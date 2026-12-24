using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Navigation;
using Microsoft.Phone.Controls;
using NotPipeWP.Core;

namespace NotPipeWP
{
    public partial class SettingsPage : PhoneApplicationPage
    {
        private readonly BusyTracker busy;
        private bool loadingTheme;

        public SettingsPage()
        {
            InitializeComponent();
            ThemeManager.ApplyToPage(this);
            busy = new BusyTracker(this);
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);

            string q = Config.Quality;
            foreach (UIElement child in QualityPanel.Children)
            {
                RadioButton rb = child as RadioButton;
                if (rb != null) rb.IsChecked = (string)rb.Tag == q;
            }
            loadingTheme = true;
            string th = Config.Theme;
            foreach (UIElement child in ThemePanel.Children)
            {
                RadioButton rb = child as RadioButton;
                if (rb != null) rb.IsChecked = (string)rb.Tag == th;
            }
            loadingTheme = false;
            ShowFpsBox.IsChecked = Config.ShowFps;
            ExternalPlayerBox.IsChecked = Config.UseExternalPlayer;
            AutoUpdateBox.IsChecked = Config.UpdateFromUrl;
            UpdateUrlBox.Text = Config.UpdateUrl;
            InstancesBox.Text = Config.InstancesToText();
            UpdateStatus.Text = Manager.Instance.Describe();
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            base.OnNavigatedFrom(e);
            SaveSimpleSettings();
        }

        private void Theme_Checked(object sender, RoutedEventArgs e)
        {
            if (loadingTheme) return;
            RadioButton rb = (RadioButton)sender;
            Config.Theme = (string)rb.Tag;
            ThemeManager.Apply();
            ThemeManager.ApplyToFrame(App.RootFrame);
            ThemeManager.ApplyToPage(this);
        }

        private void SaveSimpleSettings()
        {
            foreach (UIElement child in QualityPanel.Children)
            {
                RadioButton rb = child as RadioButton;
                if (rb != null && rb.IsChecked == true) Config.Quality = (string)rb.Tag;
            }
            Config.ShowFps = ShowFpsBox.IsChecked == true;
            try { Application.Current.Host.Settings.EnableFrameRateCounter = Config.ShowFps; }
            catch (Exception) { }
            Config.UseExternalPlayer = ExternalPlayerBox.IsChecked == true;
            Config.UpdateFromUrl = AutoUpdateBox.IsChecked == true;
            string url = UpdateUrlBox.Text.Trim();
            if (url.Length > 0) Config.UpdateUrl = url;
        }

        private async void UpdateNow_Click(object sender, RoutedEventArgs e)
        {
            SaveSimpleSettings();
            UpdateStatus.Text = "Обновление…";
            UpdateNowButton.IsEnabled = false;
            busy.Begin();
            try
            {
                await InstancesUpdater.UpdateAsync();
                InstancesBox.Text = Config.InstancesToText();
                UpdateStatus.Text = "Список обновлён. " + Manager.Instance.Describe();
            }
            catch (Exception ex)
            {
                UpdateStatus.Text = "Не удалось обновить: " + Ui.Describe(ex);
            }
            finally
            {
                busy.End();
                UpdateNowButton.IsEnabled = true;
            }
        }

        private void SaveInstances_Click(object sender, RoutedEventArgs e)
        {
            int n = Config.InstancesFromText(InstancesBox.Text);
            Manager.Instance.Reload();
            InstancesBox.Text = Config.InstancesToText();
            UpdateStatus.Text = "Сохранено серверов: " + n + ". " + Manager.Instance.Describe();
        }
    }
}
