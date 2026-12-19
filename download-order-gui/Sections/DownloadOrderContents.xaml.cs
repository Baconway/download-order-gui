using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;

namespace download_order_gui.Sections
{
    public sealed partial class DownloadOrderContents : Page
    {
        private readonly IniLoader _iniLoader;
        private int _imageLoadVersion;

        public ObservableCollection<OptionFolderItem> OptionFolders { get; } = new();
        public ObservableCollection<OptionInformationItem> InformationItems { get; } = new();

        public DownloadOrderContents()
        {
            InitializeComponent();
            _iniLoader = App.Settings;
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            ReloadOutputDirectory();
        }

        private void RefreshButton_Click(object sender, RoutedEventArgs e)
        {
            ReloadOutputDirectory();
        }

        private void ReloadOutputDirectory()
        {
            _iniLoader.LoadOrCreate();
            string outputFolder = _iniLoader.GetValue(
                IniLoader.SettingsSection,
                IniLoader.OutputFolderKey
            );

            OptionFolders.Clear();
            InformationItems.Clear();
            ClearPreview("No notice selected", "Choose an entry from Information Notices to render its banner.");

            if (string.IsNullOrWhiteSpace(outputFolder))
            {
                OutputDirectorySubtitleText.Text = "Output Folder is not configured.";
                ShowWarning("Output Folder is empty. Configure an Output Folder in the Settings tab.");
                UpdateCountsAndEmptyOverlays(selectedOption: null);
                return;
            }

            OutputDirectorySubtitleText.Text = outputFolder;

            if (!Directory.Exists(outputFolder))
            {
                ShowWarning($"Configured Output Folder does not exist: {outputFolder}");
                UpdateCountsAndEmptyOverlays(selectedOption: null);
                return;
            }

            HideWarning();

            List<OptionFolderItem> loadedOptions =
                OptionXMLReader.LoadOptionsFromOutputDirectory(outputFolder);
            foreach (OptionFolderItem item in loadedOptions)
            {
                OptionFolders.Add(item);
            }

            UpdateCountsAndEmptyOverlays(selectedOption: null);

            if (OptionFolders.Count > 0)
            {
                OptionFolderItem initialOption =
                    OptionFolders.FirstOrDefault(o => o.HasInformation) ?? OptionFolders[0];
                OptionFoldersListView.SelectedItem = initialOption;
            }
        }

        private void OptionFoldersListView_SelectionChanged(
            object sender,
            SelectionChangedEventArgs e
        )
        {
            InformationItems.Clear();

            if (OptionFoldersListView.SelectedItem is not OptionFolderItem selectedOption)
            {
                UpdateCountsAndEmptyOverlays(selectedOption: null);
                ClearPreview(
                    "No notice selected",
                    "Choose an entry from Information Notices to render its banner."
                );
                return;
            }

            foreach (OptionInformationItem info in selectedOption.InformationItems)
            {
                InformationItems.Add(info);
            }

            UpdateCountsAndEmptyOverlays(selectedOption);

            if (InformationItems.Count > 0)
            {
                InformationFoldersListView.SelectedItem = InformationItems[0];
            }
            else
            {
                ClearPreview(
                    "No News Information",
                    $"Option folder '{selectedOption.OptionName}' does not contain any Information notices."
                );
            }
        }

        private async void InformationFoldersListView_SelectionChanged(
            object sender,
            SelectionChangedEventArgs e
        )
        {
            if (InformationFoldersListView.SelectedItem is not OptionInformationItem selectedInfo)
            {
                return;
            }

            await RenderInformationItemAsync(selectedInfo);
        }

