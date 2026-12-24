using System;
using System.Collections.Generic;
using System.Diagnostics;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Threading.Tasks;

namespace NotPipeWP.Core
{
    /// <summary>Invidious API (https://docs.invidious.io/api/). Metadata + 360p combined stream.</summary>
    internal class Invidious : IMetadata, IVideoStream, IPlaylistApi
    {
        private const int VideoThumb = 4;
        private const int AuthorThumb = 2;
        private readonly string baseUrl;

        public Invidious(string baseUrl)
        {
            this.baseUrl = baseUrl;
        }

        public string Name { get { return "Invidious"; } }
        public string Host { get { return Util.HostOf(baseUrl); } }

        private string VideoThumbUrl(JToken j)
        {
            return Util.ParseUrl(baseUrl, j.Arr("videoThumbnails").At(VideoThumb).Str("url"));
        }

        private string AuthorThumbUrl(JToken j)
        {
            return Util.ParseUrl(baseUrl + "/ggpht", j.Arr("authorThumbnails").At(AuthorThumb).Str("url"));
        }

        /// <summary>Popular = YouTube "hyped" playlists.</summary>
        public async Task<List<VideoInfo>> GetPopularVideosAsync()
        {
            string body = await Http.GetStringAsync(baseUrl, "/api/v1/playlists/" + Util.GetHypePlaylist()).ConfigureAwait(false);
            JArray arr = J.ParseObject(body).Arr("videos");
            List<VideoInfo> videos = new List<VideoInfo>();
            for (int i = 0; i < arr.Count; i++)
            {
                JToken j = arr[i];
                if (j.StrOr("type", "video") != "video") continue;
                videos.Add(new VideoInfo(j.Str("videoId"), j.Str("title"), VideoThumbUrl(j), j.Str("author"), "",
                    j.Str("authorId"), Util.FormatDuration(j.Int("lengthSeconds")), -1, null));
            }
            return videos;
        }

        public async Task<List<VideoInfo>> SearchPlaylistsAsync(string q)
        {
            string body = await Http.GetStringAsync(baseUrl, Http.Query("/api/v1/search", "q", q, "type", "playlist")).ConfigureAwait(false);
            JArray arr = J.ParseArray(body);
            List<VideoInfo> list = new List<VideoInfo>();
            for (int i = 0; i < arr.Count; i++)
            {
                try
                {
                    JToken j = arr[i];
                    if (j.Str("type") != "playlist") continue;
                    string thumb = "";
                    if (j.Has("videos") && j.Arr("videos").Count > 0)
                        thumb = baseUrl + "/vi/" + j.Arr("videos")[0].Str("videoId") + "/mqdefault.jpg";
                    list.Add(new PlaylistInfo(j.Str("playlistId"), j.Str("title"), thumb,
                        j.StrOr("author", ""), Util.TryInt(j.StrOr("videoCount", ""), 0)));
                }
                catch (Exception e) { Debug.WriteLine("Invidious playlist item: " + e.Message); }
            }
            return list;
        }

        public async Task<PlaylistData> GetPlaylistAsync(string id)
        {
            string body = await Http.GetStringAsync(baseUrl, "/api/v1/playlists/" + id).ConfigureAwait(false);
            JToken json = J.ParseObject(body);
            JArray arr = json.Arr("videos");
            List<VideoInfo> videos = new List<VideoInfo>();
            for (int i = 0; i < arr.Count; i++)
            {
                try
                {
                    JToken j = arr[i];
                    if (j.StrOr("type", "video") != "video") continue;
                    videos.Add(new VideoInfo(j.Str("videoId"), j.Str("title"), VideoThumbUrl(j), j.StrOr("author", ""), "",
                        j.StrOr("authorId", ""), Util.FormatDuration(j.Int("lengthSeconds")), -1, null));
                }
                catch (Exception e) { Debug.WriteLine("Invidious playlist video: " + e.Message); }
            }
            return new PlaylistData(json.StrOr("title", ""), json.StrOr("author", ""), videos);
        }

