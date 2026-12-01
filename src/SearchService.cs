using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Web.Script.Serialization;

namespace RadioTrayWin11
{
    public class SearchResult
    {
        public string Name { get; set; }
        public string Url { get; set; }
        public string Country { get; set; }
        public string Tags { get; set; }
        public string Bitrate { get; set; }
        public string Codec { get; set; }

        public SearchResult()
        {
            Name = "";
            Url = "";
            Country = "";
            Tags = "";
            Bitrate = "";
            Codec = "";
        }

        public override string ToString()
        {
            return Name;
        }
    }

    public static class SearchService
    {
        private static readonly string[] Mirrors =
        {
            "all.api.radio-browser.info",
            "de1.api.radio-browser.info",
            "de2.api.radio-browser.info"
        };

        public static List<SearchResult> Search(string query)
        {
            if (string.IsNullOrEmpty(query) || query.Trim().Length == 0)
            {
                return new List<SearchResult>();
            }

            Exception lastError = null;
            foreach (string mirror in Mirrors)
            {
                foreach (string scheme in new string[] { "https", "http" })
                {
                    try
                    {
                        List<SearchResult> results = SearchMirror(scheme, mirror, query.Trim());
                        if (results.Count > 0)
                        {
                            return results;
                        }
                        lastError = null;
                        break;
                    }
                    catch (Exception ex)
                    {
                        lastError = ex;
                        Log.Write("Поиск станций через " + scheme + "://" + mirror +
                                  " не удался: " + ex.Message);
                    }
                }
            }

            if (lastError != null)
            {
                throw new Exception(
                    "Не удалось подключиться к Radio Browser. Проверьте интернет.\n" + lastError.Message,
                    lastError);
            }

            return new List<SearchResult>();
        }

        private static List<SearchResult> SearchMirror(string scheme, string host, string query)
        {
            string url = scheme + "://" + host + "/json/stations/search?name=" +
                         Uri.EscapeDataString(query) +
                         "&limit=20&hidebroken=true";
            string json = HttpUtil.GetString(url, 12000);

            JavaScriptSerializer ser = new JavaScriptSerializer();
            ser.MaxJsonLength = 16 * 1024 * 1024;
            object parsed = ser.DeserializeObject(json);
            object[] rows = parsed as object[];
            List<SearchResult> results = new List<SearchResult>();
            if (rows == null)
            {
                return results;
            }

            Dictionary<string, bool> seen = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            foreach (object rowObj in rows)
            {
                Dictionary<string, object> row = rowObj as Dictionary<string, object>;
                if (row == null)
                {
                    continue;
                }

                string name = WebUtility.HtmlDecode(Str(row, "name")).Trim();
                string streamUrl = WebUtility.HtmlDecode(Str(row, "url_resolved")).Trim();
                if (streamUrl.Length == 0)
                {
                    streamUrl = WebUtility.HtmlDecode(Str(row, "url")).Trim();
                }
                if (name.Length == 0 || streamUrl.Length == 0)
                {
                    continue;
                }
                if (!streamUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                    !streamUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                if (seen.ContainsKey(streamUrl))
                {
                    continue;
                }
                seen[streamUrl] = true;

                SearchResult r = new SearchResult();
                r.Name = name;
                r.Url = streamUrl;
                r.Country = WebUtility.HtmlDecode(Str(row, "country")).Trim();
                r.Tags = WebUtility.HtmlDecode(Str(row, "tags")).Trim();
                r.Bitrate = Str(row, "bitrate").Trim();
                r.Codec = Str(row, "codec").Trim();
                results.Add(r);
            }

            return results;
        }

        private static string Str(Dictionary<string, object> row, string key)
        {
            object value;
            if (!row.TryGetValue(key, out value) || value == null)
            {
                return "";
            }
            if (value is string)
            {
                return (string)value;
            }
            IFormattable formattable = value as IFormattable;
            if (formattable != null)
            {
                return formattable.ToString(null, CultureInfo.InvariantCulture);
            }
            return value.ToString();
        }
    }
}
