using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Windows.Foundation;
using Windows.Foundation.Collections;
using download_order_gui.Sections;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace download_order_gui
{
    public sealed partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
        }

        public void NavBar_Loaded(object sender, RoutedEventArgs e)
        {
            NavBar.SelectedItem = NavBar.MenuItems[0];
            System.Diagnostics.Debug.WriteLine(NavBar.MenuItems);
        }

        private void NavBar_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
        {   
            if (args.IsSettingsSelected)
            {
                ContentFrame.Navigate(typeof(DownloadOrderSettings));
                return;
            }

            if  (args.SelectedItem is not NavigationViewItem selectedItem)
            {
                return;
            }

            string selectedPageName = selectedItem.Tag.ToString() ?? "DownloadOrderMenu";
            System.Diagnostics.Debug.WriteLine(selectedPageName);

            ContentFrame.Navigate(selectedPageName switch
            {
                "DownloadOrderMenu" => typeof(DownloadOrderMenu),
                "DownloadOrderContents" => typeof(DownloadOrderContents),
                "DownloadOrderSettings" => typeof(DownloadOrderSettings),
                _ => throw new ArgumentException("Unknown page", nameof(selectedPageName))
            });
        }
    }
}
