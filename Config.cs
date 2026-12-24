using System;
using System.Collections.Generic;
using System.IO;
using System.IO.IsolatedStorage;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace NotPipeWP.Core
{
    /// <summary>Settings persisted in IsolatedStorageSettings.</summary>
    public static class Config
    {
        public const string DefaultUpdateUrl = "http://144.31.189.129/notPipe.json";
        public const string DefaultYtApiInstance = "http://45.132.96.44:2823";

        private const string KeyYtApi = "inst_ytapilegacy";
        private const string KeyInvidious = "inst_invidious";
        private const string KeyYt2009 = "inst_yt2009";
        private const string KeyPiped = "inst_piped";

        private static IsolatedStorageSettings Store
        {
            get { return IsolatedStorageSettings.ApplicationSettings; }
        }

        private static T Get<T>(string key, T def)
        {
            try
            {
                T v;
                if (Store.TryGetValue<T>(key, out v)) return v;
            }
            catch (Exception) { }
            return def;
        }

        private static void Set(string key, object value)
        {
            try
            {
                Store[key] = value;
                Store.Save();
            }
            catch (Exception) { }
        }

        private static List<string> GetList(string key)
        {
            string s = Get<string>(key, "");
            List<string> list = new List<string>();
            foreach (string line in s.Split('\n'))
            {
                string t = line.Trim();
                if (t.Length > 0) list.Add(t);
            }
            return list;
        }

        private static void SetList(string key, IEnumerable<string> items)
        {
            StringBuilder sb = new StringBuilder();
            foreach (string i in items)
            {
                string t = (i ?? "").Trim();
                if (t.Length == 0) continue;
                if (sb.Length > 0) sb.Append('\n');
                sb.Append(t);
            }
            Set(key, sb.ToString());
        }

        public static List<string> YtApiLegacyInstances
        {
            get { return GetList(KeyYtApi); }
            set { SetList(KeyYtApi, value); }
        }

        public static List<string> InvidiousInstances
        {
            get { return GetList(KeyInvidious); }
            set { SetList(KeyInvidious, value); }
        }

        public static List<string> Yt2009Instances
        {
            get { return GetList(KeyYt2009); }
            set { SetList(KeyYt2009, value); }
        }

        /// <summary>Entries are "baseUrl" or "baseUrl,proxyUrl".</summary>
        public static List<string> PipedInstances
        {
            get { return GetList(KeyPiped); }
            set { SetList(KeyPiped, value); }
        }

        /// <summary>"system", "light" or "dark".</summary>
        public static string Theme
        {
            get { return Get<string>("theme", "system"); }
            set { Set("theme", value); }
        }

        public static bool ShowFps
        {
            get { return Get<bool>("show_fps", false); }
            set { Set("show_fps", value); }
        }

        /// <summary>"off", "all" (playlist / the video again) or "one" (the same video).</summary>
        public static string Repeat
        {
            get { return Get<string>("repeat", "off"); }
            set { Set("repeat", value); }
        }

        public static string Quality
        {
            get { return Get<string>("quality", "360"); }
            set { Set("quality", value); }
        }

        public static bool UseExternalPlayer
        {
            get { return Get<bool>("external_player", false); }
            set { Set("external_player", value); }
        }

        public static bool UpdateFromUrl
        {
            get { return Get<bool>("update_from_url", true); }
            set { Set("update_from_url", value); }
        }

        public static string UpdateUrl
        {
            get { return Get<string>("update_url", DefaultUpdateUrl); }
            set { Set("update_url", value); }
        }

        public static int UpdateFrequencyDays
        {
            get { return Get<int>("update_days", 1); }
            set { Set("update_days", value); }
        }

        public static long LastUpdateTicks
        {
            get { return Get<long>("last_update", 0L); }
            set { Set("last_update", value); }
        }

        public static bool HasAnyInstance
        {
            get
            {
                return YtApiLegacyInstances.Count + InvidiousInstances.Count
                       + Yt2009Instances.Count + PipedInstances.Count > 0;
            }
        }

        /// <summary>Puts the built-in instance in if the user has none (first run).</summary>
        public static void EnsureDefaults()
        {
            if (HasAnyInstance) return;
            YtApiLegacyInstances = new List<string> { DefaultYtApiInstance };
        }

        /// <summary>One instance per line: "type url", type = ytapilegacy | invidious | yt2009 | piped.</summary>
        public static string InstancesToText()
        {
            StringBuilder sb = new StringBuilder();
            foreach (string s in YtApiLegacyInstances) sb.Append("ytapilegacy ").Append(s).Append("\r\n");
            foreach (string s in InvidiousInstances) sb.Append("invidious ").Append(s).Append("\r\n");
            foreach (string s in Yt2009Instances) sb.Append("yt2009 ").Append(s).Append("\r\n");
            foreach (string s in PipedInstances) sb.Append("piped ").Append(s).Append("\r\n");
            return sb.ToString();
        }

        /// <summary>Returns the number of instances parsed.</summary>
        public static int InstancesFromText(string text)
        {
            List<string> yt = new List<string>(), inv = new List<string>(), y09 = new List<string>(), pip = new List<string>();
            foreach (string raw in (text ?? "").Split('\n'))
            {
                string line = raw.Trim();
                int sp = line.IndexOf(' ');
                if (sp <= 0) continue;
                string type = line.Substring(0, sp).ToLowerInvariant();
                string url = line.Substring(sp + 1).Trim().TrimEnd('/');
                if (!url.StartsWith("http://") && !url.StartsWith("https://")) continue;
                if (type == "ytapilegacy") yt.Add(url);
                else if (type == "invidious") inv.Add(url);
                else if (type == "yt2009") y09.Add(url);
                else if (type == "piped") pip.Add(url);
            }
            YtApiLegacyInstances = yt;
            InvidiousInstances = inv;
            Yt2009Instances = y09;
            PipedInstances = pip;
            return yt.Count + inv.Count + y09.Count + pip.Count;
        }
    }

    /// <summary>Downloads the instance list (JSON with ytapilegacy / invidious / yt2009 / piped arrays).</summary>
    public static class InstancesUpdater
    {
        public static bool IsDue()
        {
            if (!Config.UpdateFromUrl) return false;
            if (!Config.HasAnyInstance) return true;
            long ticks = Config.LastUpdateTicks;
            if (ticks <= 0) return true;
            DateTime last = new DateTime(ticks, DateTimeKind.Utc);
            return (DateTime.UtcNow - last).TotalDays >= Config.UpdateFrequencyDays;
        }

        public static async Task UpdateAsync()
        {
            string body = await Http.GetStringAsync(Config.UpdateUrl, "").ConfigureAwait(false);
            JToken obj = J.ParseObject(body);

            List<string> yt = ReadList(obj, "ytapilegacy");
            List<string> inv = ReadList(obj, "invidious");
            List<string> y09 = ReadList(obj, "yt2009");
            List<string> pip = ReadList(obj, "piped");
            if (yt.Count + inv.Count + y09.Count + pip.Count == 0)
                throw new IOException("The instance list is empty");

            Config.YtApiLegacyInstances = yt;
            Config.InvidiousInstances = inv;
            Config.Yt2009Instances = y09;
            Config.PipedInstances = pip;
            Config.LastUpdateTicks = DateTime.UtcNow.Ticks;
            Manager.Instance.Reload();
        }

        private static List<string> ReadList(JToken obj, string key)
        {
            List<string> list = new List<string>();
            if (!obj.Has(key)) return list;
            JArray arr = obj.Arr(key);
            for (int i = 0; i < arr.Count; i++) list.Add(arr.ArrStr(i));
            return list;
        }
    }
}
