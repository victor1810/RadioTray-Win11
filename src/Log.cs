using System;
using System.IO;
using System.Text;

namespace RadioTrayWin11
{
    public static class Log
    {
        private static readonly object Sync = new object();

        public static void Write(string message)
        {
            try
            {
                lock (Sync)
                {
                    Directory.CreateDirectory(AppSettings.DataDir);
                    string path = AppSettings.LogPath;
                    FileInfo fi = new FileInfo(path);
                    if (fi.Exists && fi.Length > 1024 * 1024)
                    {
                        string old = path + ".old";
                        try
                        {
                            if (File.Exists(old))
                            {
                                File.Delete(old);
                            }
                            File.Move(path, old);
                        }
                        catch
                        {
                        }
                    }
                    string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + message + Environment.NewLine;
                    File.AppendAllText(path, line, new UTF8Encoding(false));
                }
            }
            catch
            {
                // Журналирование не должно ломать приложение.
            }
        }
    }
}
