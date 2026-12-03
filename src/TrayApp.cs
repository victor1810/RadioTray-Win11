using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace RadioTrayWin11
{
    public class TrayApp : ApplicationContext
    {
        private readonly NotifyIcon _tray;
        private readonly ContextMenuStrip _menu;
        private readonly ToolStripProfessionalRenderer _menuRenderer;
        private readonly MpvPlayer _player;
        private readonly PopupForm _popup;
        private readonly HotkeyWindow _hotkeys;
        private readonly Control _marshal;
        private readonly EventWaitHandle _showEvent;
        private readonly Thread _showThread;
        private readonly System.Windows.Forms.Timer _saveTimer;
        private AppSettings _settings;
        private SettingsForm _settingsForm;
        private AboutForm _aboutForm;
        private Icon _trayIcon;
        private string _currentStationName = "";
        private string _lastNotifiedTitle = "";
        private int _lastPopupHideTicks = Environment.TickCount - 10000;
        private bool _exiting;
        private bool _downloading;
        private bool _recording;
        private bool _checkingUpdate;
        private Process _recordProcess;
        private string _recordPath;

        public TrayApp()
        {
            _settings = AppSettings.Load();
            if (_settings.Stations == null || _settings.Stations.Count == 0)
            {
                _settings.Stations = AppSettings.CreateDefaultStations();
            }
            Ui.Apply(_settings.ThemeMode);

            _marshal = new Control();
            IntPtr unused = _marshal.Handle;

            _saveTimer = new System.Windows.Forms.Timer();
            _saveTimer.Interval = 1500;
            _saveTimer.Tick += delegate
            {
                _saveTimer.Stop();
                _settings.Save();
            };

            _player = new MpvPlayer();
            _player.StateChanged += delegate { Post(OnPlayerStateChanged); };
            _player.TitleChanged += delegate { Post(OnPlayerTitleChanged); };
            _player.VolumeChanged += delegate { Post(OnPlayerVolumeChanged); };
            _player.PlayerError += delegate(string message) { Post(delegate { OnPlayerError(message); }); };

            _hotkeys = new HotkeyWindow();
            _hotkeys.HotkeyPressed += delegate(string action) { Post(delegate { HandleHotkey(action); }); };

            _tray = new NotifyIcon();
            _menu = new ContextMenuStrip();
            _menuRenderer = new ThemedMenuRenderer();
            _menu.Renderer = _menuRenderer;
            _menu.HandleCreated += delegate { Ui.ApplyDarkWindow(_menu.Handle); };

            _menu.Opening += delegate { RebuildMenu(); };
            // Do not assign ContextMenuStrip: on Win11 it can swallow left clicks
            // and make right-click menu require an extra click to dismiss/show.
            _tray.MouseUp += TrayMouseUp;
            _tray.BalloonTipClicked += delegate { ShowPopup(); };

            _popup = new PopupForm(this);
            _popup.VisibleChanged += delegate
            {
                if (!_popup.Visible)
                {
                    _lastPopupHideTicks = Environment.TickCount;
                }
            };
            Ui.ThemeChanged += delegate { Post(delegate { ApplyThemeToWindows(); }); };

            UpdateTrayIcon();
            UpdateTrayText();
            _tray.Visible = true;

            _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset,
                AppInfo.CodeName + "_Show_Event");
            _showThread = new Thread(ShowEventLoop);
            _showThread.IsBackground = true;
            _showThread.Name = AppInfo.CodeName + "-show-event";
            _showThread.Start();

            int volume = _settings.KeepVolume ? _settings.LastVolume : _settings.InitialVolume;
            if (_player.Start(volume))
            {
                Log.Write(AppInfo.Name + " запущен. Громкость: " + volume);
            }

            ApplyAutostart(_settings.StartWithWindows);
            ApplyHotkeys();
            ScheduleUpdateCheck();

            if (_settings.FirstRun)
            {
                _settings.FirstRun = false;
                _settings.Save();
                ShowBalloon(AppInfo.Name,
                    "Приложение работает в системном трее. Нажмите на значок, чтобы открыть панель радио.",
                    ToolTipIcon.Info, 6000);
            }

            if (_settings.AutoPlayLastStation && !string.IsNullOrEmpty(_settings.LastUrl))
            {
                System.Windows.Forms.Timer startTimer = new System.Windows.Forms.Timer();
                startTimer.Interval = 900;
                startTimer.Tick += delegate
                {
                    startTimer.Stop();
                    startTimer.Dispose();
                    Station station = _settings.FindByUrl(_settings.LastUrl);
                    if (station != null)
                    {
                        PlayStation(station);
                    }
                };
                startTimer.Start();
            }
        }

        public AppSettings Settings
        {
            get { return _settings; }
        }

        public MpvPlayer Player
        {
            get { return _player; }
        }

        public List<Station> GetIncludedStations()
        {
            return _settings.GetIncluded();
        }

        public string CurrentStationName
        {
            get
            {
                if (!string.IsNullOrEmpty(_currentStationName))
                {
                    return _currentStationName;
                }
                Station station = _settings.FindByUrl(_player.CurrentUrl);
                if (station != null)
                {
                    return station.Name;
                }
                return _settings.LastStation;
            }
        }

        public string CurrentSongTitle
        {
            get { return _player.CurrentTitle; }
        }

        public string StatusText
        {
            get
            {
                switch (_player.State)
                {
                    case PlaybackState.Playing:
                        return "● В эфире";
                    case PlaybackState.Paused:
                        return "● Пауза";
                    case PlaybackState.Loading:
                        return "● Подключение…";
                    case PlaybackState.Error:
                        return "● Ошибка";
                    default:
                        return "Остановлено";
                }
            }
        }

        private void ShowEventLoop()
        {
            while (!_exiting)
            {
                try
                {
                    if (_showEvent.WaitOne(1000))
                    {
                        if (_exiting)
                        {
                            break;
                        }
                        Post(ShowPopup);
                    }
                }
                catch
                {
                    break;
                }
            }
        }

        private int _lastTrayLeftClickTicks;

        private void TrayMouseUp(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                Log.Write("Tray MouseUp Left");
                QueueTrayLeftClick();
            }
            else if (e.Button == MouseButtons.Right)
            {
                Log.Write("Tray MouseUp Right");
                ShowContextMenu();
            }
            else if (e.Button == MouseButtons.Middle)
            {
                TogglePlayPause();
            }
        }

        private void ShowContextMenu()
        {
            try
            {
                RebuildMenu();
                ClaimForeground();
                // Show() requires foreground window to dismiss on click-away.
                if (_marshal != null && _marshal.IsHandleCreated)
                {
                    SetForegroundWindow(_marshal.Handle);
                }
                _menu.Show(Cursor.Position);
                if (_marshal != null && _marshal.IsHandleCreated)
                {
                    PostMessage(_marshal.Handle, WM_NULL, IntPtr.Zero, IntPtr.Zero);
                }
            }
            catch (Exception ex)
            {
                Log.Write("Ошибка показа контекстного меню: " + ex);
            }
        }

        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);
        private const uint WM_NULL = 0x0000;

        private void QueueTrayLeftClick()
        {
            int now = Environment.TickCount;
            int diff = unchecked(now - _lastTrayLeftClickTicks);
            Log.Write("QueueTrayLeftClick now=" + now + " last=" + _lastTrayLeftClickTicks + " diff=" + diff);
            if (diff >= 0 && diff < 350)
            {
                Log.Write("QueueTrayLeftClick dedup");
                return;
            }
            _lastTrayLeftClickTicks = now;
            ClaimForeground();
            // Вызываем напрямую - Post теряет контекст foreground-права от трея.
            try
            {
                HandleTrayLeftClick();
            }
            catch (Exception ex)
            {
                Log.Write("Ошибка обработки клика по трею: " + ex);
            }
        }

        private void ClaimForeground()
        {
            try
            {
                AllowSetForegroundWindow(ASFW_ANY);
                keybd_event(VK_MENU, 0, 0, UIntPtr.Zero);
                keybd_event(VK_MENU, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
                if (_marshal != null && _marshal.IsHandleCreated)
                {
                    SetForegroundWindow(_marshal.Handle);
                }
            }
            catch { }
        }

        // Wrap-safe: TickCount is a signed 32-bit value that wraps every ~49.7 days.
        private static int ElapsedMs(int since)
        {
            return unchecked(Environment.TickCount - since);
        }

        private void HandleTrayLeftClick()
        {
            Log.Write("Tray left click, popup.Visible=" + _popup.Visible);
            int sinceHide = ElapsedMs(_lastPopupHideTicks);
            if (_popup.Visible)
            {
                if (sinceHide >= 0 && sinceHide < 2000)
                {
                    Log.Write("Popup visible but recently shown/hidden (" + sinceHide + "ms), forcing foreground");
                    ShowPopup();
                    return;
                }
                Log.Write("Hiding popup");
                _popup.Hide();
                return;
            }
            if (sinceHide >= 0 && sinceHide < 220)
            {
                Log.Write("Ignoring click, too soon after hide (" + sinceHide + "ms)");
                return;
            }
            ShowPopup();
        }

        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, IntPtr processId);
        [DllImport("user32.dll")] private static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);
        [DllImport("user32.dll")] private static extern bool AllowSetForegroundWindow(int dwProcessId);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        [DllImport("user32.dll")] private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
        private const int SW_SHOW = 5;
        private const int SW_RESTORE = 9;
        private const int ASFW_ANY = -1;
        private const byte VK_MENU = 0x12;
        private const uint KEYEVENTF_KEYUP = 0x0002;
        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_SHOWWINDOW = 0x0040;

        public void ShowPopup()
        {
            if (_exiting)
            {
                return;
            }
            Log.Write("ShowPopup, visible=" + _popup.Visible);
            if (_popup.Visible)
            {
                ForceForeground(_popup.Handle);
                _popup.BringToFront();
                try { _popup.Activate(); } catch { }
                return;
            }

            _popup.RefreshAll();
            PositionPopup();
            _popup.Show();
            ForceForeground(_popup.Handle);
            try
            {
                _popup.Activate();
                _popup.BringToFront();
            }
            catch
            {
            }
            Log.Write("ShowPopup done, visible=" + _popup.Visible);
        }

        private static void ForceForeground(IntPtr handle)
        {
            if (handle == IntPtr.Zero)
            {
                return;
            }
            try
            {
                keybd_event(VK_MENU, 0, 0, UIntPtr.Zero);
                keybd_event(VK_MENU, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);

                IntPtr fg = GetForegroundWindow();
                uint fgThread = GetWindowThreadProcessId(fg, IntPtr.Zero);
                uint curThread = GetCurrentThreadId();
                AllowSetForegroundWindow(ASFW_ANY);
                if (fgThread != 0 && fgThread != curThread)
                {
                    AttachThreadInput(fgThread, curThread, true);
                    SetWindowPos(handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_SHOWWINDOW);
                    ShowWindow(handle, SW_SHOW);
                    SetForegroundWindow(handle);
                    AttachThreadInput(fgThread, curThread, false);
                }
                else
                {
                    SetWindowPos(handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_SHOWWINDOW);
                    ShowWindow(handle, SW_SHOW);
                    SetForegroundWindow(handle);
                }
            }
            catch
            {
                try { SetForegroundWindow(handle); } catch { }
            }
        }

        private void PositionPopup()
        {
            Screen screen = Screen.FromPoint(Cursor.Position);
            Rectangle area = screen.WorkingArea;
            int x = area.Right - _popup.Width - 10;
            int y = area.Bottom - _popup.Height - 10;
            if (x < area.Left + 10)
            {
                x = area.Left + 10;
            }
            if (y < area.Top + 10)
            {
                y = area.Top + 10;
            }
            _popup.Location = new Point(x, y);
        }

        public void TogglePlayPause()
        {
            if (_player.State == PlaybackState.Stopped || _player.State == PlaybackState.Error)
            {
                ResumeLastOrFirst();
                return;
            }
            _player.TogglePause();
        }

        private void ResumeLastOrFirst()
        {
            Station station = _settings.FindByUrl(_settings.LastUrl);
            if (station == null)
            {
                List<Station> included = _settings.GetIncluded();
                if (included.Count > 0)
                {
                    station = included[0];
                }
            }
            if (station != null)
            {
                PlayStation(station);
            }
        }

        public void PlayStation(Station station)
        {
            if (station == null || string.IsNullOrEmpty(station.Url))
            {
                return;
            }
            _currentStationName = station.Name;
            _lastNotifiedTitle = "";
            if (_player.Play(station.Url, station.Name))
            {
                _settings.LastUrl = station.Url;
                _settings.LastStation = station.Name;
                SaveSettingsDebounced();
                UpdateTrayIcon();
                UpdateTrayText();
                _popup.RefreshAll();
            }
        }

        public void StopPlayback()
        {
            _player.Stop();
            _lastNotifiedTitle = "";
            _settings.LastVolume = _player.Volume;
            SaveSettingsDebounced();
            UpdateTrayIcon();
            UpdateTrayText();
            _popup.RefreshPlayback();
        }

        public void SetVolume(int volume)
        {
            _player.SetVolume(volume);
            if (_settings.KeepVolume)
            {
                _settings.LastVolume = _player.Volume;
                SaveSettingsDebounced();
            }
            _popup.RefreshPlayback();
        }

        public void AdjustVolume(int delta)
        {
            SetVolume(_player.Volume + delta);
        }

        public void ToggleMute()
        {
            _player.ToggleMute();
            _popup.RefreshPlayback();
        }

        public bool IsRecording
        {
            get { return _recording; }
        }

        public string RecordPath
        {
            get { return _recordPath; }
        }

        public void ToggleRecording()
        {
            if (_recording)
            {
                StopRecording();
            }
            else
            {
                StartRecording();
            }
        }

        private void StartRecording()
        {
            if (_recording)
            {
                return;
            }
            string url = _player.CurrentUrl;
            if (string.IsNullOrEmpty(url) || !_player.IsActive)
            {
                ShowBalloon(AppInfo.Name, "Сначала включите станцию.", ToolTipIcon.Info, 3000);
                return;
            }

            string ffmpeg = YtDlp.FindFfmpegExe();
            if (string.IsNullOrEmpty(ffmpeg))
            {
                MessageBox.Show(
                    "Для записи эфира нужен ffmpeg.\n\nСкачайте его в Настройки → Загрузка → «Скачать ffmpeg».",
                    AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string dir = string.IsNullOrEmpty(_settings.DownloadDir) ? "." : _settings.DownloadDir;
            try
            {
                Directory.CreateDirectory(dir);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Не удалось создать папку записи: " + ex.Message, AppInfo.Name,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string station = SanitizeFilePart(CurrentStationName);
            if (string.IsNullOrEmpty(station))
            {
                station = "Radio";
            }
            string name = station + " " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss") + ".mp3";
            string path = Path.Combine(dir, name);
            string args = "-hide_banner -loglevel warning -y -i " + QuoteProcessArg(url) +
                          " -vn -c:a libmp3lame -b:a 192k " + QuoteProcessArg(path);

            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = ffmpeg;
                psi.Arguments = args;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardError = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardInput = true;

                Process proc = new Process();
                proc.StartInfo = psi;
                proc.EnableRaisingEvents = true;
                proc.Exited += delegate { Post(delegate { OnRecordProcessExited(proc); }); };
                proc.Start();
                try { proc.BeginErrorReadLine(); } catch { }
                try { proc.BeginOutputReadLine(); } catch { }

                _recordProcess = proc;
                _recordPath = path;
                _recording = true;
                Log.Write("Запись эфира начата: " + path);
                ShowBalloon(AppInfo.Name, "Запись начата:\n" + path, ToolTipIcon.Info, 4000);
                UpdateTrayIcon();
                UpdateTrayText();
                _popup.RefreshPlayback();
            }
            catch (Exception ex)
            {
                Log.Write("Ошибка запуска записи: " + ex);
                MessageBox.Show("Не удалось запустить запись: " + ex.Message, AppInfo.Name,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void StopRecording()
        {
            StopRecordingInternal(!_exiting);
        }

        private void StopRecordingInternal(bool notify)
        {
            Process proc = _recordProcess;
            _recordProcess = null;
            _recording = false;
            string path = _recordPath;
            _recordPath = null;
            if (!_exiting)
            {
                try { UpdateTrayIcon(); } catch { }
                try { UpdateTrayText(); } catch { }
                try { _popup.RefreshPlayback(); } catch { }
            }
            if (proc == null)
            {
                return;
            }
            try
            {
                if (!proc.HasExited)
                {
                    try
                    {
                        proc.StandardInput.WriteLine("q");
                        proc.StandardInput.Flush();
                        proc.StandardInput.Close();
                    }
                    catch { }
                    if (!proc.WaitForExit(4000))
                    {
                        try { proc.Kill(); } catch { }
                        try { proc.WaitForExit(2000); } catch { }
                    }
                }
            }
            catch { }
            finally
            {
                try { proc.Dispose(); } catch { }
            }
            Log.Write("Запись эфира остановлена: " + path);
            if (notify && !_exiting)
            {
                ShowBalloon(AppInfo.Name, "Запись сохранена:\n" + path, ToolTipIcon.Info, 5000);
            }
        }

        private void OnRecordProcessExited(Process proc)
        {
            if (!ReferenceEquals(proc, _recordProcess))
            {
                return;
            }
            _recordProcess = null;
            bool wasRecording = _recording;
            _recording = false;
            string path = _recordPath;
            _recordPath = null;
            UpdateTrayIcon();
            UpdateTrayText();
            _popup.RefreshPlayback();
            if (wasRecording)
            {
                Log.Write("ffmpeg записи завершился: " + path);
                ShowBalloon(AppInfo.Name, "Запись завершена:\n" + path, ToolTipIcon.Info, 4000);
            }
        }

        private static string QuoteProcessArg(string value)
        {
            if (value == null) return "\"\"";
            return "\"" + value.Replace("\"", "\\\"") + "\"";
        }

        private static string SanitizeFilePart(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            char[] invalid = Path.GetInvalidFileNameChars();
            StringBuilder sb = new StringBuilder(name.Length);
            foreach (char c in name)
            {
                bool bad = false;
                foreach (char i in invalid)
                {
                    if (c == i) { bad = true; break; }
                }
                sb.Append(bad ? '_' : c);
            }
            string result = sb.ToString().Trim().TrimEnd('.');
            if (result.Length > 80) result = result.Substring(0, 80).Trim();
            return result;
        }

        public void CopyCurrentTitle()
        {
            string title = _player.CurrentTitle;
            if (string.IsNullOrEmpty(title))
            {
                ShowBalloon(AppInfo.Name, "Сейчас нет названия песни.", ToolTipIcon.Info, 3000);
                return;
            }
            try
            {
                Clipboard.SetText(title);
                ShowBalloon(AppInfo.Name, "Название скопировано:\n" + title, ToolTipIcon.Info, 3000);
            }
            catch (Exception ex)
            {
                ShowBalloon(AppInfo.Name, "Не удалось скопировать: " + ex.Message,
                    ToolTipIcon.Warning, 4000);
            }
        }

        public void DownloadCurrentTitle()
        {
            if (_downloading)
            {
                ShowBalloon(AppInfo.Name, "Загрузка уже выполняется.", ToolTipIcon.Info, 3000);
                return;
            }
            string title = _player.CurrentTitle;
            if (string.IsNullOrEmpty(title))
            {
                ShowBalloon(AppInfo.Name, "Сейчас нет названия песни для поиска.", ToolTipIcon.Info, 3000);
                return;
            }

            _downloading = true;
            string ytDlp = _settings.YtDlpPath;
            string directory = _settings.DownloadDir;
            ShowBalloon(AppInfo.Name, "Скачивание: " + title, ToolTipIcon.Info, 3000);

            Task.Factory.StartNew(delegate
            {
                return YtDlp.Download(ytDlp, title, directory, _settings.ProxyUrl, _settings.SearchSource, YtDlp.FindFfmpegLocation());
            }).ContinueWith(delegate(Task<string> completed)
            {
                Post(delegate
                {
                    _downloading = false;
                    if (completed.IsFaulted)
                    {
                        Exception error = completed.Exception == null
                            ? new Exception("Неизвестная ошибка")
                            : completed.Exception.GetBaseException();
                        Log.Write("Ошибка загрузки с YouTube: " + error);
                        MessageBox.Show(
                            "Не удалось скачать песню.\n\n" + error.Message +
                            "\n\nПроверьте, что yt-dlp установлен. Его можно скачать в " +
                            "Настройки → Загрузка → «Скачать yt-dlp».",
                            AppInfo.Name,
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Warning);
                    }
                    else
                    {
                        string saved = completed.Result;
                        string text;
                        if (!string.IsNullOrEmpty(saved))
                        {
                            text = "Сохранено:\n" + saved;
                            if (!saved.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase))
                            {
                                text += "\n(ffmpeg не найден — файл без конвертации в mp3)";
                            }
                        }
                        else
                        {
                            text = "Песня сохранена в папку:\n" + directory;
                        }
                        ShowBalloon(AppInfo.Name, text, ToolTipIcon.Info, 7000);
                    }
                });
            });
        }

        public void RemoveStation(Station station)
        {
            if (station == null)
            {
                return;
            }
            for (int i = _settings.Stations.Count - 1; i >= 0; i--)
            {
                Station st = _settings.Stations[i];
                if (st != null && string.Equals(st.Url, station.Url, StringComparison.OrdinalIgnoreCase))
                {
                    _settings.Stations.RemoveAt(i);
                }
            }
            _settings.Save();
            _popup.RefreshStations();
            UpdateTrayText();
        }

        public void ShowSettings(bool searchTab)
        {
            if (_popup.Visible)
            {
                _popup.Hide();
            }

            if (_settingsForm != null && !_settingsForm.IsDisposed)
            {
                if (searchTab)
                {
                    _settingsForm.SelectTab(1);
                }
                if (!_settingsForm.Visible)
                {
                    _settingsForm.Show();
                }
                if (_settingsForm.WindowState == FormWindowState.Minimized)
                {
                    _settingsForm.WindowState = FormWindowState.Normal;
                }
                _settingsForm.Activate();
                return;
            }

            _settingsForm = new SettingsForm(_settings, searchTab);
            _settingsForm.Saved += ApplySettings;
            _settingsForm.FormClosed += delegate { _settingsForm = null; };
            _settingsForm.Show();
            _settingsForm.Activate();
        }

        private void ApplySettings(AppSettings updated)
        {
            if (updated == null)
            {
                return;
            }
            _settings = updated;
            _settings.Normalize();
            _settings.Save();
            Ui.Apply(_settings.ThemeMode);
            ApplyAutostart(_settings.StartWithWindows);
            ApplyHotkeys();
            if (_settings.CheckForUpdates)
            {
                ScheduleUpdateCheck();
            }

            Station current = _settings.FindByUrl(_player.CurrentUrl);
            if (current != null)
            {
                _currentStationName = current.Name;
            }

            ApplyThemeToWindows();
            _popup.RefreshAll();
            UpdateTrayText();
            UpdateTrayIcon();
            Log.Write("Настройки сохранены");
        }

        private void ApplyThemeToWindows()
        {
            try
            {
                if (_menu != null && !_menu.IsDisposed)
                {
                    AttachMenuTheme(_menu);
                }
            }
            catch { }
            try
            {
                if (_popup != null && !_popup.IsDisposed)
                {
                    _popup.ApplyTheme();
                }
            }
            catch { }
            try
            {
                if (_settingsForm != null && !_settingsForm.IsDisposed)
                {
                    Ui.ApplyTheme(_settingsForm);
                    _settingsForm.Invalidate(true);
                }
            }
            catch { }
            try
            {
                if (_aboutForm != null && !_aboutForm.IsDisposed)
                {
                    Ui.ApplyTheme(_aboutForm);
                    _aboutForm.Invalidate(true);
                }
            }
            catch { }
        }

        private void ApplyAutostart(bool enabled)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Run", true))
                {
                    if (key == null)
                    {
                        return;
                    }
                    if (enabled)
                    {
                        string command = "\"" + Application.ExecutablePath + "\" --tray";
                        key.SetValue(AppInfo.RunKeyName, command, RegistryValueKind.String);
                    }
                    else
                    {
                        if (key.GetValue(AppInfo.RunKeyName) != null)
                        {
                            key.DeleteValue(AppInfo.RunKeyName, false);
                        }
                    }

                    // Удаляем ссылку на старый exe, если она осталась после переименования.
                    try
                    {
                        key.DeleteValue(AppInfo.LegacyRunKeyName, false);
                    }
                    catch
                    {
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Write("Не удалось изменить автозапуск: " + ex);
                if (enabled)
                {
                    ShowBalloon(AppInfo.Name, "Не удалось включить автозапуск: " + ex.Message,
                        ToolTipIcon.Warning, 5000);
                }
            }
        }

        private void RebuildMenu()
        {
            while (_menu.Items.Count > 0)
            {
                ToolStripItem item = _menu.Items[0];
                _menu.Items.RemoveAt(0);
                item.Dispose();
            }

            ToolStripMenuItem open = new ToolStripMenuItem("Открыть панель");
            open.Click += delegate { ShowPopup(); };
            _menu.Items.Add(open);

            ToolStripMenuItem checkUpdate = new ToolStripMenuItem("Проверить обновления…");
            checkUpdate.Click += delegate { CheckForUpdates(true); };
            _menu.Items.Add(checkUpdate);
            _menu.Items.Add(new ToolStripSeparator());

            string stationName = CurrentStationName;
            string song = _player.CurrentTitle;
            ToolStripMenuItem now = new ToolStripMenuItem(
                string.IsNullOrEmpty(stationName) ? AppInfo.Name : "Сейчас: " + stationName);
            now.Enabled = false;
            _menu.Items.Add(now);
            if (!string.IsNullOrEmpty(song))
            {
                ToolStripMenuItem songItem = new ToolStripMenuItem(Ui.Truncate(song, 60));
                songItem.Enabled = false;
                _menu.Items.Add(songItem);
            }

            ToolStripMenuItem playPause = new ToolStripMenuItem(
                (_player.State == PlaybackState.Playing || _player.State == PlaybackState.Loading)
                    ? "Пауза"
                    : "Играть");
            playPause.Click += delegate { TogglePlayPause(); };
            _menu.Items.Add(playPause);

            ToolStripMenuItem stop = new ToolStripMenuItem("Стоп");
            stop.Enabled = _player.IsActive;
            stop.Click += delegate { StopPlayback(); };
            _menu.Items.Add(stop);

            ToolStripMenuItem volume = new ToolStripMenuItem("Громкость");
            ToolStripMenuItem louder = new ToolStripMenuItem(
                "Громче (+" + _settings.VolumeStep + ")");
            louder.Click += delegate { AdjustVolume(_settings.VolumeStep); };
            ToolStripMenuItem quieter = new ToolStripMenuItem(
                "Тише (-" + _settings.VolumeStep + ")");
            quieter.Click += delegate { AdjustVolume(-_settings.VolumeStep); };
            ToolStripMenuItem mute = new ToolStripMenuItem("Без звука");
            mute.Checked = _player.Muted;
            mute.Click += delegate { ToggleMute(); };
            volume.DropDownItems.Add(louder);
            volume.DropDownItems.Add(quieter);
            volume.DropDownItems.Add(mute);
            volume.DropDownItems.Add(new ToolStripSeparator());
            int[] presets = new int[] { 25, 50, 75, 100 };
            foreach (int preset in presets)
            {
                int value = preset;
                ToolStripMenuItem presetItem = new ToolStripMenuItem(value + "%");
                presetItem.Checked = _player.Volume == value;
                presetItem.Click += delegate { SetVolume(value); };
                volume.DropDownItems.Add(presetItem);
            }
            _menu.Items.Add(volume);

            ToolStripMenuItem stations = new ToolStripMenuItem("Мои станции");
            List<Station> included = _settings.GetIncluded();
            if (included.Count == 0)
            {
                ToolStripMenuItem empty = new ToolStripMenuItem("Список пуст");
                empty.Enabled = false;
                stations.DropDownItems.Add(empty);
            }
            else
            {
                foreach (Station st in included)
                {
                    Station captured = st;
                    ToolStripMenuItem item = new ToolStripMenuItem(st.Name);
                    item.Checked = string.Equals(st.Url, _player.CurrentUrl,
                        StringComparison.OrdinalIgnoreCase);
                    item.ToolTipText = st.Url;
                    item.Click += delegate { PlayStation(captured); };
                    stations.DropDownItems.Add(item);
                }
            }
            _menu.Items.Add(stations);

            _menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem download = new ToolStripMenuItem("Скачать текущую песню");
            download.Enabled = !string.IsNullOrEmpty(song);
            download.Click += delegate { DownloadCurrentTitle(); };
            _menu.Items.Add(download);

            ToolStripMenuItem record = new ToolStripMenuItem(_recording ? "Остановить запись эфира" : "Записать эфир…");
            record.Enabled = _recording || _player.IsActive;
            record.Click += delegate { ToggleRecording(); };
            _menu.Items.Add(record);

            ToolStripMenuItem search = new ToolStripMenuItem("Поиск станций…");
            search.Click += delegate { ShowSettings(true); };
            _menu.Items.Add(search);

            ToolStripMenuItem settings = new ToolStripMenuItem("Настройки…");
            settings.Click += delegate { ShowSettings(false); };
            _menu.Items.Add(settings);

            ToolStripMenuItem about = new ToolStripMenuItem("О программе…");
            about.Click += delegate { ShowAbout(); };
            _menu.Items.Add(about);

            _menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem exit = new ToolStripMenuItem("Выход");
            exit.Click += delegate { ExitApp(); };
            _menu.Items.Add(exit);

            AttachMenuTheme(_menu);
        }

        private void AttachMenuTheme(ToolStrip menu)
        {
            menu.Renderer = _menuRenderer;
            menu.BackColor = Ui.Surface;
            menu.ForeColor = Ui.Text;
            menu.Invalidate();
            if (!object.ReferenceEquals(menu.Tag, _menuRenderer))
            {
                menu.Tag = _menuRenderer;
                menu.HandleCreated += delegate(object sender, EventArgs e)
                {
                    Ui.ApplyDarkWindow(((ToolStrip) sender).Handle);
                };
            }
            if (menu.IsHandleCreated)
            {
                Ui.ApplyDarkWindow(menu.Handle);
            }

            foreach (ToolStripItem item in menu.Items)
            {
                ToolStripDropDownItem drop = item as ToolStripDropDownItem;
                if (drop != null && drop.DropDown != null)
                {
                    AttachMenuTheme(drop.DropDown);
                }
            }
        }

        private void ShowAbout()
        {
            if (_aboutForm != null && !_aboutForm.IsDisposed)
            {
                if (!_aboutForm.Visible)
                {
                    _aboutForm.Show();
                }
                _aboutForm.Activate();
                return;
            }
            _aboutForm = new AboutForm();
            _aboutForm.StartPosition = FormStartPosition.CenterScreen;
            _aboutForm.FormClosed += delegate { _aboutForm = null; };
            _aboutForm.Show();
            _aboutForm.Activate();
        }

        private void OnPlayerStateChanged()
        {
            UpdateTrayIcon();
            UpdateTrayText();
            _popup.RefreshPlayback();

            if (_player.State == PlaybackState.Stopped && _settings.KeepVolume)
            {
                _settings.LastVolume = _player.Volume;
                SaveSettingsDebounced();
            }
        }

        private void OnPlayerTitleChanged()
        {
            UpdateTrayText();
            _popup.RefreshPlayback();

            string title = _player.CurrentTitle;
            if (_player.State != PlaybackState.Playing || title.Length == 0)
            {
                return;
            }
            if (_lastNotifiedTitle.Length == 0)
            {
                _lastNotifiedTitle = title;
                return;
            }
            if (!string.Equals(title, _lastNotifiedTitle, StringComparison.Ordinal))
            {
                _lastNotifiedTitle = title;
                if (_settings.NotifyOnTrackChange)
                {
                    ShowBalloon("Сейчас играет", title, ToolTipIcon.Info, 4000);
                }
            }
        }

        private void OnPlayerVolumeChanged()
        {
            if (_settings.KeepVolume)
            {
                _settings.LastVolume = _player.Volume;
                SaveSettingsDebounced();
            }
            _popup.RefreshPlayback();
        }

        private void OnPlayerError(string message)
        {
            Log.Write("Ошибка плеера: " + message);
            ShowBalloon(AppInfo.Name + " — ошибка", Ui.Truncate(message, 240),
                ToolTipIcon.Error, 8000);
        }

        private void UpdateTrayIcon()
        {
            Icon icon = IconFactory.CreateTrayIcon(_player.State, _recording);
            Icon old = _trayIcon;
            _tray.Icon = icon;
            _trayIcon = icon;
            if (old != null)
            {
                IconFactory.Destroy(old);
            }
        }

        private void UpdateTrayText()
        {
            string station = CurrentStationName;
            string song = _player.CurrentTitle;
            string text;
            if (_player.State == PlaybackState.Stopped)
            {
                text = AppInfo.Name + " — остановлено";
            }
            else
            {
                text = AppInfo.Name;
                if (_settings.ShowStationInTooltip && !string.IsNullOrEmpty(station))
                {
                    text += " — " + station;
                }
                if (!string.IsNullOrEmpty(song))
                {
                    text += "\n" + song;
                }
                if (_recording)
                {
                    text += "\n● Идёт запись эфира";
                }
            }
            try
            {
                _tray.Text = Ui.Truncate(text, 63);
            }
            catch
            {
            }
        }

        private void ShowBalloon(string title, string text, ToolTipIcon icon, int timeout)
        {
            try
            {
                _tray.BalloonTipTitle = title;
                _tray.BalloonTipText = text;
                _tray.BalloonTipIcon = icon;
                _tray.ShowBalloonTip(timeout);
            }
            catch
            {
            }
        }

        private void SaveSettingsDebounced()
        {
            if (_saveTimer == null)
            {
                _settings.Save();
                return;
            }
            _saveTimer.Stop();
            _saveTimer.Start();
        }

        private void HandleHotkey(string action)
        {
            switch (action)
            {
                case "playpause":
                    TogglePlayPause();
                    break;
                case "stop":
                    StopPlayback();
                    break;
                case "volup":
                    AdjustVolume(_settings.VolumeStep);
                    break;
                case "voldown":
                    AdjustVolume(-_settings.VolumeStep);
                    break;
                case "show":
                    ShowPopup();
                    break;
            }
        }

        private void ApplyHotkeys()
        {
            if (_hotkeys == null)
            {
                return;
            }
            try
            {
                var failed = _hotkeys.Apply(_settings);
                if (failed != null && failed.Count > 0)
                {
                    Log.Write("Не удалось зарегистрировать горячие клавиши: " + string.Join("; ", failed.ToArray()));
                    ShowBalloon(AppInfo.Name, "Некоторые горячие клавиши не зарегистрированы:\n" + string.Join("\n", failed.ToArray()), ToolTipIcon.Warning, 5000);
                }
            }
            catch (Exception ex)
            {
                Log.Write("Ошибка горячих клавиш: " + ex);
            }
        }

        private void ScheduleUpdateCheck()
        {
            if (!_settings.CheckForUpdates || _checkingUpdate)
            {
                return;
            }
            System.Windows.Forms.Timer t = new System.Windows.Forms.Timer();
            t.Interval = 4000;
            t.Tick += delegate
            {
                t.Stop();
                t.Dispose();
                CheckForUpdates(false);
            };
            t.Start();
        }

        public void CheckForUpdates(bool manual)
        {
            if (_checkingUpdate)
            {
                if (manual)
                {
                    ShowBalloon(AppInfo.Name, "Проверка обновлений уже выполняется.", ToolTipIcon.Info, 2500);
                }
                return;
            }
            _checkingUpdate = true;
            Task.Factory.StartNew(delegate { return UpdateChecker.Check(); }).ContinueWith(delegate(Task<UpdateInfo> completed)
            {
                Post(delegate
                {
                    _checkingUpdate = false;
                    if (completed.IsFaulted)
                    {
                        Exception err = completed.Exception == null ? new Exception("Неизвестная ошибка") : completed.Exception.GetBaseException();
                        Log.Write("Ошибка проверки обновлений: " + err);
                        if (manual)
                        {
                            MessageBox.Show("Не удалось проверить обновления.\n\n" + err.Message, AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        }
                        return;
                    }

                    UpdateInfo info = completed.Result;
                    if (info == null)
                    {
                        if (manual)
                        {
                            MessageBox.Show("Установлена актуальная версия " + Application.ProductVersion + ".", AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Information);
                        }
                        return;
                    }

                    DialogResult r = MessageBox.Show(
                        "Доступна новая версия " + info.Version + ".\nТекущая версия: " + Application.ProductVersion + ".\n\nОткрыть страницу релиза?",
                        AppInfo.Name + " — обновление",
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Information);
                    if (r == DialogResult.Yes)
                    {
                        try
                        {
                            ProcessStartInfo psi = new ProcessStartInfo(info.Url);
                            psi.UseShellExecute = true;
                            Process.Start(psi);
                        }
                        catch (Exception ex)
                        {
                            MessageBox.Show("Не удалось открыть ссылку: " + ex.Message, AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        }
                    }
                });
            });
        }

        private void Post(Action action)
        {
            if (_exiting)
            {
                return;
            }
            try
            {
                if (_marshal != null && _marshal.IsHandleCreated)
                {
                    _marshal.BeginInvoke(action);
                }
            }
            catch
            {
            }
        }

        public void ExitApp()
        {
            if (_exiting)
            {
                return;
            }
            _exiting = true;
            Log.Write("Выход из " + AppInfo.Name);

            _saveTimer.Stop();
            _settings.LastVolume = _player.Volume;
            _settings.Save();

            if (_settingsForm != null && !_settingsForm.IsDisposed)
            {
                _settingsForm.Close();
            }
            if (_aboutForm != null && !_aboutForm.IsDisposed)
            {
                _aboutForm.Close();
            }
            if (_popup != null && !_popup.IsDisposed)
            {
                _popup.Dispose();
            }

            _tray.Visible = false;
            if (_hotkeys != null)
            {
                try { _hotkeys.Dispose(); } catch { }
            }
            _player.Dispose();
            try { StopRecordingInternal(false); } catch { }

            if (_showEvent != null)
            {
                try
                {
                    _showEvent.Set();
                }
                catch
                {
                }
            }
            if (_showThread != null && _showThread.IsAlive)
            {
                try
                {
                    _showThread.Join(800);
                }
                catch
                {
                }
            }

            if (_trayIcon != null)
            {
                IconFactory.Destroy(_trayIcon);
                _trayIcon = null;
            }
            _tray.Dispose();
            _menu.Dispose();
            if (_showEvent != null)
            {
                _showEvent.Dispose();
            }
            if (_marshal != null)
            {
                try
                {
                    _marshal.Dispose();
                }
                catch
                {
                }
            }

            ExitThread();
        }
    }
}
