using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace RadioTrayWin11
{
    public static class IconFactory
    {
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool DestroyIcon(IntPtr handle);

        private static Image _baseImage;

        private static Image BaseImage
        {
            get
            {
                if (_baseImage == null)
                {
                    Assembly asm = Assembly.GetExecutingAssembly();
                    using (Stream stream = asm.GetManifestResourceStream(AppInfo.CodeName + ".icon.png"))
                    {
                        if (stream != null)
                        {
                            _baseImage = Image.FromStream(stream);
                        }
                    }
                }
                return _baseImage;
            }
        }

        public static Icon CreateAppIcon()
        {
            using (Bitmap bmp = RenderBase(32))
            {
                IntPtr handle = bmp.GetHicon();
                return Icon.FromHandle(handle);
            }
        }

        public static Icon CreateTrayIcon(PlaybackState state)
        {
            Color dot;
            switch (state)
            {
                case PlaybackState.Playing:
                    dot = Ui.Accent;
                    break;
                case PlaybackState.Paused:
                    dot = Ui.AccentPaused;
                    break;
                case PlaybackState.Loading:
                    dot = Ui.Warning;
                    break;
                case PlaybackState.Error:
                    dot = Ui.Danger;
                    break;
                default:
                    dot = Color.FromArgb(140, 140, 140);
                    break;
            }

            using (Bitmap bmp = RenderBase(32))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    using (SolidBrush outline = new SolidBrush(Color.FromArgb(245, 245, 245)))
                    {
                        g.FillEllipse(outline, 18f, 18f, 14f, 14f);
                    }
                    using (SolidBrush brush = new SolidBrush(dot))
                    {
                        g.FillEllipse(brush, 20f, 20f, 10f, 10f);
                    }
                    // Маленький индикатор формы состояния внутри точки.
                    using (Pen p = new Pen(Color.FromArgb(230, 255, 255, 255), 1.6f))
                    {
                        if (state == PlaybackState.Playing)
                        {
                            g.DrawLine(p, 23.5f, 22.5f, 23.5f, 27.5f);
                            g.DrawLine(p, 26.5f, 22.5f, 26.5f, 27.5f);
                        }
                        else if (state == PlaybackState.Paused)
                        {
                            PointF[] tri = new PointF[] { new PointF(23.2f, 22.2f), new PointF(27.8f, 25f), new PointF(23.2f, 27.8f) };
                            g.DrawLines(p, tri);
                            g.DrawLine(p, 23.2f, 22.2f, 23.2f, 27.8f);
                        }
                        else if (state == PlaybackState.Error)
                        {
                            g.DrawLine(p, 23f, 23f, 27f, 27f);
                            g.DrawLine(p, 27f, 23f, 23f, 27f);
                        }
                        else if (state == PlaybackState.Loading)
                        {
                            g.DrawArc(p, 22.2f, 22.2f, 5.6f, 5.6f, 30, 250);
                        }
                    }
                }
                IntPtr handle = bmp.GetHicon();
                return Icon.FromHandle(handle);
            }
        }

        private static Bitmap RenderBase(int size)
        {
            Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.SmoothingMode = SmoothingMode.HighQuality;
                Image image = BaseImage;
                if (image != null)
                {
                    g.DrawImage(image, 0, 0, size, size);
                }
                else
                {
                    using (SolidBrush brush = new SolidBrush(Ui.Accent))
                    {
                        g.FillEllipse(brush, 1, 1, size - 2, size - 2);
                    }
                }
            }
            return bmp;
        }

        public static void Destroy(Icon icon)
        {
            if (icon == null)
            {
                return;
            }
            try
            {
                DestroyIcon(icon.Handle);
            }
            catch
            {
            }
        }
    }
}
