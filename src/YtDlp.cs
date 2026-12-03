using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace RadioTrayWin11
{
    public static class YtDlp
    {
        public static string Check(string path)
        {
            string command = ResolveCommand(path);
            string stdout;
            string stderr;
            int exitCode;
            bool finished = RunProcess(command, "--version", 10000,
                out stdout, out stderr, out exitCode);

            if (!finished)
            {
                throw new Exception("превышено время ожидания");
            }
            if (exitCode != 0)
            {
                string message = (stderr + " " + stdout).Trim();
                throw new Exception(message.Length == 0
                    ? "код возврата " + exitCode
                    : message);
            }
            string version = stdout.Trim();
            if (version.Length == 0)
            {
                version = "версия не определена";
            }
            return version;
        }

        public static string Download(string path, string title, string directory, string proxy, string source, string ffmpegDir)
        {
            if (string.IsNullOrEmpty(title))
            {
                throw new Exception("Нет названия песни.");
            }
            string command = ResolveCommand(path);
            string dir = string.IsNullOrEmpty(directory) ? "." : directory;
            Directory.CreateDirectory(dir);

            string safeTitle = title.Replace("\"", "'").Replace("\r", " ").Replace("\n", " ");
            string target;
            if (string.Equals(source, "rutube", StringComparison.OrdinalIgnoreCase))
            {
                target = Quote(RutubeSearch(title));
            }
            else
            {
                target = Quote("ytsearch1:" + safeTitle);
            }
            string output = "-o " + Quote(Path.Combine(dir, "%(title)s.%(ext)s")) + " " + target;
            string proxyArg = "";
            if (!string.IsNullOrEmpty(proxy) && proxy.Trim().Length > 0)
            {
                string proxyValue = proxy.Trim();
                if (proxyValue.IndexOf("://") < 0)
                {
                    proxyValue = "http://" + proxyValue;
                }
                proxyArg = "--proxy " + Quote(proxyValue) + " ";
            }
            string ffmpegArg = string.IsNullOrEmpty(ffmpegDir)
                ? ""
                : "--ffmpeg-location " + Quote(ffmpegDir) + " ";

            string stdout;
            string stderr;
            int exitCode;
            bool finished = RunProcess(command,
                proxyArg + ffmpegArg + "-x --audio-format mp3 --no-playlist --no-warnings --windows-filenames " + output,
                10 * 60 * 1000, out stdout, out stderr, out exitCode);

            if (!finished)
            {
                throw new Exception("превышено время загрузки");
            }

            if (exitCode != 0 && LooksLikeMissingFfmpeg(stderr + "\n" + stdout))
            {
                // ffmpeg не установлен: качаем исходный аудиопоток без конвертации в mp3.
                Log.Write("ffmpeg не найден, повторная загрузка без конвертации");
                finished = RunProcess(command,
                    proxyArg + ffmpegArg + "-f bestaudio/best[height<=360]/worst --no-playlist --no-warnings --windows-filenames " + output,
                    10 * 60 * 1000, out stdout, out stderr, out exitCode);
                if (!finished)
                {
                    throw new Exception("превышено время загрузки");
                }
            }

            if (exitCode != 0)
            {
                string friendly = FriendlyNetworkError(stderr + "\n" + stdout);
                if (friendly != null)
                {
                    throw new Exception(friendly);
                }
                string message = (stderr + "\n" + stdout).Trim();
                if (message.Length > 1200)
                {
                    message = message.Substring(message.Length - 1200);
                }
                throw new Exception(message.Length == 0
                    ? "yt-dlp завершился с кодом " + exitCode
                    : message);
            }
            return ExtractDestination(stdout) ?? stdout.Trim();
        }

        private static string ExtractDestination(string stdout)
        {
            if (string.IsNullOrEmpty(stdout)) return null;
            string[] lines = stdout.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = lines.Length - 1; i >= 0; i--)
            {
                string line = lines[i];
                int marker = line.IndexOf("Destination:", StringComparison.OrdinalIgnoreCase);
                if (marker >= 0)
                {
                    string path = line.Substring(marker + "Destination:".Length).Trim();
                    if (path.Length > 0) return path;
                }
            }
            return null;
        }

        private static string RutubeSearch(string title)
        {
            try
            {
                System.Net.ServicePointManager.SecurityProtocol |=
                    (System.Net.SecurityProtocolType)3072 | (System.Net.SecurityProtocolType)768;
            }
            catch { }

            string url = "https://rutube.ru/api/search/video/?query=" +
                         Uri.EscapeDataString(title.Trim()) + "&limit=5";
            System.Net.HttpWebRequest request =
                (System.Net.HttpWebRequest)System.Net.WebRequest.Create(url);
            request.UserAgent = AppInfo.CodeName + "/download-search";
            request.Accept = "application/json";
            request.Timeout = 15000;
            request.ReadWriteTimeout = 15000;
            string json;
            try
            {
                using (System.Net.HttpWebResponse response =
                    (System.Net.HttpWebResponse)request.GetResponse())
                using (Stream stream = response.GetResponseStream())
                using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                {
                    json = reader.ReadToEnd();
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Не удалось выполнить поиск на Rutube: " + ex.Message, ex);
            }

            try
            {
                System.Web.Script.Serialization.JavaScriptSerializer serializer =
                    new System.Web.Script.Serialization.JavaScriptSerializer();
                serializer.MaxJsonLength = 4 * 1024 * 1024;
                Dictionary<string, object> root =
                    serializer.DeserializeObject(json) as Dictionary<string, object>;
                object resultsObj;
                if (root != null && root.TryGetValue("results", out resultsObj))
                {
                    object[] results = resultsObj as object[];
                    if (results != null)
                    {
                        string firstUrl = null;
                        string songUrl = null;
                        foreach (object item in results)
                        {
                            Dictionary<string, object> video = item as Dictionary<string, object>;
                            object urlObj;
                            if (video == null || !video.TryGetValue("video_url", out urlObj))
                            {
                                continue;
                            }
                            string videoUrl = Convert.ToString(urlObj);
                            if (string.IsNullOrEmpty(videoUrl) ||
                                !videoUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                            {
                                continue;
                            }
                            if (firstUrl == null)
                            {
                                firstUrl = videoUrl;
                            }
                            if (songUrl == null)
                            {
                                int duration = 0;
                                object durationObj;
                                if (video.TryGetValue("duration", out durationObj))
                                {
                                    int.TryParse(Convert.ToString(durationObj), out duration);
                                }
                                if (duration >= 30 && duration <= 900)
                                {
                                    songUrl = videoUrl;
                                }
                            }
                        }
                        string chosen = songUrl ?? firstUrl;
                        if (!string.IsNullOrEmpty(chosen))
                        {
                            Log.Write("Rutube: найден " + chosen);
                            return chosen;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Не удалось разобрать ответ Rutube: " + ex.Message, ex);
            }
            throw new Exception("На Rutube ничего не найдено для «" + title + "».");
        }

        private static string FriendlyNetworkError(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            string lower = text.ToLowerInvariant();
            if (lower.IndexOf("getaddrinfo failed") >= 0 ||
                lower.IndexOf("failed to resolve") >= 0 ||
                lower.IndexOf("name or service not known") >= 0 ||
                lower.IndexOf("temporary failure in name resolution") >= 0 ||
                lower.IndexOf("nodename nor servname") >= 0)
            {
                return "Не удалось подключиться к YouTube: домен www.youtube.com не разрешается.\n\n" +
                       "Проверьте доступ к YouTube. Если доступ ограничен, укажите прокси " +
                       "в Настройки → Загрузка.";
            }
            if (lower.IndexOf("connection refused") >= 0 ||
                lower.IndexOf("timed out") >= 0 ||
                lower.IndexOf("network is unreachable") >= 0 ||
                lower.IndexOf("connection reset") >= 0)
            {
                return "Не удалось подключиться к YouTube. Проверьте интернет или укажите прокси " +
                       "в Настройки → Загрузка.";
            }
            if (lower.IndexOf("confirm you're not a bot") >= 0 ||
                lower.IndexOf("sign in to confirm") >= 0)
            {
                return "YouTube требует подтверждения (проверка на бота). " +
                       "Попробуйте позже или обновите yt-dlp.";
            }
            return null;
        }

        private static bool LooksLikeMissingFfmpeg(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            text = text.ToLowerInvariant();
            if (text.IndexOf("ffmpeg") < 0 && text.IndexOf("ffprobe") < 0) return false;
            return text.IndexOf("not found") >= 0 ||
                   text.IndexOf("not installed") >= 0 ||
                   text.IndexOf("no such file") >= 0 ||
                   text.IndexOf("not recognized") >= 0 ||
                   text.IndexOf("unable to") >= 0 ||
                   text.IndexOf("install") >= 0;
        }

        /// <summary>
        /// Скачивает официальный yt-dlp.exe в папку приложения.
        /// </summary>
        public static string DownloadLatest()
        {
            string target = DefaultInstallPath;
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            string temp = target + ".download";
            try
            {
                DownloadFile(DownloadUrl, temp, "yt-dlp-installer", 180000);
                if (File.Exists(target))
                {
                    File.Delete(target);
                }
                File.Move(temp, target);
            }
            finally
            {
                try
                {
                    if (File.Exists(temp)) File.Delete(temp);
                }
                catch { }
            }
            return target;
        }

        /// <summary>
        /// Скачивает сборку ffmpeg (gyan.dev essentials) и распаковывает
        /// ffmpeg.exe/ffprobe.exe в папку приложения.
        /// </summary>
        public static string DownloadLatestFfmpeg()
        {
            string targetDir = FfmpegInstallDir;
            Directory.CreateDirectory(targetDir);
            string tempRoot = Path.Combine(Path.GetTempPath(),
                "RadioTray-Win11-ffmpeg-" + Guid.NewGuid().ToString("N"));
            string zip = tempRoot + ".zip";
            try
            {
                DownloadFile(FfmpegUrl, zip, "ffmpeg-installer", 600000);
                Directory.CreateDirectory(tempRoot);
                System.IO.Compression.ZipFile.ExtractToDirectory(zip, tempRoot);
                string ffmpeg = FindFileRecursive(tempRoot, "ffmpeg.exe");
                string ffprobe = FindFileRecursive(tempRoot, "ffprobe.exe");
                if (ffmpeg == null)
                {
                    throw new Exception("в архиве ffmpeg не найден ffmpeg.exe");
                }
                File.Copy(ffmpeg, Path.Combine(targetDir, "ffmpeg.exe"), true);
                if (ffprobe != null)
                {
                    File.Copy(ffprobe, Path.Combine(targetDir, "ffprobe.exe"), true);
                }
                return targetDir;
            }
            finally
            {
                try
                {
                    if (File.Exists(zip)) File.Delete(zip);
                }
                catch { }
                try
                {
                    if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true);
                }
                catch { }
            }
        }

        private static void DownloadFile(string url, string target, string userAgent, int timeoutMs)
        {
            try
            {
                System.Net.ServicePointManager.SecurityProtocol |=
                    (System.Net.SecurityProtocolType)3072 | (System.Net.SecurityProtocolType)768;
            }
            catch { }

            System.Net.HttpWebRequest request =
                (System.Net.HttpWebRequest)System.Net.WebRequest.Create(url);
            request.UserAgent = AppInfo.CodeName + "/" + userAgent;
            request.Timeout = timeoutMs;
            request.ReadWriteTimeout = timeoutMs;
            request.AllowAutoRedirect = true;
            using (System.Net.HttpWebResponse response =
                (System.Net.HttpWebResponse)request.GetResponse())
            using (Stream input = response.GetResponseStream())
            using (FileStream output = new FileStream(target, FileMode.Create, FileAccess.Write))
            {
                byte[] buffer = new byte[81920];
                int read;
                while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    output.Write(buffer, 0, read);
                }
            }
        }

        private static string FindFileRecursive(string root, string fileName)
        {
            try
            {
                foreach (string file in Directory.GetFiles(root, fileName, SearchOption.AllDirectories))
                {
                    return file;
                }
            }
            catch { }
            return null;
        }

        public static string DefaultInstallPath
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    AppInfo.Name,
                    "yt-dlp.exe");
            }
        }

        public static string FfmpegInstallDir
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    AppInfo.Name,
                    "ffmpeg");
            }
        }

        /// <summary>
        /// Возвращает каталог с ffmpeg.exe или null, если ffmpeg не найден.
        /// </summary>
        public static string FindFfmpegLocation()
        {
            string exe = FindFfmpegExe();
            return exe == null ? null : Path.GetDirectoryName(exe);
        }

        /// <summary>
        /// Возвращает полный путь к ffmpeg.exe или null, если ffmpeg не найден.
        /// </summary>
        public static string FindFfmpegExe()
        {
            string local = Path.Combine(FfmpegInstallDir, "ffmpeg.exe");
            if (File.Exists(local)) return local;

            try
            {
                string beside = Path.Combine(AppContext.BaseDirectory, "ffmpeg.exe");
                if (File.Exists(beside)) return beside;
            }
            catch { }

            string pathEnv = Environment.GetEnvironmentVariable("Path") ?? "";
            foreach (string part in pathEnv.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                try
                {
                    string candidate = Path.Combine(part.Trim().Trim('"'), "ffmpeg.exe");
                    if (File.Exists(candidate)) return candidate;
                }
                catch { }
            }
            return null;
        }

        private const string DownloadUrl =
            "https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp.exe";
        private const string FfmpegUrl =
            "https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip";

        /// <summary>
        /// Запускает процесс, одновременно читая и stdout, и stderr.
        /// Синхронное чтение одного потока до ReadToEnd может привести к
        /// взаимной блокировке, если второй поток заполнит буфер.
        /// </summary>
        private static bool RunProcess(string command, string arguments, int timeoutMilliseconds,
            out string stdout, out string stderr, out int exitCode)
        {
            StringBuilder outBuilder = new StringBuilder();
            StringBuilder errBuilder = new StringBuilder();

            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = command;
            psi.Arguments = arguments;
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.StandardOutputEncoding = Encoding.UTF8;
            psi.StandardErrorEncoding = Encoding.UTF8;
            psi.WindowStyle = ProcessWindowStyle.Hidden;

            using (Process process = new Process())
            {
                process.StartInfo = psi;
                process.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e)
                {
                    if (e.Data != null)
                    {
                        lock (outBuilder)
                        {
                            outBuilder.AppendLine(e.Data);
                        }
                    }
                };
                process.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e)
                {
                    if (e.Data != null)
                    {
                        lock (errBuilder)
                        {
                            errBuilder.AppendLine(e.Data);
                        }
                    }
                };

                try
                {
                    process.Start();
                }
                catch (Exception ex)
                {
                    stdout = "";
                    stderr = "";
                    exitCode = -1;
                    throw new Exception("не удалось запустить «" + command + "»: " + ex.Message, ex);
                }
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();

                bool finished = process.WaitForExit(timeoutMilliseconds);
                if (!finished)
                {
                    try
                    {
                        process.Kill();
                    }
                    catch
                    {
                    }
                    try
                    {
                        process.WaitForExit(3000);
                    }
                    catch
                    {
                    }
                }
                else
                {
                    // Второй вызов без таймаута дожидается окончания
                    // асинхронного чтения уже завершившегося процесса.
                    process.WaitForExit();
                }

                lock (outBuilder)
                {
                    stdout = outBuilder.ToString();
                }
                lock (errBuilder)
                {
                    stderr = errBuilder.ToString();
                }

                if (finished)
                {
                    try
                    {
                        exitCode = process.ExitCode;
                    }
                    catch
                    {
                        exitCode = -1;
                    }
                }
                else
                {
                    exitCode = -1;
                }
                return finished;
            }
        }

        private static string ResolveCommand(string path)
        {
            string raw = string.IsNullOrEmpty(path) ? "" : path.Trim().Trim('"');
            if (raw.Length == 0 || IsBareYtDlp(raw))
            {
                string found = FindYtDlp();
                if (found != null)
                {
                    return found;
                }
                throw new Exception(
                    "yt-dlp не найден. Нажмите «Скачать yt-dlp» в Настройки → Загрузка " +
                    "или укажите полный путь к yt-dlp.exe.");
            }
            if (Directory.Exists(raw))
            {
                raw = Path.Combine(raw, "yt-dlp.exe");
            }
            if (File.Exists(raw))
            {
                return raw;
            }
            if (!raw.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(raw + ".exe"))
            {
                return raw + ".exe";
            }
            throw new Exception("Файл yt-dlp не найден: " + raw);
        }

        private static bool IsBareYtDlp(string raw)
        {
            if (raw.IndexOf('\\') >= 0 || raw.IndexOf('/') >= 0 || raw.IndexOf(':') >= 0)
            {
                return false;
            }
            string name = Path.GetFileNameWithoutExtension(raw);
            return string.Equals(name, "yt-dlp", StringComparison.OrdinalIgnoreCase);
        }

        private static string FindYtDlp()
        {
            string local = DefaultInstallPath;
            if (File.Exists(local))
            {
                return local;
            }

            string[] names = { "yt-dlp.exe", "yt-dlp" };
            List<string> dirs = new List<string>();
            try
            {
                dirs.Add(AppContext.BaseDirectory);
                dirs.Add(Path.Combine(AppContext.BaseDirectory, "bin"));
                dirs.Add(Path.Combine(AppContext.BaseDirectory, "tools"));
            }
            catch { }

            string pathEnv = Environment.GetEnvironmentVariable("Path") ?? "";
            foreach (string part in pathEnv.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                dirs.Add(part.Trim().Trim('"'));
            }

            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            dirs.Add(Path.Combine(localAppData, "Microsoft", "WinGet", "Links"));
            dirs.Add(Path.Combine(localAppData, "pipx", "bin"));
            dirs.Add(Path.Combine(userProfile, "scoop", "shims"));
            dirs.Add(Path.Combine(userProfile, ".local", "bin"));
            dirs.Add(Path.Combine(programData, "chocolatey", "bin"));
            dirs.Add(Path.Combine(appData, "Python", "Scripts"));
            dirs.Add(Path.Combine(localAppData, "Programs", "Python", "Scripts"));

            foreach (string dir in dirs)
            {
                if (string.IsNullOrEmpty(dir)) continue;
                foreach (string name in names)
                {
                    try
                    {
                        string candidate = Path.Combine(dir, name);
                        if (File.Exists(candidate))
                        {
                            return candidate;
                        }
                    }
                    catch { }
                }
            }
            return null;
        }

        private static string Quote(string value)
        {
            return "\"" + value.Replace("\"", "'") + "\"";
        }
    }
}
