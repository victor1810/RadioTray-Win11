using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace RadioTrayWin11
{
    public static class Ui
    {
        public static bool Dark { get; private set; }
        public static string Mode { get; private set; }
        public static Color Bg { get; private set; }
        public static Color Surface { get; private set; }
        public static Color SurfaceHover { get; private set; }
        public static Color Text { get; private set; }
        public static Color SubText { get; private set; }
        public static Color Border { get; private set; }
        public static Color Accent { get; private set; }
        public static Color AccentPaused { get; private set; }
        public static Color Warning { get; private set; }
        public static Color Danger { get; private set; }
        public static Color DisabledGlyph { get; private set; }

        public static event Action ThemeChanged;

        static Ui()
        {
            Accent = Color.FromArgb(39, 174, 96);
            AccentPaused = Color.FromArgb(159, 225, 231);
            Warning = Color.FromArgb(240, 180, 41);
            Danger = Color.FromArgb(231, 76, 60);
            Apply("system");
        }

        public static void Apply(string mode)
        {
            if (string.IsNullOrEmpty(mode)) mode = "system";
            mode = mode.ToLowerInvariant();
            if (mode != "system" && mode != "dark" && mode != "light") mode = "system";
            Mode = mode;
            bool dark = mode == "dark" || (mode == "system" && IsSystemDark());
            Dark = dark;
            if (dark)
            {
                Bg = Color.FromArgb(32, 32, 32);
                Surface = Color.FromArgb(43, 43, 43);
                SurfaceHover = Color.FromArgb(58, 58, 58);
                Text = Color.FromArgb(245, 245, 245);
                SubText = Color.FromArgb(160, 160, 160);
                Border = Color.FromArgb(64, 64, 64);
                DisabledGlyph = Color.FromArgb(150, 150, 150);
            }
            else
            {
                Bg = Color.FromArgb(243, 243, 243);
                Surface = Color.FromArgb(255, 255, 255);
                SurfaceHover = Color.FromArgb(232, 232, 232);
                Text = Color.FromArgb(26, 26, 26);
                SubText = Color.FromArgb(100, 100, 100);
                Border = Color.FromArgb(210, 210, 210);
                DisabledGlyph = Color.FromArgb(125, 125, 125);
            }
            Action handler = ThemeChanged;
            if (handler != null)
            {
                try { handler(); } catch { }
            }
        }

        public static bool IsSystemDark()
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

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        public static void AttachWindowTheme(Form form)
        {
            if (form == null)
            {
                return;
            }
            form.HandleCreated += delegate { ApplyWindowTheme(form); };
            if (form.IsHandleCreated)
            {
                ApplyWindowTheme(form);
            }
        }

        public static void ApplyDarkWindow(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero)
            {
                return;
            }
            try
            {
                int dark = Dark ? 1 : 0;
                if (DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int)) != 0)
                {
                    DwmSetWindowAttribute(hwnd, 19, ref dark, sizeof(int));
                }
            }
            catch
            {
            }
        }

        public static void ApplyWindowTheme(Form form)
        {
            if (form == null || form.IsDisposed || !form.IsHandleCreated)
            {
                return;
            }
            try
            {
                ApplyDarkWindow(form.Handle);

                int caption = Dark ? ColorRef(Bg) : unchecked((int)0xFFFFFFFF);
                int border = Dark ? ColorRef(Border) : unchecked((int)0xFFFFFFFF);
                DwmSetWindowAttribute(form.Handle, 35, ref caption, sizeof(int));
                DwmSetWindowAttribute(form.Handle, 34, ref border, sizeof(int));
            }
            catch
            {
            }
        }

        private static int ColorRef(Color color)
        {
            return color.R | (color.G << 8) | (color.B << 16);
        }

        public static void ApplyTheme(Control root)
        {
            if (root == null) return;
            ApplyThemeToControl(root);
        }

        private static void ApplyThemeToControl(Control c)
        {
            if (c == null) return;
            if (c is PopupForm) return; // PopupForm handles itself
            if (c is LinkLabel)
            {
                LinkLabel link = (LinkLabel)c;
                link.LinkColor = Dark ? Color.FromArgb(120, 210, 160) : Color.FromArgb(30, 130, 80);
                link.ActiveLinkColor = Accent;
                link.VisitedLinkColor = link.LinkColor;
                link.BackColor = Color.Transparent;
            }
            else if (c is ThemedButton)
            {
                ((ThemedButton)c).ApplyTheme();
            }
            else if (c is Button)
            {
                Button b = (Button)c;
                // keep FlatStyle as-is; only style standard buttons lightly
                if (b.FlatStyle == FlatStyle.Standard || b.FlatStyle == FlatStyle.System)
                {
                    b.BackColor = Surface;
                    b.ForeColor = Text;
                }
            }
            else if (c is ThemedInputHost)
            {
                ((ThemedInputHost)c).ApplyTheme();
            }
            else if (c is TextBox || c is NumericUpDown)
            {
                c.BackColor = Dark ? Color.FromArgb(45, 45, 45) : Color.White;
                c.ForeColor = Text;
            }
            else if (c is DataGridView)
            {
                StyleGrid((DataGridView)c);
            }
            else if (c is TabControl)
            {
                TabControl tc = (TabControl)c;
                tc.BackColor = Bg;
                tc.ForeColor = Text;
                foreach (TabPage tp in tc.TabPages)
                {
                    tp.BackColor = Bg;
                    tp.ForeColor = Text;
                }
            }
            else if (c is ThemedGroupBox)
            {
                ((ThemedGroupBox)c).ApplyTheme();
            }
            else if (c is GroupBox)
            {
                c.BackColor = Bg;
                c.ForeColor = Text;
            }
            else if (c is Label)
            {
                Label l = (Label)c;
                if (l.ForeColor != Warning && l.ForeColor != Danger && l.ForeColor != Accent && l.ForeColor != AccentPaused)
                {
                    // preserve gray-text hints by heuristic
                    if (l.ForeColor == SystemColors.GrayText || l.ForeColor == SubText || l.ForeColor.R == 160 || l.ForeColor.R == 100)
                    {
                        l.ForeColor = SubText;
                    }
                    else
                    {
                        l.ForeColor = Text;
                    }
                }
                l.BackColor = Color.Transparent;
            }
            else if (c is CheckBox || c is RadioButton)
            {
                c.ForeColor = Text;
                c.BackColor = Color.Transparent;
            }
            else if (c is Panel || c is FlowLayoutPanel || c is TableLayoutPanel)
            {
                // Panels are layout surfaces, not colored content: force the current
                // background so a live theme switch cannot leave old light panels behind.
                c.BackColor = Bg;
                c.ForeColor = Text;
            }
            else if (c is Form)
            {
                c.BackColor = Bg;
                c.ForeColor = Text;
                ApplyWindowTheme((Form)c);
            }

            foreach (Control child in c.Controls)
            {
                ApplyThemeToControl(child);
            }
        }

        private static void StyleGrid(DataGridView grid)
        {
            grid.BackgroundColor = Dark ? Color.FromArgb(40, 40, 40) : SystemColors.Window;
            grid.DefaultCellStyle.BackColor = Dark ? Color.FromArgb(45, 45, 45) : SystemColors.Window;
            grid.DefaultCellStyle.ForeColor = Text;
            grid.DefaultCellStyle.SelectionBackColor = Dark ? Color.FromArgb(70, 70, 70) : SystemColors.Highlight;
            grid.DefaultCellStyle.SelectionForeColor = Dark ? Text : SystemColors.HighlightText;
            grid.ColumnHeadersDefaultCellStyle.BackColor = Dark ? Color.FromArgb(55, 55, 55) : SystemColors.Control;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Text;
            grid.EnableHeadersVisualStyles = !Dark;
            grid.GridColor = Border;
            grid.BorderStyle = BorderStyle.None;
            grid.CellBorderStyle = DataGridViewCellBorderStyle.Single;
            grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
            grid.RowHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
            grid.AdvancedCellBorderStyle.All = DataGridViewAdvancedCellBorderStyle.Single;
            grid.AdvancedColumnHeadersBorderStyle.All = DataGridViewAdvancedCellBorderStyle.Single;
            grid.AdvancedRowHeadersBorderStyle.All = DataGridViewAdvancedCellBorderStyle.Single;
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
            GlyphButtonControl button = new GlyphButtonControl();
            button.Text = glyph;
            button.Font = GlyphFont(primary ? 15f : 12.5f);
            button.Size = new Size(primary ? 46 : 36, primary ? 40 : 34);
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 0;
            button.UseVisualStyleBackColor = false;
            button.TabStop = false;
            button.Cursor = Cursors.Hand;
            ApplyGlyphButtonStyle(button, primary);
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

        public static void ApplyGlyphButtonStyle(Button button, bool primary)
        {
            if (button == null) return;
            Color normal = primary ? Accent : Surface;
            Color foreground = primary ? Color.White : Text;
            Color hover = primary ? Color.FromArgb(46, 190, 108) : SurfaceHover;
            Color pressed = primary ? Color.FromArgb(33, 150, 83) : Border;
            button.BackColor = normal;
            button.ForeColor = foreground;
            button.FlatAppearance.MouseOverBackColor = hover;
            button.FlatAppearance.MouseDownBackColor = pressed;

            GlyphButtonControl glyph = button as GlyphButtonControl;
            if (glyph != null)
            {
                glyph.ApplyPalette(normal, foreground, hover, pressed);
            }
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

    public class ThemedTabControl : TabControl
    {
        public ThemedTabControl()
        {
            DrawMode = TabDrawMode.OwnerDrawFixed;
            SizeMode = TabSizeMode.Normal;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            DrawTab(e.Graphics, e.Index);
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == 0x000F && !IsDisposed && IsHandleCreated)
            {
                try
                {
                    using (Graphics g = Graphics.FromHwnd(Handle))
                    {
                        PaintChrome(g);
                    }
                }
                catch
                {
                }
            }
        }

        private void PaintChrome(Graphics g)
        {
            if (Width <= 0 || Height <= 0)
            {
                return;
            }

            Rectangle display = DisplayRectangle;
            // Header strip background and any gap above/around tabs.
            Rectangle header = new Rectangle(0, 0, Width, Math.Max(0, display.Top));
            using (SolidBrush brush = new SolidBrush(Ui.Bg))
            {
                g.FillRectangle(brush, header);
                g.FillRectangle(brush, 0, 0, Math.Max(0, display.Left), Height);
                g.FillRectangle(brush, Math.Max(0, display.Right), 0, Math.Max(0, Width - display.Right), Height);
                g.FillRectangle(brush, 0, Math.Max(0, display.Bottom), Width, Math.Max(0, Height - display.Bottom));
            }

            for (int i = 0; i < TabCount; i++)
            {
                DrawTab(g, i);
            }

            Rectangle border = new Rectangle(display.X - 1, display.Y - 1,
                Math.Max(0, display.Width + 1), Math.Max(0, display.Height + 1));
            if (border.Width > 0 && border.Height > 0)
            {
                using (Pen pen = new Pen(Ui.Border))
                {
                    g.DrawRectangle(pen, border);
                }
            }
        }

        private void DrawTab(Graphics g, int index)
        {
            if (index < 0 || index >= TabCount)
            {
                return;
            }

            Rectangle bounds = GetTabRect(index);
            bool selected = SelectedIndex == index;
            Rectangle tabRect = selected
                ? new Rectangle(bounds.X - 2, bounds.Y - 2, bounds.Width + 4, bounds.Height + 3)
                : new Rectangle(bounds.X, bounds.Y + 2, bounds.Width, bounds.Height - 1);

            using (SolidBrush brush = new SolidBrush(Ui.Bg))
            {
                g.FillRectangle(brush, tabRect);
            }

            using (Pen pen = new Pen(Ui.Border))
            {
                if (selected)
                {
                    g.DrawLine(pen, tabRect.Left, tabRect.Bottom - 1, tabRect.Left, tabRect.Top + 2);
                    g.DrawLine(pen, tabRect.Left, tabRect.Top + 2, tabRect.Left + 2, tabRect.Top);
                    g.DrawLine(pen, tabRect.Left + 2, tabRect.Top, tabRect.Right - 3, tabRect.Top);
                    g.DrawLine(pen, tabRect.Right - 3, tabRect.Top, tabRect.Right - 1, tabRect.Top + 2);
                    g.DrawLine(pen, tabRect.Right - 1, tabRect.Top + 2, tabRect.Right - 1, tabRect.Bottom - 1);
                    using (Pen erase = new Pen(Ui.Bg))
                    {
                        g.DrawLine(erase, tabRect.Left + 1, tabRect.Bottom - 1, tabRect.Right - 2, tabRect.Bottom - 1);
                    }
                }
                else
                {
                    g.DrawRectangle(pen, tabRect.X, tabRect.Y, tabRect.Width - 1, tabRect.Height - 1);
                }
            }

            Color fore = selected ? Ui.Text : Ui.SubText;
            TextRenderer.DrawText(g, TabPages[index].Text, Font, bounds, fore,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }
    }

    public class ThemedMenuRenderer : ToolStripProfessionalRenderer
    {
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            using (SolidBrush brush = new SolidBrush(Ui.Surface))
            {
                e.Graphics.FillRectangle(brush, e.AffectedBounds);
            }
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            Rectangle bounds = e.AffectedBounds;
            if (bounds.Width <= 1 || bounds.Height <= 1)
            {
                return;
            }
            using (Pen pen = new Pen(Ui.Border))
            {
                e.Graphics.DrawRectangle(pen,
                    bounds.X, bounds.Y, bounds.Width - 1, bounds.Height - 1);
            }
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            Color back = e.Item.Enabled && e.Item.Selected ? Ui.SurfaceHover : Ui.Surface;
            using (SolidBrush brush = new SolidBrush(back))
            {
                e.Graphics.FillRectangle(brush, new Rectangle(Point.Empty, e.Item.Size));
            }
        }

        protected override void OnRenderDropDownButtonBackground(ToolStripItemRenderEventArgs e)
        {
            OnRenderMenuItemBackground(e);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            Color fore = e.Item.Enabled ? Ui.Text : Ui.DisabledGlyph;
            TextRenderer.DrawText(e.Graphics, e.Text, e.Item.Font, e.TextRectangle,
                fore, e.TextFormat);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            Rectangle r = e.Item.Bounds;
            using (Pen pen = new Pen(Ui.Border))
            {
                if (e.Vertical)
                {
                    int x = r.X + r.Width / 2;
                    e.Graphics.DrawLine(pen, x, r.Top + 4, x, r.Bottom - 4);
                }
                else
                {
                    int y = r.Y + r.Height / 2;
                    e.Graphics.DrawLine(pen, r.Left + 4, y, r.Right - 4, y);
                }
            }
        }

        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e)
        {
            using (SolidBrush brush = new SolidBrush(Ui.Surface))
            {
                e.Graphics.FillRectangle(brush, e.AffectedBounds);
            }
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            ToolStripMenuItem item = e.Item as ToolStripMenuItem;
            if (item == null || !item.Checked)
            {
                return;
            }

            Rectangle source = e.ImageRectangle;
            Rectangle rect = source.Width > 0 && source.Height > 0
                ? source
                : new Rectangle(4,
                    e.Item.ContentRectangle.Top +
                    Math.Max(0, (e.Item.ContentRectangle.Height - 12) / 2), 12, 12);
            using (Pen pen = new Pen(item.Enabled ? Ui.Accent : Ui.DisabledGlyph, 2f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                e.Graphics.DrawLines(pen, new Point[]
                {
                    new Point(rect.Left, rect.Top + 6),
                    new Point(rect.Left + 4, rect.Top + 10),
                    new Point(rect.Right, rect.Top + 1)
                });
            }
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            Rectangle r = e.ArrowRectangle;
            if (r.Width <= 0 || r.Height <= 0)
            {
                r = new Rectangle(e.Item.Bounds.Right - 18, e.Item.Bounds.Top,
                    14, e.Item.Bounds.Height);
            }
            using (Pen pen = new Pen(e.Item.Enabled ? Ui.Text : Ui.DisabledGlyph))
            {
                int cx = r.X + r.Width / 2;
                int cy = r.Y + r.Height / 2;
                if (e.Direction == ArrowDirection.Right)
                {
                    e.Graphics.DrawLines(pen, new Point[]
                    {
                        new Point(cx - 2, cy - 4), new Point(cx + 2, cy),
                        new Point(cx - 2, cy + 4)
                    });
                }
                else if (e.Direction == ArrowDirection.Down)
                {
                    e.Graphics.DrawLines(pen, new Point[]
                    {
                        new Point(cx - 4, cy - 2), new Point(cx, cy + 2),
                        new Point(cx + 4, cy - 2)
                    });
                }
                else if (e.Direction == ArrowDirection.Up)
                {
                    e.Graphics.DrawLines(pen, new Point[]
                    {
                        new Point(cx - 4, cy + 2), new Point(cx, cy - 2),
                        new Point(cx + 4, cy + 2)
                    });
                }
                else
                {
                    e.Graphics.DrawLines(pen, new Point[]
                    {
                        new Point(cx + 2, cy - 4), new Point(cx - 2, cy),
                        new Point(cx + 2, cy + 4)
                    });
                }
            }
        }
    }

    public class ThemedDataGridView : DataGridView
    {
        public ThemedDataGridView()
        {
            BorderStyle = BorderStyle.None;
            SetStyle(ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (Width > 1 && Height > 1)
            {
                using (Pen pen = new Pen(Ui.Border))
                {
                    e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
                }
            }
        }
    }

    // A thin 1px border is drawn by the host panel. The native TextBox keeps
    // drawing its own text/caret, so no character is lost or repainted incorrectly.
    public class ThemedInputHost : Panel
    {
        private readonly Control _content;
        private bool _focused;

        protected ThemedInputHost(Control content)
        {
            if (content == null) throw new ArgumentNullException("content");
            _content = content;
            BorderStyle = BorderStyle.None;
            Padding = new Padding(1);
            BackColor = Ui.Surface;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            _content.Dock = DockStyle.Fill;
            _content.Enter += delegate { _focused = true; Invalidate(); };
            _content.Leave += delegate { _focused = false; Invalidate(); };
            Controls.Add(_content);
        }

        public Control Content
        {
            get { return _content; }
        }

        public new string Text
        {
            get { return _content.Text; }
            set { _content.Text = value; }
        }

        public new bool Focus()
        {
            return _content.Focus();
        }

        public void ApplyTheme()
        {
            BackColor = Ui.Surface;
            _content.BackColor = Ui.Dark ? Color.FromArgb(45, 45, 45) : Color.White;
            _content.ForeColor = Ui.Text;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (Width > 1 && Height > 1)
            {
                using (Pen pen = new Pen(_focused ? Ui.Accent : Ui.Border))
                {
                    e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
                }
            }
        }
    }

    public class ThemedTextBoxHost : ThemedInputHost
    {
        public ThemedTextBoxHost()
            : base(new TextBox())
        {
            TextBox.BorderStyle = BorderStyle.None;
            Height = 23;
            ApplyTheme();
        }

        public TextBox TextBox
        {
            get { return (TextBox)Content; }
        }
    }

    public class ThemedComboBox : ComboBox
    {
        public ThemedComboBox()
        {
            FlatStyle = FlatStyle.Flat;
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == 0x000F && !IsDisposed && IsHandleCreated &&
                Width > 2 && Height > 2)
            {
                try
                {
                    using (Graphics g = Graphics.FromHwnd(Handle))
                    {
                        // Cover the native flat border with the field background.
                        // The host panel draws the only visible 1px border.
                        using (SolidBrush brush = new SolidBrush(BackColor))
                        {
                            g.FillRectangle(brush, 0, 0, Width, 1);
                            g.FillRectangle(brush, 0, Height - 1, Width, 1);
                            g.FillRectangle(brush, 0, 0, 1, Height);
                            g.FillRectangle(brush, Width - 1, 0, 1, Height);
                        }
                    }
                }
                catch
                {
                }
            }
        }
    }

    public class ThemedComboBoxHost : ThemedInputHost
    {
        public ThemedComboBoxHost()
            : base(new ThemedComboBox())
        {
            Height = 23;
            ApplyTheme();
        }

        public ComboBox ComboBox
        {
            get { return (ComboBox)Content; }
        }

        public ComboBoxStyle DropDownStyle
        {
            get { return ComboBox.DropDownStyle; }
            set { ComboBox.DropDownStyle = value; }
        }

        public ComboBox.ObjectCollection Items
        {
            get { return ComboBox.Items; }
        }

        public int SelectedIndex
        {
            get { return ComboBox.SelectedIndex; }
            set { ComboBox.SelectedIndex = value; }
        }
    }

    public class ThemedGroupBox : GroupBox
    {
        public ThemedGroupBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            ApplyTheme();
        }

        public void ApplyTheme()
        {
            BackColor = Ui.Bg;
            ForeColor = Ui.Text;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);

            using (SolidBrush background = new SolidBrush(Ui.Bg))
            {
                e.Graphics.FillRectangle(background, ClientRectangle);
            }

            Size titleSize = TextRenderer.MeasureText(Text, Font);
            int titleX = 10;
            int titleHeight = Math.Max(titleSize.Height, 14);
            int lineTop = Math.Max(2, titleHeight / 2);

            using (SolidBrush background = new SolidBrush(Ui.Bg))
            {
                e.Graphics.FillRectangle(background,
                    new Rectangle(titleX - 2, 0, titleSize.Width + 6, titleHeight + 2));
            }

            using (Pen pen = new Pen(Ui.Border))
            {
                int right = Width - 1;
                int bottom = Height - 1;
                if (right > 0 && bottom > lineTop)
                {
                    int titleEnd = titleX + titleSize.Width + 4;
                    if (titleX > 0)
                    {
                        e.Graphics.DrawLine(pen, 0, lineTop, Math.Min(titleX - 2, right), lineTop);
                    }
                    if (titleEnd < right)
                    {
                        e.Graphics.DrawLine(pen, Math.Max(titleEnd, 0), lineTop, right, lineTop);
                    }
                    e.Graphics.DrawLine(pen, 0, lineTop, 0, bottom);
                    e.Graphics.DrawLine(pen, right, lineTop, right, bottom);
                    e.Graphics.DrawLine(pen, 0, bottom, right, bottom);
                }
            }

            TextRenderer.DrawText(e.Graphics, Text, Font, new Point(titleX, 0), Ui.Text,
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        }
    }

    public class ThemedButton : Button
    {
        private bool _hover;
        private bool _pressed;

        public ThemedButton()
        {
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            ApplyTheme();
        }

        public void ApplyTheme()
        {
            BackColor = Ui.Surface;
            ForeColor = Ui.Text;
            FlatAppearance.MouseOverBackColor = Ui.SurfaceHover;
            FlatAppearance.MouseDownBackColor = Ui.Border;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Color background = Ui.Surface;
            if (Enabled)
            {
                if (_pressed) background = Ui.Border;
                else if (_hover) background = Ui.SurfaceHover;
            }

            using (SolidBrush brush = new SolidBrush(background))
            {
                e.Graphics.FillRectangle(brush, ClientRectangle);
            }

            if (Width > 1 && Height > 1)
            {
                using (Pen pen = new Pen(Ui.Border))
                {
                    e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
                }
            }

            Color foreground = Enabled ? Ui.Text : Ui.DisabledGlyph;
            TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, foreground,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);

            if (Enabled && Focused)
            {
                Rectangle focus = Rectangle.Inflate(ClientRectangle, -3, -3);
                if (focus.Width > 0 && focus.Height > 0)
                {
                    ControlPaint.DrawFocusRectangle(e.Graphics, focus);
                }
            }
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = false;
            _pressed = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            if (Enabled && mevent.Button == MouseButtons.Left)
            {
                _pressed = true;
                Invalidate();
            }
            base.OnMouseDown(mevent);
        }

        protected override void OnMouseUp(MouseEventArgs mevent)
        {
            _pressed = false;
            Invalidate();
            base.OnMouseUp(mevent);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            if (!Enabled)
            {
                _hover = false;
                _pressed = false;
            }
            Invalidate();
            base.OnEnabledChanged(e);
        }
    }

    public class GlyphButtonControl : Button
    {
        private Color _normalBackColor;
        private Color _hoverBackColor;
        private Color _pressedBackColor;
        private bool _hover;
        private bool _pressed;

        public GlyphButtonControl()
        {
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        public void ApplyPalette(Color normal, Color foreground, Color hover, Color pressed)
        {
            _normalBackColor = normal;
            _hoverBackColor = hover;
            _pressedBackColor = pressed;
            ForeColor = foreground;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Color background = !Enabled
                ? _normalBackColor
                : (_pressed ? _pressedBackColor : (_hover ? _hoverBackColor : _normalBackColor));
            if (background.IsEmpty)
            {
                background = BackColor;
            }
            using (SolidBrush brush = new SolidBrush(background))
            {
                e.Graphics.FillRectangle(brush, ClientRectangle);
            }
            Color foreground = Enabled ? ForeColor : Ui.DisabledGlyph;
            TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, foreground,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = false;
            _pressed = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            if (mevent.Button == MouseButtons.Left)
            {
                _pressed = true;
                Invalidate();
            }
            base.OnMouseDown(mevent);
        }

        protected override void OnMouseUp(MouseEventArgs mevent)
        {
            _pressed = false;
            Invalidate();
            base.OnMouseUp(mevent);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            if (!Enabled)
            {
                _hover = false;
                _pressed = false;
            }
            Invalidate();
            base.OnEnabledChanged(e);
        }
    }
}
