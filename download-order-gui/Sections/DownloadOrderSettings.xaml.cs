using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;

namespace download_order_gui.Sections
{
    public sealed partial class DownloadOrderSettings : Page
    {
        private readonly IniLoader _iniLoader;
        private bool _isUpdatingUi;

        public DownloadOrderSettings()
        {
            InitializeComponent();
            _iniLoader = App.Settings;

            DecryptorTextBox.TextChanged += DecryptorTextBox_TextChanged;
            OutputFolderTextBox.TextChanged += OutputFolderTextBox_TextChanged;

            LoadSettingsIntoUi();
        }

        private void LoadSettingsIntoUi()
        {
            _iniLoader.LoadOrCreate();

            _isUpdatingUi = true;
            try
            {
                DecryptorTextBox.Text = _iniLoader.GetValue(
                    IniLoader.SettingsSection,
                    IniLoader.DecryptorKey
                );
                OutputFolderTextBox.Text = _iniLoader.GetValue(
                    IniLoader.SettingsSection,
                    IniLoader.OutputFolderKey
                );
                IniPathText.Text = $"Configuration saved automatically to {_iniLoader.FilePath}";
            }
            finally
            {
                _isUpdatingUi = false;
            }

            UpdateValidationWarnings();
        }

        private void UpdateValidationWarnings()
        {
            bool decryptorEmpty = string.IsNullOrWhiteSpace(DecryptorTextBox.Text);
            bool outputEmpty = string.IsNullOrWhiteSpace(OutputFolderTextBox.Text);

            DecryptorEmptyWarningText.Visibility = decryptorEmpty
                ? Visibility.Visible
                : Visibility.Collapsed;
            OutputFolderEmptyWarningText.Visibility = outputEmpty
                ? Visibility.Visible
                : Visibility.Collapsed;

            var missing = new List<string>();
            if (decryptorEmpty)
            {
                missing.Add("Decryptor Executable");
            }

            if (outputEmpty)
            {
                missing.Add("Output Folder");
            }

            if (missing.Count > 0)
            {
                SettingsWarningInfoBar.Message =
                    $"Please provide a value for: {string.Join(", ", missing)}.";
                SettingsWarningInfoBar.IsOpen = true;
            }
            else
            {
                SettingsWarningInfoBar.IsOpen = false;
            }
        }

        private void DecryptorTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_isUpdatingUi || sender is not TextBox textBox)
            {
                return;
            }

