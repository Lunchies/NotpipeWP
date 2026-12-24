using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace NotPipeWP.Core
{
    /// <summary>
    /// YtAPILegacy (https://github.com/ZendoMusic/yt-api-legacy): metadata and all video qualities.
    /// The video URL is just a /direct_url link, MediaElement follows the redirect itself.
    /// </summary>
    internal class YtApiLegacy : IMetadata, IVideoStream, IPlaylistApi
    {
        private readonly string baseUrl;

        public YtApiLegacy(string baseUrl)
        {
            this.baseUrl = baseUrl;
        }

        public string Name { get { return "YtAPILegacy"; } }
        public string Host { get { return Util.HostOf(baseUrl); } }

        public async Task<List<VideoInfo>> GetPopularVideosAsync()
        {
            string body = await Http.GetStringAsync(baseUrl, "/get_top_videos.php").ConfigureAwait(false);
            JArray arr = J.ParseArray(body);
            List<VideoInfo> videos = new List<VideoInfo>();
            for (int i = 0; i < arr.Count; i++)
            {
                JToken j = arr[i];
                videos.Add(new VideoInfo(j.Str("video_id"), j.Str("title"),
                    Util.ParseUrl(baseUrl, j.Str("thumbnail")), j.Str("author"),
                    Util.ParseUrl(baseUrl, j.StrOr("channel_thumbnail", "")), "",
                    j.StrOr("duration", ""), -1, null));
            }
            return videos;
        }

        public async Task<List<VideoInfo>> SearchAsync(string q)
        {
            string body = await Http.GetStringAsync(baseUrl, Http.Query("/get_search_videos.php", "query", q)).ConfigureAwait(false);
            JArray arr = J.ParseArray(body);
            List<VideoInfo> videos = new List<VideoInfo>();
            for (int i = 0; i < arr.Count; i++)
            {
                JToken j = arr[i];
                videos.Add(new VideoInfo(j.Str("video_id"), j.Str("title"),
                    Util.ParseUrl(baseUrl, j.Str("thumbnail")), j.Str("author"),
                    Util.ParseUrl(baseUrl, j.StrOr("channel_thumbnail", "")), j.StrOr("channel_id", ""),
                    j.StrOr("duration", ""), Util.DigitsToLong(j.StrOr("views", ""), -1),
                    Util.ParseRelativeDate(j.StrOr("published", ""))));
            }
            return videos;
        }

        public async Task<List<string>> SearchSuggestionsAsync(string q)
        {
            string body = await Http.GetStringAsync(baseUrl, Http.Query("/get_search_suggestions.php", "query", q)).ConfigureAwait(false);
            JArray arr = J.ParseObject(body).Arr("suggestions");
            List<string> s = new List<string>();
            for (int i = 0; i < arr.Count; i++)
            {
                JArray item = arr[i] as JArray;
                if (item != null && item.Count > 0) s.Add(item.ArrStr(0));
            }
            return s;
        }

        public async Task<Video> GetVideoAsync(string id)
        {
            string body = await Http.GetStringAsync(baseUrl, Http.Query("/get-ytvideo-info.php", "video_id", id)).ConfigureAwait(false);
            JToken json = J.ParseObject(body);
            string title = json.Str("title"), channel = json.Str("author");
            if (title.Length == 0 && channel.Length == 0)
                throw new ContentUnavailableException("Video unavailable");

            string dateString = json.StrOr("published_at", "");
            DateTime? publishedAt = Util.ParseDate(dateString) ?? Util.ParseRelativeDate(dateString);

            List<Comment> comments = ParseComments(json);

            int likes = Util.TryInt(json.StrOr("likes", ""), -1);
            string duration = json.StrOr("duration", "");
            int length;
            try { length = json.Int("length_seconds"); }
            catch (JsonException) { length = Util.ParseIsoDuration(duration); }

            string channelId = channel;
            if (json.Has("channel_custom_url"))
                channelId = Uri.UnescapeDataString(json.Str("channel_custom_url").Replace('+', ' '));

            string subs = json.StrOr("subscriberCount", "");
            int subscribers = Util.TryInt(subs, -1);
            if (subscribers < 0) subscribers = (int)Util.ParseTextCount(subs);

            return new Video(id, title, Util.ParseUrl(baseUrl, json.Str("thumbnail")), channel,
                Util.ParseUrl(baseUrl, json.StrOr("channel_thumbnail", "")), channelId, duration, length,
                Util.DigitsToLong(json.StrOr("views", ""), -1), publishedAt, json.StrOr("description", ""),
                likes, subscribers, baseUrl + "/direct_url?video_id=" + id, null, comments);
        }

        /// <summary>Debug text about the last comments answer (shown in the app when there are none).</summary>
        public static string LastCommentsInfo = "";

        private static readonly string[] AuthorKeys = { "author", "author_name", "authorName", "name", "user", "username" };
        private static readonly string[] TextKeys = { "text", "content", "comment", "comment_text", "commentText", "body", "message" };
        private static readonly string[] ThumbKeys = { "author_thumbnail", "authorThumbnail", "author_avatar", "avatar", "thumbnail", "profile_image" };
        private static readonly string[] DateKeys = { "published_at", "published", "publishedAt", "published_time", "time", "date" };

        private static string FirstOf(JToken j, string[] keys)
        {
            for (int i = 0; i < keys.Length; i++)
            {
                if (!j.Has(keys[i])) continue;
                JValue v = ((JObject)j)[keys[i]] as JValue;
                if (v != null) return J.Str(j, keys[i]);
            }
            return "";
        }

        /// <summary>Looks for the comment array: "comments" directly, or inside an object under it.</summary>
        private static JArray FindCommentArray(JToken json)
        {
            string[] names = { "comments", "comment_list", "top_comments", "commentList" };
            for (int i = 0; i < names.Length; i++)
            {
                if (!json.Has(names[i])) continue;
                JToken c = ((JObject)json)[names[i]];
                JArray arr = c as JArray;
                if (arr != null) return arr;
                JObject obj = c as JObject;
                if (obj != null)
                {
                    string[] inner = { "items", "comments", "list", "data", "results" };
                    for (int k = 0; k < inner.Length; k++)
                    {
                        JArray ia = obj.Has(inner[k]) ? obj[inner[k]] as JArray : null;
                        if (ia != null) return ia;
                    }
                }
            }
            return null;
        }

        private static string Describe(JToken json)
        {
            JObject obj = json as JObject;
            if (obj == null) return "ответ не объект";
            System.Text.StringBuilder sb = new System.Text.StringBuilder("поля: ");
            foreach (JProperty p in obj.Properties()) sb.Append(p.Name).Append(", ");
            JToken c = obj["comments"];
            if (c == null) sb.Append("| comments: нет");
            else
            {
                sb.Append("| comments: ").Append(c.Type);
                JArray a = c as JArray;
                if (a != null)
                {
                    sb.Append(" (").Append(a.Count).Append(")");
                    JObject first = a.Count > 0 ? a[0] as JObject : null;
                    if (first != null)
                    {
                        sb.Append(" ключи: ");
                        foreach (JProperty p in first.Properties()) sb.Append(p.Name).Append(", ");
                    }
                }
            }
            string s = sb.ToString();
            return s.Length > 400 ? s.Substring(0, 400) : s;
        }

        private List<Comment> ParseComments(JToken json)
        {
            List<Comment> comments = new List<Comment>();
            JArray arr = FindCommentArray(json);
            if (arr == null) { LastCommentsInfo = Describe(json); return comments; }
            for (int i = 0; i < arr.Count; i++)
            {
                JToken j = arr[i];
                if (!(j is JObject)) continue;
                string author = FirstOf(j, AuthorKeys);
                string text = FirstOf(j, TextKeys);
                if (text.Length == 0) continue;
                string date = FirstOf(j, DateKeys);
                DateTime? when = Util.ParseDate(date) ?? Util.ParseRelativeDate(date);
                comments.Add(new Comment(author, Util.ParseUrl(baseUrl, FirstOf(j, ThumbKeys)), text, when, author));
            }
            LastCommentsInfo = comments.Count == 0 ? Describe(json) : "";
            return comments;
        }

        public Task<List<VideoInfo>> SearchPlaylistsAsync(string q)
        {
            return Task.FromResult(new List<VideoInfo>()); // this server cannot search playlists
        }

        public async Task<PlaylistData> GetPlaylistAsync(string id)
        {
            string body = await Http.GetStringAsync(baseUrl, "/playlist/" + id).ConfigureAwait(false);
            JToken json = J.ParseObject(body);
            JArray arr = json.Arr("videos");
            List<VideoInfo> videos = new List<VideoInfo>();
            for (int i = 0; i < arr.Count; i++)
            {
                JToken j = arr[i];
                videos.Add(new VideoInfo(j.Str("video_id"), j.Str("title"), Util.ParseUrl(baseUrl, j.StrOr("thumbnail", "")),
                    j.StrOr("author", ""), "", "", j.StrOr("duration", ""),
                    Util.DigitsToLong(j.StrOr("views", ""), -1), Util.ParseDate(j.StrOr("published_at", ""))));
            }
            return new PlaylistData(json.StrOr("title", json.StrOr("name", "")), json.StrOr("author", ""), videos);
        }

        public Task<string> GetVideoUrlAsync(string id, string quality, int timeoutMs)
        {
            // No request here: a dead instance is detected when the player fails and the next one is tried.
            return Task.FromResult(baseUrl + "/direct_url?video_id=" + id + "&quality=" + quality);
        }

        public async Task<List<VideoInfo>> GetRelatedAsync(string id)
        {
            string body = await Http.GetStringAsync(baseUrl, Http.Query("/get_related_videos.php", "video_id", id),
                Http.VideoTimeout).ConfigureAwait(false);
            JArray arr = J.ParseArray(body);
            List<VideoInfo> videos = new List<VideoInfo>();
            for (int i = 0; i < arr.Count; i++)
            {
                JToken j = arr[i];
                videos.Add(new VideoInfo(j.Str("video_id"), j.Str("title"), Util.ParseUrl(baseUrl, j.Str("thumbnail")),
                    j.Str("author"), Util.ParseUrl(baseUrl, j.StrOr("channel_thumbnail", "")), "", "",
                    Util.DigitsToLong(j.StrOr("views", ""), -1), Util.ParseRelativeDate(j.StrOr("published_at", ""))));
            }
            return videos;
        }

        public async Task<List<Comment>> GetCommentsAsync(string id)
        {
            string body = await Http.GetStringAsync(baseUrl, Http.Query("/get-ytvideo-info.php", "video_id", id)).ConfigureAwait(false);
            return ParseComments(J.ParseObject(body));
        }

        public string GetThumbnail(string id)
        {
            return baseUrl + "/thumbnail/" + id;
        }

        public async Task<Channel> GetChannelAsync(string id)
        {
            string endpoint = id.StartsWith("UC")
                ? Http.Query("/get_author_videos_by_id.php", "channel_id", id)
                : Http.Query("/get_author_videos.php", "author", id);
            JToken obj = J.ParseObject(await Http.GetStringAsync(baseUrl, endpoint).ConfigureAwait(false));

            JArray arr = obj.Arr("videos");
            List<VideoInfo> videos = new List<VideoInfo>();
            for (int i = 0; i < arr.Count; i++)
            {
                JToken j = arr[i];
                videos.Add(new VideoInfo(j.Str("video_id"), j.Str("title"), Util.ParseUrl(baseUrl, j.Str("thumbnail")),
                    j.StrOr("author", ""), "", "", j.StrOr("duration", null),
                    Util.DigitsToLong(j.StrOr("views", ""), -1), Util.ParseRelativeDate(j.StrOr("published_at", ""))));
            }

            JToken info = obj.Obj("channel_info");
            string thumbnail = info.Str("thumbnail");
            string banner = info.StrOr("banner", "");
            string subs = info.StrOr("subscriber_count", "");
            int subscribers = Util.TryInt(subs, -1);
            if (subscribers < 0) subscribers = (int)Util.ParseTextCount(subs);

            return new Channel(thumbnail.Substring(thumbnail.LastIndexOf('/') + 1), info.Str("title"),
                Util.ParseUrl(baseUrl, thumbnail), Util.ParseUrl(baseUrl, banner.Replace("w2560", "w900")),
                info.StrOr("description", ""), subscribers, videos);
        }

        public Task<string> GetChannelIconAsync(string id)
        {
            return Task.FromResult(baseUrl + "/channel_icon/" + id);
        }

        public async Task<List<VideoInfo>> GetChannelVideosAsync(string id, int sort)
        {
            List<VideoInfo> videos = new List<VideoInfo>();
            if (sort != 0 || !id.StartsWith("UC")) return videos; // only the latest videos are available
            string body = await Http.GetStringAsync(baseUrl, "/playlist/UU" + id.Substring(2)).ConfigureAwait(false);
            JArray arr = J.ParseObject(body).Arr("videos");
            for (int i = 0; i < arr.Count; i++)
            {
                JToken j = arr[i];
                videos.Add(new VideoInfo(j.Str("video_id"), j.Str("title"), Util.ParseUrl(baseUrl, j.Str("thumbnail")),
                    null, null, null, "", Util.DigitsToLong(j.StrOr("views", ""), -1), Util.ParseDate(j.StrOr("published_at", ""))));
            }
            return videos;
        }
    }
}
