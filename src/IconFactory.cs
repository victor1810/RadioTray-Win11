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
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                using (Stream stream = asm.GetManifestResourceStream(AppInfo.CodeName + ".app.ico"))
                {
                    if (stream != null)
                    {
                        return new Icon(stream);
                    }
                }
            }
            catch
            {
            }

            using (Bitmap bmp = RenderBase(32))
            {
                IntPtr handle = bmp.GetHicon();
                return Icon.FromHandle(handle);
            }
        }

        public static Icon CreateTrayIcon(PlaybackState state)
        {
            return CreateTrayIcon(state, false);
        }

        public static Icon CreateTrayIcon(PlaybackState state, bool recording)
        {
            Color dot;
            if (recording)
            {
                dot = Color.FromArgb(232, 68, 68);
            }
            else
            {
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
            }

            using (Bitmap bmp = RenderBase(32))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    DrawStateBadge(g, state, recording, dot);
                }
                IntPtr handle = bmp.GetHicon();
                return Icon.FromHandle(handle);
            }
        }

        private static void DrawStateBadge(Graphics g, PlaybackState state, bool recording, Color color)
        {
            // Значок статуса рисуется прямо в правом нижнем углу без фонового круга,
            // чтобы оставаться крупным и читаемым на маленькой иконке трея.
            const float cx = 24f;
            const float cy = 24f;
            Color outline = Color.FromArgb(230, 12, 12, 12);

            using (SolidBrush brush = new SolidBrush(color))
            using (Pen pen = new Pen(color, 2.6f))
            using (Pen outlinePen = new Pen(outline, 4.2f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                outlinePen.StartCap = LineCap.Round;
                outlinePen.EndCap = LineCap.Round;
                outlinePen.LineJoin = LineJoin.Round;

                if (recording)
                {
                    DrawOutlinedEllipse(g, brush, outline, cx - 5.2f, cy - 5.2f, 10.4f, 10.4f);
                }
                else
                {
                    switch (state)
                    {
                        case PlaybackState.Playing:
                            PointF[] triangle = new PointF[]
                            {
                                new PointF(cx - 3.8f, cy - 5.4f),
                                new PointF(cx - 3.8f, cy + 5.4f),
                                new PointF(cx + 5.8f, cy)
                            };
                            DrawOutlinedPolygon(g, brush, outlinePen, triangle);
                            break;
                        case PlaybackState.Paused:
                            DrawOutlinedRectangle(g, brush, outline, cx - 4.6f, cy - 5.2f, 3.2f, 10.4f);
                            DrawOutlinedRectangle(g, brush, outline, cx + 1.4f, cy - 5.2f, 3.2f, 10.4f);
                            break;
                        case PlaybackState.Error:
                            g.DrawLine(outlinePen, cx - 4.4f, cy - 4.4f, cx + 4.4f, cy + 4.4f);
                            g.DrawLine(outlinePen, cx + 4.4f, cy - 4.4f, cx - 4.4f, cy + 4.4f);
                            g.DrawLine(pen, cx - 4.4f, cy - 4.4f, cx + 4.4f, cy + 4.4f);
                            g.DrawLine(pen, cx + 4.4f, cy - 4.4f, cx - 4.4f, cy + 4.4f);
                            break;
                        case PlaybackState.Loading:
                            using (Pen loadOutline = new Pen(outline, 4.0f))
                            {
                                loadOutline.StartCap = LineCap.Round;
                                loadOutline.EndCap = LineCap.Round;
                                g.DrawArc(loadOutline, cx - 5.2f, cy - 5.2f, 10.4f, 10.4f, 28f, 275f);
                            }
                            g.DrawArc(pen, cx - 5.2f, cy - 5.2f, 10.4f, 10.4f, 28f, 275f);
                            break;
                        default:
                            DrawOutlinedRectangle(g, brush, outline, cx - 4.5f, cy - 4.5f, 9f, 9f);
                            break;
                    }
                }
            }
        }

        private static void DrawOutlinedEllipse(Graphics g, Brush fill, Color outline, float x, float y, float width, float height)
        {
            using (Pen outlinePen = new Pen(outline, 2.4f))
            {
                g.DrawEllipse(outlinePen, x, y, width, height);
            }
            g.FillEllipse(fill, x, y, width, height);
        }

        private static void DrawOutlinedRectangle(Graphics g, Brush fill, Color outline, float x, float y, float width, float height)
        {
            using (Pen outlinePen = new Pen(outline, 2.2f))
            {
                outlinePen.LineJoin = LineJoin.Round;
                g.DrawRectangle(outlinePen, x, y, width, height);
            }
            g.FillRectangle(fill, x, y, width, height);
        }

        private static void DrawOutlinedPolygon(Graphics g, Brush fill, Pen outlinePen, PointF[] points)
        {
            g.DrawPolygon(outlinePen, points);
            g.FillPolygon(fill, points);
        }

        private static Color GlyphColor(Color background)
        {
            int luminance = (int)(0.299 * background.R + 0.587 * background.G + 0.114 * background.B);
            return luminance > 155
                ? Color.FromArgb(30, 30, 30)
                : Color.FromArgb(255, 255, 255);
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