        public async Task<List<VideoInfo>> SearchAsync(string q)
        {
            string body = await Http.GetStringAsync(baseUrl, Http.Query("/api/v1/search", "q", q, "type", "video")).ConfigureAwait(false);
            JArray arr = J.ParseArray(body);
            List<VideoInfo> videos = new List<VideoInfo>();
            for (int i = 0; i < arr.Count; i++)
            {
                JToken j = arr[i];
                if (j.Str("type") != "video") continue; // sometimes the API returns channels
                videos.Add(new VideoInfo(j.Str("videoId"), j.Str("title"), VideoThumbUrl(j), j.Str("author"),
                    AuthorThumbUrl(j), j.Str("authorId"), Util.FormatDuration(j.Int("lengthSeconds")),
                    j.Long("viewCount"), Util.FromUnixSeconds(j.Long("published"))));
            }
            return videos;
        }

        public async Task<List<string>> SearchSuggestionsAsync(string q)
        {
            string body = await Http.GetStringAsync(baseUrl, Http.Query("/api/v1/search/suggestions", "q", q)).ConfigureAwait(false);
            JArray arr = J.ParseObject(body).Arr("suggestions");
            List<string> s = new List<string>();
            for (int i = 0; i < arr.Count; i++) s.Add(arr.ArrStr(i));
            return s;
        }

        public async Task<Video> GetVideoAsync(string id)
        {
            string body = await Http.GetStringAsync(baseUrl, "/api/v1/videos/" + id + "?local=true").ConfigureAwait(false);
            JToken json = J.ParseObject(body);
            if (json.Has("error"))
            {
                string error = json.Str("error");
                Debug.WriteLine("Invidious: " + error);
                // Bot/protection errors are an instance problem, not a content problem.
                if (!(error.Contains("bot") || error.Contains("protect") || error.Contains("page") || error.Contains("Companion")))
                    throw new ContentUnavailableException(error);
            }

            List<VideoInfo> related = ParseRelated(json.Arr("recommendedVideos"));
            return new Video(id, json.Str("title"), VideoThumbUrl(json), json.Str("author"), AuthorThumbUrl(json),
                json.Str("authorId"), json.Int("lengthSeconds"), json.Long("viewCount"),
                Util.FromUnixSeconds(json.Long("published")), json.Str("description"), json.Int("likeCount"),
                (int)Util.ParseTextCount(json.Str("subCountText")),
                Util.ParseUrl(baseUrl, json.Arr("formatStreams").At(0).Str("url")), related, null);
        }

        public async Task<string> GetVideoUrlAsync(string id, string quality, int timeoutMs)
        {
            // Invidious provides a combined stream only in 360p, so quality is ignored
            // (the Manager never asks Invidious for other qualities).
            string body = await Http.GetStringAsync(baseUrl, "/api/v1/videos/" + id + "?local=true", timeoutMs).ConfigureAwait(false);
            JToken json = J.ParseObject(body);
            return Util.ParseUrl(baseUrl, json.Arr("formatStreams").At(0).Str("url"));
        }

        public async Task<List<Comment>> GetCommentsAsync(string id)
        {
            // Request errors are not hidden any more: the caller shows which server failed and why.
            string body = await Http.GetStringAsync(baseUrl, "/api/v1/comments/" + id).ConfigureAwait(false);
            JArray arr = J.ParseObject(body).Arr("comments");
            List<Comment> comments = new List<Comment>();
            for (int i = 0; i < arr.Count; i++)
            {
                try
                {
                    JToken j = arr[i];
                    string avatar = "";
                    try { avatar = Util.ParseUrl(baseUrl + "/ggpht", j.Arr("authorThumbnails").At(0).Str("url")); }
                    catch (Exception) { }
                    comments.Add(new Comment(j.StrOr("author", ""), avatar,
                        j.Str("content"), Util.FromUnixSeconds(j.Long("published")), j.StrOr("authorId", "")));
                }
                catch (Exception e) { Debug.WriteLine("Invidious comment: " + e.Message); }
            }
            return comments;
        }

        public async Task<List<VideoInfo>> GetRelatedAsync(string id)
        {
            string body = await Http.GetStringAsync(baseUrl, "/api/v1/videos/" + id, Http.VideoTimeout).ConfigureAwait(false);
            return ParseRelated(J.ParseObject(body).Arr("recommendedVideos"));
        }

