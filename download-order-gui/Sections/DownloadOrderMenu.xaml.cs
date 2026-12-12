using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace download_order_gui.Sections
{
    public sealed partial class DownloadOrderMenu : Page
    {
        private static readonly (string Key, string Label)[] MenuFields =
        {
            (IniLoader.GameIdKey, "Game ID"),
            (IniLoader.VersionKey, "Version"),
            (IniLoader.SerialKey, "Serial"),
            (IniLoader.DownloadOrderUrlKey, "Order Base URL"),
            (IniLoader.EncodeKey, "Encode"),
            (IniLoader.DownloadOrderPathKey, "Order Endpoint"),
        };

        private readonly IniLoader _iniLoader;
        private readonly Dictionary<string, TextBox> _textBoxesByKey = new();
        private readonly Dictionary<TextBox, string> _keysByTextBox = new();
        private bool _isUpdatingUi;
        private DownloadStep _lastActiveStep = DownloadStep.Idle;

        public ObservableCollection<DownloadOptions> DownloadOptionsCollection { get; } = new();

        public string GameId
        {
            get => GetField(IniLoader.GameIdKey);
            set => SetField(IniLoader.GameIdKey, value);
        }

        public string Version
        {
            get => GetField(IniLoader.VersionKey);
            set => SetField(IniLoader.VersionKey, value);
        }

        public string Serial
        {
            get => GetField(IniLoader.SerialKey);
            set => SetField(IniLoader.SerialKey, value);
        }

        public string DownloadOrderPath
        {
            get => GetField(IniLoader.DownloadOrderPathKey);
            set => SetField(IniLoader.DownloadOrderPathKey, value);
        }

        public string Encode
        {
            get => GetField(IniLoader.EncodeKey);
            set => SetField(IniLoader.EncodeKey, value);
        }

        public string DownloadOrderUrl
        {
            get => GetField(IniLoader.DownloadOrderUrlKey);
            set => SetField(IniLoader.DownloadOrderUrlKey, value);
        }

        public DownloadOrderMenu()
        {
            InitializeComponent();
            _iniLoader = App.Settings;

            DownloadOptionsCollection.CollectionChanged += (_, _) => UpdatePackageSummary();

            BindInputGrid();
            LoadInputsFromIni();
            UpdatePackageSummary();
            UpdateEmptyFieldWarnings();
            SetStepperState(DownloadStep.Idle);
        }

        private void BindInputGrid()
        {
            foreach (UIElement child in InputFieldsGrid.Children)
            {
                if (child is TextBox textBox && Grid.GetColumn(textBox) == 1)
                {
                    int row = Grid.GetRow(textBox);
                    if (row >= 0 && row < MenuFields.Length)
                    {
                        string key = MenuFields[row].Key;
                        _textBoxesByKey[key] = textBox;
                        _keysByTextBox[textBox] = key;
                        textBox.TextChanged += InputTextBox_TextChanged;
                    }
                }
            }
        }

        private void LoadInputsFromIni()
        {
            _iniLoader.LoadOrCreate();

            _isUpdatingUi = true;
            try
            {
                foreach (var (key, textBox) in _textBoxesByKey)
                {
                    textBox.Text = _iniLoader.GetValue(IniLoader.MenuSection, key);
                }
            }
            finally
            {
                _isUpdatingUi = false;
            }
        }

        private void InputTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_isUpdatingUi || sender is not TextBox textBox)
            {
                return;
            }

            if (_keysByTextBox.TryGetValue(textBox, out string? key))
            {
                _iniLoader.SetValue(IniLoader.MenuSection, key, textBox.Text);
                UpdateEmptyFieldWarnings();
            }
        }

        private string GetField(string key)
        {
            if (_textBoxesByKey.TryGetValue(key, out TextBox? textBox))
            {
                return textBox.Text;
            }

            return _iniLoader.GetValue(IniLoader.MenuSection, key);
        }

        private void SetField(string key, string value)
        {
            string normalized = value ?? string.Empty;

            if (_textBoxesByKey.TryGetValue(key, out TextBox? textBox))
            {
                _isUpdatingUi = true;
                try
                {
                    textBox.Text = normalized;
                }
                finally
                {
                    _isUpdatingUi = false;
                }
            }

            _iniLoader.SetValue(IniLoader.MenuSection, key, normalized);
            UpdateEmptyFieldWarnings();
        }

        private List<(string Key, string Label)> GetEmptyMenuFields()
        {
            var missing = new List<(string Key, string Label)>();
            foreach (var (key, label) in MenuFields)
            {
                if (string.IsNullOrWhiteSpace(GetField(key)))
                {
                    missing.Add((key, label));
                }
            }

            return missing;
        }

        private List<string> GetEmptySettingsFields()
        {
            var missing = new List<string>();
            if (
                string.IsNullOrWhiteSpace(
                    _iniLoader.GetValue(IniLoader.SettingsSection, IniLoader.DecryptorKey)
                )
            )
            {
                missing.Add("Decryptor Executable");
            }

            if (
                string.IsNullOrWhiteSpace(
                    _iniLoader.GetValue(IniLoader.SettingsSection, IniLoader.OutputFolderKey)
                )
            )
            {
                missing.Add("Output Folder");
            }

            return missing;
        }

        private void UpdateEmptyFieldWarnings()
        {
            List<(string Key, string Label)> emptyMenu = GetEmptyMenuFields();
            List<string> emptySettings = GetEmptySettingsFields();

            if (emptyMenu.Count == 0 && emptySettings.Count == 0)
            {
                MenuWarningInfoBar.IsOpen = false;
                MenuWarningInfoBar.Visibility = Visibility.Collapsed;
                return;
            }

            var parts = new List<string>();
            if (emptyMenu.Count > 0)
            {
                parts.Add(
                    $"Request parameters: {string.Join(", ", emptyMenu.Select(f => f.Label))}"
                );
            }

            if (emptySettings.Count > 0)
            {
                parts.Add($"Settings tab: {string.Join(", ", emptySettings)}");
            }

            MenuWarningInfoBar.Message =
                $"Please fill in empty fields before proceeding - {string.Join(" \u2022 ", parts)}.";
            MenuWarningInfoBar.Visibility = Visibility.Visible;
            MenuWarningInfoBar.IsOpen = true;
        }

        private void FocusFirstEmptyField(string key)
        {
            if (_textBoxesByKey.TryGetValue(key, out TextBox? textBox))
            {
                textBox.Focus(FocusState.Programmatic);
            }
        }

        private void UpdatePackageSummary()
        {
            int total = DownloadOptionsCollection.Count;
            EmptyListPanel.Visibility = total == 0 ? Visibility.Visible : Visibility.Collapsed;

            if (total == 0)
            {
                PackageSummaryBadgeText.Text = "0 packages";
                return;
            }

            int installed = DownloadOptionsCollection.Count(o => o.IsOptionInstalled);
            PackageSummaryBadgeText.Text = $"{total} packages \u2022 {installed} installed";
        }

        private async void FetchButton_Click(object sender, RoutedEventArgs e)
        {
            UpdateEmptyFieldWarnings();
            List<(string Key, string Label)> emptyMenu = GetEmptyMenuFields();
            if (emptyMenu.Count > 0)
            {
                FocusFirstEmptyField(emptyMenu[0].Key);
                string bulletList = string.Join(
                    "\n",
                    emptyMenu.Select(f => $"\u2022 {f.Label}")
                );
                ProgressTitleText.Text = "Missing Required Values";
                ProgressDetailText.Text =
                    $"Fill in: {string.Join(", ", emptyMenu.Select(f => f.Label))}";
                ProgressBadgeText.Text = "Warning";

                await ShowDialogAsync(
                    "Empty Values Detected",
                    $"Please fill in all request parameters before fetching:\n\n{bulletList}"
                );
                return;
            }

            FetchButton.IsEnabled = false;
            DownloadButton.IsEnabled = false;

            SetStepperState(DownloadStep.Idle);
            DownloadProgressBar.ShowError = false;
            DownloadProgressBar.IsIndeterminate = true;
            ProgressTitleText.Text = "Fetching Download Order";
            ProgressDetailText.Text = "Querying server for available option packages...";
            ProgressBadgeText.Text = "Fetching";

            try
            {
                DownloadOptionsCollection.Clear();
                string downloadLinks = await DownloadOrderService.GetDownloadLinksAsync(
                    _iniLoader,
                    GameId,
                    Version,
                    Serial,
                    Encode
                );

                string txtLink = DownloadInstructions.getDownloadInstructionTxt(downloadLinks);
                string[] downloadInstructionLinks =
                    await DownloadInstructions.GetDownloadInstructionLinksAsync(txtLink, Serial);
                Dictionary<string, string> downloadInstructionNames =
                    DownloadInstructions.GetDownloadInstructionNames(downloadInstructionLinks);

                Dictionary<string, DownloadOptions> assembledOptions =
                    DownloadOrderService.AssembleDownloadOptionsDictionary(
                        _iniLoader,
                        downloadInstructionNames
                    );

                foreach (DownloadOptions option in assembledOptions.Values)
                {
                    DownloadOptionsCollection.Add(option);
                }

                DownloadProgressBar.IsIndeterminate = false;
                DownloadProgressBar.Value = 0;
                ProgressTitleText.Text = "Ready";
                ProgressDetailText.Text =
                    DownloadOptionsCollection.Count > 0
                        ? $"Loaded {DownloadOptionsCollection.Count} option package(s). Ready to download."
                        : "No option packages were returned by the server.";
                ProgressBadgeText.Text = "Idle";
            }
            catch (TaskCanceledException)
            {
                DownloadProgressBar.IsIndeterminate = false;
                DownloadProgressBar.ShowError = true;
                ProgressTitleText.Text = "Fetch Timed Out";
                ProgressDetailText.Text = "The server took longer than 30 seconds to respond.";
                ProgressBadgeText.Text = "Timed out";

                await ShowDialogAsync(
                    "Request Timed Out",
                    "The HTTP request took longer than 30 seconds to respond."
                );
            }
            catch (Exception ex)
            {
                DownloadProgressBar.IsIndeterminate = false;
                DownloadProgressBar.ShowError = true;
                ProgressTitleText.Text = "Fetch Failed";
                ProgressDetailText.Text = ex.Message;
                ProgressBadgeText.Text = "Error";

                await ShowDialogAsync("Fetch Failed", ex.Message);
            }
            finally
            {
                FetchButton.IsEnabled = true;
                DownloadButton.IsEnabled = true;
            }
        }

        private async void DownloadButton_Click(object sender, RoutedEventArgs e)
        {
            UpdateEmptyFieldWarnings();
            List<(string Key, string Label)> emptyMenu = GetEmptyMenuFields();
            List<string> emptySettings = GetEmptySettingsFields();
            if (emptyMenu.Count > 0 || emptySettings.Count > 0)
            {
                if (emptyMenu.Count > 0)
                {
                    FocusFirstEmptyField(emptyMenu[0].Key);
                }

                var allEmpty = emptyMenu
                    .Select(f => f.Label)
                    .Concat(emptySettings.Select(s => $"{s} (Settings tab)"))
                    .ToList();
                string bulletList = string.Join("\n", allEmpty.Select(s => $"\u2022 {s}"));

                ProgressTitleText.Text = "Missing Required Values";
                ProgressDetailText.Text = $"Fill in: {string.Join(", ", allEmpty)}";
                ProgressBadgeText.Text = "Warning";

                await ShowDialogAsync(
                    "Empty Values Detected",
                    $"The following required field(s) cannot be empty:\n\n{bulletList}"
                );
                return;
            }

            if (DownloadOptionsCollection.Count == 0)
            {
                ProgressTitleText.Text = "Nothing to Download";
                ProgressDetailText.Text = "Click Fetch first to load option packages.";
                return;
            }

            List<DownloadOptions> targets =
                RestoreScrollListView.SelectedItems.Count > 0
                    ? RestoreScrollListView.SelectedItems.OfType<DownloadOptions>().ToList()
                    : DownloadOptionsCollection.Where(o => !o.IsOptionInstalled).ToList();

            if (targets.Count == 0)
            {
                ProgressTitleText.Text = "Up to Date";
                ProgressDetailText.Text = "All listed option packages are already installed.";
                ProgressBadgeText.Text = "Up to date";
                return;
            }

            DownloadButton.IsEnabled = false;
            FetchButton.IsEnabled = false;
            DownloadProgressBar.ShowError = false;

            var progress = new Progress<DownloadProgressReport>(UpdateProgressUi);

            try
            {
                for (int i = 0; i < targets.Count; i++)
                {
                    DownloadOptions option = targets[i];
                    await DownloadOrderService.DownloadAndDecryptOptionAsync(
                        _iniLoader,
                        option,
                        progress,
                        currentItemIndex: i + 1,
                        totalItems: targets.Count
                    );

                    option.IsOptionInstalled = true;

                    int index = DownloadOptionsCollection.IndexOf(option);
                    if (index >= 0)
                    {
                        DownloadOptionsCollection[index] = new DownloadOptions
                        {
                            OptionName = option.OptionName,
                            OptionDownloadLink = option.OptionDownloadLink,
                            IsOptionInstalled = true,
                        };
                    }
                }

                SetStepperState(DownloadStep.Completed);
                DownloadProgressBar.IsIndeterminate = false;
                DownloadProgressBar.Value = 100;
                ProgressTitleText.Text =
                    targets.Count == 1
                        ? $"Completed {targets[0].OptionName}"
                        : $"Completed all {targets.Count} packages";
                ProgressDetailText.Text =
                    $"Successfully downloaded, extracted, and moved {targets.Count} package(s) to the output folder.";
                ProgressBadgeText.Text = "Completed";
            }
            catch (TaskCanceledException)
            {
                SetStepperState(DownloadStep.Failed);
                DownloadProgressBar.IsIndeterminate = false;
                DownloadProgressBar.ShowError = true;
                ProgressTitleText.Text = "Download Timed Out";
                ProgressDetailText.Text =
                    "The download connection stalled for more than 30 seconds.";
                ProgressBadgeText.Text = "Timed out";

                await ShowDialogAsync(
                    "Request Timed Out",
                    "The download request took longer than 30 seconds to respond."
                );
            }
            catch (Exception ex)
            {
                SetStepperState(DownloadStep.Failed);
                DownloadProgressBar.IsIndeterminate = false;
                DownloadProgressBar.ShowError = true;
                ProgressTitleText.Text = "Download Failed";
                ProgressDetailText.Text = ex.Message;
                ProgressBadgeText.Text = "Failed";

                await ShowDialogAsync("Download Failed", ex.Message);
            }
            finally
            {
                DownloadButton.IsEnabled = true;
                FetchButton.IsEnabled = true;
            }
        }

        private void UpdateProgressUi(DownloadProgressReport report)
        {
            _lastActiveStep = report.Step;
            SetStepperState(report.Step);

            string itemCounter =
                report.TotalItems > 1 ? $" ({report.CurrentItemIndex} of {report.TotalItems})" : "";

            ProgressTitleText.Text = report.Step switch
            {
                DownloadStep.Downloading => $"Downloading {report.OptionName}{itemCounter}",
                DownloadStep.ExtractingFile => $"Extracting {report.OptionName}{itemCounter}",
                DownloadStep.MovingToOutput => $"Moving {report.OptionName} to Output{itemCounter}",
                DownloadStep.Completed => $"Completed {report.OptionName}{itemCounter}",
                _ => "Processing",
            };

            ProgressDetailText.Text = report.DetailMessage;

            ProgressBadgeText.Text = report.Step switch
            {
                DownloadStep.Downloading => "Step 1 of 4 \u2022 Downloading",
                DownloadStep.ExtractingFile => "Step 2 of 4 \u2022 Extracting file",
                DownloadStep.MovingToOutput => "Step 3 of 4 \u2022 Moving to output",
                DownloadStep.Completed => "Step 4 of 4 \u2022 Completed",
                _ => "Working",
            };

            DownloadProgressBar.ShowError = false;
            if (report.Step == DownloadStep.Downloading)
            {
                if (report.DownloadPercentage.HasValue)
                {
                    DownloadProgressBar.IsIndeterminate = false;
                    DownloadProgressBar.Value = report.DownloadPercentage.Value;
                }
                else
                {
                    DownloadProgressBar.IsIndeterminate = true;
                }
            }
            else if (
                report.Step is DownloadStep.ExtractingFile or DownloadStep.MovingToOutput
            )
            {
                DownloadProgressBar.IsIndeterminate = true;
            }
            else if (report.Step == DownloadStep.Completed)
            {
                DownloadProgressBar.IsIndeterminate = false;
                DownloadProgressBar.Value = 100;
            }
        }

        private void SetStepperState(DownloadStep step)
        {
            // StepState: 0 = Pending, 1 = Active, 2 = Done
            int s1 = 0;
            int s2 = 0;
            int s3 = 0;
            int s4 = 0;

            switch (step)
            {
                case DownloadStep.Downloading:
                    s1 = 1;
                    break;
                case DownloadStep.ExtractingFile:
                    s1 = 2;
                    s2 = 1;
                    break;
                case DownloadStep.MovingToOutput:
                    s1 = 2;
                    s2 = 2;
                    s3 = 1;
                    break;
                case DownloadStep.Completed:
                    s1 = 2;
                    s2 = 2;
                    s3 = 2;
                    s4 = 2;
                    break;
                case DownloadStep.Failed:
                    if (_lastActiveStep >= DownloadStep.ExtractingFile)
                    {
                        s1 = 2;
                    }

                    if (_lastActiveStep >= DownloadStep.MovingToOutput)
                    {
                        s2 = 2;
                    }
                    break;
            }

            SetThreeStateStep(Step1Pending, Step1Active, Step1Done, s1);
            SetThreeStateStep(Step2Pending, Step2Active, Step2Done, s2);
            SetThreeStateStep(Step3Pending, Step3Active, Step3Done, s3);

            Step4Pending.Visibility = s4 == 2 ? Visibility.Collapsed : Visibility.Visible;
            Step4Done.Visibility = s4 == 2 ? Visibility.Visible : Visibility.Collapsed;

            Connector1Done.Visibility = s1 == 2 ? Visibility.Visible : Visibility.Collapsed;
            Connector2Done.Visibility = s2 == 2 ? Visibility.Visible : Visibility.Collapsed;
            Connector3Done.Visibility = s3 == 2 ? Visibility.Visible : Visibility.Collapsed;
        }

        private static void SetThreeStateStep(
            UIElement pendingElement,
            UIElement activeElement,
            UIElement doneElement,
            int state
        )
        {
            pendingElement.Visibility = state == 0 ? Visibility.Visible : Visibility.Collapsed;
            activeElement.Visibility = state == 1 ? Visibility.Visible : Visibility.Collapsed;
            doneElement.Visibility = state == 2 ? Visibility.Visible : Visibility.Collapsed;
        }

        private async Task ShowDialogAsync(string title, string content)
        {
            var dialog = new ContentDialog
            {
                Title = title,
                Content = content,
                CloseButtonText = "OK",
                XamlRoot = XamlRoot,
            };
            await dialog.ShowAsync();
        }
    }
}
