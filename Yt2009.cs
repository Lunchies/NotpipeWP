using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace NotPipeWP.Core
{
    /// <summary>
    /// yt2009 video endpoints (all qualities) and channel pages.
    /// yt2009 is a frontend rather than an API, so channel videos are scraped from its HTML.
    /// </summary>
    internal class Yt2009 : IVideoStream, IChannelApi
    {
        private static readonly Regex ChannelItem = new Regex(
            @"<div\s+class=""playnav-item playnav-video\s*""\s+id=""playnav-video-([a-zA-Z0-9_-]+)"".*?" +
            @"<span\s+class=""video-title-[a-zA-Z0-9_-]+"">([^<]+)</span>.*?" +
            @"<div\s+class=""metadata video-meta-[a-zA-Z0-9_-]+"">([^<]+)</div>",
            RegexOptions.Singleline);

        private readonly string baseUrl;

        public Yt2009(string baseUrl)
        {
            this.baseUrl = baseUrl;
        }

        public string Name { get { return "yt2009"; } }
        public string Host { get { return Util.HostOf(baseUrl); } }

        public Task<string> GetVideoUrlAsync(string id, string quality, int timeoutMs)
        {
            string url;
            switch (quality)
            {
                case "480": url = "/get_480?video_id=" + id; break;
                case "720": url = "/exp_hd?video_id=" + id; break;
                case "1080": url = "/exp_hd?video_id=" + id + "&fhd=1"; break;
                default: url = "/channel_fh264_getvideo?v=" + id; break;
            }
            // Resolving the redirect also tells us whether the instance is alive and has this quality.
            return Http.GetRedirectUrlAsync(baseUrl, url, timeoutMs);
        }

        public async Task<List<VideoInfo>> GetChannelVideosAsync(string id, int sort)
        {
            Dictionary<string, string> headers = new Dictionary<string, string>();
            headers["source"] = id;
            headers["sort"] = sort == 1 ? "popularity" : "date";
            string html = await Http.GetStringAsync(baseUrl, "/channel_sort", Http.DefaultTimeout, headers).ConfigureAwait(false);

            List<VideoInfo> videos = new List<VideoInfo>();
            MatchCollection matches = ChannelItem.Matches(html);
            foreach (Match m in matches)
            {
                string videoId = m.Groups[1].Value;
                string title = Util.DecodeHtmlEntities(m.Groups[2].Value.Trim());
                string raw = m.Groups[3].Value;

                long views = -1;
                System.DateTime? date = null;
                int delimiter = raw.IndexOf(" - ", System.StringComparison.Ordinal);
                if (delimiter != -1)
                {
                    views = Util.DigitsToLong(raw.Substring(0, delimiter), -1);
                    date = Util.ParseRelativeDate(raw.Substring(delimiter + 3));
                }
                else
                {
                    views = Util.DigitsToLong(raw, -1);
                }
                videos.Add(new VideoInfo(videoId, title, baseUrl + "/thumb_proxy?v=" + videoId, "", "", "", null, views, date));
            }
            return videos;
        }
    }
}
