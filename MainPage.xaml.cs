using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Navigation;
using Microsoft.Phone.Controls;
using NotPipeWP.Core;

namespace NotPipeWP
{
    public partial class MainPage : PhoneApplicationPage
    {
        private readonly ObservableCollection<VideoInfo> popular = new ObservableCollection<VideoInfo>();
        private readonly ObservableCollection<VideoInfo> results = new ObservableCollection<VideoInfo>();
        private readonly BusyTracker busy;
        private bool started;

        public MainPage()
        {
            InitializeComponent();
            PopularList.ItemsSource = popular;
            SearchList.ItemsSource = results;
            busy = new BusyTracker(this);
        }

        protected override async void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            if (started) return;
            started = true;

            // The instance list may be outdated: refresh it first when it is due.
            if (InstancesUpdater.IsDue())
            {
                busy.Begin();
                try { await InstancesUpdater.UpdateAsync(); }
                catch (Exception) { /* keep the old list */ }
                finally { busy.End(); }
            }
            await LoadPopularAsync();
        }

        private async Task LoadPopularAsync()
        {
            PopularStatus.Text = "";
            busy.Begin();
            try
            {
                List<VideoInfo> list = await Manager.Instance.GetPopularAsync();
                popular.Clear();
                foreach (VideoInfo v in list) popular.Add(v);
                if (list.Count == 0) PopularStatus.Text = "Ничего не найдено.";
            }
            catch (Exception ex)
            {
                PopularStatus.Text = Ui.Describe(ex);
            }
            finally
            {
                busy.End();
            }
        }

        private async Task SearchAsync(string query)
        {
            if (query.Length == 0) return;
            SearchStatus.Text = "";
            results.Clear();
            busy.Begin();
            try
            {
                List<VideoInfo> list = await Manager.Instance.Metadata().Call(
                    delegate(IMetadata a) { return a.SearchAsync(query); });
                foreach (VideoInfo v in list) results.Add(v);
                if (list.Count == 0) SearchStatus.Text = "Ничего не найдено.";
            }
            catch (Exception ex)
            {
                SearchStatus.Text = Ui.Describe(ex);
            }
            finally
            {
                busy.End();
            }
        }

        private async void SearchBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            string query = SearchBox.Text.Trim();
            Focus(); // hides the keyboard
            await SearchAsync(query);
        }

        private DateTime lastOpen = DateTime.MinValue;

        private void OpenVideo(VideoInfo v)
        {
            if ((DateTime.Now - lastOpen).TotalMilliseconds < 1500) return;
            lastOpen = DateTime.Now;
            try
            {
                if (string.IsNullOrEmpty(v.Id)) { MessageBox.Show("У видео пустой ID", "Debug", MessageBoxButton.OK); return; }
                NavigationService.Navigate(Ui.VideoUri(v.Id));
            }
            catch (Exception ex) { Ui.ShowError("Navigate", ex); }
        }

        private void VideoList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ListBox list = (ListBox)sender;
            VideoInfo v = list.SelectedItem as VideoInfo;
            if (v == null) return;
            list.SelectedIndex = -1;
            OpenVideo(v);
        }

        private void VideoList_Tap(object sender, GestureEventArgs e)
        {
            FrameworkElement fe = e.OriginalSource as FrameworkElement;
            if (fe == null) return;
            VideoInfo v = fe.DataContext as VideoInfo;
            if (v != null) OpenVideo(v);
        }

        private async void Refresh_Click(object sender, EventArgs e)
        {
            await LoadPopularAsync();
        }

        private void About_Click(object sender, EventArgs e)
        {
            NavigationService.Navigate(new Uri("/AboutPage.xaml", UriKind.Relative));
        }

        private void License_Click(object sender, EventArgs e)
        {
            NavigationService.Navigate(new Uri("/AboutPage.xaml?tab=license", UriKind.Relative));
        }

        private void Settings_Click(object sender, EventArgs e)
        {
            NavigationService.Navigate(new Uri("/SettingsPage.xaml", UriKind.Relative));
        }
    }
}
