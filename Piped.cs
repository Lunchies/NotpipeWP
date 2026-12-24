using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace NotPipeWP.Core
{
    /// <summary>Piped API (https://docs.piped.video/docs/api-documentation/). Metadata + best combined 360p stream.</summary>
    internal class Piped : IMetadata, IVideoStream, IPlaylistApi
    {
        private readonly string baseUrl;
        private readonly string proxyUrl;

        public Piped(string baseUrl, string proxyUrl)
        {
            this.baseUrl = baseUrl;
            this.proxyUrl = proxyUrl;
        }

        public string Name { get { return "Piped"; } }
        public string Host { get { return Util.HostOf(baseUrl); } }

        private string ThumbUrl(string videoId)
        {
            return proxyUrl + "/vi/" + videoId + "/mqdefault.jpg?host=i.ytimg.com&rewrite=false";
        }

        /// <summary>-no-rw (WebP) is replaced by -no-rj (JPEG): Windows Phone cannot decode WebP.</summary>
        private string AvatarUrl(string raw)
        {
            return Util.ParseUrl(proxyUrl, raw.Replace("-no-rw?host=", "-no-rj?host=") + "&rewrite=false");
        }

        /// <summary>"/watch?v=ID" or "/channel/ID" -> ID</summary>
        private static string IdFromUrl(string url)
        {
            return url.Length > 9 ? url.Substring(9) : url;
        }

        private VideoInfo ParseStream(JToken j)
        {
            string videoId = IdFromUrl(j.Str("url"));
            return new VideoInfo(videoId, j.Str("title"), ThumbUrl(videoId), j.Str("uploaderName"),
                j.Has("uploaderAvatar") ? AvatarUrl(j.Str("uploaderAvatar")) : "",
                j.Has("uploaderUrl") ? IdFromUrl(j.Str("uploaderUrl")) : "",
                Util.FormatDuration(j.Int("duration")), j.Long("views"), Util.FromUnixMillis(j.Long("uploaded")));
        }

        private List<VideoInfo> ParseStreams(JArray arr, bool skipBroken)
        {
            List<VideoInfo> list = new List<VideoInfo>();
            for (int i = 0; i < arr.Count; i++)
            {
                try { list.Add(ParseStream(arr[i])); }
                catch (Exception e)
                {
                    if (!skipBroken) throw;
                    Debug.WriteLine("Piped item: " + e.Message);
                }
            }
            return list;
        }

        public async Task<List<VideoInfo>> GetPopularVideosAsync()
        {
            string body = await Http.GetStringAsync(baseUrl, "/playlists/" + Util.GetHypePlaylist()).ConfigureAwait(false);
            return ParseStreams(J.ParseObject(body).Arr("relatedStreams"), false);
        }

        public async Task<List<VideoInfo>> SearchPlaylistsAsync(string q)
        {
            string body = await Http.GetStringAsync(baseUrl, Http.Query("/search", "q", q, "filter", "playlists")).ConfigureAwait(false);
            JArray arr = J.ParseObject(body).Arr("items");
            List<VideoInfo> list = new List<VideoInfo>();
            for (int i = 0; i < arr.Count; i++)
            {
                try
                {
                    JToken j = arr[i];
                    string url = j.Str("url");
                    int k = url.IndexOf("list=", StringComparison.Ordinal);
                    if (k < 0) continue;
                    string thumb = j.StrOr("thumbnail", "");
                    list.Add(new PlaylistInfo(url.Substring(k + 5), j.StrOr("name", ""),
                        thumb.Length > 0 ? AvatarUrl(thumb) : "", j.StrOr("uploaderName", ""),
                        Util.TryInt(j.StrOr("videos", ""), 0)));
                }
                catch (Exception e) { Debug.WriteLine("Piped playlist item: " + e.Message); }
            }
            return list;
        }

        public async Task<PlaylistData> GetPlaylistAsync(string id)
        {
            string body = await Http.GetStringAsync(baseUrl, "/playlists/" + id).ConfigureAwait(false);
            JToken json = J.ParseObject(body);
            return new PlaylistData(json.StrOr("name", ""), json.StrOr("uploader", ""),
                ParseStreams(json.Arr("relatedStreams"), true));
        }

        public async Task<List<VideoInfo>> SearchAsync(string q)
        {
            string body = await Http.GetStringAsync(baseUrl, Http.Query("/search", "q", q, "filter", "videos")).ConfigureAwait(false);
            return ParseStreams(J.ParseObject(body).Arr("items"), false);
        }

        public async Task<List<string>> SearchSuggestionsAsync(string q)
        {
            string body = await Http.GetStringAsync(baseUrl, Http.Query("/suggestions", "query", q)).ConfigureAwait(false);
            JArray arr = J.ParseArray(body);
            List<string> s = new List<string>();
            for (int i = 0; i < arr.Count; i++) s.Add(arr.ArrStr(i));
            return s;
        }

        public async Task<Video> GetVideoAsync(string id)
        {
            string body = await Http.GetStringAsync(baseUrl, "/streams/" + id).ConfigureAwait(false);
            JToken json = J.ParseObject(body);
            if (json.Has("error") && json.Has("message"))
            {
                string error = json.Str("error"), message = json.Str("message");
                Debug.WriteLine("Piped: " + error);
                if (error.Length > 0 && !(message.Contains("bot") || message.Contains("protect") || message.Contains("page")))
                    throw new ContentUnavailableException(message);
            }

            List<VideoInfo> related = ParseStreams(json.Arr("relatedStreams"), true);
            JArray videoStreams = json.Arr("videoStreams");
            return new Video(id, json.Str("title"), ThumbUrl(id), json.Str("uploader"),
                AvatarUrl(json.Str("uploaderAvatar")), IdFromUrl(json.Str("uploaderUrl")),
                json.Int("duration"), json.Long("views"), Util.FromUnixMillis(json.Long("uploaded")),
                Util.CleanHtml(json.Str("description")), json.Int("likes"), json.Int("uploaderSubscriberCount"),
                Util.ParseUrl(proxyUrl, videoStreams[videoStreams.Count - 1].Str("url")), related, null);
        }

        public async Task<string> GetVideoUrlAsync(string id, string quality, int timeoutMs)
        {
            string body = await Http.GetStringAsync(baseUrl, "/streams/" + id, timeoutMs).ConfigureAwait(false);
            JArray videoStreams = J.ParseObject(body).Arr("videoStreams");
            if (videoStreams.Count == 0) throw new System.IO.IOException("No streams");
            return Util.ParseUrl(proxyUrl, videoStreams[videoStreams.Count - 1].Str("url"));
        }

        public async Task<List<Comment>> GetCommentsAsync(string id)
        {
            string body = await Http.GetStringAsync(baseUrl, "/comments/" + id).ConfigureAwait(false);
            JArray arr = J.ParseObject(body).Arr("comments");
            List<Comment> comments = new List<Comment>();
            for (int i = 0; i < arr.Count; i++)
            {
                try
                {
                    JToken j = arr[i];
                    comments.Add(new Comment(j.Str("author"), AvatarUrl(j.StrOr("thumbnail", "")),
                        Util.CleanHtml(j.Str("commentText")), Util.ParseRelativeDate(j.StrOr("commentedTime", "")),
                        IdFromUrl(j.StrOr("commentorUrl", ""))));
                }
                catch (Exception e) { Debug.WriteLine("Piped comment: " + e.Message); }
            }
            return comments;
        }

        public async Task<List<VideoInfo>> GetRelatedAsync(string id)
        {
            string body = await Http.GetStringAsync(baseUrl, "/streams/" + id).ConfigureAwait(false);
            return ParseStreams(J.ParseObject(body).Arr("relatedStreams"), true);
        }

        public string GetThumbnail(string id)
        {
            return ThumbUrl(id);
        }

        public async Task<Channel> GetChannelAsync(string id)
        {
            if (!id.StartsWith("UC"))
            {
                string found = await Http.GetStringAsync(baseUrl, Http.Query("/search", "q", id, "filter", "channels")).ConfigureAwait(false);
                id = IdFromUrl(J.ParseObject(found).Arr("items")[0].Str("url"));
            }
            string body = await Http.GetStringAsync(baseUrl, "/channel/" + id).ConfigureAwait(false);
            JToken json = J.ParseObject(body);
            if (json.Has("error") && json.Str("error").Length > 0)
                throw new ContentUnavailableException(json.StrOr("message", "Channel unavailable"));

            string thumbnail = AvatarUrl(json.Str("avatarUrl"));
            List<VideoInfo> videos = new List<VideoInfo>();
            JArray arr = json.Arr("relatedStreams");
            for (int i = 0; i < arr.Count; i++)
            {
                try
                {
                    JToken j = arr[i];
                    string videoId = IdFromUrl(j.Str("url"));
                    videos.Add(new VideoInfo(videoId, j.Str("title"), ThumbUrl(videoId), j.Str("uploaderName"),
                        thumbnail, id, Util.FormatDuration(j.Int("duration")), j.Long("views"),
                        Util.FromUnixMillis(j.Long("uploaded"))));
                }
                catch (Exception e) { Debug.WriteLine("Piped channel item: " + e.Message); }
            }

            string banner = "";
            if (json.Has("bannerUrl"))
                banner = Util.ParseUrl(proxyUrl, json.Str("bannerUrl").Replace("w2560", "w900").Replace("-rw?host=", "-rj?host=") + "&rewrite=false");
            return new Channel(json.Str("id"), json.Str("name"), thumbnail, banner, json.StrOr("description", ""),
                (int)json.Long("subscriberCount"), videos);
        }

        public async Task<string> GetChannelIconAsync(string id)
        {
            string body = await Http.GetStringAsync(baseUrl, "/channel/" + id).ConfigureAwait(false);
            return AvatarUrl(J.ParseObject(body).Str("avatarUrl"));
        }

        public async Task<List<VideoInfo>> GetChannelVideosAsync(string id, int sort)
        {
            List<VideoInfo> videos = new List<VideoInfo>();
            if (sort != 0 || !id.StartsWith("UC")) return videos; // only the latest videos are available
            string body = await Http.GetStringAsync(baseUrl, "/playlists/UU" + id.Substring(2)).ConfigureAwait(false);
            JArray arr = J.ParseObject(body).Arr("relatedStreams");
            for (int i = 0; i < arr.Count; i++)
            {
                try
                {
                    JToken j = arr[i];
                    string videoId = IdFromUrl(j.Str("url"));
                    videos.Add(new VideoInfo(videoId, j.Str("title"), ThumbUrl(videoId), null, null, null,
                        Util.FormatDuration(j.Int("duration")), j.Long("views"), Util.FromUnixMillis(j.Long("uploaded"))));
                }
                catch (Exception e) { Debug.WriteLine("Piped playlist item: " + e.Message); }
            }
            return videos;
        }
    }
}
