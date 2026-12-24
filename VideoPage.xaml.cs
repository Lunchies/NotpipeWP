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
        private bool inPlaylist;
        private bool updatingSlider;
        private double seekTarget;

        public VideoPage()
        {
            InitializeComponent();
            ThemeManager.ApplyToPage(this);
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

            // Keep playing when the phone is locked with the power button. Windows Phone does not
            // allow to set this back to Enabled while the app is running, so it is set once.
            try { PhoneApplicationService.Current.ApplicationIdleDetectionMode = IdleDetectionMode.Disabled; }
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
            string lst, auto;
            inPlaylist = NavigationContext.QueryString.TryGetValue("list", out lst) && lst == "1";
            if (NavigationContext.QueryString.TryGetValue("auto", out auto) && auto == "1")
            {
                try { NavigationService.RemoveBackEntry(); }
                catch (Exception) { }
            }
            loaded = true;
            videoId = id;
            quality = Config.Quality;
            QualityButton.Content = quality + "p";
            UpdateMenuTexts();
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
                RelatedList.ItemsSource = null; // give the memory back
                CommentList.ItemsSource = null;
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
                Ui.Fill(RelatedList, related, v.Related, false);
            if (v.Comments != null && v.Comments.Count > 0)
            {
                foreach (Comment c in v.Comments) comments.Add(c);
                commentsLoaded = true;
            }
        }

        private static string YtApiLegacyDebug()
        {
            return string.IsNullOrEmpty(YtApiLegacy.LastCommentsInfo) ? "(сервер не дал подробностей)" : YtApiLegacy.LastCommentsInfo;
        }

        private async Task LoadRelatedAsync()
        {
            await Task.Delay(1200); // do not compete with the video for the weak CPU while it starts
            if (related.Count > 0) return;
            try
            {
                List<VideoInfo> list = await meta.Call(delegate(IMetadata a) { return a.GetRelatedAsync(videoId); });
                Ui.Fill(RelatedList, related, list, false);
            }
            catch (Exception) { /* related videos are optional */ }

            // A couple of playlists on the topic, if some server can search them.
            try
            {
                string topic = video != null ? video.Title : "";
                if (topic.Length == 0) return;
                List<VideoInfo> pls = await Manager.Instance.PlaylistApi().Call(
                    delegate(IPlaylistApi a) { return a.SearchPlaylistsAsync(topic); });
                for (int i = 0; i < pls.Count && i < 2; i++)
                    related.Insert(Math.Min(1 + i * 3, related.Count), pls[i]);
            }
            catch (Exception) { /* playlists are optional */ }
        }

        private async void InfoPivot_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (InfoPivot.SelectedIndex != 2 || commentsLoaded || meta == null) return;
            commentsLoaded = true;
            CommentStatus.Text = "Загрузка…";
            try
            {
                List<string> log = new List<string>();
                Func<List<Comment>, bool> notEmpty = delegate(List<Comment> l) { return l.Count > 0; };
                List<Comment> list = new List<Comment>();

                // yt-api-legacy first: it is the main server, then everybody else.
                Fallback<IMetadata> yt = Manager.Instance.YtApiMetadata();
                if (yt != null)
                {
                    try
                    {
                        list = await yt.CallUntil(delegate(IMetadata a) { return a.GetCommentsAsync(videoId); }, notEmpty, 2, log);
                    }
                    catch (Exception cex) { log.Add("yt-api-legacy: " + cex.Message); }
                }
                if (list.Count == 0)
                {
                    try
                    {
                        list = await meta.CallUntil(delegate(IMetadata a) { return a.GetCommentsAsync(videoId); }, notEmpty, 10, log);
                    }
                    catch (Exception cex) { log.Add(cex.Message); }
                }
                Ui.Fill(CommentList, comments, list, false);
                CommentStatus.Text = list.Count == 0
                    ? "Комментариев нет ни на одном из проверенных серверов.\n[debug]\n" +
                      string.Join("\n", log.ToArray()) + "\n" + YtApiLegacyDebug()
                    : "";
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
            NavigationService.Navigate(v is PlaylistInfo ? Ui.PlaylistUri(v.Id) : Ui.VideoUri(v.Id));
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
                    SetPlayIcon(false);
                    break;
                case MediaElementState.Paused:
                    PlayerStatus.Text = "";
                    SetPlayIcon(true);
                    ControlsPanel.Visibility = Visibility.Visible;
                    break;
            }
        }

        // ------------------------------------------------------------------ menu

        private ApplicationBarMenuItem MenuItemAt(int index)
        {
            try { return (ApplicationBarMenuItem)ApplicationBar.MenuItems[index]; }
            catch (Exception) { return null; }
        }

        /// <summary>Keeps the texts of the quality / repeat menu items and the player buttons in sync.</summary>
        private void UpdateMenuTexts()
        {
            string mode = Config.Repeat;
            ApplicationBarMenuItem q = MenuItemAt(0);
            if (q != null) q.Text = "качество: " + quality + "p";
            ApplicationBarMenuItem r = MenuItemAt(1);
            if (r != null)
                r.Text = mode == "one" ? "повтор: одно видео" : mode == "all" ? "повтор: плейлист" : "повтор: выкл";
            RepeatOneMark.Visibility = mode == "one" ? Visibility.Visible : Visibility.Collapsed;
            RepeatButton.Opacity = mode == "off" ? 0.45 : 1.0;
        }

        private void QualityMenu_Click(object sender, EventArgs e)
        {
            ShowControls();
            QualityPicker.Visibility = Visibility.Visible;
            hideTimer.Stop();
        }

        private void Repeat_Click(object sender, EventArgs e)
        {
            string mode = Config.Repeat;
            Config.Repeat = mode == "off" ? "all" : mode == "all" ? "one" : "off";
            UpdateMenuTexts();
        }

        private void QualityButton_Click(object sender, RoutedEventArgs e)
        {
            if (QualityPicker.Visibility == Visibility.Visible)
            {
                QualityPicker.Visibility = Visibility.Collapsed;
                ShowControls();
            }
            else
            {
                QualityPicker.Visibility = Visibility.Visible;
                hideTimer.Stop();
            }
        }

        private async void QualityPick_Click(object sender, RoutedEventArgs e)
        {
            QualityPicker.Visibility = Visibility.Collapsed;
            ShowControls();
            await ChangeQuality((string)((Button)sender).Tag);
        }

        private async Task ChangeQuality(string q)
        {
            quality = q;
            QualityButton.Content = q + "p";
            UpdateMenuTexts();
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

        private void OpenInPlaylist(VideoInfo v)
        {
            NavigationService.Navigate(new Uri(
                "/VideoPage.xaml?id=" + Uri.EscapeDataString(v.Id) + "&list=1&auto=1", UriKind.Relative));
        }

        private void Replay()
        {
            Player.Position = TimeSpan.Zero;
            Player.Play();
        }

        private void Player_MediaEnded(object sender, RoutedEventArgs e)
        {
            string mode = Config.Repeat;
            if (mode == "one") { Replay(); return; }
            if (inPlaylist)
            {
                VideoInfo next = PlaylistSession.Next(videoId);
                if (next == null && mode == "all") next = PlaylistSession.First();
                if (next != null && next.Id != videoId) { OpenInPlaylist(next); return; }
                if (next != null && mode == "all") Replay(); // a playlist of one video
            }
            else if (mode == "all")
            {
                Replay();
            }
        }

        private void NextInList_Click(object sender, EventArgs e)
        {
            VideoInfo next = inPlaylist ? PlaylistSession.Next(videoId) : null;
            if (next == null) { PlayerStatus.Text = "Нет следующего видео в плейлисте."; return; }
            OpenInPlaylist(next);
        }

        private void PrevInList_Click(object sender, EventArgs e)
        {
            VideoInfo prev = inPlaylist ? PlaylistSession.Previous(videoId) : null;
            if (prev == null) { PlayerStatus.Text = "Нет предыдущего видео в плейлисте."; return; }
            OpenInPlaylist(prev);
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
                QualityPicker.Visibility = Visibility.Collapsed;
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
            PositionTimer_Tick(null, EventArgs.Empty);
            hideTimer.Stop();
            hideTimer.Start();
        }

        private void HideTimer_Tick(object sender, EventArgs e)
        {
            hideTimer.Stop();
            if (QualityPicker.Visibility == Visibility.Visible) return;
            if (Player.CurrentState == MediaElementState.Playing)
                ControlsPanel.Visibility = Visibility.Collapsed;
        }

        /// <summary>true = show the "play" triangle (paused), false = show the "pause" bars (playing).</summary>
        private void SetPlayIcon(bool showPlay)
        {
            PlayIcon.Visibility = showPlay ? Visibility.Visible : Visibility.Collapsed;
            PauseIcon.Visibility = showPlay ? Visibility.Collapsed : Visibility.Visible;
        }

        private void PlayPause_Click(object sender, RoutedEventArgs e)
        {
            if (Player.CurrentState == MediaElementState.Playing) Player.Pause();
            else Player.Play();
            ShowControls();
        }

        private void PositionTimer_Tick(object sender, EventArgs e)
        {
            if (ControlsPanel.Visibility != Visibility.Visible) return; // nothing to update while hidden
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
