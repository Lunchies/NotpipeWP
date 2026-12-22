using System.Collections.Generic;
using System.Threading.Tasks;

namespace NotPipeWP.Core
{
    public interface IInstance
    {
        string Name { get; }
        string Host { get; }
    }

    public interface IMetadata : IInstance
    {
        Task<List<VideoInfo>> GetPopularVideosAsync();
        Task<List<VideoInfo>> SearchAsync(string q);
        Task<List<string>> SearchSuggestionsAsync(string q);

        Task<Video> GetVideoAsync(string id);
        Task<List<VideoInfo>> GetRelatedAsync(string id);
        Task<List<Comment>> GetCommentsAsync(string id);
        string GetThumbnail(string id);

        /// <summary>Resolves both @usernames and UC channel IDs.</summary>
        Task<Channel> GetChannelAsync(string id);
        Task<string> GetChannelIconAsync(string id);

        /// <param name="sort">0 = latest, 1 = popular</param>
        Task<List<VideoInfo>> GetChannelVideosAsync(string id, int sort);
    }

    public interface IVideoStream : IInstance
    {
        /// <param name="quality">"360", "480", "720" or "1080". Only 360 is guaranteed on every instance.</param>
        Task<string> GetVideoUrlAsync(string id, string quality, int timeoutMs);
    }

    /// <summary>Channel listing with proper sorting (used when IMetadata cannot do it).</summary>
    public interface IChannelApi : IInstance
    {
        Task<List<VideoInfo>> GetChannelVideosAsync(string id, int sort);
    }
}
