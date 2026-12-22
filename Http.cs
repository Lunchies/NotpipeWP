using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Phone.Net.NetworkInformation;

namespace NotPipeWP.Core
{
    /// <summary>The server answered, but with an error status.</summary>
    public class HttpException : Exception
    {
        public HttpException(int status, string message, string body) : base(message)
        {
            Status = status;
            Body = body;
        }

        public int Status { get; private set; }
        public string Body { get; private set; }
    }

    /// <summary>
    /// The content genuinely does not exist / is private. Unlike network errors the Manager
    /// does not switch to another instance when this is thrown.
    /// </summary>
    public class ContentUnavailableException : Exception
    {
        public ContentUnavailableException(string message) : base(message) { }
    }

    public static class Net
    {
        public static bool IsOnline
        {
            get
            {
                try { return DeviceNetworkInformation.IsNetworkAvailable; }
                catch (Exception) { return true; }
            }
        }
    }

    /// <summary>HttpWebRequest based client with timeouts (Silverlight has no Timeout property).</summary>
    public static class Http
    {
        public const int DefaultTimeout = 20000;
        public const int VideoTimeout = 60000;
        public const string UserAgent = "notPipe-WP/0.3.0 (https://github.com/gohoski/notPipe)";

        /// <summary>Appends ?k=v&amp;k=v (URL-encoded) to the endpoint. Pairs with a null value are skipped.</summary>
        public static string Query(string endpoint, params string[] keyValues)
        {
            StringBuilder sb = new StringBuilder(endpoint);
            bool first = endpoint.IndexOf('?') < 0;
            for (int i = 0; i + 1 < keyValues.Length; i += 2)
            {
                if (keyValues[i + 1] == null) continue;
                sb.Append(first ? '?' : '&');
                first = false;
                sb.Append(Uri.EscapeDataString(keyValues[i])).Append('=').Append(Uri.EscapeDataString(keyValues[i + 1]));
            }
            return sb.ToString();
        }

        public static Task<string> GetStringAsync(string baseUrl, string endpoint)
        {
            return GetStringAsync(baseUrl, endpoint, DefaultTimeout, null);
        }

        public static Task<string> GetStringAsync(string baseUrl, string endpoint, int timeoutMs)
        {
            return GetStringAsync(baseUrl, endpoint, timeoutMs, null);
        }

        /// <summary>
        /// GET and return the body as a string. On 4xx/5xx a JSON object body is still returned
        /// (the API classes look for its "error"/"message"), anything else throws HttpException.
        /// </summary>
        public static async Task<string> GetStringAsync(string baseUrl, string endpoint, int timeoutMs,
                                                        IDictionary<string, string> headers)
        {
            string url = baseUrl + endpoint;
            HttpWebRequest req = CreateRequest(url, headers, true);
            HttpWebResponse resp = await GetResponseAsync(req, timeoutMs).ConfigureAwait(false);
            try
            {
                string body = await ReadBodyAsync(resp).ConfigureAwait(false);
                int status = (int)resp.StatusCode;
                if (status >= 200 && status < 300) return body;

                string t = body == null ? "" : body.Trim();
                if (t.StartsWith("{") && t.EndsWith("}")) return body;
                throw new HttpException(status, "HTTP " + status + " " + url, body);
            }
            finally
            {
                resp.Close();
            }
        }

        /// <summary>
        /// Requests the URL without following redirects and returns the Location header
        /// (the real video URL). 404 means the quality is not available (FileNotFoundException).
        /// If the platform cannot disable auto-redirects the final URL is returned instead.
        /// </summary>
        public static async Task<string> GetRedirectUrlAsync(string baseUrl, string endpoint, int timeoutMs)
        {
            string url = baseUrl + endpoint;
            HttpWebRequest req = CreateRequest(url, null, false);
            try { req.AllowAutoRedirect = false; }
            catch (Exception) { }

            HttpWebResponse resp = await GetResponseAsync(req, timeoutMs).ConfigureAwait(false);
            try
            {
                int status = (int)resp.StatusCode;
                if (status == 404) throw new FileNotFoundException("Video quality not available (HTTP 404)");

                string loc = null;
                try { loc = resp.Headers["Location"]; }
                catch (Exception) { }

                if (!string.IsNullOrEmpty(loc))
                {
                    if (loc.StartsWith("http://") || loc.StartsWith("https://")) return loc;
                    return baseUrl + loc;
                }
                if (status >= 200 && status < 300) return resp.ResponseUri.ToString();
                throw new IOException("No video url returned (HTTP " + status + ")");
            }
            finally
            {
                resp.Close();
            }
        }

        private static HttpWebRequest CreateRequest(string url, IDictionary<string, string> headers, bool noCache)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(new Uri(url));
            req.Method = "GET";
            try { req.Headers[HttpRequestHeader.UserAgent] = UserAgent; }
            catch (Exception) { }
            if (noCache)
            {
                // Windows Phone caches GET responses aggressively.
                try { req.Headers[HttpRequestHeader.IfModifiedSince] = DateTime.UtcNow.ToString("R", CultureInfo.InvariantCulture); }
                catch (Exception) { }
            }
            if (headers != null)
            {
                foreach (KeyValuePair<string, string> h in headers)
                {
                    try { req.Headers[h.Key] = h.Value; }
                    catch (Exception) { }
                }
            }
            return req;
        }

        /// <summary>
        /// Awaits the response with a timeout. A WebException that carries a response (4xx/5xx/3xx)
        /// is turned into a normal return so callers can inspect the status code.
        /// </summary>
        private static async Task<HttpWebResponse> GetResponseAsync(HttpWebRequest req, int timeoutMs)
        {
            Task<WebResponse> task = Task.Factory.FromAsync<WebResponse>(req.BeginGetResponse, req.EndGetResponse, null);
            Task delay = Task.Delay(timeoutMs);
            Task done = await Task.WhenAny(task, delay).ConfigureAwait(false);
            if (done == delay)
            {
                try { req.Abort(); }
                catch (Exception) { }
                Task ignoredTask = task.ContinueWith(delegate(Task<WebResponse> t) { var ignored = t.Exception; });
                throw new TimeoutException("Request timed out: " + req.RequestUri);
            }

            try
            {
                return (HttpWebResponse)await task.ConfigureAwait(false);
            }
            catch (WebException ex)
            {
                HttpWebResponse r = ex.Response as HttpWebResponse;
                if (r != null) return r;
                throw;
            }
        }

        private static Task<string> ReadBodyAsync(HttpWebResponse resp)
        {
            return Task.Run(delegate()
            {
                using (Stream s = resp.GetResponseStream())
                using (StreamReader r = new StreamReader(s, Encoding.UTF8))
                {
                    return r.ReadToEnd();
                }
            });
        }
    }
}
