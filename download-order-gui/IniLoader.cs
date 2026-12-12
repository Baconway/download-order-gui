using System;
using System.IO;
using System.Text;
using Windows.Storage;
using IniParser.Model;
using IniParser.Parser;

namespace download_order_gui
{
    internal class IniLoader
    {
        public const string AppDataFolderName = "download-order-gui";

        public const string SettingsSection = "Settings";
        public const string DecryptorKey = "Decryptor";
        public const string OutputFolderKey = "OutputFolder";

        public const string MenuSection = "DownloadOrderMenu";
        public const string GameIdKey = "GameId";
        public const string VersionKey = "Version";
        public const string SerialKey = "Serial";
        public const string DownloadOrderPathKey = "DownloadOrderPath";
        public const string EncodeKey = "Encode";
        public const string DownloadOrderUrlKey = "DownloadOrderUrl";

        private IniData _iniData = new();
        private readonly string _filePath;

        public string FilePath => _filePath;

        public IniLoader(string filePath = "settings.ini")
        {
            string fileName = string.IsNullOrWhiteSpace(filePath) ? "settings.ini" : filePath;
            _filePath = Path.IsPathRooted(fileName)
                ? fileName
                : Path.Combine(GetAppDataFolderPath(), fileName);

            LoadOrCreate();
        }

        private static string GetUnpackagedAppDataFolderPath()
        {
            string localAppData = Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData
            );
            if (string.IsNullOrWhiteSpace(localAppData))
            {
                localAppData = Environment.GetFolderPath(
                    Environment.SpecialFolder.ApplicationData
                );
            }

            if (string.IsNullOrWhiteSpace(localAppData))
            {
                localAppData = Path.GetTempPath();
            }

            return Path.Combine(localAppData, AppDataFolderName);
        }

        private static string GetAppDataFolderPath()
        {
            try
            {
                // Packaged MSIX path: %LOCALAPPDATA%\Packages\<PackageFamilyName>\LocalState
                string packagedPath = ApplicationData.Current.LocalFolder.Path;
                if (!string.IsNullOrWhiteSpace(packagedPath))
                {
                    return packagedPath;
                }
            }
            catch
            {
                // Fallback when running unpackaged without MSIX package identity
            }

            return GetUnpackagedAppDataFolderPath();
        }

        private static System.Collections.Generic.IEnumerable<string> GetSeedCandidatePaths(
            string fileName
        )
        {
            yield return Path.Combine(GetUnpackagedAppDataFolderPath(), fileName);

            string? packagedVfsPath = null;
            try
            {
                packagedVfsPath = Path.Combine(
                    Windows.ApplicationModel.Package.Current.InstalledLocation.Path,
                    "VFS",
                    "LocalAppData",
                    AppDataFolderName,
                    fileName
                );
            }
            catch
            {
                // Not running inside an MSIX package
            }

            if (!string.IsNullOrWhiteSpace(packagedVfsPath))
            {
                yield return packagedVfsPath;
            }
        }

        public void LoadOrCreate()
        {
            try
            {
                string? directory = Path.GetDirectoryName(_filePath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                // If running packaged for the first time, seed LocalState\settings.ini from packaged VFS or %LOCALAPPDATA%\download-order-gui\settings.ini
                if (!File.Exists(_filePath))
                {
                    foreach (string candidate in GetSeedCandidatePaths(Path.GetFileName(_filePath)))
                    {
                        if (
                            !string.Equals(
                                candidate,
                                _filePath,
                                StringComparison.OrdinalIgnoreCase
                            )
                            && File.Exists(candidate)
                        )
                        {
                            File.Copy(candidate, _filePath, overwrite: false);
                            break;
                        }
                    }
                }

                if (File.Exists(_filePath))
                {
                    var parser = new IniDataParser();
                    parser.Configuration.SkipInvalidLines = true;
                    parser.Configuration.AllowDuplicateKeys = true;
                    parser.Configuration.OverrideDuplicateKeys = true;

                    string content = File.ReadAllText(_filePath, Encoding.UTF8)
                        .TrimStart('\uFEFF');
                    _iniData = parser.Parse(content) ?? new IniData();

                    if (EnsureDefaultKeys(_iniData))
                    {
                        Save();
                    }

                    return;
                }
            }
            catch
            {
                _iniData = new IniData();
            }

            _iniData = CreateDefaultIniData();
            Save();
        }

        private static IniData CreateDefaultIniData()
        {
            var data = new IniData();
            EnsureDefaultKeys(data);
            return data;
        }

        private static bool EnsureDefaultKeys(IniData data)
        {
            bool modified = false;

            if (!data.Sections.ContainsSection(SettingsSection))
            {
                data.Sections.AddSection(SettingsSection);
                modified = true;
            }

            if (!data[SettingsSection].ContainsKey(DecryptorKey))
            {
                data[SettingsSection][DecryptorKey] = string.Empty;
                modified = true;
            }

            if (!data[SettingsSection].ContainsKey(OutputFolderKey))
            {
                data[SettingsSection][OutputFolderKey] = string.Empty;
                modified = true;
            }

            if (!data.Sections.ContainsSection(MenuSection))
            {
                data.Sections.AddSection(MenuSection);
                modified = true;
            }

            string[] menuKeys =
            {
                GameIdKey,
                VersionKey,
                SerialKey,
                DownloadOrderUrlKey,
                EncodeKey,
                DownloadOrderPathKey,
            };

            foreach (string key in menuKeys)
            {
                if (!data[MenuSection].ContainsKey(key))
                {
                    data[MenuSection][key] = string.Empty;
                    modified = true;
                }
            }

            return modified;
        }

        public string GetValue(string section, string key)
        {
            if (_iniData.Sections.ContainsSection(section))
            {
                var sectionData = _iniData[section];
                if (sectionData.ContainsKey(key))
                {
                    return sectionData[key] ?? string.Empty;
                }
            }

            return string.Empty;
        }

        public string SetValue(string section, string key, string value)
        {
            if (!_iniData.Sections.ContainsSection(section))
            {
                _iniData.Sections.AddSection(section);
            }

            _iniData[section][key] = value;
            Save();
            return value;
        }

        private void Save()
        {
            try
            {
                string? directory = Path.GetDirectoryName(_filePath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                File.WriteAllText(
                    _filePath,
                    _iniData.ToString(),
                    new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)
                );
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Failed to save settings.ini: {ex.Message}");
            }
        }
    }
}
