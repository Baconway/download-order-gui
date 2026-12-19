using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Microsoft.UI.Xaml;

namespace download_order_gui
{
    public sealed class OptionFolderItem
    {
        public string OptionName { get; set; } = string.Empty;
        public string FolderPath { get; set; } = string.Empty;
        public IReadOnlyList<OptionInformationItem> InformationItems { get; set; } =
            Array.Empty<OptionInformationItem>();

        public bool HasInformation => InformationItems.Count > 0;

        public Visibility NoNewsVisibility =>
            HasInformation ? Visibility.Collapsed : Visibility.Visible;

        public Visibility HasNewsVisibility =>
            HasInformation ? Visibility.Visible : Visibility.Collapsed;

        public string InfoCountBadgeText =>
            InformationItems.Count == 1 ? "1 item" : $"{InformationItems.Count} items";
    }

    public sealed class OptionInformationItem
    {
        public string FolderName { get; set; } = string.Empty;
        public string FolderPath { get; set; } = string.Empty;
        public string XmlFilePath { get; set; } = string.Empty;
        public string InfoText { get; set; } = string.Empty;
        public string EventId { get; set; } = string.Empty;
        public DateTime? LiveDate { get; set; }
        public string FormattedDate { get; set; } = string.Empty;
        public string FileNamePath { get; set; } = string.Empty;
        public string ResolvedImagePath { get; set; } = string.Empty;
        public string InfoKind { get; set; } = string.Empty;
        public bool HasValidImageFile { get; set; }

        public string DisplayTitle =>
            !string.IsNullOrWhiteSpace(InfoText) ? InfoText : FolderName;

        public Visibility InfoKindVisibility =>
            string.IsNullOrWhiteSpace(InfoKind) ? Visibility.Collapsed : Visibility.Visible;
    }

    public static class OptionXMLReader
    {
        private static readonly HashSet<string> SupportedImageExtensions = new(
            StringComparer.OrdinalIgnoreCase
        )
        {
            ".png",
            ".jpg",
            ".jpeg",
            ".bmp",
            ".gif",
            ".webp",
        };

        public static List<OptionFolderItem> LoadOptionsFromOutputDirectory(string? outputFolderPath)
        {
            var results = new List<OptionFolderItem>();
            if (string.IsNullOrWhiteSpace(outputFolderPath) || !Directory.Exists(outputFolderPath))
            {
                return results;
            }

            string[] subDirectories;
            try
            {
                subDirectories = Directory.GetDirectories(outputFolderPath);
            }
            catch
            {
                return results;
            }

            foreach (
                string dirPath in subDirectories.OrderBy(
                    Path.GetFileName,
                    StringComparer.OrdinalIgnoreCase
                )
            )
            {
                string optionName = Path.GetFileName(dirPath);
                if (string.IsNullOrWhiteSpace(optionName))
                {
                    continue;
                }

                List<OptionInformationItem> infoItems = ReadOptionInformationItems(dirPath);
                results.Add(
                    new OptionFolderItem
                    {
                        OptionName = optionName,
                        FolderPath = dirPath,
                        InformationItems = infoItems,
                    }
                );
            }

            return results;
        }

        public static List<OptionInformationItem> ReadOptionInformationItems(string optionFolderPath)
        {
            var items = new List<OptionInformationItem>();
            if (string.IsNullOrWhiteSpace(optionFolderPath) || !Directory.Exists(optionFolderPath))
            {
                return items;
            }

            string informationRoot = Path.Combine(optionFolderPath, "Information");
            if (!Directory.Exists(informationRoot))
            {
                return items;
            }

            string[] infoSubDirs;
            try
            {
                infoSubDirs = Directory.GetDirectories(informationRoot);
            }
            catch
            {
                return items;
            }

            foreach (
                string infoDir in infoSubDirs.OrderBy(
                    Path.GetFileName,
                    StringComparer.OrdinalIgnoreCase
                )
            )
            {
                string xmlPath = Path.Combine(infoDir, "Information.xml");
                if (!File.Exists(xmlPath))
                {
                    continue;
                }

                OptionInformationItem? parsed = ReadInformationXml(xmlPath);
                if (parsed is not null)
                {
                    items.Add(parsed);
                }
            }

            return items;
        }

