using System;
using System.Net;
using System.Threading;
using System.Windows.Forms;

namespace RadioPlusPlus
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            bool createdNew;
            using (Mutex mutex = new Mutex(true, "RadioPlusPlus_SingleInstance_Mutex", out createdNew))
            {
                if (!createdNew)
                {
                    // Второй экземпляр просто раскрывает панель уже запущенного приложения.
                    try
                    {
                        using (EventWaitHandle showEvent =
                            EventWaitHandle.OpenExisting("RadioPlusPlus_Show_Event"))
                        {
                            showEvent.Set();
                        }
                    }
                    catch
                    {
                    }
                    return;
                }

                Log.Write("=== Запуск Radio++ ===");

                try
                {
                    ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
                }
                catch
                {
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);

                Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e)
                {
                    Log.Write("Необработанное исключение интерфейса: " + e.Exception);
                    MessageBox.Show(
                        "Произошла ошибка:\n\n" + e.Exception.Message +
                        "\n\nПодробности записаны в журнал Radio++.",
                        "Radio++",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                };

                AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
                {
                    Log.Write("Необработанное исключение: " + e.ExceptionObject);
                };

                try
                {
                    Application.Run(new TrayApp());
                }
                catch (Exception ex)
                {
                    Log.Write("Критическая ошибка запуска: " + ex);
                    MessageBox.Show(
                        "Не удалось запустить Radio++:\n\n" + ex.Message +
                        "\n\nПодробности записаны в журнал:\n" + LogPathSafe(),
                        "Radio++",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                }
            }
        }

        private static string LogPathSafe()
        {
            try
            {
                return AppSettings.LogPath;
            }
            catch
            {
                return "%APPDATA%\\Radio++\\app.log";
            }
        }
    }
}