        private async Task RenderInformationItemAsync(OptionInformationItem info)
        {
            int loadVersion = ++_imageLoadVersion;

            PreviewEventNameText.Text = info.DisplayTitle;
            PreviewDateBadgeText.Text = info.FormattedDate;
            PreviewDateBadgeBorder.Visibility = Visibility.Visible;

            string kindPart = !string.IsNullOrWhiteSpace(info.InfoKind)
                ? $" \u2022 {info.InfoKind}"
                : string.Empty;
            string filePart = !string.IsNullOrWhiteSpace(info.FileNamePath)
                ? $" \u2022 {info.FileNamePath}"
                : string.Empty;
            PreviewMetaSubtitleText.Text = $"{info.FolderName}{kindPart}{filePart}";

            if (!info.HasValidImageFile || string.IsNullOrWhiteSpace(info.ResolvedImagePath))
            {
                InformationPreviewImage.Source = null;
                PreviewEmptyTitleText.Text = "Image preview unavailable";
                PreviewEmptyDetailText.Text = !string.IsNullOrWhiteSpace(info.FileNamePath)
                    ? $"Referenced media file '{info.FileNamePath}' is not a supported image or could not be found."
                    : "No notice image was specified in Information.xml.";
                PreviewEmptyStatePanel.Visibility = Visibility.Visible;
                return;
            }

            try
            {
                var bitmap = new BitmapImage();
                await using (
                    var fileStream = new FileStream(
                        info.ResolvedImagePath,
                        FileMode.Open,
                        FileAccess.Read,
                        FileShare.ReadWrite
                    )
                )
                {
                    await bitmap.SetSourceAsync(fileStream.AsRandomAccessStream());
                }

                if (loadVersion != _imageLoadVersion)
                {
                    return;
                }

                InformationPreviewImage.Source = bitmap;
                PreviewEmptyStatePanel.Visibility = Visibility.Collapsed;
            }
            catch (Exception ex)
            {
                if (loadVersion != _imageLoadVersion)
                {
                    return;
                }

                InformationPreviewImage.Source = null;
                PreviewEmptyTitleText.Text = "Failed to load image";
                PreviewEmptyDetailText.Text = ex.Message;
                PreviewEmptyStatePanel.Visibility = Visibility.Visible;
            }
        }

        private void ClearPreview(string emptyTitle, string emptyDetail)
        {
            _imageLoadVersion++;
            InformationPreviewImage.Source = null;
            PreviewEventNameText.Text = "Select an information notice";
            PreviewMetaSubtitleText.Text = "Notice image and go-live schedule will appear here.";
            PreviewDateBadgeBorder.Visibility = Visibility.Collapsed;
            PreviewEmptyTitleText.Text = emptyTitle;
            PreviewEmptyDetailText.Text = emptyDetail;
            PreviewEmptyStatePanel.Visibility = Visibility.Visible;
        }

        private void UpdateCountsAndEmptyOverlays(OptionFolderItem? selectedOption)
        {
            OptionCountBadgeText.Text = OptionFolders.Count.ToString();
            EmptyOptionsPanel.Visibility =
                OptionFolders.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

            InformationCountBadgeText.Text = InformationItems.Count.ToString();
            if (InformationItems.Count > 0)
            {
                EmptyInformationPanel.Visibility = Visibility.Collapsed;
            }
            else
            {
                EmptyInformationPanel.Visibility = Visibility.Visible;
                if (selectedOption is not null && !selectedOption.HasInformation)
                {
                    EmptyInformationTitleText.Text = "No News Information";
                    EmptyInformationSubtitleText.Text =
                        $"'{selectedOption.OptionName}' has no Information subfolder or notices.";
                }
                else
                {
                    EmptyInformationTitleText.Text = "No option selected";
                    EmptyInformationSubtitleText.Text =
                        "Select an option folder on the left to view its notices.";
                }
            }
        }

        private void ShowWarning(string message)
        {
            ContentsWarningInfoBar.Message = message;
            ContentsWarningInfoBar.Visibility = Visibility.Visible;
            ContentsWarningInfoBar.IsOpen = true;
        }

        private void HideWarning()
        {
            ContentsWarningInfoBar.IsOpen = false;
            ContentsWarningInfoBar.Visibility = Visibility.Collapsed;
        }
    }
}
