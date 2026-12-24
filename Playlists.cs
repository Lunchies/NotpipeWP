using System.Collections.Generic;
using System.Threading.Tasks;

namespace NotPipeWP.Core
{
    /// <summary>Playlist in a list of results. Id is the playlist id, Duration holds "N видео".</summary>
    public class PlaylistInfo : VideoInfo
    {
        public PlaylistInfo(string id, string title, string thumbnail, string author, int count)
            : base(id, "[плейлист] " + (title ?? ""), thumbnail, author, "", "",
                   count > 0 ? count + " видео" : "плейлист", -1, null)
        {
            Count = count;
        }

        public int Count { get; private set; }
    }

    public class PlaylistData
    {
        public PlaylistData(string title, string author, List<VideoInfo> videos)
        {
            Title = title ?? "";
            Author = author ?? "";
            Videos = videos;
        }

        public string Title { get; private set; }
        public string Author { get; private set; }
        public List<VideoInfo> Videos { get; private set; }
    }

    public interface IPlaylistApi : IInstance
    {
        Task<List<VideoInfo>> SearchPlaylistsAsync(string q);
        Task<PlaylistData> GetPlaylistAsync(string id);
    }

    /// <summary>The playlist that is being played now (kept in memory only).</summary>
    public static class PlaylistSession
    {
        private static List<VideoInfo> videos = new List<VideoInfo>();

        public static string Id = "";
        public static string Title = "";

        public static void Start(string id, string title, List<VideoInfo> list)
        {
            Id = id ?? "";
            Title = title ?? "";
            videos = list ?? new List<VideoInfo>();
        }

        public static int IndexOf(string videoId)
        {
            for (int i = 0; i < videos.Count; i++)
                if (videos[i].Id == videoId) return i;
            return -1;
        }

        public static VideoInfo First()
        {
            return videos.Count > 0 ? videos[0] : null;
        }

        public static VideoInfo Next(string videoId)
        {
            int i = IndexOf(videoId);
            return i >= 0 && i + 1 < videos.Count ? videos[i + 1] : null;
        }

        public static VideoInfo Previous(string videoId)
        {
            int i = IndexOf(videoId);
            return i > 0 ? videos[i - 1] : null;
        }
    }
}
