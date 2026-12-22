using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace NotPipeWP.Core
{
    public static class Util
    {
        private static readonly string[] HypePlaylists =
        {
            "OLXuPDPDe3URMWBdmS4_jxdqVF08DAlAXWQ", "OLd7LoUR1ndxIsyTJ_5pK4tvrWBcvkewBLg",
            "OLNUaVf-BhE20xpEEdOmnxF6oyKQwpN1tBQ", "OLUZ2nAWnPVwwoXomaTvbFi1Cje8td4Z0zg",
            "OLewrgOzMLeOADYzQ1ewNeqtPlJP20RE_Zg", "OLbXum44nJ19cZmR7GxDm5rF_Nj_coRoO5g",
            "OLPPB3977IfFUtPW8213fFOsf2lmAWfahDg", "OLZyZj8vWFMkIOGlFzyKuFlLA2PY42VhRuA"
        };

        private static readonly Random Rng = new Random();
        private static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        public static int NextInt(int max)
        {
            lock (Rng) { return Rng.Next(max); }
        }

        public static string GetHypePlaylist()
        {
            return HypePlaylists[NextInt(HypePlaylists.Length)];
        }

        /// <summary>Fisher-Yates shuffle of list[start..].</summary>
        public static void Shuffle<T>(IList<T> list, int start)
        {
            for (int i = list.Count - 1; i > start; i--)
            {
                int j = start + NextInt(i - start + 1);
                T tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }

        public static string HostOf(string baseUrl)
        {
            return baseUrl.Replace("https://", "").Replace("http://", "");
        }

        /// <summary>
        /// Rewrites absolute URLs so that they go through the instance (baseUrl), keeps relative ones relative to it.
        /// </summary>
        public static string ParseUrl(string baseUrl, string url)
        {
            if (url == null) return "";
            if (url.StartsWith("/")) return baseUrl + url;
            if (url.StartsWith("http://") || url.StartsWith("https://"))
            {
                int pathStart = url.IndexOf('/', url.IndexOf("://", StringComparison.Ordinal) + 3);
                if (pathStart != -1) return baseUrl + url.Substring(pathStart);
                return baseUrl;
            }
            return url;
        }

        // ------------------------------------------------------------------ numbers

        public static string FormatDuration(int totalSeconds)
        {
            if (totalSeconds < 1) return "";
            int hours = totalSeconds / 3600;
            int minutes = (totalSeconds % 3600) / 60;
            int seconds = totalSeconds % 60;
            if (hours > 0)
                return string.Format(CultureInfo.InvariantCulture, "{0}:{1:00}:{2:00}", hours, minutes, seconds);
            return string.Format(CultureInfo.InvariantCulture, "{0}:{1:00}", minutes, seconds);
        }

        /// <summary>"1.29K" -> 1290, "2.44M" -> 2440000, "500" -> 500</summary>
        public static long ParseTextCount(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            string s = text.Trim();
            long multiplier = 1;
            if (s.EndsWith("K")) { multiplier = 1000; s = s.Substring(0, s.Length - 1); }
            else if (s.EndsWith("M")) { multiplier = 1000000; s = s.Substring(0, s.Length - 1); }
            else if (s.EndsWith("B")) { multiplier = 1000000000; s = s.Substring(0, s.Length - 1); }
            double d;
            if (double.TryParse(s.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out d))
                return (long)Math.Round(d * multiplier);
            return 0;
        }

        /// <summary>Keeps only the digits. Returns def if there are none.</summary>
        public static long DigitsToLong(string s, long def)
        {
            if (string.IsNullOrEmpty(s)) return def;
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
                if (s[i] >= '0' && s[i] <= '9') sb.Append(s[i]);
            if (sb.Length == 0) return def;
            long r;
            return long.TryParse(sb.ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out r) ? r : def;
        }

        public static int TryInt(string s, int def)
        {
            int r;
            if (s != null && int.TryParse(s.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out r)) return r;
            return def;
        }

        /// <summary>ISO 8601 duration ("PT16M21S") to seconds, -1 if invalid.</summary>
        public static int ParseIsoDuration(string duration)
        {
            if (string.IsNullOrEmpty(duration) || duration[0] != 'P') return -1;
            int total = 0, current = 0;
            bool hasValue = false;
            int start = (duration.Length > 1 && duration[1] == 'T') ? 2 : 1;
            for (int i = start; i < duration.Length; i++)
            {
                char c = duration[i];
                if (c >= '0' && c <= '9')
                {
                    current = current * 10 + (c - '0');
                    hasValue = true;
                }
                else
                {
                    if (!hasValue) return -1;
                    switch (c)
                    {
                        case 'D': total += current * 86400; break;
                        case 'H': total += current * 3600; break;
                        case 'M': total += current * 60; break;
                        case 'S': total += current; break;
                        default: return -1;
                    }
                    current = 0;
                    hasValue = false;
                }
            }
            return total;
        }

        // ------------------------------------------------------------------ dates

        public static DateTime? FromUnixSeconds(long seconds)
        {
            if (seconds <= 0) return null;
            return Epoch.AddSeconds(seconds).ToLocalTime();
        }

        public static DateTime? FromUnixMillis(long millis)
        {
            if (millis <= 0) return null;
            return Epoch.AddMilliseconds(millis).ToLocalTime();
        }

        private static readonly string[] IsoFormats =
        {
            "yyyy-MM-dd'T'HH:mm:ss'Z'", "yyyy-MM-dd'T'HH:mm:ss.fff'Z'",
            "yyyy-MM-dd'T'HH:mm:ssK", "yyyy-MM-dd'T'HH:mm:ss.fffK"
        };

        private static readonly string[] PlainFormats =
        {
            "MMM d, yyyy", "MMM dd, yyyy", "d MMM yyyy", "yyyy-MM-dd"
        };

        /// <summary>Tries the date formats the different APIs use. Returns null if none fits.</summary>
        public static DateTime? ParseDate(string s)
        {
            if (string.IsNullOrEmpty(s)) return null;
            s = s.Trim();
            DateTime dt;
            if (DateTime.TryParseExact(s, IsoFormats, CultureInfo.InvariantCulture,
                    DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out dt))
                return dt.ToLocalTime();
            if (DateTime.TryParseExact(s, PlainFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out dt))
                return dt;
            return null;
        }

        private static readonly Regex RelativeRegex = new Regex(@"^(\d+)\s*([a-zа-яё]+)?$", RegexOptions.IgnoreCase);

        /// <summary>"3 months ago", "2 дня назад" -> approximate date. null if not a relative date.</summary>
        public static DateTime? ParseRelativeDate(string relativeDate)
        {
            if (relativeDate == null) return null;
            string[] words = relativeDate.ToLowerInvariant().Trim().Replace(" (edited)", "")
                .Split(new char[] { ' ', '\t', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
            int len = words.Length;
            int start = Math.Max(0, len - 3);
            StringBuilder sb = new StringBuilder();
            for (int i = start; i < len; i++) sb.Append(words[i]).Append(' ');
            string input = sb.ToString().Trim();

            if (input.EndsWith("ago")) input = input.Substring(0, input.Length - 3).Trim();
            else if (input.EndsWith("назад")) input = input.Substring(0, input.Length - 5).Trim();
            else return null;

            Match m = RelativeRegex.Match(input);
            if (!m.Success) return null;
            int amount;
            if (!int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out amount))
                return null;
            string unit = m.Groups[2].Value;
            if (string.IsNullOrEmpty(unit)) return null;

            DateTime now = DateTime.Now;
            switch (unit)
            {
                case "month": case "months": case "месяц": case "месяца": case "месяцев": case "mo":
                    return now.AddMonths(-amount);
                case "year": case "years": case "год": case "года": case "лет": case "y":
                    return now.AddYears(-amount);
                case "day": case "days": case "день": case "дня": case "дней": case "d":
                    return now.AddDays(-amount);
                case "week": case "weeks": case "неделю": case "недели": case "недель": case "w":
                    return now.AddDays(-7.0 * amount);
                case "hour": case "hours": case "час": case "часа": case "часов": case "h":
                    return now.AddHours(-amount);
                case "minute": case "minutes": case "минуту": case "минуты": case "минут": case "m":
                    return now.AddMinutes(-amount);
                default:
                    return now.AddSeconds(-amount);
            }
        }

        // ------------------------------------------------------------------ display text (Russian)

        /// <summary>Russian plural form: 1 год, 2 года, 5 лет.</summary>
        public static string Plural(long n, string one, string few, string many)
        {
            long a = Math.Abs(n);
            long m10 = a % 10, m100 = a % 100;
            if (m10 == 1 && m100 != 11) return one;
            if (m10 >= 2 && m10 <= 4 && (m100 < 12 || m100 > 14)) return few;
            return many;
        }

        public static string TimeAgo(DateTime? date)
        {
            if (!date.HasValue) return "";
            TimeSpan diff = DateTime.Now - date.Value;
            if (diff < TimeSpan.Zero) diff = TimeSpan.Zero;
            long seconds = (long)diff.TotalSeconds;
            long minutes = seconds / 60;
            long hours = minutes / 60;
            long days = hours / 24;
            long weeks = days / 7;
            long months = days / 30;
            long years = days / 365;

            if (years > 0) return years + " " + Plural(years, "год", "года", "лет") + " назад";
            if (months > 0) return months + " " + Plural(months, "месяц", "месяца", "месяцев") + " назад";
            if (weeks > 0) return weeks + " " + Plural(weeks, "неделю", "недели", "недель") + " назад";
            if (days > 0) return days + " " + Plural(days, "день", "дня", "дней") + " назад";
            if (hours > 0) return hours + " " + Plural(hours, "час", "часа", "часов") + " назад";
            if (minutes > 0) return minutes + " " + Plural(minutes, "минуту", "минуты", "минут") + " назад";
            if (seconds > 30) return seconds + " " + Plural(seconds, "секунду", "секунды", "секунд") + " назад";
            return "только что";
        }

        /// <summary>1234 -> "1,23 тыс.", 2500000 -> "2,5 млн"</summary>
        public static string FormatNumber(long number)
        {
            long abs = Math.Abs(number);
            if (abs < 1000) return number.ToString(CultureInfo.InvariantCulture);

            long divisor;
            string suffix;
            if (abs >= 1000000000L) { divisor = 1000000000L; suffix = " млрд"; }
            else if (abs >= 1000000L) { divisor = 1000000L; suffix = " млн"; }
            else { divisor = 1000L; suffix = " тыс."; }

            StringBuilder sb = new StringBuilder();
            if (number < 0) sb.Append('-');
            long whole = abs / divisor;
            sb.Append(whole);
            if (whole < 10)
            {
                int frac = (int)(abs / (divisor / 100) % 100);
                if (frac > 0)
                {
                    sb.Append(',').Append(frac / 10);
                    if (frac % 10 != 0) sb.Append(frac % 10);
                }
            }
            return sb.Append(suffix).ToString();
        }

        public static string ViewsText(long views)
        {
            if (views < 0) return "";
            if (views < 1000)
                return views + " " + Plural(views, "просмотр", "просмотра", "просмотров");
            return FormatNumber(views) + " просмотров";
        }

        public static string BuildMeta(string channel, long views, DateTime? date)
        {
            List<string> parts = new List<string>();
            if (!string.IsNullOrEmpty(channel)) parts.Add(channel);
            string v = ViewsText(views);
            if (v.Length > 0) parts.Add(v);
            string age = TimeAgo(date);
            if (age.Length > 0) parts.Add(age);
            return string.Join(" · ", parts.ToArray());
        }

        /// <summary>
        /// TextBlock cannot render more than ~2000 px in height on Windows Phone, so long texts are cut.
        /// </summary>
        public static string Truncate(string s, int max)
        {
            if (s == null) return "";
            if (s.Length <= max) return s;
            return s.Substring(0, max) + "…";
        }

        // ------------------------------------------------------------------ html

        public static string DecodeHtmlEntities(string text)
        {
            if (text == null) return null;
            text = text.Replace("&nbsp;", " ").Replace("&lt;", "<").Replace("&gt;", ">")
                       .Replace("&apos;", "'").Replace("&quot;", "\"");
            text = Regex.Replace(text, @"&#(\d+);", delegate(Match m)
            {
                int code;
                if (int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out code)
                    && code > 0 && code < 0xFFFF)
                    return ((char)code).ToString();
                return m.Value;
            });
            return text.Replace("&amp;", "&");
        }

        /// <summary>Converts the HTML of Piped descriptions/comments to plain text.</summary>
        public static string CleanHtml(string html)
        {
            if (html == null) return null;
            StringBuilder sb = new StringBuilder();
            int i = 0;
            int len = html.Length;

            while (i < len)
            {
                int tagStart = html.IndexOf('<', i);
                if (tagStart == -1)
                {
                    sb.Append(html, i, len - i);
                    break;
                }
                sb.Append(html, i, tagStart - i);

                int tagEnd = html.IndexOf('>', tagStart);
                if (tagEnd == -1)
                {
                    sb.Append(html, tagStart, len - tagStart);
                    break;
                }

                if (string.Compare(html, tagStart, "<br", 0, 3, StringComparison.OrdinalIgnoreCase) == 0)
                {
                    sb.Append('\n');
                    i = tagEnd + 1;
                }
                else if (string.Compare(html, tagStart, "<a", 0, 2, StringComparison.OrdinalIgnoreCase) == 0)
                {
                    int closeTagStart = IndexOfIgnoreCase(html, "</a>", tagEnd + 1, len);
                    if (closeTagStart == -1)
                    {
                        i = tagEnd + 1;
                        continue;
                    }

                    string href = ExtractAttribute(html, tagStart, tagEnd + 1, "href");
                    string innerText = CleanHtml(html.Substring(tagEnd + 1, closeTagStart - tagEnd - 1));

                    if (!string.IsNullOrEmpty(href))
                    {
                        href = DecodeHtmlEntities(href);
                        bool isHashtag = href.Contains("/hashtag/");
                        bool isTimestamp = (href.Contains("youtube.com") || href.Contains("youtu.be"))
                                           && (href.Contains("t=") || href.Contains("time_continue="));
                        if (isHashtag || isTimestamp)
                        {
                            sb.Append(innerText);
                        }
                        else
                        {
                            string clean = innerText.Trim();
                            if (IsUrlOrTruncated(clean)) sb.Append(href);
                            else sb.Append(clean).Append(" (").Append(href).Append(")");
                        }
                    }
                    else
                    {
                        sb.Append(innerText);
                    }
                    i = closeTagStart + 4;
                }
                else
                {
                    i = tagEnd + 1;
                }
            }
            return DecodeHtmlEntities(sb.ToString());
        }

        private static string ExtractAttribute(string html, int start, int end, string attr)
        {
            string attrMatch = attr + "=";
            int idx = IndexOfIgnoreCase(html, attrMatch, start, end);
            if (idx == -1) return null;

            int valStart = idx + attrMatch.Length;
            if (valStart >= end) return null;

            char quote = html[valStart];
            if (quote == '"' || quote == '\'')
            {
                for (int j = valStart + 1; j < end; j++)
                    if (html[j] == quote) return html.Substring(valStart + 1, j - valStart - 1);
                return null;
            }
            int valEnd = valStart;
            while (valEnd < end && html[valEnd] != ' ' && html[valEnd] != '>') valEnd++;
            return html.Substring(valStart, valEnd - valStart);
        }

        private static bool IsUrlOrTruncated(string text)
        {
            string lower = text.ToLowerInvariant();
            if (lower.StartsWith("http://") || lower.StartsWith("https://") || lower.StartsWith("www.")) return true;
            if (text.Contains(".") && !text.Contains(" ")) return true;
            int dots = text.IndexOf("...", StringComparison.Ordinal);
            if (dots >= 0)
            {
                string prefix = lower.Substring(0, dots);
                if (prefix.Contains(".") || prefix.Contains("/")) return true;
            }
            return false;
        }

        private static int IndexOfIgnoreCase(string src, string target, int start, int end)
        {
            int max = end - target.Length;
            for (int i = start; i <= max; i++)
                if (string.Compare(src, i, target, 0, target.Length, StringComparison.OrdinalIgnoreCase) == 0)
                    return i;
            return -1;
        }
    }
}
