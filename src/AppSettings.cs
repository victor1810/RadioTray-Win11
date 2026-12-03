using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace RadioTrayWin11
{
    public class Station
    {
        public string Name { get; set; }
        public string Url { get; set; }
        public bool Inc { get; set; }

        public Station()
        {
            Inc = true;
        }

        public Station(string name, string url)
        {
            Name = name;
            Url = url;
            Inc = true;
        }

        public Station Clone()
        {
            return new Station(Name, Url) { Inc = Inc };
        }
    }

    public class AppSettings
    {
        public List<Station> Stations { get; set; }
        public bool KeepVolume { get; set; }
        public int InitialVolume { get; set; }
        public int LastVolume { get; set; }
        public string LastUrl { get; set; }
        public string LastStation { get; set; }
        public bool ShowStationInTooltip { get; set; }
        public bool NotifyOnTrackChange { get; set; }
        public bool StartWithWindows { get; set; }
        public bool AutoPlayLastStation { get; set; }
        public int VolumeStep { get; set; }
        public string YtDlpPath { get; set; }
        public string DownloadDir { get; set; }
        public string ProxyUrl { get; set; }
        public string SearchSource { get; set; }
        public bool FirstRun { get; set; }
        public bool CheckForUpdates { get; set; }
        public bool GlobalHotkeysEnabled { get; set; }
        public string HotkeyPlayPause { get; set; }
        public string HotkeyStop { get; set; }
        public string HotkeyVolumeUp { get; set; }
        public string HotkeyVolumeDown { get; set; }
        public string HotkeyShowPopup { get; set; }
        public string ThemeMode { get; set; }

        public AppSettings()
        {
            Stations = CreateDefaultStations();
            KeepVolume = true;
            InitialVolume = 50;
            LastVolume = 80;
            LastUrl = "";
            LastStation = "";
            ShowStationInTooltip = true;
            NotifyOnTrackChange = false;
            StartWithWindows = false;
            AutoPlayLastStation = false;
            VolumeStep = 5;
            YtDlpPath = "yt-dlp";
            DownloadDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic), "Radio");
            ProxyUrl = "";
            SearchSource = "youtube";
            FirstRun = true;
            CheckForUpdates = true;
            GlobalHotkeysEnabled = false;
            HotkeyPlayPause = "Ctrl+Alt+P";
            HotkeyStop = "Ctrl+Alt+S";
            HotkeyVolumeUp = "Ctrl+Alt+Up";
            HotkeyVolumeDown = "Ctrl+Alt+Down";
            HotkeyShowPopup = "Ctrl+Alt+R";
            ThemeMode = "system";
        }

        public static List<Station> CreateDefaultStations()
        {
            // Список по умолчанию: станция из оригинального Radio++ и несколько
            // популярных рабочих потоков, чтобы приложение сразу было полезным.
            return new List<Station>
            {
                new Station("Smooth Chill", "https://media-ssl.musicradio.com/ChillMP3"),
                new Station("Radio Record", "https://radiorecord.hostingradio.ru/rr_main96.aacp"),
                new Station("Европа Плюс", "https://ep128.hostingradio.ru:8030/ep128"),
                new Station("DFM", "https://dfm.hostingradio.ru/dfm96.aacp"),
                new Station("Наше радио", "https://nashe1.hostingradio.ru:80/nashe-128.mp3"),
                new Station("Радио Maximum", "https://maximum.hostingradio.ru/maximum96.aacp"),
                new Station("Ретро FM", "https://retroserver.streamr.ru:8043/retro256.mp3")
            };
        }

        public static string DataDir
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    AppInfo.DataDirName);
            }
        }

        private static string LegacyDataDir
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    AppInfo.LegacyDataDirName);
            }
        }

        /// <summary>
        /// Переносит настройки из старой папки %APPDATA%\Radio++ в новую.
        /// Вызывается до первого обращения к Log/Settings.
        /// </summary>
        public static void MigrateLegacyData()
        {
            try
            {
                string oldDir = LegacyDataDir;
                if (!Directory.Exists(oldDir) || string.Equals(oldDir, DataDir, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                Directory.CreateDirectory(DataDir);
                foreach (string file in Directory.GetFiles(oldDir))
                {
                    string target = Path.Combine(DataDir, Path.GetFileName(file));
                    if (!File.Exists(target))
                    {
                        File.Move(file, target);
                    }
                }

                try
                {
                    if (Directory.GetFileSystemEntries(oldDir).Length == 0)
                    {
                        Directory.Delete(oldDir);
                    }
                }
                catch
                {
                    // Старую папку можно оставить — она больше не используется.
                }
            }
            catch (Exception ex)
            {
                Log.Write("Не удалось перенести старые настройки: " + ex);
            }
        }

        public static string SettingsPath
        {
            get { return Path.Combine(DataDir, "settings.json"); }
        }

        public static string LogPath
        {
            get { return Path.Combine(DataDir, "app.log"); }
        }

        public static string MpvLogPath
        {
            get { return Path.Combine(DataDir, "mpv.log"); }
        }

        public static AppSettings Load()
        {
            try
            {
                if (File.Exists(SettingsPath))
                {
                    string json = File.ReadAllText(SettingsPath, Encoding.UTF8);
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    ser.RecursionLimit = 100;
                    ser.MaxJsonLength = 4 * 1024 * 1024;
                    AppSettings loaded = ser.Deserialize<AppSettings>(json);
                    if (loaded != null)
                    {
                        loaded.Normalize();
                        return loaded;
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Write("Не удалось загрузить настройки: " + ex);
                try
                {
                    File.Copy(SettingsPath, SettingsPath + ".bad", true);
                }
                catch
                {
                }
            }

            return new AppSettings();
        }

        public void Normalize()
        {
            if (Stations == null || Stations.Count == 0)
            {
                Stations = CreateDefaultStations();
            }

            for (int i = Stations.Count - 1; i >= 0; i--)
            {
                Station st = Stations[i];
                if (st == null)
                {
                    Stations.RemoveAt(i);
                    continue;
                }
                if (st.Name == null)
                {
                    st.Name = "";
                }
                if (st.Url == null)
                {
                    st.Url = "";
                }
            }

            if (InitialVolume < 0)
            {
                InitialVolume = 0;
            }
            if (InitialVolume > 100)
            {
                InitialVolume = 100;
            }
            if (LastVolume < 0 || LastVolume > 100)
            {
                LastVolume = 80;
            }
            if (VolumeStep < 1)
            {
                VolumeStep = 1;
            }
            if (VolumeStep > 25)
            {
                VolumeStep = 25;
            }
            if (LastUrl == null)
            {
                LastUrl = "";
            }
            if (LastStation == null)
            {
                LastStation = "";
            }
            if (string.IsNullOrEmpty(YtDlpPath))
            {
                YtDlpPath = "yt-dlp";
            }
            if (string.IsNullOrEmpty(DownloadDir))
            {
                DownloadDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.MyMusic), "Radio");
            }
            if (ProxyUrl == null)
            {
                ProxyUrl = "";
            }
            if (string.IsNullOrEmpty(SearchSource))
            {
                SearchSource = "youtube";
            }
            string source = SearchSource.ToLowerInvariant();
            if (source != "youtube" && source != "rutube")
            {
                SearchSource = "youtube";
            }
            // Старые settings.json не содержат новых полей: включаем проверку обновлений по умолчанию.
            bool oldSettings = string.IsNullOrEmpty(HotkeyPlayPause) && string.IsNullOrEmpty(HotkeyStop)
                && string.IsNullOrEmpty(HotkeyVolumeUp) && string.IsNullOrEmpty(HotkeyVolumeDown)
                && string.IsNullOrEmpty(HotkeyShowPopup);
            if (oldSettings)
            {
                CheckForUpdates = true;
            }
            if (string.IsNullOrEmpty(HotkeyPlayPause))
            {
                HotkeyPlayPause = "Ctrl+Alt+P";
            }
            if (string.IsNullOrEmpty(HotkeyStop))
            {
                HotkeyStop = "Ctrl+Alt+S";
            }
            if (string.IsNullOrEmpty(HotkeyVolumeUp))
            {
                HotkeyVolumeUp = "Ctrl+Alt+Up";
            }
            if (string.IsNullOrEmpty(HotkeyVolumeDown))
            {
                HotkeyVolumeDown = "Ctrl+Alt+Down";
            }
            if (string.IsNullOrEmpty(HotkeyShowPopup))
            {
                HotkeyShowPopup = "Ctrl+Alt+R";
            }
            if (string.IsNullOrEmpty(ThemeMode))
            {
                ThemeMode = "system";
            }
            string tm = ThemeMode.ToLowerInvariant();
            if (tm != "system" && tm != "dark" && tm != "light")
            {
                ThemeMode = "system";
            }
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(DataDir);
                JavaScriptSerializer ser = new JavaScriptSerializer();
                ser.RecursionLimit = 100;
                string json = ser.Serialize(this);
                string tmp = SettingsPath + ".tmp";
                File.WriteAllText(tmp, json, new UTF8Encoding(false));
                if (File.Exists(SettingsPath))
                {
                    File.Replace(tmp, SettingsPath, null);
                }
                else
                {
                    File.Move(tmp, SettingsPath);
                }
            }
            catch (Exception ex)
            {
                Log.Write("Не удалось сохранить настройки: " + ex);
            }
        }

        public AppSettings Clone()
        {
            AppSettings c = new AppSettings();
            c.Stations = new List<Station>();
            foreach (Station st in Stations)
            {
                c.Stations.Add(st.Clone());
            }
            c.KeepVolume = KeepVolume;
            c.InitialVolume = InitialVolume;
            c.LastVolume = LastVolume;
            c.LastUrl = LastUrl;
            c.LastStation = LastStation;
            c.ShowStationInTooltip = ShowStationInTooltip;
            c.NotifyOnTrackChange = NotifyOnTrackChange;
            c.StartWithWindows = StartWithWindows;
            c.AutoPlayLastStation = AutoPlayLastStation;
            c.VolumeStep = VolumeStep;
            c.YtDlpPath = YtDlpPath;
            c.DownloadDir = DownloadDir;
            c.ProxyUrl = ProxyUrl;
            c.SearchSource = SearchSource;
            c.FirstRun = FirstRun;
            c.CheckForUpdates = CheckForUpdates;
            c.GlobalHotkeysEnabled = GlobalHotkeysEnabled;
            c.HotkeyPlayPause = HotkeyPlayPause;
            c.HotkeyStop = HotkeyStop;
            c.HotkeyVolumeUp = HotkeyVolumeUp;
            c.HotkeyVolumeDown = HotkeyVolumeDown;
            c.HotkeyShowPopup = HotkeyShowPopup;
            c.ThemeMode = ThemeMode;
            return c;
        }

        public List<Station> GetIncluded()
        {
            List<Station> list = new List<Station>();
            foreach (Station st in Stations)
            {
                if (st != null && st.Inc && !string.IsNullOrEmpty(st.Name) && !string.IsNullOrEmpty(st.Url))
                {
                    list.Add(st);
                }
            }
            return list;
        }

        public Station FindByUrl(string url)
        {
            if (string.IsNullOrEmpty(url))
            {
                return null;
            }
            foreach (Station st in Stations)
            {
                if (st != null && string.Equals(st.Url, url, StringComparison.OrdinalIgnoreCase))
                {
                    return st;
                }
            }
            return null;
        }
    }
}
