using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace download_order_gui
{
    public enum DownloadStep
    {
        Idle,
        Downloading,
        ExtractingFile,
        MovingToOutput,
        Completed,
        Failed,
    }

    public sealed class DownloadProgressReport
    {
        public DownloadStep Step { get; init; }
        public string OptionName { get; init; } = string.Empty;
        public int CurrentItemIndex { get; init; }
        public int TotalItems { get; init; }
        public double? DownloadPercentage { get; init; }
        public long BytesReceived { get; init; }
        public long? TotalBytes { get; init; }
        public string DetailMessage { get; init; } = string.Empty;
    }

    internal static class DownloadOrderService
    {
        private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

        private static readonly HttpClient _downloadOrderClient = new()
        {
            Timeout = RequestTimeout,
        };

        private static readonly HttpClient _fileDownloadClient = new()
        {
            Timeout = Timeout.InfiniteTimeSpan,
        };

        public static string GetFullDownloadOrderPath(IniLoader iniLoader)
        {
            string url = iniLoader.GetValue(IniLoader.MenuSection, IniLoader.DownloadOrderUrlKey);
            string path = iniLoader.GetValue(IniLoader.MenuSection, IniLoader.DownloadOrderPathKey);
            return $"{url}{path}";
        }

        public static async Task<string> GetDownloadLinksAsync(
            IniLoader iniLoader,
            string gameId,
            string version,
            string serial,
            string encode,
            CancellationToken cancellationToken = default
        )
        {
            string downloadOrder = GetFullDownloadOrderPath(iniLoader);
            if (string.IsNullOrWhiteSpace(downloadOrder))
            {
                throw new InvalidOperationException(
                    "Download Order URL and Path must be provided before fetching."
                );
            }

            string urlEncodedParams =
                $"game_id={gameId}&ver={version}&serial={serial}&encode={encode}";

            byte[] bytes = Encoding.UTF8.GetBytes(urlEncodedParams);
            string base64 = Convert.ToBase64String(bytes);
            byte[] zlibCompressed = ZlibHelper.Compress(Convert.FromBase64String(base64));

            using var request = new HttpRequestMessage(HttpMethod.Post, downloadOrder)
            {
                Content = new StringContent(
                    Convert.ToBase64String(zlibCompressed),
                    Encoding.UTF8,
                    "application/x-www-form-urlencoded"
                ),
                Headers = { { "User-Agent", "Windows/3.0" }, { "Pragma", "DFI" } },
            };

            using HttpResponseMessage response = await _downloadOrderClient.SendAsync(
                request,
                cancellationToken
            );
            response.EnsureSuccessStatusCode();

            string newString = await response.Content.ReadAsStringAsync(cancellationToken);
            byte[] zlibDecompressed = ZlibHelper.Decompress(Convert.FromBase64String(newString));
            return Encoding.UTF8.GetString(zlibDecompressed);
        }

        public static Dictionary<string, DownloadOptions> AssembleDownloadOptionsDictionary(
            IniLoader iniLoader,
            Dictionary<string, string> downloadOptionsDict
        )
        {
            var downloadOptions = new Dictionary<string, DownloadOptions>();
            string outputFolder = iniLoader.GetValue(
                IniLoader.SettingsSection,
                IniLoader.OutputFolderKey
            );

            var installedFolders =
                !string.IsNullOrWhiteSpace(outputFolder) && Directory.Exists(outputFolder)
                    ? Directory
                        .GetDirectories(outputFolder)
                        .Select(Path.GetFileName)
                        .Where(name => name is not null)
                        .ToHashSet(StringComparer.OrdinalIgnoreCase)!
                    : new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var (name, link) in downloadOptionsDict)
            {
                downloadOptions[name] = new DownloadOptions
                {
                    OptionName = name,
                    OptionDownloadLink = link,
                    IsOptionInstalled = installedFolders.Contains(name),
                };
            }

            return downloadOptions;
        }

        public static async Task DownloadAndDecryptOptionAsync(
            IniLoader iniLoader,
            DownloadOptions option,
            IProgress<DownloadProgressReport>? progress = null,
            int currentItemIndex = 1,
            int totalItems = 1,
            CancellationToken cancellationToken = default
        )
        {
            string decryptorPath = iniLoader.GetValue(
                IniLoader.SettingsSection,
                IniLoader.DecryptorKey
            );
            string outputFolder = iniLoader.GetValue(
                IniLoader.SettingsSection,
                IniLoader.OutputFolderKey
            );

            if (string.IsNullOrWhiteSpace(decryptorPath) || !File.Exists(decryptorPath))
            {
                throw new FileNotFoundException(
                    "Decryptor executable not found. Please configure a valid .exe in Settings.",
                    decryptorPath
                );
            }

            if (string.IsNullOrWhiteSpace(outputFolder))
            {
                throw new InvalidOperationException(
                    "Output folder is not configured. Please select an output directory in Settings."
                );
            }

            Directory.CreateDirectory(outputFolder);

            string workDir = Path.Combine(
                Path.GetTempPath(),
                "download-order-gui",
                Guid.NewGuid().ToString("N")
            );
            Directory.CreateDirectory(workDir);

            try
            {
                string optFileName = Path.GetFileName(new Uri(option.OptionDownloadLink).LocalPath);
                if (string.IsNullOrWhiteSpace(optFileName))
                {
                    optFileName = $"{option.OptionName}.opt";
                }

                string optFilePath = Path.Combine(workDir, optFileName);

                // Step 1: Downloading
                progress?.Report(
                    new DownloadProgressReport
                    {
                        Step = DownloadStep.Downloading,
                        OptionName = option.OptionName,
                        CurrentItemIndex = currentItemIndex,
                        TotalItems = totalItems,
                        DownloadPercentage = 0,
                        DetailMessage = $"Connecting to download {optFileName}...",
                    }
                );

                string serial = iniLoader
                    .GetValue(IniLoader.MenuSection, IniLoader.SerialKey)
                    .Trim();

                using (
                    var headerTimeoutCts = CancellationTokenSource.CreateLinkedTokenSource(
                        cancellationToken
                    )
                )
                {
                    headerTimeoutCts.CancelAfter(RequestTimeout);

                    using var downloadRequest = new HttpRequestMessage(
                        HttpMethod.Get,
                        option.OptionDownloadLink
                    );
                    if (!string.IsNullOrWhiteSpace(serial))
                    {
                        downloadRequest.Headers.TryAddWithoutValidation("User-Agent", serial);
                    }

                    using HttpResponseMessage response = await _fileDownloadClient.SendAsync(
                        downloadRequest,
                        HttpCompletionOption.ResponseHeadersRead,
                        headerTimeoutCts.Token
                    );
                    response.EnsureSuccessStatusCode();

                    long? totalBytes = response.Content.Headers.ContentLength;
                    await using Stream networkStream = await response.Content.ReadAsStreamAsync(
                        headerTimeoutCts.Token
                    );
                    await using FileStream fs = new(
                        optFilePath,
                        FileMode.Create,
                        FileAccess.Write,
                        FileShare.None,
                        bufferSize: 81920,
                        useAsync: true
                    );

                    byte[] buffer = new byte[81920];
                    long totalRead = 0;
                    long lastReportTick = 0;

                    while (true)
                    {
                        using var readTimeoutCts = CancellationTokenSource.CreateLinkedTokenSource(
                            cancellationToken
                        );
                        readTimeoutCts.CancelAfter(RequestTimeout);

                        int bytesRead = await networkStream.ReadAsync(
                            buffer,
                            readTimeoutCts.Token
                        );
                        if (bytesRead == 0)
                        {
                            break;
                        }

                        await fs.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken);
                        totalRead += bytesRead;

                        long now = Environment.TickCount64;
                        if (now - lastReportTick >= 50)
                        {
                            lastReportTick = now;
                            double? pct =
                                totalBytes is > 0
                                    ? Math.Min(100.0, (double)totalRead / totalBytes.Value * 100.0)
                                    : null;

                            progress?.Report(
                                new DownloadProgressReport
                                {
                                    Step = DownloadStep.Downloading,
                                    OptionName = option.OptionName,
                                    CurrentItemIndex = currentItemIndex,
                                    TotalItems = totalItems,
                                    BytesReceived = totalRead,
                                    TotalBytes = totalBytes,
                                    DownloadPercentage = pct,
                                    DetailMessage = FormatDownloadDetail(
                                        optFileName,
                                        totalRead,
                                        totalBytes
                                    ),
                                }
                            );
                        }
                    }

                    progress?.Report(
                        new DownloadProgressReport
                        {
                            Step = DownloadStep.Downloading,
                            OptionName = option.OptionName,
                            CurrentItemIndex = currentItemIndex,
                            TotalItems = totalItems,
                            BytesReceived = totalRead,
                            TotalBytes = totalBytes ?? totalRead,
                            DownloadPercentage = 100,
                            DetailMessage = FormatDownloadDetail(
                                optFileName,
                                totalRead,
                                totalBytes ?? totalRead
                            ),
                        }
                    );
                }

                // Step 2: Extracting file
                progress?.Report(
                    new DownloadProgressReport
                    {
                        Step = DownloadStep.ExtractingFile,
                        OptionName = option.OptionName,
                        CurrentItemIndex = currentItemIndex,
                        TotalItems = totalItems,
                        DetailMessage =
                            $"Extracting {optFileName} using {Path.GetFileName(decryptorPath)}...",
                    }
                );

                var startInfo = new ProcessStartInfo
                {
                    FileName = decryptorPath,
                    Arguments = $"\"{optFileName}\"",
                    WorkingDirectory = workDir,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                };

                using Process process =
                    Process.Start(startInfo)
                    ?? throw new InvalidOperationException("Failed to start decryptor process.");
                await process.WaitForExitAsync(cancellationToken);

                if (process.ExitCode != 0)
                {
                    throw new InvalidOperationException(
                        $"Decryptor exited with code {process.ExitCode}."
                    );
                }

                if (File.Exists(optFilePath))
                {
                    File.Delete(optFilePath);
                }

                // Step 3: Moving to output
                string targetFolder = Path.Combine(outputFolder, option.OptionName);
                progress?.Report(
                    new DownloadProgressReport
                    {
                        Step = DownloadStep.MovingToOutput,
                        OptionName = option.OptionName,
                        CurrentItemIndex = currentItemIndex,
                        TotalItems = totalItems,
                        DetailMessage = $"Moving {option.OptionName} to {targetFolder}...",
                    }
                );

                await Task.Run(
                    () => MoveExtractedContentsToTarget(workDir, targetFolder),
                    cancellationToken
                );

                // Step 4: Completed
                progress?.Report(
                    new DownloadProgressReport
                    {
                        Step = DownloadStep.Completed,
                        OptionName = option.OptionName,
                        CurrentItemIndex = currentItemIndex,
                        TotalItems = totalItems,
                        DownloadPercentage = 100,
                        DetailMessage = $"Installed {option.OptionName} to {targetFolder}",
                    }
                );
            }
            finally
            {
                if (Directory.Exists(workDir))
                {
                    try
                    {
                        Directory.Delete(workDir, recursive: true);
                    }
                    catch
                    {
                        // Ignore cleanup errors
                    }
                }
            }
        }

        private static string FormatDownloadDetail(
            string fileName,
            long bytesReceived,
            long? totalBytes
        )
        {
            string receivedText = FormatBytes(bytesReceived);
            if (totalBytes is > 0)
            {
                string totalText = FormatBytes(totalBytes.Value);
                double pct = Math.Min(100.0, (double)bytesReceived / totalBytes.Value * 100.0);
                return $"Downloading {fileName} — {receivedText} / {totalText} ({pct:0.#}%)";
            }

            return $"Downloading {fileName} — {receivedText}";
        }

        private static string FormatBytes(long bytes)
        {
            const double KB = 1024.0;
            const double MB = KB * 1024.0;
            const double GB = MB * 1024.0;

            if (bytes >= GB)
            {
                return $"{bytes / GB:0.00} GB";
            }

            if (bytes >= MB)
            {
                return $"{bytes / MB:0.0} MB";
            }

            if (bytes >= KB)
            {
                return $"{bytes / KB:0.0} KB";
            }

            return $"{bytes} B";
        }

        private static void MoveExtractedContentsToTarget(string workDir, string targetFolder)
        {
            if (Directory.Exists(targetFolder))
            {
                Directory.Delete(targetFolder, recursive: true);
            }

            string[] extractedDirs = Directory.GetDirectories(workDir);
            string[] extractedFiles = Directory.GetFiles(workDir);

            if (extractedDirs.Length == 1 && extractedFiles.Length == 0)
            {
                MoveDirectoryCrossVolume(extractedDirs[0], targetFolder);
            }
            else
            {
                Directory.CreateDirectory(targetFolder);
                foreach (string dir in extractedDirs)
                {
                    MoveDirectoryCrossVolume(
                        dir,
                        Path.Combine(targetFolder, Path.GetFileName(dir))
                    );
                }

                foreach (string file in extractedFiles)
                {
                    MoveFileCrossVolume(file, Path.Combine(targetFolder, Path.GetFileName(file)));
                }
            }
        }

        private static void MoveDirectoryCrossVolume(string sourceDir, string destDir)
        {
            string? sourceRoot = Path.GetPathRoot(Path.GetFullPath(sourceDir));
            string? destRoot = Path.GetPathRoot(Path.GetFullPath(destDir));

            if (string.Equals(sourceRoot, destRoot, StringComparison.OrdinalIgnoreCase))
            {
                Directory.Move(sourceDir, destDir);
                return;
            }

            CopyDirectoryRecursive(sourceDir, destDir);
            Directory.Delete(sourceDir, recursive: true);
        }

        private static void CopyDirectoryRecursive(string sourceDir, string destDir)
        {
            Directory.CreateDirectory(destDir);

            foreach (string file in Directory.GetFiles(sourceDir))
            {
                string destFile = Path.Combine(destDir, Path.GetFileName(file));
                File.Copy(file, destFile, overwrite: true);
            }

            foreach (string subDir in Directory.GetDirectories(sourceDir))
            {
                string destSubDir = Path.Combine(destDir, Path.GetFileName(subDir));
                CopyDirectoryRecursive(subDir, destSubDir);
            }
        }

        private static void MoveFileCrossVolume(string sourceFile, string destFile)
        {
            string? sourceRoot = Path.GetPathRoot(Path.GetFullPath(sourceFile));
            string? destRoot = Path.GetPathRoot(Path.GetFullPath(destFile));

            if (string.Equals(sourceRoot, destRoot, StringComparison.OrdinalIgnoreCase))
            {
                File.Move(sourceFile, destFile, overwrite: true);
                return;
            }

            File.Copy(sourceFile, destFile, overwrite: true);
            File.Delete(sourceFile);
        }
    }
}
