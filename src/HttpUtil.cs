using System;
using System.IO;
using System.Net;
using System.Text;

namespace RadioTrayWin11
{
    public static class HttpUtil
    {
        /// <summary>
        /// Загружает JSON-документ. Чтение прекращается, как только получен
        /// синтаксически завершённый JSON: сервер Radio Browser иногда
        /// оставляет HTTP-соединение открытым после конца ответа.
        /// </summary>
        public static string GetString(string url, int timeoutMilliseconds)
        {
            try
            {
                ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
            }
            catch
            {
            }

            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(url);
            request.UserAgent = AppInfo.CodeName + "/1.1 (Windows; internet radio tray player)";
            request.Accept = "application/json";
            request.Timeout = timeoutMilliseconds;
            request.ReadWriteTimeout = timeoutMilliseconds;
            request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            request.AllowAutoRedirect = true;

            using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
            {
                Stream stream = response.GetResponseStream();
                if (stream == null)
                {
                    return "";
                }
                Encoding enc = Encoding.UTF8;
                try
                {
                    if (!string.IsNullOrEmpty(response.CharacterSet))
                    {
                        enc = Encoding.GetEncoding(response.CharacterSet);
                    }
                }
                catch
                {
                }

                using (StreamReader reader = new StreamReader(stream, enc))
                {
                    StringBuilder sb = new StringBuilder();
                    char[] buffer = new char[4096];
                    int depth = 0;
                    bool started = false;
                    bool inString = false;
                    bool escaped = false;

                    while (true)
                    {
                        int count;
                        try
                        {
                            count = reader.Read(buffer, 0, buffer.Length);
                        }
                        catch
                        {
                            // Если JSON уже собран полностью, обрыв соединения
                            // при ожидании закрывающего чанка не важен.
                            if (started && depth == 0 && !inString)
                            {
                                break;
                            }
                            throw;
                        }
                        if (count <= 0)
                        {
                            break;
                        }

                        for (int i = 0; i < count; i++)
                        {
                            char c = buffer[i];
                            sb.Append(c);

                            if (inString)
                            {
                                if (escaped)
                                {
                                    escaped = false;
                                }
                                else if (c == '\\')
                                {
                                    escaped = true;
                                }
                                else if (c == '"')
                                {
                                    inString = false;
                                }
                                continue;
                            }

                            if (c == '"')
                            {
                                inString = true;
                            }
                            else if (c == '[' || c == '{')
                            {
                                depth++;
                                started = true;
                            }
                            else if (c == ']' || c == '}')
                            {
                                depth--;
                                if (started && depth <= 0)
                                {
                                    return sb.ToString();
                                }
                            }
                        }
                    }

                    return sb.ToString();
                }
            }
        }
    }
}