        private List<VideoInfo> ParseRelated(JArray arr)
        {
            List<VideoInfo> related = new List<VideoInfo>();
            for (int i = 0; i < arr.Count; i++)
            {
                JToken j = arr[i];
                DateTime? published = Util.ParseDate(j.StrOr("published", ""));
                related.Add(new VideoInfo(j.Str("videoId"), j.Str("title"), VideoThumbUrl(j), j.Str("author"), "",
                    j.Str("authorId"), Util.FormatDuration(j.Int("lengthSeconds")),
                    Util.ParseTextCount(j.StrOr("viewCountText", "")), published));
            }
            return related;
        }

        public string GetThumbnail(string id)
        {
            return baseUrl + "/vi/" + id + "/mqdefault.jpg";
        }

        public async Task<Channel> GetChannelAsync(string id)
        {
            if (!id.StartsWith("UC"))
            {
                string found = await Http.GetStringAsync(baseUrl, Http.Query("/api/v1/search", "q", id, "type", "channel")).ConfigureAwait(false);
                id = J.ParseArray(found)[0].Str("authorId");
            }
            string body = await Http.GetStringAsync(baseUrl, "/api/v1/channels/" + id).ConfigureAwait(false);
            JToken json = J.ParseObject(body);
            if (json.Has("error") && json.Str("error").Length > 0)
                throw new ContentUnavailableException("Channel unavailable");

            List<VideoInfo> videos = ParseChannelVideos(json.Arr("latestVideos"));
            JArray banners = json.Arr("authorBanners");
            string banner = "";
            if (banners.Count > 0)
                banner = Util.ParseUrl(baseUrl + "/ggpht", banners[0].Str("url").Replace("w2560", "w900"));
            return new Channel(id, json.Str("author"), AuthorThumbUrl(json), banner, json.Str("description"),
                json.Int("subCount"), videos);
        }

        public async Task<string> GetChannelIconAsync(string id)
        {
            string body = await Http.GetStringAsync(baseUrl, "/api/v1/channels/" + id).ConfigureAwait(false);
            return AuthorThumbUrl(J.ParseObject(body));
        }

        public async Task<List<VideoInfo>> GetChannelVideosAsync(string id, int sort)
        {
            string body = await Http.GetStringAsync(baseUrl,
                Http.Query("/api/v1/channels/" + id + "/videos", "sort_by", sort == 1 ? "popular" : "newest")).ConfigureAwait(false);
            List<VideoInfo> videos = ParseChannelVideos(J.ParseObject(body).Arr("videos"));
            if (videos.Count == 0)
            {
                if (sort == 1 || !id.StartsWith("UC")) return videos; // popular is not available here
                // The instance cannot parse the channel page: use the channel's uploads playlist.
                string pl = await Http.GetStringAsync(baseUrl, "/api/v1/playlists/UU" + id.Substring(2)).ConfigureAwait(false);
                JArray arr = J.ParseObject(pl).Arr("videos");
                for (int i = 0; i < arr.Count; i++)
                {
                    JToken j = arr[i];
                    videos.Add(new VideoInfo(j.Str("videoId"), j.Str("title"), VideoThumbUrl(j), null, null, null,
                        Util.FormatDuration(j.Int("lengthSeconds")), -1, null));
                }
            }
            return videos;
        }

        private List<VideoInfo> ParseChannelVideos(JArray arr)
        {
            List<VideoInfo> videos = new List<VideoInfo>();
            for (int i = 0; i < arr.Count; i++)
            {
                try
                {
                    JToken j = arr[i];
                    string type = j.Str("type");
                    if (type == "video")
                    {
                        videos.Add(new VideoInfo(j.Str("videoId"), j.Str("title"), VideoThumbUrl(j), null, null, null,
                            Util.FormatDuration(j.Int("lengthSeconds")), j.Long("viewCount"),
                            Util.FromUnixSeconds(j.Long("published"))));
                    }
                    else if (type == "playlist")
                    {
                        // Videos are sometimes incorrectly returned as playlists, but with valid info.
                        string videoId = j.Str("playlistId");
                        videos.Add(new VideoInfo(videoId, j.Str("title"), baseUrl + "/vi/" + videoId + "/mqdefault.jpg",
                            "", null, null, "", -1, null));
                    }
                }
                catch (Exception e)
                {
                    Debug.WriteLine("Invidious channel item: " + e.Message);
                }
            }
            return videos;
        }
    }
}
