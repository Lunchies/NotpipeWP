using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Navigation;
using System.Windows.Threading;
using Microsoft.Phone.Controls;
using Microsoft.Phone.Shell;
using Microsoft.Phone.Tasks;
using NotPipeWP.Core;

namespace NotPipeWP
{
    public partial class VideoPage : PhoneApplicationPage
    {
        private const int MaxPlaybackRetries = 3;

        private readonly ObservableCollection<VideoInfo> related = new ObservableCollection<VideoInfo>();
        private readonly ObservableCollection<Comment> comments = new ObservableCollection<Comment>();
        private readonly List<string> failedHosts = new List<string>();
        private readonly BusyTracker busy;

        private readonly DispatcherTimer positionTimer = new DispatcherTimer();
        private readonly DispatcherTimer hideTimer = new DispatcherTimer();
        private readonly DispatcherTimer seekTimer = new DispatcherTimer();

        private string videoId;
        private Video video;
        private Fallback<IMetadata> meta;
        private string quality;
        private string currentHost;
        private string currentUrl;
        private TimeSpan resumeAt = TimeSpan.Zero;
        private int retries;
        private bool loaded;
        private bool commentsLoaded;
        private bool updatingSlider;
        private double seekTarget;

        public VideoPage()
        {
            InitializeComponent();
            RelatedList.ItemsSource = related;
            CommentList.ItemsSource = comments;
            busy = new BusyTracker(this);

            positionTimer.Interval = TimeSpan.FromMilliseconds(500);
            positionTimer.Tick += PositionTimer_Tick;
            hideTimer.Interval = TimeSpan.FromSeconds(3);
            hideTimer.Tick += HideTimer_Tick;
            seekTimer.Interval = TimeSpan.FromMilliseconds(300);
            seekTimer.Tick += SeekTimer_Tick;
        }

        // ------------------------------------------------------------------ navigation

        protected override async void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);

            // Keep the screen on while watching.
            try { PhoneApplicationService.Current.UserIdleDetectionMode = IdleDetectionMode.Disabled; }
            catch (Exception) { }

            ApplyLayout((Orientation & PageOrientation.Landscape) == PageOrientation.Landscape);

            if (loaded)
            {
                // Coming back from the channel page.
                if (Player.Source != null) Player.Play();
                positionTimer.Start();
                return;
            }

            string id;
            if (!NavigationContext.QueryString.TryGetValue("id", out id) || string.IsNullOrEmpty(id))
            {
                StatusText.Text = "Не указан ID видео.";
                return;
            }
            loaded = true;
            videoId = id;
            quality = Config.Quality;
            positionTimer.Start();
            await LoadAsync();
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            base.OnNavigatedFrom(e);
            positionTimer.Stop();
            hideTimer.Stop();
            seekTimer.Stop();

