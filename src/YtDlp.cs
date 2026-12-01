using System;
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

        public static string Download(string path, string title, string directory)
        {
            if (string.IsNullOrEmpty(title))
            {
                throw new Exception("Нет названия песни.");
            }
            string command = ResolveCommand(path);
            string dir = string.IsNullOrEmpty(directory) ? "." : directory;
            Directory.CreateDirectory(dir);

            string safeTitle = title.Replace("\"", "'").Replace("\r", " ").Replace("\n", " ");
            string arguments = "-x --audio-format mp3 --no-playlist --no-warnings --windows-filenames " +
                               "-o " + Quote(Path.Combine(dir, "%(title)s.%(ext)s")) + " " +
                               Quote("ytsearch1:" + safeTitle);

            string stdout;
            string stderr;
            int exitCode;
            bool finished = RunProcess(command, arguments, 10 * 60 * 1000,
                out stdout, out stderr, out exitCode);

            if (!finished)
            {
                throw new Exception("превышено время загрузки");
            }
            if (exitCode != 0)
            {
                string message = (stderr + "\n" + stdout).Trim();
                if (message.Length > 1200)
                {
                    message = message.Substring(message.Length - 1200);
                }
                throw new Exception(message.Length == 0
                    ? "yt-dlp завершился с кодом " + exitCode
                    : message);
            }
            return stdout.Trim();
        }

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
            return string.IsNullOrEmpty(path) || path.Trim().Length == 0
                ? "yt-dlp"
                : path.Trim();
        }

        private static string Quote(string value)
        {
            return "\"" + value.Replace("\"", "'") + "\"";
        }
    }
}
