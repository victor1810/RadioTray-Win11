using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace RadioTrayWin11
{
    public class AboutForm : Form
    {
        public AboutForm()
        {
            Text = "О программе " + AppInfo.Name;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(560, 420);
            Font = new Font("Segoe UI", 9f, FontStyle.Regular, GraphicsUnit.Point);
            AutoScaleMode = AutoScaleMode.Dpi;

            Label title = new Label();
            title.Text = AppInfo.Name + " для Windows";
            title.Font = new Font("Segoe UI Semibold", 18f, FontStyle.Regular, GraphicsUnit.Point);
            title.AutoSize = true;
            title.Location = new Point(24, 20);

            Label version = new Label();
            string ver = System.Windows.Forms.Application.ProductVersion;
            if (ver.EndsWith(".0")) ver = ver.Substring(0, ver.Length - 2);
            version.Text = "Версия " + ver + " · интернет-радио в системном трее";
            version.AutoSize = true;
            version.ForeColor = SystemColors.GrayText;
            version.Location = new Point(26, 60);

            Label text = new Label();
            text.AutoSize = false;
            text.Location = new Point(26, 96);
            text.Size = new Size(508, 190);
            text.Text =
                "Порт апплета Radio++ (Cinnamon, Linux Mint) для Windows 11.\n\n" +
                "Оригинал: radio@driglu4it, автор jonath92.\n" +
                "Воспроизведение: mpv (https://mpv.io).\n" +
                "Поиск станций: Radio Browser (https://www.radio-browser.info).\n" +
                "Иконка: Radio++ / Cinnamon Spices.\n\n" +
                "Программа бесплатна, исходный код можно менять и распространять " +
                "при сохранении упоминания об оригинале.";

            LinkLabel site = new LinkLabel();
            site.Text = "Страница оригинального Radio++";
            site.AutoSize = true;
            site.Location = new Point(26, 294);
            site.LinkClicked += delegate { OpenUrl("https://cinnamon-spices.linuxmint.com/applets/view/297"); };

            LinkLabel mpv = new LinkLabel();
            mpv.Text = "mpv";
            mpv.AutoSize = true;
            mpv.Location = new Point(260, 294);
            mpv.LinkClicked += delegate { OpenUrl("https://mpv.io"); };

            Button openData = new Button();
            openData.Text = "Папка настроек";
            openData.Size = new Size(132, 30);
            openData.Location = new Point(26, 360);
            openData.Click += delegate { OpenFolder(AppSettings.DataDir); };

            Button openLog = new Button();
            openLog.Text = "Журнал";
            openLog.Size = new Size(96, 30);
            openLog.Location = new Point(166, 360);
            openLog.Click += delegate { OpenFile(AppSettings.LogPath); };

            Button close = new Button();
            close.Text = "Закрыть";
            close.Size = new Size(100, 30);
            close.Location = new Point(ClientSize.Width - 126, 360);
            close.Click += delegate { Close(); };

            Controls.Add(title);
            Controls.Add(version);
            Controls.Add(text);
            Controls.Add(site);
            Controls.Add(mpv);
            Controls.Add(openData);
            Controls.Add(openLog);
            Controls.Add(close);
            AcceptButton = close;
            CancelButton = close;
        }

        private static void OpenUrl(string url)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(url);
                psi.UseShellExecute = true;
                Process.Start(psi);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Не удалось открыть ссылку: " + ex.Message,
                    AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private static void OpenFolder(string path)
        {
            try
            {
                System.IO.Directory.CreateDirectory(path);
                ProcessStartInfo psi = new ProcessStartInfo(path);
                psi.UseShellExecute = true;
                Process.Start(psi);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Не удалось открыть папку: " + ex.Message,
                    AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private static void OpenFile(string path)
        {
            try
            {
                if (!System.IO.File.Exists(path))
                {
                    MessageBox.Show("Журнал пока пуст.", AppInfo.Name,
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                ProcessStartInfo psi = new ProcessStartInfo(path);
                psi.UseShellExecute = true;
                Process.Start(psi);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Не удалось открыть журнал: " + ex.Message,
                    AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