            _iniLoader.SetValue(IniLoader.SettingsSection, IniLoader.DecryptorKey, textBox.Text);
            UpdateValidationWarnings();
        }

        private void OutputFolderTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_isUpdatingUi || sender is not TextBox textBox)
            {
                return;
            }

            _iniLoader.SetValue(IniLoader.SettingsSection, IniLoader.OutputFolderKey, textBox.Text);
            UpdateValidationWarnings();
        }

        private async void BrowseDecryptorButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button senderButton)
            {
                return;
            }

            senderButton.IsEnabled = false;
            try
            {
                WindowId windowId =
                    senderButton.XamlRoot?.ContentIslandEnvironment?.AppWindowId
                    ?? App.MainWindow?.AppWindow.Id
                    ?? default;

                string? selectedExe = await PickDecryptorExeAsync(windowId, DecryptorTextBox.Text);
                if (!string.IsNullOrEmpty(selectedExe))
                {
                    SetSettingAndTextBox(DecryptorTextBox, IniLoader.DecryptorKey, selectedExe);
                }
            }
            finally
            {
                senderButton.IsEnabled = true;
            }
        }

        private async void BrowseOutputButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button senderButton)
            {
                return;
            }

            senderButton.IsEnabled = false;
            try
            {
                WindowId windowId =
                    senderButton.XamlRoot?.ContentIslandEnvironment?.AppWindowId
                    ?? App.MainWindow?.AppWindow.Id
                    ?? default;

                string? selectedFolder = await PickOutputFolderAsync(
                    windowId,
                    OutputFolderTextBox.Text
                );
                if (!string.IsNullOrEmpty(selectedFolder))
                {
                    SetSettingAndTextBox(
                        OutputFolderTextBox,
                        IniLoader.OutputFolderKey,
                        selectedFolder
                    );
                }
            }
            finally
            {
                senderButton.IsEnabled = true;
            }
        }

        private void SetSettingAndTextBox(TextBox textBox, string key, string value)
        {
            _isUpdatingUi = true;
            try
            {
                textBox.Text = value;
            }
            finally
            {
                _isUpdatingUi = false;
            }

            _iniLoader.SetValue(IniLoader.SettingsSection, key, value);
            UpdateValidationWarnings();
        }

        private static async Task<string?> PickDecryptorExeAsync(
            WindowId windowId,
            string? currentPath
        )
        {
            try
            {
                var picker = new FileOpenPicker(windowId)
                {
                    SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
                    CommitButtonText = "Select Decryptor",
                    ViewMode = PickerViewMode.List,
                };
                picker.FileTypeFilter.Add(".exe");

                TrySetStartFolder(
                    currentPath,
                    isFilePath: true,
                    dir => picker.SuggestedStartFolder = dir
                );

                PickFileResult? result = await picker.PickSingleFileAsync();
                return result?.Path;
            }
            catch
            {
                if (App.MainWindow is null)
                {
                    throw;
                }

                var fallbackPicker = new Windows.Storage.Pickers.FileOpenPicker
                {
                    SuggestedStartLocation = Windows.Storage.Pickers.PickerLocationId.DocumentsLibrary,
                    CommitButtonText = "Select Decryptor",
                    ViewMode = Windows.Storage.Pickers.PickerViewMode.List,
                };
                fallbackPicker.FileTypeFilter.Add(".exe");

                IntPtr hwnd = WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow);
                WinRT.Interop.InitializeWithWindow.Initialize(fallbackPicker, hwnd);

                Windows.Storage.StorageFile? file = await fallbackPicker.PickSingleFileAsync();
                return file?.Path;
            }
        }

        private static async Task<string?> PickOutputFolderAsync(
            WindowId windowId,
            string? currentPath
        )
        {
            try
            {
                var picker = new FolderPicker(windowId)
                {
                    SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
                    CommitButtonText = "Select Output Folder",
                    ViewMode = PickerViewMode.List,
                };

                TrySetStartFolder(
                    currentPath,
                    isFilePath: false,
                    dir => picker.SuggestedStartFolder = dir
                );

                PickFolderResult? result = await picker.PickSingleFolderAsync();
                return result?.Path;
            }
            catch
            {
                if (App.MainWindow is null)
                {
                    throw;
                }

                var fallbackPicker = new Windows.Storage.Pickers.FolderPicker
                {
                    SuggestedStartLocation = Windows.Storage.Pickers.PickerLocationId.DocumentsLibrary,
                    CommitButtonText = "Select Output Folder",
                    ViewMode = Windows.Storage.Pickers.PickerViewMode.List,
                };
                fallbackPicker.FileTypeFilter.Add("*");

                IntPtr hwnd = WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow);
                WinRT.Interop.InitializeWithWindow.Initialize(fallbackPicker, hwnd);

                Windows.Storage.StorageFolder? folder = await fallbackPicker.PickSingleFolderAsync();
                return folder?.Path;
            }
        }

        private static void TrySetStartFolder(
            string? currentPath,
            bool isFilePath,
            Action<string> applyFolder
        )
        {
            if (string.IsNullOrWhiteSpace(currentPath))
            {
                return;
            }

            try
            {
                string? directory = isFilePath ? Path.GetDirectoryName(currentPath) : currentPath;
                if (
                    !string.IsNullOrWhiteSpace(directory)
                    && Path.IsPathRooted(directory)
                    && Directory.Exists(directory)
                )
                {
                    applyFolder(directory);
                }
            }
            catch
            {
                // Ignore invalid paths and keep SuggestedStartLocation
            }
        }
    }
}