            if (e.NavigationMode == NavigationMode.Back)
            {
                Player.Stop();
                Player.Source = null;
                try { PhoneApplicationService.Current.UserIdleDetectionMode = IdleDetectionMode.Enabled; }
                catch (Exception) { }
            }
            else
            {
                Player.Pause();
            }
        }

        // ------------------------------------------------------------------ loading

        private async Task LoadAsync()
        {
            StatusText.Text = "Загрузка…";
            busy.Begin();
            try
            {
                meta = Manager.Instance.Metadata();
                video = await meta.Call(delegate(IMetadata a) { return a.GetVideoAsync(videoId); });
                ShowVideo(video);
                await StartPlaybackAsync(false);
                var ignored = LoadRelatedAsync();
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

        private void ShowVideo(Video v)
        {
            StatusText.Visibility = Visibility.Collapsed;
            TitleText.Text = v.Title;

            List<string> parts = new List<string>();
            string views = Util.ViewsText(v.Views);
            if (views.Length > 0) parts.Add(views);
            string age = Util.TimeAgo(v.PublishedAt);
            if (age.Length > 0) parts.Add(age);
            if (v.Likes >= 0) parts.Add("нравится: " + Util.FormatNumber(v.Likes));
            MetaText.Text = string.Join(" · ", parts.ToArray());

            ChannelText.Text = v.Channel;
            SubsText.Text = v.Subscribers >= 0 ? Util.FormatNumber(v.Subscribers) + " подписчиков" : "";
            ChannelImage.Source = new ThumbConverter().Convert(v.ChannelThumbnail, typeof(object), "56", null)
                                  as System.Windows.Media.ImageSource;
            ChannelRow.Visibility = v.ChannelId.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            DescriptionText.Text = Util.Truncate(v.Description, 1800);

            if (v.Related != null)
                foreach (VideoInfo r in v.Related) related.Add(r);
            if (v.Comments != null && v.Comments.Count > 0)
            {
                foreach (Comment c in v.Comments) comments.Add(c);
                commentsLoaded = true;
            }
        }

        private async Task LoadRelatedAsync()
        {
            if (related.Count > 0) return;
            try
            {
                List<VideoInfo> list = await meta.Call(delegate(IMetadata a) { return a.GetRelatedAsync(videoId); });
                foreach (VideoInfo r in list) related.Add(r);
            }
            catch (Exception) { /* related videos are optional */ }
        }

        private async void InfoPivot_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (InfoPivot.SelectedIndex != 2 || commentsLoaded || meta == null) return;
            commentsLoaded = true;
            CommentStatus.Text = "Загрузка…";
            try
            {
                List<Comment> list = await meta.Call(delegate(IMetadata a) { return a.GetCommentsAsync(videoId); });
                foreach (Comment c in list) comments.Add(c);
                CommentStatus.Text = list.Count == 0 ? "Комментариев нет." : "";
            }
            catch (Exception ex)
            {
                commentsLoaded = false;
                CommentStatus.Text = Ui.Describe(ex);
            }
        }

        private void RelatedList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            VideoInfo v = RelatedList.SelectedItem as VideoInfo;
            if (v == null) return;
            RelatedList.SelectedIndex = -1;
            NavigationService.Navigate(Ui.VideoUri(v.Id));
        }

        private void ChannelRow_Tap(object sender, GestureEventArgs e)
        {
            if (video == null || video.ChannelId.Length == 0) return;
            NavigationService.Navigate(Ui.ChannelUri(video.ChannelId));
        }

        // ------------------------------------------------------------------ playback

        /// <param name="resolve">false = use the stream URL the metadata API gave us (360p only), true = ask the Manager</param>
        private async Task StartPlaybackAsync(bool resolve)
        {
            string q = quality;
            if (q != "360" && !Manager.Instance.SupportsQuality(q)) q = "360";

            string url;
            if (!resolve && q == "360" && video != null && video.VideoUrl.Length > 0)
            {
                url = video.VideoUrl;
            }
            else
            {
                PlayerStatus.Text = "поиск сервера…";
                VideoUrlResult r = await Manager.Instance.GetVideoUrlAsync(videoId, q, Http.VideoTimeout,
                    currentHost, failedHosts);
                currentHost = r.Host;
                url = r.Url;
            }
            PlayUrl(url);
        }

        private void PlayUrl(string url)
        {
            currentUrl = url;
            if (Config.UseExternalPlayer)
            {
                PlayerStatus.Text = "";
                LaunchExternal(url);
                return;
            }
            try
            {
                PlayerStatus.Text = "загрузка…";
                Player.Source = new Uri(url, UriKind.Absolute);
                Player.Play();
            }
            catch (Exception ex)
            {
                PlayerStatus.Text = "";
                StatusText.Visibility = Visibility.Visible;
                StatusText.Text = Ui.Describe(ex);
            }
        }

        private void LaunchExternal(string url)
        {
            try
            {
                MediaPlayerLauncher launcher = new MediaPlayerLauncher();
                launcher.Media = new Uri(url, UriKind.Absolute);
                launcher.Location = MediaLocationType.Data;
                launcher.Controls = MediaPlaybackControls.All;
                launcher.Orientation = MediaPlayerOrientation.Landscape;
                launcher.Show();
            }
            catch (Exception ex)
            {
                StatusText.Visibility = Visibility.Visible;
                StatusText.Text = Ui.Describe(ex);
            }
        }

        private void Player_MediaOpened(object sender, RoutedEventArgs e)
        {
            retries = 0;
            PlayerStatus.Text = "";
            if (resumeAt > TimeSpan.Zero)
            {
                Player.Position = resumeAt;
                resumeAt = TimeSpan.Zero;
            }
            ShowControls();
        }

        private bool retrying;

        private async void Player_MediaFailed(object sender, ExceptionRoutedEventArgs e)
        {
            if (retrying) return;
            retrying = true;
            try
            {
                if (currentHost != null && !failedHosts.Contains(currentHost)) failedHosts.Add(currentHost);
                retries++;
                if (retries <= MaxPlaybackRetries)
                {
                    PlayerStatus.Text = "сервер не отвечает, пробую другой…";
                    resumeAt = Player.Position;
                    await StartPlaybackAsync(true);
                }
                else
                {
                    PlayerStatus.Text = "не удалось воспроизвести (меню: другой сервер / внешний плеер)";
                }
            }
            catch (Exception ex)
            {
                PlayerStatus.Text = Ui.Describe(ex);
                failedHosts.Clear();
            }
            finally
            {
                retrying = false;
            }
        }

        private void Player_CurrentStateChanged(object sender, RoutedEventArgs e)
        {
            switch (Player.CurrentState)
            {
                case MediaElementState.Buffering:
                case MediaElementState.Opening:
                    if (PlayerStatus.Text.Length == 0) PlayerStatus.Text = "буферизация…";
                    break;
                case MediaElementState.Playing:
                    PlayerStatus.Text = "";
                    PlayPauseButton.Content = "пауза";
                    break;
                case MediaElementState.Paused:
                    PlayerStatus.Text = "";
                    PlayPauseButton.Content = "пуск";
                    ControlsPanel.Visibility = Visibility.Visible;
                    break;
            }
        }

        // ------------------------------------------------------------------ menu

        private async void Quality_Click(object sender, EventArgs e)
        {
            string text = ((ApplicationBarMenuItem)sender).Text;
            quality = text.Replace("p", "");
            resumeAt = Player.Position;
            retries = 0;
            try { await StartPlaybackAsync(true); }
            catch (Exception ex) { PlayerStatus.Text = Ui.Describe(ex); }
        }

        private async void OtherServer_Click(object sender, EventArgs e)
        {
            if (currentHost != null && !failedHosts.Contains(currentHost)) failedHosts.Add(currentHost);
            resumeAt = Player.Position;
            retries = 0;
            try { await StartPlaybackAsync(true); }
            catch (Exception ex)
            {
                PlayerStatus.Text = Ui.Describe(ex);
                failedHosts.Clear();
            }
        }

        private void ExternalPlayer_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(currentUrl)) return;
            Player.Pause();
            LaunchExternal(currentUrl);
        }

        // ------------------------------------------------------------------ controls

        private void TapLayer_Tap(object sender, GestureEventArgs e)
        {
            if (ControlsPanel.Visibility == Visibility.Visible)
            {
                ControlsPanel.Visibility = Visibility.Collapsed;
                hideTimer.Stop();
            }
            else
            {
                ShowControls();
            }
        }

        private void ShowControls()
        {
            ControlsPanel.Visibility = Visibility.Visible;
            hideTimer.Stop();
            hideTimer.Start();
        }

        private void HideTimer_Tick(object sender, EventArgs e)
        {
            hideTimer.Stop();
            if (Player.CurrentState == MediaElementState.Playing)
                ControlsPanel.Visibility = Visibility.Collapsed;
        }

        private void PlayPause_Click(object sender, RoutedEventArgs e)
        {
            if (Player.CurrentState == MediaElementState.Playing) Player.Pause();
            else Player.Play();
            ShowControls();
        }

        private void PositionTimer_Tick(object sender, EventArgs e)
        {
            if (!Player.NaturalDuration.HasTimeSpan) return;
            TimeSpan total = Player.NaturalDuration.TimeSpan;
            if (total.TotalSeconds < 1) return;
            TimeSpan pos = Player.Position;

            updatingSlider = true;
            SeekSlider.Value = Math.Min(1.0, pos.TotalSeconds / total.TotalSeconds);
            updatingSlider = false;
            TimeText.Text = FormatTime(pos) + " / " + FormatTime(total);
        }

        private void SeekSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (updatingSlider || !Player.NaturalDuration.HasTimeSpan) return;
            // The user moved the slider: seek after a short pause so that dragging does not flood the stream.
            seekTarget = e.NewValue * Player.NaturalDuration.TimeSpan.TotalSeconds;
            seekTimer.Stop();
            seekTimer.Start();
            hideTimer.Stop();
            hideTimer.Start();
        }

        private void SeekTimer_Tick(object sender, EventArgs e)
        {
            seekTimer.Stop();
            Player.Position = TimeSpan.FromSeconds(seekTarget);
        }

        private static string FormatTime(TimeSpan t)
        {
            if (t.TotalHours >= 1)
                return string.Format("{0}:{1:00}:{2:00}", (int)t.TotalHours, t.Minutes, t.Seconds);
            return string.Format("{0}:{1:00}", t.Minutes, t.Seconds);
        }

        // ------------------------------------------------------------------ fullscreen = landscape

        protected override void OnOrientationChanged(OrientationChangedEventArgs e)
        {
            base.OnOrientationChanged(e);
            ApplyLayout((e.Orientation & PageOrientation.Landscape) == PageOrientation.Landscape);
        }

        private void ApplyLayout(bool landscape)
        {
            if (landscape)
            {
                InfoPanel.Visibility = Visibility.Collapsed;
                Grid.SetRowSpan(PlayerPanel, 2);
                PlayerPanel.Height = double.NaN;
                SystemTray.SetIsVisible(this, false);
                if (ApplicationBar != null) ApplicationBar.IsVisible = false;
            }
            else
            {
                InfoPanel.Visibility = Visibility.Visible;
                Grid.SetRowSpan(PlayerPanel, 1);
                double w = Math.Min(Application.Current.Host.Content.ActualWidth,
                                    Application.Current.Host.Content.ActualHeight);
                PlayerPanel.Height = w * 9.0 / 16.0;
                SystemTray.SetIsVisible(this, true);
                if (ApplicationBar != null) ApplicationBar.IsVisible = true;
            }
        }
    }
}
