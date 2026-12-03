using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace RadioTrayWin11
{
    public enum PlaybackState
    {
        Stopped,
        Loading,
        Playing,
        Paused,
        Error
    }

    /// <summary>
    /// Управляет mpv.exe через JSON IPC (именованный канал).
    /// mpv выбран потому, что оригинальный Radio++ тоже использует mpv:
    /// он хорошо работает с ICY-потоками, .pls/.m3u и отдаёт название песни.
    /// </summary>
    public class MpvPlayer : IDisposable
    {
        private Process _process;
        private NamedPipeClientStream _pipe;
        private StreamWriter _writer;
        private StreamReader _reader;
        private Thread _readerThread;
        private string _pipeName;
        private volatile bool _running;
        private volatile bool _disposing;
        private readonly object _writeLock = new object();
        private readonly object _startLock = new object();

        private Timer _reconnectTimer;
        private int _observeId;

        private string _currentUrl = "";
        private string _stationName = "";
        private string _mediaTitle = "";
        private string _icyTitle = "";
        private string _icyName = "";
        private bool _loading;
        private bool _idle = true;
        private bool _paused;
        private bool _muted;
        private bool _autoReconnect;
        private int _volume = 50;

        public PlaybackState State { get; private set; }

        public event Action StateChanged;
        public event Action TitleChanged;
        public event Action VolumeChanged;
        public event Action<string> PlayerError;

        public MpvPlayer()
        {
            State = PlaybackState.Stopped;
        }

        public int Volume
        {
            get { return _volume; }
        }

        public bool Muted
        {
            get { return _muted; }
        }

        public string CurrentUrl
        {
            get { return _currentUrl; }
        }

        public string StationName
        {
            get { return _stationName; }
        }

        public bool IsRunning
        {
            get { return _running && _process != null && !_process.HasExited; }
        }

        public bool IsActive
        {
            get { return State != PlaybackState.Stopped && State != PlaybackState.Error; }
        }

        public string CurrentTitle
        {
            get
            {
                // У части потоков mpv не обновляет media-title при смене песни,
                // зато присылает ICY-название в metadata. Поэтому ICY важнее.
                string title = _icyTitle;
                if (string.IsNullOrEmpty(title))
                {
                    title = _mediaTitle;
                }
                if (string.IsNullOrEmpty(title))
                {
                    return "";
                }
                title = title.Trim();
                if (title.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                    title.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                {
                    return "";
                }
                if (LooksLikeStreamName(title))
                {
                    return "";
                }
                if (!string.IsNullOrEmpty(_stationName) &&
                    string.Equals(title, _stationName, StringComparison.OrdinalIgnoreCase))
                {
                    return "";
                }
                return title;
            }
        }

        private bool LooksLikeStreamName(string title)
        {
            if (string.IsNullOrEmpty(_currentUrl))
            {
                return false;
            }
            string url = _currentUrl;
            int query = url.IndexOf('?');
            if (query >= 0)
            {
                url = url.Substring(0, query);
            }
            if (url.EndsWith("/", StringComparison.Ordinal))
            {
                url = url.Substring(0, url.Length - 1);
            }
            int slash = url.LastIndexOf('/');
            string name = slash >= 0 ? url.Substring(slash + 1) : url;
            if (name.Length == 0)
            {
                return false;
            }
            int dot = name.LastIndexOf('.');
            if (dot > 0)
            {
                name = name.Substring(0, dot);
            }
            string fullName = slash >= 0 ? url.Substring(slash + 1) : url;
            if (string.Equals(title, fullName, StringComparison.OrdinalIgnoreCase) ||
                (name.Length > 0 && string.Equals(title, name, StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }
            // Название без пробелов с аудио/видео-расширением — это имя файла потока,
            // а не песня (например, chocolate_nno_64.aac).
            if (title.IndexOf(' ') < 0 && LooksLikeMediaFileName(title))
            {
                return true;
            }
            return false;
        }

        private static bool LooksLikeMediaFileName(string title)
        {
            string lower = title.ToLowerInvariant();
            string[] extensions =
            {
                ".aac", ".aacp", ".mp3", ".m4a", ".mp4", ".ogg", ".oga", ".opus",
                ".webm", ".flac", ".wav", ".m3u", ".m3u8", ".pls", ".asx", ".ts"
            };
            foreach (string ext in extensions)
            {
                if (lower.EndsWith(ext, StringComparison.Ordinal))
                {
                    return true;
                }
            }
            return false;
        }

        public string IcyName
        {
            get { return _icyName; }
        }

        public bool Start(int initialVolume)
        {
            _volume = ClampVolume(initialVolume);
            return EnsureStarted();
        }

        private bool EnsureStarted()
        {
            lock (_startLock)
            {
                if (IsRunning)
                {
                    return true;
                }

                CleanupProcess();
                if (_disposing)
                {
                    return false;
                }

                string exePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "mpv.exe");
                if (!File.Exists(exePath))
                {
                    RaiseError("Не найден mpv.exe рядом с программой. Распакуйте архив полностью.");
                    return false;
                }

                _pipeName = AppInfo.CodeName + "_" + Guid.NewGuid().ToString("N");
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = exePath;
                psi.Arguments = BuildArguments(_pipeName);
                psi.WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.WindowStyle = ProcessWindowStyle.Hidden;

                try
                {
                    _process = new Process();
                    _process.StartInfo = psi;
                    _process.EnableRaisingEvents = true;
                    _process.Exited += OnProcessExited;
                    _process.Start();
                }
                catch (Exception ex)
                {
                    RaiseError("Не удалось запустить mpv.exe: " + ex.Message);
                    CleanupProcess();
                    return false;
                }

                NamedPipeClientStream pipe = null;
                for (int i = 0; i < 60; i++)
                {
                    if (_process == null || _process.HasExited)
                    {
                        break;
                    }
                    try
                    {
                        pipe = new NamedPipeClientStream(".", _pipeName, PipeDirection.InOut,
                            PipeOptions.Asynchronous);
                        pipe.Connect(150);
                        if (pipe.IsConnected)
                        {
                            break;
                        }
                    }
                    catch
                    {
                        if (pipe != null)
                        {
                            pipe.Dispose();
                            pipe = null;
                        }
                        Thread.Sleep(100);
                    }
                }

                if (pipe == null || !pipe.IsConnected)
                {
                    if (pipe != null)
                    {
                        try
                        {
                            pipe.Dispose();
                        }
                        catch
                        {
                        }
                    }
                    string details = ReadMpvLogTail();
                    RaiseError("mpv не запустился или не создал канал управления." +
                               (details.Length > 0 ? "\n\n" + details : ""));
                    CleanupProcess();
                    return false;
                }

                _pipe = pipe;
                _writer = new StreamWriter(_pipe, new UTF8Encoding(false));
                _writer.AutoFlush = true;
                _reader = new StreamReader(_pipe, Encoding.UTF8);
                _running = true;
                _readerThread = new Thread(ReadLoop);
                _readerThread.IsBackground = true;
                _readerThread.Name = "mpv-ipc-reader";
                _readerThread.Start();

                Observe("media-title");
                Observe("metadata");
                Observe("pause");
                Observe("idle-active");
                Observe("volume");
                Observe("mute");

                SendCommand("set_property", "volume", _volume);
                Log.Write("mpv запущен, канал " + _pipeName + ", громкость " + _volume);
                return true;
            }
        }

        private string BuildArguments(string pipeName)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("--idle=yes ");
            sb.Append("--no-video ");
            sb.Append("--force-window=no ");
            sb.Append("--no-terminal ");
            sb.Append("--no-input-default-bindings ");
            sb.Append("--no-config ");
            sb.Append("--load-scripts=no ");
            sb.Append("--osc=no ");
            sb.Append("--osd-level=0 ");
            sb.Append("--keep-open=no ");
            sb.Append("--save-position-on-quit=no ");
            sb.Append("--audio-file-auto=no ");
            sb.Append("--sub-auto=no ");
            sb.Append("--cache=yes ");
            sb.Append("--cache-secs=15 ");
            sb.Append("--demuxer-max-bytes=64MiB ");
            sb.Append("--demuxer-max-back-bytes=32MiB ");
            sb.Append("--network-timeout=20 ");
            sb.Append("--stream-lavf-o=reconnect=1,reconnect_streamed=1,reconnect_delay_max=5 ");
            sb.Append("--msg-level=all=warn ");
            sb.Append("--volume=").Append(_volume.ToString(CultureInfo.InvariantCulture)).Append(' ');
            sb.Append("--audio-client-name=").Append(QuoteArgument(AppInfo.CodeName)).Append(' ');
            sb.Append("--title=").Append(QuoteArgument(AppInfo.Name)).Append(' ');
            sb.Append("--user-agent=").Append(QuoteArgument(
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 " +
                "(KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36")).Append(' ');
            sb.Append("--input-ipc-server=\\\\.\\pipe\\").Append(pipeName).Append(' ');
            sb.Append("--log-file=").Append(QuoteArgument(AppSettings.MpvLogPath)).Append(' ');
            return sb.ToString();
        }

        private static string QuoteArgument(string value)
        {
            if (value == null)
            {
                return "\"\"";
            }
            return "\"" + value.Replace("\"", "\\\"") + "\"";
        }

        private string ReadMpvLogTail()
        {
            try
            {
                if (!File.Exists(AppSettings.MpvLogPath))
                {
                    return "";
                }
                string[] lines = File.ReadAllLines(AppSettings.MpvLogPath);
                int start = Math.Max(0, lines.Length - 8);
                StringBuilder sb = new StringBuilder();
                for (int i = start; i < lines.Length; i++)
                {
                    sb.AppendLine(lines[i]);
                }
                return sb.ToString().Trim();
            }
            catch
            {
                return "";
            }
        }

        public bool Play(string url, string stationName)
        {
            if (string.IsNullOrEmpty(url))
            {
                return false;
            }
            if (!EnsureStarted())
            {
                return false;
            }

            _currentUrl = url;
            _stationName = stationName == null ? "" : stationName;
            _mediaTitle = "";
            _icyTitle = "";
            _icyName = "";
            _loading = true;
            _autoReconnect = true;
            _paused = false;
            RaiseTitleChanged();

            SendCommand("set_property", "pause", false);
            SendCommand("loadfile", url, "replace");
            SetState(PlaybackState.Loading);
            Log.Write("Включение станции: " + _stationName + " — " + url);
            return true;
        }

        private void ReloadCurrentUrl()
        {
            if (!_autoReconnect || string.IsNullOrEmpty(_currentUrl) || _disposing)
            {
                return;
            }
            if (!EnsureStarted())
            {
                return;
            }
            _loading = true;
            SendCommand("set_property", "pause", false);
            SendCommand("loadfile", _currentUrl, "replace");
            SetState(PlaybackState.Loading);
            Log.Write("Переподключение к потоку: " + _currentUrl);
        }

        public void TogglePause()
        {
            if (!IsActive)
            {
                return;
            }
            bool newPaused = !_paused;
            SendCommand("set_property", "pause", newPaused);
            _paused = newPaused;
            if (newPaused)
            {
                SetState(PlaybackState.Paused);
            }
            else
            {
                SetState(_loading ? PlaybackState.Loading : PlaybackState.Playing);
            }
        }

        public void Stop()
        {
            _autoReconnect = false;
            _loading = false;
            _paused = false;
            if (_reconnectTimer != null)
            {
                _reconnectTimer.Dispose();
                _reconnectTimer = null;
            }
            SendCommand("stop");
            _mediaTitle = "";
            _icyTitle = "";
            _icyName = "";
            RaiseTitleChanged();
            SetState(PlaybackState.Stopped);
            Log.Write("Воспроизведение остановлено");
        }

        public void SetVolume(int volume)
        {
            int v = ClampVolume(volume);
            _volume = v;
            SendCommand("set_property", "volume", v);
            if (_muted && v > 0)
            {
                _muted = false;
                SendCommand("set_property", "mute", false);
            }
            RaiseVolumeChanged();
        }

        public void ToggleMute()
        {
            _muted = !_muted;
            SendCommand("set_property", "mute", _muted);
            RaiseVolumeChanged();
        }

        private static int ClampVolume(int volume)
        {
            if (volume < 0)
            {
                return 0;
            }
            if (volume > 100)
            {
                return 100;
            }
            return volume;
        }

        private void Observe(string name)
        {
            _observeId++;
            SendCommand("observe_property", _observeId, name);
        }

        private bool SendCommand(params object[] command)
        {
            if (_disposing)
            {
                return false;
            }
            string json;
            try
            {
                Dictionary<string, object> message = new Dictionary<string, object>();
                message["command"] = command;
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                serializer.MaxJsonLength = 4 * 1024 * 1024;
                json = serializer.Serialize(message);
            }
            catch (Exception ex)
            {
                Log.Write("Ошибка подготовки команды mpv: " + ex.Message);
                return false;
            }

            lock (_writeLock)
            {
                if (_writer == null)
                {
                    return false;
                }
                try
                {
                    _writer.WriteLine(json);
                    _writer.Flush();
                    return true;
                }
                catch (Exception ex)
                {
                    Log.Write("Ошибка отправки команды mpv: " + ex.Message);
                    return false;
                }
            }
        }

        private void ReadLoop()
        {
            while (_running && !_disposing)
            {
                string line;
                try
                {
                    line = _reader.ReadLine();
                }
                catch (Exception ex)
                {
                    if (!_disposing)
                    {
                        Log.Write("Канал mpv закрыт: " + ex.Message);
                    }
                    break;
                }

                if (line == null)
                {
                    break;
                }

                try
                {
                    HandleMessage(line);
                }
                catch (Exception ex)
                {
                    Log.Write("Ошибка разбора ответа mpv: " + ex.Message + " / " + line);
                }
            }

            if (!_disposing)
            {
                _running = false;
                SetState(PlaybackState.Stopped);
            }
        }

        private void HandleMessage(string line)
        {
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = 4 * 1024 * 1024;
            serializer.RecursionLimit = 100;
            Dictionary<string, object> message = serializer.DeserializeObject(line) as Dictionary<string, object>;
            if (message == null)
            {
                return;
            }

            object eventValue;
            if (!message.TryGetValue("event", out eventValue))
            {
                return;
            }
            string eventName = Convert.ToString(eventValue, CultureInfo.InvariantCulture);

            if (eventName == "property-change")
            {
                string name = Str(message, "name");
                object data;
                message.TryGetValue("data", out data);
                HandleProperty(name, data);
            }
            else if (eventName == "start-file")
            {
                _loading = true;
                SetState(PlaybackState.Loading);
            }
            else if (eventName == "file-loaded")
            {
                _loading = false;
                _idle = false;
                if (_reconnectTimer != null)
                {
                    _reconnectTimer.Dispose();
                    _reconnectTimer = null;
                }
                SetState(_paused ? PlaybackState.Paused : PlaybackState.Playing);
            }
            else if (eventName == "idle")
            {
                if (!_autoReconnect)
                {
                    _idle = true;
                    _loading = false;
                    SetState(PlaybackState.Stopped);
                }
            }
            else if (eventName == "end-file")
            {
                HandleEndFile(message);
            }
        }

        private void HandleProperty(string name, object data)
        {
            if (name == "media-title")
            {
                _mediaTitle = data == null ? "" : Convert.ToString(data, CultureInfo.InvariantCulture);
                RaiseTitleChanged();
            }
            else if (name == "metadata")
            {
                Dictionary<string, object> metadata = data as Dictionary<string, object>;
                if (metadata != null)
                {
                    string icyTitle = DictStr(metadata, "icy-title");
                    if (icyTitle.Length == 0)
                    {
                        icyTitle = DictStr(metadata, "StreamTitle");
                    }
                    string icyName = DictStr(metadata, "icy-name");
                    bool changed = icyTitle != _icyTitle || icyName != _icyName;
                    _icyTitle = icyTitle;
                    _icyName = icyName;
                    if (changed)
                    {
                        RaiseTitleChanged();
                    }
                }
            }
            else if (name == "pause")
            {
                _paused = ToBool(data);
                if (!_idle)
                {
                    if (_paused)
                    {
                        SetState(PlaybackState.Paused);
                    }
                    else
                    {
                        SetState(_loading ? PlaybackState.Loading : PlaybackState.Playing);
                    }
                }
            }
            else if (name == "idle-active")
            {
                _idle = ToBool(data);
                if (_idle)
                {
                    _loading = false;
                    if (!_autoReconnect)
                    {
                        SetState(PlaybackState.Stopped);
                    }
                }
            }
            else if (name == "volume")
            {
                int v = ClampVolume((int)Math.Round(ToDouble(data)));
                if (v != _volume)
                {
                    _volume = v;
                    RaiseVolumeChanged();
                }
            }
            else if (name == "mute")
            {
                bool m = ToBool(data);
                if (m != _muted)
                {
                    _muted = m;
                    RaiseVolumeChanged();
                }
            }
        }

        private void HandleEndFile(Dictionary<string, object> message)
        {
            string reason = Str(message, "reason");
            string error = Str(message, "error");
            Log.Write("mpv end-file, причина: " + reason +
                      (error.Length > 0 ? ", ошибка: " + error : ""));

            if (reason == "stop" || reason == "quit")
            {
                return;
            }

            if (_autoReconnect && !string.IsNullOrEmpty(_currentUrl) && !_disposing)
            {
                _loading = true;
                SetState(PlaybackState.Loading);
                if (_reconnectTimer != null)
                {
                    _reconnectTimer.Dispose();
                }
                _reconnectTimer = new Timer(delegate
                {
                    if (!_disposing && _autoReconnect)
                    {
                        ReloadCurrentUrl();
                    }
                }, null, 3000, Timeout.Infinite);
            }
            else
            {
                _loading = false;
                SetState(PlaybackState.Stopped);
                if (reason == "error")
                {
                    RaiseError("Поток недоступен." +
                               (error.Length > 0 ? "\n" + error : "") +
                               "\nПопробуйте выбрать другую станцию.");
                }
            }
        }

        private void OnProcessExited(object sender, EventArgs e)
        {
            if (_disposing)
            {
                return;
            }
            _running = false;
            bool shouldRestart = _autoReconnect && !string.IsNullOrEmpty(_currentUrl);
            if (shouldRestart)
            {
                Log.Write("mpv завершился неожиданно, пробую перезапуск...");
                SetState(PlaybackState.Loading);
                try
                {
                    if (_reconnectTimer != null) { _reconnectTimer.Dispose(); }
                }
                catch { }
                _reconnectTimer = new Timer(delegate
                {
                    if (_disposing || !_autoReconnect || string.IsNullOrEmpty(_currentUrl)) return;
                    if (EnsureStarted())
                    {
                        SendCommand("set_property", "volume", _volume);
                        SendCommand("set_property", "mute", _muted);
                        ReloadCurrentUrl();
                    }
                }, null, 1500, Timeout.Infinite);
                return;
            }
            SetState(PlaybackState.Stopped);
            RaiseError("Плеер mpv неожиданно завершился. При следующем включении он будет запущен снова.");
        }

        private void SetState(PlaybackState newState)
        {
            if (State == newState)
            {
                return;
            }
            State = newState;
            Action handler = StateChanged;
            if (handler != null)
            {
                try
                {
                    handler();
                }
                catch (Exception ex)
                {
                    Log.Write("Ошибка обработчика состояния: " + ex);
                }
            }
        }

        private void RaiseTitleChanged()
        {
            Action handler = TitleChanged;
            if (handler != null)
            {
                try
                {
                    handler();
                }
                catch (Exception ex)
                {
                    Log.Write("Ошибка обработчика названия: " + ex);
                }
            }
        }

        private void RaiseVolumeChanged()
        {
            Action handler = VolumeChanged;
            if (handler != null)
            {
                try
                {
                    handler();
                }
                catch (Exception ex)
                {
                    Log.Write("Ошибка обработчика громкости: " + ex);
                }
            }
        }

        private void RaiseError(string message)
        {
            Log.Write("Ошибка mpv: " + message);
            Action<string> handler = PlayerError;
            if (handler != null)
            {
                try
                {
                    handler(message);
                }
                catch (Exception ex)
                {
                    Log.Write("Ошибка обработчика ошибок: " + ex);
                }
            }
        }

        private static string Str(Dictionary<string, object> dict, string key)
        {
            object value;
            if (!dict.TryGetValue(key, out value) || value == null)
            {
                return "";
            }
            return Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        private static string DictStr(Dictionary<string, object> dict, string key)
        {
            return Str(dict, key).Trim();
        }

        private static bool ToBool(object value)
        {
            if (value == null)
            {
                return false;
            }
            try
            {
                return Convert.ToBoolean(value, CultureInfo.InvariantCulture);
            }
            catch
            {
                return false;
            }
        }

        private static double ToDouble(object value)
        {
            if (value == null)
            {
                return 0;
            }
            try
            {
                return Convert.ToDouble(value, CultureInfo.InvariantCulture);
            }
            catch
            {
                return 0;
            }
        }

        private void CleanupProcess()
        {
            _running = false;
            if (_reconnectTimer != null)
            {
                try
                {
                    _reconnectTimer.Dispose();
                }
                catch
                {
                }
                _reconnectTimer = null;
            }

            try
            {
                if (_writer != null)
                {
                    _writer.Dispose();
                }
            }
            catch
            {
            }
            _writer = null;

            try
            {
                if (_reader != null)
                {
                    _reader.Dispose();
                }
            }
            catch
            {
            }
            _reader = null;

            try
            {
                if (_pipe != null)
                {
                    _pipe.Dispose();
                }
            }
            catch
            {
            }
            _pipe = null;

            try
            {
                if (_readerThread != null && _readerThread.IsAlive)
                {
                    _readerThread.Join(400);
                }
            }
            catch
            {
            }
            _readerThread = null;

            try
            {
                if (_process != null)
                {
                    _process.Exited -= OnProcessExited;
                    if (!_process.HasExited)
                    {
                        try
                        {
                            _process.Kill();
                            _process.WaitForExit(1500);
                        }
                        catch
                        {
                        }
                    }
                    _process.Dispose();
                }
            }
            catch
            {
            }
            _process = null;
        }

        public void Dispose()
        {
            if (_disposing)
            {
                return;
            }
            _disposing = true;
            _autoReconnect = false;

            if (_reconnectTimer != null)
            {
                try
                {
                    _reconnectTimer.Dispose();
                }
                catch
                {
                }
                _reconnectTimer = null;
            }

            try
            {
                if (_writer != null)
                {
                    Dictionary<string, object> message = new Dictionary<string, object>();
                    message["command"] = new object[] { "quit" };
                    JavaScriptSerializer serializer = new JavaScriptSerializer();
                    _writer.WriteLine(serializer.Serialize(message));
                    _writer.Flush();
                }
            }
            catch
            {
            }

            Thread.Sleep(150);
            CleanupProcess();
            Log.Write("mpv остановлен");
        }
    }
}
