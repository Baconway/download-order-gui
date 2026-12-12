using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace download_order_gui
{
    internal class DownloadInstructions
    {
        private static readonly HttpClient _DownloadInstructionsClient = new()
        {
            Timeout = TimeSpan.FromSeconds(30),
        };

        public static string getDownloadInstructionTxt(string downloadOrderResponse)
        {
            System.Diagnostics.Debug.WriteLine(downloadOrderResponse);
            string match = Regex
                .Match(
                    downloadOrderResponse,
                    @"(?<=(?:^|&)uri=[^&\r\n]*)https?://[^|&\s]+",
                    RegexOptions.Multiline
                )
                .Value;

            return match;
        }

        public static string[] getDownloadInstructionLinks(
            string downloadInstructionTxtLink,
            string Serial
        )
        {
            return GetDownloadInstructionLinksAsync(downloadInstructionTxtLink, Serial)
                .GetAwaiter()
                .GetResult();
        }

        public static async Task<string[]> GetDownloadInstructionLinksAsync(
            string downloadInstructionTxtLink,
            string serial,
            CancellationToken cancellationToken = default
        )
        {
            if (string.IsNullOrWhiteSpace(downloadInstructionTxtLink))
            {
                return [];
            }

            string effectiveSerial = !string.IsNullOrWhiteSpace(serial)
                ? serial.Trim()
                : App.Settings.GetValue(IniLoader.MenuSection, IniLoader.SerialKey).Trim();

            using var request = new HttpRequestMessage(HttpMethod.Get, downloadInstructionTxtLink);
            if (!string.IsNullOrWhiteSpace(effectiveSerial))
            {
                request.Headers.TryAddWithoutValidation("User-Agent", effectiveSerial);
            }

            using HttpResponseMessage response = await _DownloadInstructionsClient.SendAsync(
                request,
                cancellationToken
            );
            response.EnsureSuccessStatusCode();

            string content = await response.Content.ReadAsStringAsync(cancellationToken);

            string[] matches = Regex
                .Matches(
                    content,
                    @"(?<=^[ \t]*INSTALL\d+=[ \t]*)https?://[^;\s]+",
                    RegexOptions.Multiline
                )
                .Select(m => m.Value)
                .ToArray();

            return matches;
        }

        public static Dictionary<string, string> GetDownloadInstructionNames(string[] DownloadLinks)
        {
            var names = new Dictionary<string, string>();
            for (int i = 0; i < DownloadLinks.Length; i++)
            {
                string optName = Regex.Match(DownloadLinks[i], @"(?<=_)[A-Za-z]\d+(?=_)").Value;
                if (string.IsNullOrWhiteSpace(optName))
                {
                    optName = Regex.Match(DownloadLinks[i], @"(?<=/[^/_]+_)[^_]+(?=_)").Value;
                }

                if (!string.IsNullOrWhiteSpace(optName))
                {
                    names[optName] = DownloadLinks[i];
                }
            }

            return names;
        }
    }
}
