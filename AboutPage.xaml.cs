using System;
using System.Windows;
using System.Windows.Navigation;
using Microsoft.Phone.Controls;
using Microsoft.Phone.Tasks;

namespace NotPipeWP
{
    public partial class AboutPage : PhoneApplicationPage
    {
        public AboutPage()
        {
            InitializeComponent();
            ThemeManager.ApplyToPage(this);
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            string tab;
            if (NavigationContext.QueryString.TryGetValue("tab", out tab) && tab == "license")
                AboutPivot.SelectedIndex = 1;
        }

        private static void OpenUrl(string url)
        {
            try
            {
                WebBrowserTask task = new WebBrowserTask();
                task.Uri = new Uri(url, UriKind.Absolute);
                task.Show();
            }
            catch (Exception) { }
        }

        private void Original_Click(object sender, RoutedEventArgs e)
        {
            OpenUrl("https://github.com/gohoski/notPipe");
        }

        private void Legal_Click(object sender, RoutedEventArgs e)
        {
            OpenUrl("https://creativecommons.org/publicdomain/zero/1.0/legalcode");
        }
    }
}
