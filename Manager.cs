using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Threading.Tasks;

namespace NotPipeWP.Core
{
    public sealed class VideoUrlResult
    {
        public string Url { get; set; }
        public string Host { get; set; }
        public string Name { get; set; }
    }

    /// <summary>
    /// Calls an operation on one instance of the pool and switches to another instance if it fails.
    /// The instance that worked is kept for the lifetime of this object (one page = one object),
    /// so related data (video, comments, thumbnails) comes from the same server.
    /// </summary>
    public sealed class Fallback<T> where T : class, IInstance
    {
        private readonly Manager manager;
        private readonly Func<List<T>> snapshot;
        private T current;

        internal Fallback(Manager manager, Func<List<T>> snapshot)
        {
            this.manager = manager;
            this.snapshot = snapshot;
        }

        public async Task<R> Call<R>(Func<T, Task<R>> operation)
        {
            Exception last = null;
            List<T> local = snapshot();

            while (local.Count > 0)
            {
                if (current == null || !local.Contains(current))
                    current = local[Util.NextInt(local.Count)];
                T instance = current;
                try
                {
                    return await operation(instance).ConfigureAwait(false);
                }
                catch (ContentUnavailableException)
                {
                    throw;
                }
                catch (Exception e)
                {
                    Debug.WriteLine(instance.Name + " " + instance.Host + ": " + e.Message);
                    last = e;
                    local.Remove(instance);
                    current = null;
                    manager.ReportFailure(instance, e);
                }
            }

            if (snapshot().Count == 0) manager.Reload();
            if (last != null) throw last;
            throw new IOException("No instances available. Check the instance list in the settings.");
        }

        /// <summary>
        /// Like Call, but also moves on to the next instance when the answer is empty
        /// (not every server supports everything, e.g. comments). Returns the last empty
        /// answer if nobody had anything. The log gets one line per tried instance.
        /// </summary>
        public async Task<R> CallUntil<R>(Func<T, Task<R>> operation, Func<R, bool> accept, int maxTries, List<string> log)
        {
            List<T> local = snapshot();
            R empty = default(R);
            bool haveEmpty = false;
            Exception last = null;
            int start = local.Count > 0 ? Util.NextInt(local.Count) : 0;
            int tries = 0;

            for (int k = 0; k < local.Count && tries < maxTries; k++)
            {
                T instance = local[(start + k) % local.Count];
                tries++;
                string who = instance.Name + " " + instance.Host;
                try
                {
                    R r = await operation(instance).ConfigureAwait(false);
                    if (accept(r)) return r;
                    empty = r;
                    haveEmpty = true;
                    if (log != null) log.Add(who + ": пусто");
                }
                catch (ContentUnavailableException)
                {
                    throw;
                }
                catch (Exception e)
                {
                    last = e;
                    if (log != null)
                    {
                        string m = e.Message ?? "";
                        log.Add(who + ": " + (m.Length > 60 ? m.Substring(0, 60) : m));
                    }
                }
            }

            if (haveEmpty) return empty;
            if (last != null) throw last;
            throw new IOException("No instances available. Check the instance list in the settings.");
        }
    }

    /// <summary>
    /// Holds all configured API instances and picks them at random so that no single server
    /// gets enough traffic to be banned by YouTube.
    /// </summary>
    public sealed class Manager
    {
        private static Manager instance;
        private static readonly object InitLock = new object();

        public static Manager Instance
        {
            get
            {
                lock (InitLock)
                {
                    if (instance == null)
                    {
                        instance = new Manager();
                        instance.Reload();
                    }
                    return instance;
                }
            }
        }

        private readonly object sync = new object();
        private List<IMetadata> metadata = new List<IMetadata>();
        private List<IMetadata> ytApiMetadata = new List<IMetadata>();
        private List<IVideoStream> video = new List<IVideoStream>();   // all instances, 360p
        private List<IVideoStream> hq = new List<IVideoStream>();      // 480p and above
        private List<IChannelApi> channelApis = new List<IChannelApi>();
        private List<IPlaylistApi> playlistApis = new List<IPlaylistApi>();

        private Manager() { }

        /// <summary>Rebuilds the pools from the saved configuration (also revives removed dead instances).</summary>
        public void Reload()
        {
            Config.EnsureDefaults();

            List<IMetadata> md = new List<IMetadata>();
            List<IMetadata> yt = new List<IMetadata>();
            List<IVideoStream> vs = new List<IVideoStream>();
            List<IVideoStream> hqs = new List<IVideoStream>();
            List<IChannelApi> ch = new List<IChannelApi>();
            List<IPlaylistApi> pl = new List<IPlaylistApi>();

            foreach (string url in Config.InvidiousInstances)
            {
                Invidious inv = new Invidious(url);
                md.Add(inv);
                pl.Add(inv);
                vs.Add(inv);
            }
            foreach (string url in Config.Yt2009Instances)
            {
                Yt2009 y = new Yt2009(url);
                vs.Add(y);
                hqs.Add(y);
                ch.Add(y);
            }
            foreach (string entry in Config.PipedInstances)
            {
                string[] parts = entry.Split(new char[] { ',' }, 2);
                string baseUrl = parts[0].Trim();
                string proxy = parts.Length > 1 ? parts[1].Trim() : baseUrl;
                Piped p = new Piped(baseUrl, proxy);
                md.Add(p);
                pl.Add(p);
                vs.Add(p);
            }
            foreach (string url in Config.YtApiLegacyInstances)
            {
                YtApiLegacy y = new YtApiLegacy(url);
                md.Add(y);
                pl.Add(y);
                yt.Add(y);
                vs.Add(y);
                hqs.Add(y);
            }

            lock (sync)
            {
                metadata = md;
                ytApiMetadata = yt;
                video = vs;
                hq = hqs;
                channelApis = ch;
                playlistApis = pl;
            }
        }

