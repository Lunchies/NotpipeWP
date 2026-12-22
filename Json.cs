using System;
using System.Globalization;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace NotPipeWP.Core
{
    /// <summary>
    /// Thin helpers over Json.NET that mimic the semantics of the NNJSON library used by the
    /// original Android app: a missing key throws JsonException, numbers and strings are
    /// coerced into each other, dates are never auto-parsed.
    /// </summary>
    public static class J
    {
        public static JToken Parse(string json)
        {
            if (json == null) throw new JsonException("Empty response");
            using (StringReader sr = new StringReader(json))
            using (JsonTextReader r = new JsonTextReader(sr))
            {
                r.DateParseHandling = DateParseHandling.None;
                return JToken.ReadFrom(r);
            }
        }

        public static JObject ParseObject(string json)
        {
            JObject o = Parse(json) as JObject;
            if (o == null) throw new JsonException("Expected a JSON object");
            return o;
        }

        public static JArray ParseArray(string json)
        {
            JArray a = Parse(json) as JArray;
            if (a == null) throw new JsonException("Expected a JSON array");
            return a;
        }

        /// <summary>Returns the child token or throws if it is missing or null.</summary>
        public static JToken Req(this JToken o, string key)
        {
            JObject obj = o as JObject;
            if (obj == null) throw new JsonException("Not an object when reading '" + key + "'");
            JToken v;
            if (!obj.TryGetValue(key, out v) || v == null || v.Type == JTokenType.Null)
                throw new JsonException("Missing key: " + key);
            return v;
        }

        public static bool Has(this JToken o, string key)
        {
            JObject obj = o as JObject;
            if (obj == null) return false;
            JToken v;
            return obj.TryGetValue(key, out v) && v != null && v.Type != JTokenType.Null;
        }

        public static string Str(this JToken o, string key)
        {
            JValue jv = o.Req(key) as JValue;
            if (jv == null) throw new JsonException("Not a value: " + key);
            return ValueToString(jv);
        }

        public static string StrOr(this JToken o, string key, string def)
        {
            try { return o.Str(key); }
            catch (JsonException) { return def; }
        }

        public static long Long(this JToken o, string key)
        {
            JValue jv = o.Req(key) as JValue;
            if (jv == null) throw new JsonException("Not a number: " + key);
            if (jv.Type == JTokenType.Integer) return (long)jv;
            if (jv.Type == JTokenType.Float) return (long)Math.Round((double)jv);
            long r;
            if (long.TryParse(ValueToString(jv).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out r))
                return r;
            throw new JsonException("Not a number: " + key);
        }

        public static int Int(this JToken o, string key)
        {
            return (int)o.Long(key);
        }

        public static JToken Obj(this JToken o, string key)
        {
            JObject v = o.Req(key) as JObject;
            if (v == null) throw new JsonException("Not an object: " + key);
            return v;
        }

        public static JArray Arr(this JToken o, string key)
        {
            JArray v = o.Req(key) as JArray;
            if (v == null) throw new JsonException("Not an array: " + key);
            return v;
        }

        /// <summary>Array element, clamped to the last element if the index is too big.</summary>
        public static JToken At(this JArray a, int index)
        {
            if (a.Count == 0) throw new JsonException("Empty array");
            return a[Math.Min(index, a.Count - 1)];
        }

        public static string ArrStr(this JArray a, int index)
        {
            JValue jv = a[index] as JValue;
            if (jv == null) throw new JsonException("Not a string at index " + index);
            return ValueToString(jv);
        }

        private static string ValueToString(JValue jv)
        {
            object x = jv.Value;
            if (x == null) return "";
            IFormattable f = x as IFormattable;
            if (f != null) return f.ToString(null, CultureInfo.InvariantCulture);
            return x.ToString();
        }
    }
}
