using System;
using System.Net;
using System.Reflection;
using System.Text;
using System.Web.Script.Serialization;

namespace RadioTrayWin11
{
    internal sealed class UpdateInfo
    {
        public string Version { get; set; }
        public string Url { get; set; }
        public string Tag { get; set; }
    }

    internal static class UpdateChecker
    {
        public static UpdateInfo Check()
        {
            try
            {
                ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072 | (SecurityProtocolType)768;
            }
            catch { }

            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(AppInfo.ReleasesApiUrl);
            req.UserAgent = AppInfo.CodeName + "/update-check";
            req.Accept = "application/vnd.github+json";
            req.Timeout = 10000;
            req.ReadWriteTimeout = 10000;
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (System.IO.Stream s = resp.GetResponseStream())
            using (System.IO.StreamReader r = new System.IO.StreamReader(s, Encoding.UTF8))
            {
                string json = r.ReadToEnd();
                JavaScriptSerializer ser = new JavaScriptSerializer();
                ser.MaxJsonLength = 2 * 1024 * 1024;
                object obj = ser.DeserializeObject(json);
                System.Collections.Generic.Dictionary<string, object> dict = obj as System.Collections.Generic.Dictionary<string, object>;
                if (dict == null) return null;
                string tag = Get(dict, "tag_name");
                string url = Get(dict, "html_url");
                if (string.IsNullOrEmpty(url)) url = AppInfo.ReleasesPageUrl;
                string version = tag;
                if (version.StartsWith("v", StringComparison.OrdinalIgnoreCase)) version = version.Substring(1);
                Version latest;
                if (!Version.TryParse(NormalizeVersion(version), out latest)) return null;
                Version current = Assembly.GetExecutingAssembly().GetName().Version;
                Version curNorm = new Version(current.Major, current.Minor, Math.Max(0, current.Build));
                if (latest > curNorm)
                {
                    UpdateInfo info = new UpdateInfo();
                    info.Version = version;
                    info.Url = url;
                    info.Tag = tag;
                    return info;
                }
                return null;
            }
        }

        private static string NormalizeVersion(string v)
        {
            if (string.IsNullOrEmpty(v)) return "0.0.0";
            string[] parts = v.Split('.');
            if (parts.Length == 1) return v + ".0.0";
            if (parts.Length == 2) return v + ".0";
            return parts[0] + "." + parts[1] + "." + parts[2];
        }

        private static string Get(System.Collections.Generic.Dictionary<string, object> dict, string key)
        {
            object v;
            if (dict.TryGetValue(key, out v) && v != null) return Convert.ToString(v);
            return "";
        }
    }
}