        public int HqCount
        {
            get { lock (sync) { return hq.Count; } }
        }

        public bool SupportsQuality(string quality)
        {
            return quality == "360" || HqCount > 0;
        }

        private List<T> Copy<T>(List<T> source)
        {
            lock (sync) { return new List<T>(source); }
        }

        public Fallback<IMetadata> Metadata()
        {
            EnsureNotEmpty(metadata.Count);
            return new Fallback<IMetadata>(this, delegate() { return Copy(metadata); });
        }

        public Fallback<IChannelApi> ChannelApi()
        {
            EnsureNotEmpty(channelApis.Count);
            return new Fallback<IChannelApi>(this, delegate() { return Copy(channelApis); });
        }

        /// <summary>Only the yt-api-legacy servers, or null if there are none in the list.</summary>
        public Fallback<IMetadata> YtApiMetadata()
        {
            if (Copy(ytApiMetadata).Count == 0) return null;
            return new Fallback<IMetadata>(this, delegate() { return Copy(ytApiMetadata); });
        }

        public Fallback<IPlaylistApi> PlaylistApi()
        {
            EnsureNotEmpty(playlistApis.Count);
            return new Fallback<IPlaylistApi>(this, delegate() { return Copy(playlistApis); });
        }

        private void EnsureNotEmpty(int count)
        {
            if (count > 0) return;
            Reload();
        }

        /// <summary>Popular videos: YtAPILegacy first (real "most popular"), then any instance (hyped playlists).</summary>
        public async Task<List<VideoInfo>> GetPopularAsync()
        {
            List<VideoInfo> first = null;
            if (Copy(ytApiMetadata).Count > 0)
            {
                try
                {
                    Fallback<IMetadata> yt = new Fallback<IMetadata>(this, delegate() { return Copy(ytApiMetadata); });
                    first = await yt.Call(delegate(IMetadata a) { return a.GetPopularVideosAsync(); }).ConfigureAwait(false);
                    if (first.Count > 0) return first;
                }
                catch (Exception e)
                {
                    Debug.WriteLine("Popular via YtAPILegacy failed: " + e.Message);
                }
            }

            // An empty list from one server is not an answer: ask the other servers too.
            try
            {
                return await Metadata().CallUntil(
                    delegate(IMetadata a) { return a.GetPopularVideosAsync(); },
                    delegate(List<VideoInfo> l) { return l.Count > 0; }, 6, null).ConfigureAwait(false);
            }
            catch (Exception)
            {
                if (first != null) return first;
                throw;
            }
        }

        /// <summary>
        /// Finds a playable URL for the video. Instances whose host is in excludeHosts are skipped,
        /// preferredHost (the one that worked before) is tried first.
        /// </summary>
        public async Task<VideoUrlResult> GetVideoUrlAsync(string videoId, string quality, int timeoutMs,
                                                           string preferredHost, ICollection<string> excludeHosts)
        {
            List<IVideoStream> list = Copy(quality == "360" ? video : hq);
            if (excludeHosts != null && excludeHosts.Count > 0)
                list.RemoveAll(delegate(IVideoStream s) { return excludeHosts.Contains(s.Host); });
            if (list.Count == 0)
            {
                Reload();
                throw new IOException("No video instances left");
            }

            int start = 0;
            if (preferredHost != null)
            {
                int idx = list.FindIndex(delegate(IVideoStream s) { return s.Host == preferredHost; });
                if (idx > 0)
                {
                    IVideoStream p = list[idx];
                    list.RemoveAt(idx);
                    list.Insert(0, p);
                }
                if (idx >= 0) start = 1;
            }
            Util.Shuffle(list, start);

            Exception last = null;
            for (int i = 0; i < list.Count; i++)
            {
                IVideoStream s = list[i];
                try
                {
                    string url = await s.GetVideoUrlAsync(videoId, quality, timeoutMs).ConfigureAwait(false);
                    return new VideoUrlResult { Url = url, Host = s.Host, Name = s.Name };
                }
                catch (ContentUnavailableException) { throw; }
                catch (FileNotFoundException) { throw; }
                catch (Exception e)
                {
                    Debug.WriteLine(s.Name + " " + s.Host + ": " + e.Message);
                    last = e;
                    ReportFailure(s, e);
                }
            }

            if (Copy(video).Count == 0 || Copy(hq).Count == 0) Reload();
            if (last != null) throw last;
            throw new IOException("All instances failed");
        }

        private static bool IsDeadInstanceError(Exception e)
        {
            if (!Net.IsOnline) return false;
            if (e is HttpException) return false;
            return e is TimeoutException || e is WebException;
        }

        internal void ReportFailure(IInstance failed, Exception e)
        {
            if (IsDeadInstanceError(e)) RemoveHost(failed.Host);
        }

        /// <summary>Drops an unreachable instance from all pools until the next Reload().</summary>
        public void RemoveHost(string host)
        {
            lock (sync)
            {
                metadata.RemoveAll(delegate(IMetadata x) { return x.Host == host; });
                ytApiMetadata.RemoveAll(delegate(IMetadata x) { return x.Host == host; });
                video.RemoveAll(delegate(IVideoStream x) { return x.Host == host; });
                hq.RemoveAll(delegate(IVideoStream x) { return x.Host == host; });
                channelApis.RemoveAll(delegate(IChannelApi x) { return x.Host == host; });
            }
        }

        /// <summary>One-line summary for the settings page.</summary>
        public string Describe()
        {
            lock (sync)
            {
                return "Серверов в работе: " + video.Count + " (HD: " + hq.Count + ")";
            }
        }
    }
}
