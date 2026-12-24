using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Navigation;
using Microsoft.Phone.Controls;
using NotPipeWP.Core;

namespace NotPipeWP
{
    public partial class PlaylistPage : PhoneApplicationPage
    {
        private readonly ObservableCollection<VideoInfo> videos = new ObservableCollection<VideoInfo>();
        private string playlistId = "";
        private string title = "";
        private bool loaded;

        public PlaylistPage()
        {
            InitializeComponent();
            ThemeManager.ApplyToPage(this);
            VideoList.ItemsSource = videos;
        }

        protected override async void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            if (loaded) return;
            string id;
            if (!NavigationContext.QueryString.TryGetValue("id", out id) || string.IsNullOrEmpty(id))
            {
                StatusText.Text = "Не указан ID плейлиста.";
                return;
            }
            loaded = true;
            playlistId = id;
            await LoadAsync();
        }

        private async Task LoadAsync()
        {
            StatusText.Text = "Загрузка…";
            try
            {
                PlaylistData data = await Manager.Instance.PlaylistApi().Call(
                    delegate(IPlaylistApi a) { return a.GetPlaylistAsync(playlistId); });
                title = data.Title;
                TitleText.Text = data.Title.Length > 0 ? data.Title : "Плейлист";
                AuthorText.Text = data.Author;
                Ui.Fill(VideoList, videos, data.Videos, false);
                StatusText.Text = videos.Count == 0 ? "Плейлист пуст." : "";
            }
            catch (Exception ex)
            {
                loaded = false;
                StatusText.Text = Ui.Describe(ex);
            }
        }

        private void StartAt(int index)
        {
            if (index < 0 || index >= videos.Count) return;
            PlaylistSession.Start(playlistId, title, new List<VideoInfo>(videos));
            NavigationService.Navigate(new Uri(
                "/VideoPage.xaml?id=" + Uri.EscapeDataString(videos[index].Id) + "&list=1", UriKind.Relative));
        }

        private void PlayAll_Click(object sender, RoutedEventArgs e)
        {
            StartAt(0);
        }

        private void VideoList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            VideoInfo v = VideoList.SelectedItem as VideoInfo;
            if (v == null) return;
            int index = videos.IndexOf(v);
            VideoList.SelectedIndex = -1;
            StartAt(index);
        }
    }
}