        public static OptionInformationItem? ReadInformationXml(string xmlFilePath)
        {
            if (string.IsNullOrWhiteSpace(xmlFilePath) || !File.Exists(xmlFilePath))
            {
                return null;
            }

            try
            {
                string folderPath = Path.GetDirectoryName(xmlFilePath) ?? string.Empty;
                string folderName = Path.GetFileName(folderPath);

                XDocument doc = XDocument.Load(xmlFilePath);
                XElement? root = doc.Root;
                if (root is null)
                {
                    return null;
                }

                string infoText = root.Element("infoText")?.Value?.Trim() ?? string.Empty;
                string eventId =
                    root.Element("eventName")?.Element("id")?.Value?.Trim() ?? string.Empty;
                if (string.IsNullOrWhiteSpace(eventId) || eventId == "-1" || eventId == "0")
                {
                    eventId = root.Element("name")?.Element("id")?.Value?.Trim() ?? eventId;
                }

                string fileNamePath =
                    root.Element("fileName")?.Element("path")?.Value?.Trim() ?? string.Empty;
                string infoKind = root.Element("infoKind")?.Value?.Trim() ?? string.Empty;

                DateTime? liveDate = TryParseEventDate(eventId, out DateTime parsedDate)
                    ? parsedDate
                    : TryParseEventDate(folderName, out DateTime folderDate)
                        ? folderDate
                        : null;

                string formattedDate = liveDate.HasValue
                    ? liveDate.Value.ToString("d", CultureInfo.CurrentCulture)
                    : !string.IsNullOrWhiteSpace(eventId)
                        ? eventId
                        : "Unknown date";

                (string resolvedImagePath, bool hasValidImage) = ResolveImageFile(
                    folderPath,
                    fileNamePath
                );

                return new OptionInformationItem
                {
                    FolderName = folderName,
                    FolderPath = folderPath,
                    XmlFilePath = xmlFilePath,
                    InfoText = infoText,
                    EventId = eventId,
                    LiveDate = liveDate,
                    FormattedDate = formattedDate,
                    FileNamePath = fileNamePath,
                    ResolvedImagePath = resolvedImagePath,
                    InfoKind = infoKind,
                    HasValidImageFile = hasValidImage,
                };
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"Failed to parse Information.xml at '{xmlFilePath}': {ex.Message}"
                );
                return null;
            }
        }

        public static bool TryParseEventDate(string? rawValue, out DateTime date)
        {
            date = default;
            if (string.IsNullOrWhiteSpace(rawValue))
            {
                return false;
            }

            // Extract the first contiguous run of at least 6 digits (e.g. "260626011" or "20260626011")
            int start = -1;
            int length = 0;
            for (int i = 0; i < rawValue.Length; i++)
            {
                if (char.IsDigit(rawValue[i]))
                {
                    if (start < 0)
                    {
                        start = i;
                    }

                    length++;
                }
                else if (start >= 0)
                {
                    if (length >= 6)
                    {
                        break;
                    }

                    start = -1;
                    length = 0;
                }
            }

            if (start < 0 || length < 6)
            {
                return false;
            }

            string digits = rawValue.Substring(start, length);

            // Check 4-digit year format first: YYYYMMDD... (e.g. 20260626011)
            if (
                digits.Length >= 8
                && (digits.StartsWith("19", StringComparison.Ordinal)
                    || digits.StartsWith("20", StringComparison.Ordinal))
                && DateTime.TryParseExact(
                    digits.Substring(0, 8),
                    "yyyyMMdd",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out date
                )
            )
            {
                return true;
            }

            // 2-digit year format: YYMMDD__ORDER (e.g. 260626011 -> 2026-06-26)
            if (
                int.TryParse(digits.AsSpan(0, 2), out int yy)
                && int.TryParse(digits.AsSpan(2, 2), out int month)
                && int.TryParse(digits.AsSpan(4, 2), out int day)
            )
            {
                int year = 2000 + yy;
                if (month is >= 1 and <= 12 && day >= 1 && day <= DateTime.DaysInMonth(year, month))
                {
                    date = new DateTime(year, month, day);
                    return true;
                }
            }

            return false;
        }

        private static (string ResolvedPath, bool IsValidImage) ResolveImageFile(
            string folderPath,
            string xmlFileNamePath
        )
        {
            if (!string.IsNullOrWhiteSpace(xmlFileNamePath))
            {
                string candidate = Path.IsPathRooted(xmlFileNamePath)
                    ? xmlFileNamePath
                    : Path.Combine(folderPath, xmlFileNamePath);

                string ext = Path.GetExtension(candidate);
                if (SupportedImageExtensions.Contains(ext) && File.Exists(candidate))
                {
                    return (candidate, true);
                }
            }

            // Fallback: check if any .png exists inside the InformationXXXXX directory
            try
            {
                string? fallbackPng = Directory
                    .GetFiles(folderPath, "*.png")
                    .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                    .FirstOrDefault();
                if (!string.IsNullOrWhiteSpace(fallbackPng))
                {
                    return (fallbackPng, true);
                }
            }
            catch
            {
                // Ignore directory read errors
            }

            string rawPath = !string.IsNullOrWhiteSpace(xmlFileNamePath)
                ? Path.Combine(folderPath, xmlFileNamePath)
                : string.Empty;
            return (rawPath, false);
        }
    }
}
