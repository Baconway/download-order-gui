using System;
using System.IO;
using System.Linq;

namespace download_order_gui
{
    internal static class OutputDirectory
    {
        public static string[] GetAllOptionsFromDirectory()
        {
            string outputFolder = App.Settings.GetValue(
                IniLoader.SettingsSection,
                IniLoader.OutputFolderKey
            );

            if (string.IsNullOrWhiteSpace(outputFolder) || !Directory.Exists(outputFolder))
            {
                return [];
            }

            return Directory
                .GetDirectories(outputFolder)
                .Select(Path.GetFileName)
                .Where(name => name is not null)
                .ToArray()!;
        }
    }
}
