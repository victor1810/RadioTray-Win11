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
        public int Clicks { get; set; }

        public SearchResult()
        {
            Name = "";
            Url = "";
            Country = "";
            Tags = "";
            Bitrate = "";
            Codec = "";
            Clicks = 0;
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
            return Search(query, "", "", "name");
        }

        public static List<SearchResult> Search(string query, string country, string tag, string order)
        {
            query = query == null ? "" : query.Trim();
            country = country == null ? "" : country.Trim();
            tag = tag == null ? "" : tag.Trim();
            order = string.IsNullOrEmpty(order) ? "name" : order;

            Exception lastError = null;
            foreach (string mirror in Mirrors)
            {
                foreach (string scheme in new string[] { "https", "http" })
                {
                    try
                    {
                        List<SearchResult> results = SearchMirror(scheme, mirror, query, country, tag, order);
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

        public static List<string> GetCountries()
        {
            return GetFacet("/json/countries?order=stationcount&reverse=true&hidebroken=true", "name");
        }

        public static List<string> GetTags()
        {
            return GetFacet("/json/tags?order=stationcount&reverse=true&hidebroken=true&limit=300", "name");
        }

        private static List<string> GetFacet(string pathAndQuery, string field)
        {
            Exception lastError = null;
            foreach (string mirror in Mirrors)
            {
                foreach (string scheme in new string[] { "https", "http" })
                {
                    try
                    {
                        string url = scheme + "://" + mirror + pathAndQuery;
                        string json = HttpUtil.GetString(url, 15000);
                        JavaScriptSerializer ser = new JavaScriptSerializer();
                        ser.MaxJsonLength = 16 * 1024 * 1024;
                        object[] rows = ser.DeserializeObject(json) as object[];
                        List<string> list = new List<string>();
                        if (rows == null) return list;
                        Dictionary<string, bool> seen = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
                        foreach (object rowObj in rows)
                        {
                            Dictionary<string, object> row = rowObj as Dictionary<string, object>;
                            if (row == null) continue;
                            string name = WebUtility.HtmlDecode(Str(row, field)).Trim();
                            if (name.Length == 0 || seen.ContainsKey(name)) continue;
                            seen[name] = true;
                            list.Add(name);
                        }
                        return list;
                    }
                    catch (Exception ex)
                    {
                        lastError = ex;
                        Log.Write("Загрузка " + pathAndQuery + " через " + scheme + "://" + mirror + " не удалась: " + ex.Message);
                    }
                }
            }
            if (lastError != null) throw lastError;
            return new List<string>();
        }

        private static List<SearchResult> SearchMirror(string scheme, string host, string query, string country, string tag, string order)
        {
            bool hasFilter = !string.IsNullOrEmpty(query) || !string.IsNullOrEmpty(country) || !string.IsNullOrEmpty(tag);
            string url;
            if (!hasFilter)
            {
                // Пустой запрос: показываем популярные станции.
                url = scheme + "://" + host + "/json/stations/topclick/100";
            }
            else
            {
                url = scheme + "://" + host + "/json/stations/search?limit=100&hidebroken=true";
                if (!string.IsNullOrEmpty(query))
                {
                    url += "&name=" + Uri.EscapeDataString(query);
                }
                if (!string.IsNullOrEmpty(country))
                {
                    url += "&country=" + Uri.EscapeDataString(country);
                }
                if (!string.IsNullOrEmpty(tag))
                {
                    url += "&tag=" + Uri.EscapeDataString(tag);
                }
                if (string.Equals(order, "clickcount", StringComparison.OrdinalIgnoreCase))
                {
                    url += "&order=clickcount&reverse=true";
                }
                else if (string.Equals(order, "votes", StringComparison.OrdinalIgnoreCase))
                {
                    url += "&order=votes&reverse=true";
                }
                else
                {
                    url += "&order=name&reverse=false";
                }
            }

            string json = HttpUtil.GetString(url, 15000);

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
                r.Clicks = Int(row, "clickcount");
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

        private static int Int(Dictionary<string, object> row, string key)
        {
            object value;
            if (!row.TryGetValue(key, out value) || value == null)
            {
                return 0;
            }
            try
            {
                if (value is int) return (int)value;
                if (value is long) return (int)(long)value;
                if (value is double) return (int)(double)value;
                int parsed;
                if (int.TryParse(Str(row, key), NumberStyles.Any, CultureInfo.InvariantCulture, out parsed))
                {
                    return parsed;
                }
            }
            catch
            {
            }
            return 0;
        }
    }
}
