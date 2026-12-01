using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Microsoft.Win32;

namespace RadioTrayWin11
{
    public static class Ui
    {
        public static readonly bool Dark;
        public static readonly Color Bg;
        public static readonly Color Surface;
        public static readonly Color SurfaceHover;
        public static readonly Color Text;
        public static readonly Color SubText;
        public static readonly Color Border;
        public static readonly Color Accent;
        public static readonly Color AccentPaused;
        public static readonly Color Warning;
        public static readonly Color Danger;

        static Ui()
        {
            Dark = IsDarkTheme();
            if (Dark)
            {
                Bg = Color.FromArgb(32, 32, 32);
                Surface = Color.FromArgb(43, 43, 43);
                SurfaceHover = Color.FromArgb(58, 58, 58);
                Text = Color.FromArgb(245, 245, 245);
                SubText = Color.FromArgb(160, 160, 160);
                Border = Color.FromArgb(64, 64, 64);
            }
            else
            {
                Bg = Color.FromArgb(243, 243, 243);
                Surface = Color.FromArgb(255, 255, 255);
                SurfaceHover = Color.FromArgb(232, 232, 232);
                Text = Color.FromArgb(26, 26, 26);
                SubText = Color.FromArgb(100, 100, 100);
                Border = Color.FromArgb(210, 210, 210);
            }
            Accent = Color.FromArgb(39, 174, 96);
            AccentPaused = Color.FromArgb(159, 225, 231);
            Warning = Color.FromArgb(240, 180, 41);
            Danger = Color.FromArgb(231, 76, 60);
        }

        private static bool IsDarkTheme()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    if (key != null)
                    {
                        object value = key.GetValue("AppsUseLightTheme");
                        if (value != null)
                        {
                            return Convert.ToInt32(value) == 0;
                        }
                    }
                }
            }
            catch
            {
            }
            return true;
        }

        public static Font NormalFont(float size)
        {
            return new Font("Segoe UI", size, FontStyle.Regular, GraphicsUnit.Point);
        }

        public static Font BoldFont(float size)
        {
            return new Font("Segoe UI", size, FontStyle.Bold, GraphicsUnit.Point);
        }

        public static Font SemiboldFont(float size)
        {
            return new Font("Segoe UI Semibold", size, FontStyle.Regular, GraphicsUnit.Point);
        }

        public static Font GlyphFont(float size)
        {
            return new Font("Segoe MDL2 Assets", size, FontStyle.Regular, GraphicsUnit.Point);
        }

        public static Button GlyphButton(string glyph, string tooltip, EventHandler onClick, bool primary)
        {
            Button button = new Button();
            button.Text = glyph;
            button.Font = GlyphFont(primary ? 15f : 12.5f);
            button.Size = new Size(primary ? 46 : 36, primary ? 40 : 34);
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 0;
            button.UseVisualStyleBackColor = false;
            button.TabStop = false;
            button.Cursor = Cursors.Hand;
            button.BackColor = primary ? Accent : Surface;
            button.ForeColor = primary ? Color.White : Text;
            button.FlatAppearance.MouseOverBackColor = primary
                ? Color.FromArgb(46, 190, 108)
                : SurfaceHover;
            button.FlatAppearance.MouseDownBackColor = primary
                ? Color.FromArgb(33, 150, 83)
                : Border;
            if (onClick != null)
            {
                button.Click += onClick;
            }
            if (!string.IsNullOrEmpty(tooltip))
            {
                ToolTip tip = new ToolTip();
                tip.SetToolTip(button, tooltip);
                tip.AutomaticDelay = 350;
                tip.ReshowDelay = 100;
            }
            return button;
        }

        public static LinkLabel Link(string text, LinkLabelLinkClickedEventHandler onClick)
        {
            LinkLabel link = new LinkLabel();
            link.Text = text;
            link.AutoSize = true;
            link.Font = NormalFont(9f);
            link.LinkColor = Dark ? Color.FromArgb(120, 210, 160) : Color.FromArgb(30, 130, 80);
            link.ActiveLinkColor = Accent;
            link.VisitedLinkColor = link.LinkColor;
            link.LinkBehavior = LinkBehavior.HoverUnderline;
            link.BackColor = Color.Transparent;
            if (onClick != null)
            {
                link.LinkClicked += onClick;
            }
            return link;
        }

        public static void RoundedRegion(Control control, int radius)
        {
            if (control.Width <= 0 || control.Height <= 0)
            {
                return;
            }
            using (GraphicsPath path = RoundPath(new Rectangle(0, 0, control.Width, control.Height), radius))
            {
                control.Region = new Region(path);
            }
        }

        public static GraphicsPath RoundPath(Rectangle bounds, int radius)
        {
            int d = radius * 2;
            GraphicsPath path = new GraphicsPath();
            if (d <= 0)
            {
                path.AddRectangle(bounds);
                path.CloseFigure();
                return path;
            }
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static string Truncate(string text, int maxLength)
        {
            if (text == null)
            {
                return "";
            }
            if (text.Length <= maxLength)
            {
                return text;
            }
            if (maxLength <= 1)
            {
                return text.Substring(0, maxLength);
            }
            return text.Substring(0, maxLength - 1) + "…";
        }

        public static Label Label(string text, float size, bool bold, Color color)
        {
            Label label = new Label();
            label.Text = text;
            label.AutoSize = false;
            label.Font = bold ? BoldFont(size) : NormalFont(size);
            label.ForeColor = color;
            label.BackColor = Color.Transparent;
            label.AutoEllipsis = true;
            label.TextAlign = ContentAlignment.MiddleLeft;
            return label;
        }
    }
}
