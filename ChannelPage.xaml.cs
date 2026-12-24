using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Navigation;
using Microsoft.Phone.Controls;
using NotPipeWP.Core;

namespace NotPipeWP
{
    public partial class ChannelPage : PhoneApplicationPage
    {
        private readonly ObservableCollection<VideoInfo> latest = new ObservableCollection<VideoInfo>();
        private readonly ObservableCollection<VideoInfo> popular = new ObservableCollection<VideoInfo>();
        private readonly BusyTracker busy;

        private Fallback<IMetadata> meta;
        private string channelId;
        private bool loaded;
        private bool popularLoaded;
        private bool descriptionExpanded;

        public ChannelPage()
        {
            InitializeComponent();
            ThemeManager.ApplyToPage(this);
            LatestList.ItemsSource = latest;
            PopularList.ItemsSource = popular;
            busy = new BusyTracker(this);
        }

        protected override async void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            if (loaded) return;

            string id;
            if (!NavigationContext.QueryString.TryGetValue("id", out id) || string.IsNullOrEmpty(id))
            {
                StatusText.Text = "Не указан канал.";
                return;
            }
            loaded = true;
            channelId = id;
            await LoadAsync();
        }

        private async Task LoadAsync()
        {
            StatusText.Text = "Загрузка…";
            busy.Begin();
            try
            {
                meta = Manager.Instance.Metadata();
                Channel ch = await meta.Call(delegate(IMetadata a) { return a.GetChannelAsync(channelId); });

                // From now on use the canonical UC id, it works with every API.
                if (ch.Id.StartsWith("UC")) channelId = ch.Id;

                TitleText.Text = ch.Title;
                SubsText.Text = ch.SubscriberCount >= 0 ? Util.FormatNumber(ch.SubscriberCount) + " подписчиков" : "";
                DescriptionText.Text = Util.Truncate(ch.Description, 1500);
                AvatarImage.Source = new ThumbConverter().Convert(ch.Thumbnail, typeof(object), "72", null) as ImageSource;
                if (!string.IsNullOrEmpty(ch.Banner))
                {
                    BannerImage.Source = new ThumbConverter().Convert(ch.Banner, typeof(object), "480", null) as ImageSource;
                    BannerBox.Visibility = Visibility.Visible;
                }
                foreach (VideoInfo v in ch.Videos) latest.Add(v);
                StatusText.Visibility = Visibility.Collapsed;
            }
            catch (Exception ex)
            {
                StatusText.Text = Ui.Describe(ex);
            }
            finally
            {
                busy.End();
            }
        }

        private async void SortPivot_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (SortPivot.SelectedIndex != 1 || popularLoaded || meta == null) return;
            popularLoaded = true;
            PopularStatus.Text = "Загрузка…";
            busy.Begin();
            try
            {
                List<VideoInfo> list = await LoadSortedAsync(1);
                Ui.Fill(PopularList, popular, list, false);
                PopularStatus.Text = list.Count == 0 ? "Нет данных." : "";
            }
            catch (Exception ex)
            {
                popularLoaded = false;
                PopularStatus.Text = Ui.Describe(ex);
            }
            finally
            {
                busy.End();
            }
        }

        /// <summary>
        /// Channel videos with a sort order: try the metadata API first, then the yt2009 channel pages
        /// (the only source of popular videos on most setups).
        /// </summary>
        private async Task<List<VideoInfo>> LoadSortedAsync(int sort)
        {
            List<VideoInfo> list = null;
            Exception metaError = null;
            try
            {
                list = await meta.Call(delegate(IMetadata a) { return a.GetChannelVideosAsync(channelId, sort); });
            }
            catch (ContentUnavailableException) { throw; }
            catch (Exception ex) { metaError = ex; }

            if (list != null && list.Count > 0) return list;

            try
            {
                Fallback<IChannelApi> api = Manager.Instance.ChannelApi();
                return await api.Call(delegate(IChannelApi a) { return a.GetChannelVideosAsync(channelId, sort); });
            }
            catch (Exception ex)
            {
                if (list != null) return list; // metadata worked but had nothing
                throw metaError ?? ex;
            }
        }

        private void VideoList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ListBox list = (ListBox)sender;
            VideoInfo v = list.SelectedItem as VideoInfo;
            if (v == null) return;
            list.SelectedIndex = -1;
            NavigationService.Navigate(Ui.VideoUri(v.Id));
        }

        private void DescriptionText_Tap(object sender, GestureEventArgs e)
        {
            descriptionExpanded = !descriptionExpanded;
            DescriptionText.MaxHeight = descriptionExpanded ? 600 : 72;
        }
    }
}
