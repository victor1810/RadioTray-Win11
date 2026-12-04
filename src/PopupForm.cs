using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace RadioTrayWin11
{
    /// <summary>
    /// Неоновая палитра главной панели. Следует за Ui.Dark, сохраняя тот же
    /// минималистичный стиль: неон только как акцент, без ярких заливок.
    /// </summary>
    internal static class PopupPalette
    {
        public static Color Bg { get { return Ui.Dark ? Color.FromArgb(11, 13, 17) : Color.FromArgb(242, 244, 248); } }
        public static Color Surface { get { return Ui.Dark ? Color.FromArgb(18, 21, 26) : Color.FromArgb(255, 255, 255); } }
        public static Color SurfaceHover { get { return Ui.Dark ? Color.FromArgb(27, 31, 38) : Color.FromArgb(235, 240, 246); } }
        public static Color Text { get { return Ui.Dark ? Color.FromArgb(232, 237, 243) : Color.FromArgb(28, 36, 48); } }
        public static Color SubText { get { return Ui.Dark ? Color.FromArgb(142, 152, 166) : Color.FromArgb(96, 108, 124); } }
        public static Color Border { get { return Ui.Dark ? Color.FromArgb(36, 43, 52) : Color.FromArgb(210, 218, 228); } }
        public static Color Divider { get { return Ui.Dark ? Color.FromArgb(38, 51, 62) : Color.FromArgb(214, 224, 235); } }
        public static Color Icon { get { return Ui.Dark ? Color.FromArgb(178, 187, 198) : Color.FromArgb(88, 100, 116); } }
        public static Color Disabled { get { return Ui.Dark ? Color.FromArgb(85, 94, 105) : Color.FromArgb(160, 170, 182); } }
        public static Color Cyan { get { return Ui.Dark ? Color.FromArgb(34, 211, 238) : Color.FromArgb(0, 163, 196); } }
        public static Color Purple { get { return Ui.Dark ? Color.FromArgb(168, 85, 247) : Color.FromArgb(124, 58, 237); } }
        public static Color Paused { get { return Ui.Dark ? Color.FromArgb(129, 140, 248) : Color.FromArgb(99, 102, 241); } }
        public static Color Warning { get { return Ui.Dark ? Color.FromArgb(240, 180, 41) : Color.FromArgb(217, 119, 6); } }
        public static Color Danger { get { return Ui.Dark ? Color.FromArgb(255, 82, 99) : Color.FromArgb(220, 38, 38); } }
    }

    public class PopupForm : Form
    {
        private readonly TrayApp _app;
        private Label _stationLabel;
        private Label _titleLabel;
        private Label _statusLabel;
        private Button _playButton;
        private Button _stopButton;
        private Button _copyButton;
        private Button _downloadButton;
        private Button _recordButton;
        private Button _muteButton;
        private NeonVolumeBar _volumeBar;
        private Label _volumeLabel;
        private StationListBox _list;
        private NeonVScrollBar _listScroll;
        private Panel _listHost;
        private Label _emptyLabel;
        private readonly ToolTip _tips;
        private readonly ContextMenuStrip _stationMenu;
        private readonly Font _listFont;
        private readonly Font _listBold;
        private readonly Font _listGlyph;
        private bool _updating;
        private int _shownAtTicks;

        public PopupForm(TrayApp app)
        {
            _app = app;
            _listFont = Ui.NormalFont(9.5f);
            _listBold = Ui.BoldFont(9.5f);
            _listGlyph = Ui.GlyphFont(9f);

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            Size = new Size(384, 556);
            BackColor = PopupPalette.Bg;
            Padding = new Padding(14);
            DoubleBuffered = true;
            KeyPreview = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            this.MouseWheel += PopupMouseWheel;

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.BackColor = PopupPalette.Bg;
            root.ColumnCount = 1;
            root.RowCount = 5;
            root.Margin = new Padding(0);
            root.Padding = new Padding(0);
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 84));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));

            root.Controls.Add(BuildHeader(), 0, 0);
            root.Controls.Add(BuildButtons(), 0, 1);
            root.Controls.Add(BuildVolume(), 0, 2);
            root.Controls.Add(BuildList(), 0, 3);
            root.Controls.Add(BuildFooter(), 0, 4);
            Controls.Add(root);

            _tips = new ToolTip();
            _tips.AutomaticDelay = 350;
            _tips.ReshowDelay = 100;
            _tips.SetToolTip(_stopButton, "Остановить");
            _tips.SetToolTip(_copyButton, "Скопировать название песни (Ctrl+C)");
            _tips.SetToolTip(_downloadButton, "Скачать текущую песню (yt-dlp)");
            _tips.SetToolTip(_recordButton, "Записать эфир в файл (ffmpeg)");
            _tips.SetToolTip(_muteButton, "Звук вкл/выкл (Ctrl+M)");
            _tips.SetToolTip(_stationLabel, "Прокрутите колесо, чтобы листать список станций");

            _stationMenu = new ContextMenuStrip();
            ToolStripMenuItem playItem = new ToolStripMenuItem("Включить");
            playItem.Click += delegate
            {
                Station st = _list.SelectedItem as Station;
                if (st != null)
                {
                    _app.PlayStation(st);
                }
            };
            ToolStripMenuItem removeItem = new ToolStripMenuItem("Удалить станцию");
            removeItem.Click += delegate { RemoveSelectedStation(); };
            _stationMenu.Items.Add(playItem);
            _stationMenu.Items.Add(new ToolStripSeparator());
            _stationMenu.Items.Add(removeItem);

            RefreshAll();
        }

        private Control BuildHeader()
        {
            TableLayoutPanel panel = new TableLayoutPanel();
            panel.Dock = DockStyle.Fill;
            panel.BackColor = PopupPalette.Bg;
            panel.ColumnCount = 1;
            panel.RowCount = 3;
            panel.Margin = new Padding(0);
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));

            WheelLabel station = new WheelLabel(this, WheelAction.ScrollStations);
            station.Text = AppInfo.Name;
            station.Font = Ui.SemiboldFont(13f);
            station.Dock = DockStyle.Fill;
            station.Margin = new Padding(0);
            station.Cursor = Cursors.Default;

            WheelLabel title = new WheelLabel(this, WheelAction.ScrollStations);
            title.Text = "";
            title.Font = Ui.NormalFont(9.5f);
            title.Dock = DockStyle.Fill;
            title.Margin = new Padding(0);
            title.Cursor = Cursors.Default;

            WheelLabel status = new WheelLabel(this, WheelAction.ScrollStations);
            status.Text = "Остановлено";
            status.Font = Ui.NormalFont(8.5f);
            status.Dock = DockStyle.Fill;
            status.Margin = new Padding(0);

            panel.Controls.Add(station, 0, 0);
            panel.Controls.Add(title, 0, 1);
            panel.Controls.Add(status, 0, 2);

            _stationLabel = station;
            _titleLabel = title;
            _statusLabel = status;
            return panel;
        }

        private Control BuildButtons()
        {
            FlowLayoutPanel panel = new FlowLayoutPanel();
            panel.Dock = DockStyle.Fill;
            panel.BackColor = PopupPalette.Bg;
            panel.FlowDirection = FlowDirection.LeftToRight;
            panel.WrapContents = false;
            panel.Margin = new Padding(0);
            panel.Padding = new Padding(2, 4, 0, 0);

            _playButton = new NeonGlyphButton("\uE768", 15f, new Size(48, 42),
                true, PopupPalette.Cyan, delegate { _app.TogglePlayPause(); });
            _playButton.Margin = new Padding(0, 0, 6, 0);
            _stopButton = new NeonGlyphButton("\uE71A", 15f, new Size(48, 42),
                true, PopupPalette.Cyan, delegate { _app.StopPlayback(); });
            _stopButton.Margin = new Padding(0, 0, 6, 0);
            _copyButton = new NeonGlyphButton("\uE8C8", 15f, new Size(48, 42),
                true, PopupPalette.Cyan, delegate { _app.CopyCurrentTitle(); });
            _copyButton.Margin = new Padding(0, 0, 6, 0);
            _downloadButton = new NeonGlyphButton("\uE896", 15f, new Size(48, 42),
                true, PopupPalette.Cyan, delegate { _app.DownloadCurrentTitle(); });
            _downloadButton.Margin = new Padding(0, 0, 6, 0);
            _recordButton = new NeonGlyphButton("\uE7C8", 15f, new Size(48, 42),
                true, PopupPalette.Cyan, delegate { _app.ToggleRecording(); });
            _recordButton.Margin = new Padding(0, 0, 6, 0);

            panel.Controls.Add(_playButton);
            panel.Controls.Add(_stopButton);
            panel.Controls.Add(_copyButton);
            panel.Controls.Add(_downloadButton);
            panel.Controls.Add(_recordButton);
            return panel;
        }

        private Control BuildVolume()
        {
            TableLayoutPanel panel = new TableLayoutPanel();
            panel.Dock = DockStyle.Fill;
            panel.BackColor = PopupPalette.Bg;
            panel.ColumnCount = 3;
            panel.RowCount = 1;
            panel.Margin = new Padding(0);
            panel.Padding = new Padding(0, 3, 0, 0);
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 40));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 44));

            _muteButton = new NeonGlyphButton("\uE767", 13f, new Size(40, 36),
                true, PopupPalette.Cyan, delegate { _app.ToggleMute(); });
            _muteButton.Dock = DockStyle.Fill;
            _muteButton.Margin = new Padding(0);

            _volumeBar = new NeonVolumeBar();
            _volumeBar.Dock = DockStyle.Fill;
            _volumeBar.Margin = new Padding(6, 2, 6, 2);
            _volumeBar.ValueChanged += delegate
            {
                if (!_updating)
                {
                    _app.SetVolume(_volumeBar.Value);
                }
            };

            _volumeLabel = Ui.Label("50%", 8.5f, false, PopupPalette.SubText);
            _volumeLabel.Dock = DockStyle.Fill;
            _volumeLabel.TextAlign = ContentAlignment.MiddleRight;
            _volumeLabel.Margin = new Padding(0);

            panel.Controls.Add(_muteButton, 0, 0);
            panel.Controls.Add(_volumeBar, 1, 0);
            panel.Controls.Add(_volumeLabel, 2, 0);
            return panel;
        }

        private Control BuildList()
        {
            Panel panel = new Panel();
            panel.Dock = DockStyle.Fill;
            panel.BackColor = PopupPalette.Surface;
            panel.Margin = new Padding(0, 8, 0, 8);

            Label header = Ui.Label("Мои станции", 9f, false, PopupPalette.SubText);
            header.Dock = DockStyle.Top;
            header.Height = 24;
            header.Padding = new Padding(8, 0, 0, 0);
            header.BackColor = PopupPalette.Surface;

            _listHost = new Panel();
            _listHost.Dock = DockStyle.Fill;
            _listHost.BackColor = PopupPalette.Surface;

            _list = new StationListBox();
            _list.Dock = DockStyle.Fill;
            _list.BackColor = PopupPalette.Surface;
            _list.ForeColor = PopupPalette.Text;
            _list.BorderStyle = BorderStyle.None;
            _list.DrawMode = DrawMode.OwnerDrawFixed;
            _list.ItemHeight = 34;
            _list.IntegralHeight = false;
            _list.Margin = new Padding(0);
            _list.ScrollAlwaysVisible = false;
            _list.DrawItem += DrawStationItem;
            _list.DoubleClick += delegate { PlaySelectedStation(); };
            _list.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter)
                {
                    PlaySelectedStation();
                    e.Handled = true;
                }
                else if (e.KeyCode == Keys.Delete)
                {
                    RemoveSelectedStation();
                    e.Handled = true;
                }
            };
            _list.MouseDown += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Right)
                {
                    int index = _list.IndexFromPoint(e.Location);
                    if (index >= 0)
                    {
                        _list.SelectedIndex = index;
                        _stationMenu.Show(_list, e.Location);
                    }
                }
            };
            _list.Resize += delegate { SyncListScroll(); };
            _list.SelectedIndexChanged += delegate { SyncListScroll(); };
            _list.ScrollChanged += delegate { SyncListScroll(); };

            _listScroll = new NeonVScrollBar();
            _listScroll.Dock = DockStyle.Right;
            _listScroll.Width = 8;
            _listScroll.Visible = false;
            _listScroll.ValueChanged += delegate
            {
                if (_list == null) return;
                int top = _listScroll.Value;
                if (top < 0) top = 0;
                if (top < _list.Items.Count)
                {
                    _list.TopIndex = top;
                }
            };

            _emptyLabel = Ui.Label("Список станций пуст.\nОткройте настройки и добавьте станции.", 9f, false, PopupPalette.SubText);
            _emptyLabel.Dock = DockStyle.Fill;
            _emptyLabel.TextAlign = ContentAlignment.MiddleCenter;
            _emptyLabel.BackColor = PopupPalette.Surface;
            _emptyLabel.Visible = false;

            _listHost.Controls.Add(_list);
            _listHost.Controls.Add(_listScroll);
            panel.Controls.Add(_listHost);
            panel.Controls.Add(_emptyLabel);
            panel.Controls.Add(header);
            _emptyLabel.BringToFront();
            return panel;
        }

        private Control BuildFooter()
        {
            TableLayoutPanel panel = new TableLayoutPanel();
            panel.Dock = DockStyle.Fill;
            panel.BackColor = PopupPalette.Bg;
            panel.ColumnCount = 3;
            panel.RowCount = 1;
            panel.Margin = new Padding(0);
            panel.Padding = new Padding(0, 4, 0, 0);
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33));

            LinkLabel settings = Ui.Link("Настройки", delegate { OpenSettings(false); });
            settings.Anchor = AnchorStyles.Left;
            StyleFooterLink(settings);
            LinkLabel search = Ui.Link("Поиск станций", delegate { OpenSettings(true); });
            search.Anchor = AnchorStyles.None;
            StyleFooterLink(search);
            LinkLabel exit = Ui.Link("Выход", delegate { _app.ExitApp(); });
            exit.Anchor = AnchorStyles.Right;
            StyleFooterLink(exit);

            panel.Controls.Add(settings, 0, 0);
            panel.Controls.Add(search, 1, 0);
            panel.Controls.Add(exit, 2, 0);
            return panel;
        }

        private void OpenSettings(bool searchTab)
        {
            Hide();
            _app.ShowSettings(searchTab);
        }

        private static void StyleFooterLink(LinkLabel link)
        {
            if (link == null) return;
            link.LinkColor = PopupPalette.SubText;
            link.ActiveLinkColor = PopupPalette.Cyan;
            link.VisitedLinkColor = PopupPalette.SubText;
            link.BackColor = Color.Transparent;
            link.MouseEnter += delegate { link.LinkColor = PopupPalette.Cyan; };
            link.MouseLeave += delegate { link.LinkColor = PopupPalette.SubText; };
        }

        private void PopupMouseWheel(object sender, MouseEventArgs e)
        {
            // Колесо меняет громкость только над полосой громкости.
            // Остальные области панели обрабатывают его сами (список/заголовок).
            if (_volumeBar == null || _volumeBar.IsDisposed) return;
            Point local = _volumeBar.PointToClient(Cursor.Position);
            if (!_volumeBar.ClientRectangle.Contains(local)) return;
            int step = _app.Settings.VolumeStep;
            int delta = e.Delta > 0 ? step : -step;
            _app.AdjustVolume(delta);
        }

        private void ScrollStationsByWheel(MouseEventArgs e)
        {
            ScrollStationsByDelta(e.Delta);
        }

        private void ScrollStationsByDelta(int delta)
        {
            if (_list == null || _list.Items.Count == 0) return;
            int direction = delta > 0 ? -1 : 1;
            int visible = Math.Max(1, _list.ClientSize.Height / Math.Max(1, _list.ItemHeight));
            int max = Math.Max(0, _list.Items.Count - visible);
            int top = _list.TopIndex + direction * 3;
            if (top < 0) top = 0;
            if (top > max) top = max;
            _list.TopIndex = top;
            SyncListScroll();
        }

        private void PlaySelectedStation()
        {
            Station st = _list.SelectedItem as Station;
            if (st != null)
            {
                _app.PlayStation(st);
            }
        }

        private void RemoveSelectedStation()
        {
            Station st = _list.SelectedItem as Station;
            if (st == null)
            {
                return;
            }
            DialogResult result = MessageBox.Show(
                "Удалить станцию «" + st.Name + "» из списка?",
                AppInfo.Name,
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (result == DialogResult.Yes)
            {
                _app.RemoveStation(st);
                RefreshAll();
            }
        }

        private void DrawStationItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _list.Items.Count)
            {
                return;
            }
            Station st = _list.Items[e.Index] as Station;
            if (st == null)
            {
                return;
            }

            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            bool current = IsCurrent(st);
            bool paused = current && _app.Player.State == PlaybackState.Paused;
            bool loading = current && _app.Player.State == PlaybackState.Loading;
            Color background = PopupPalette.Surface;
            if ((e.State & DrawItemState.Selected) == DrawItemState.Selected || current)
            {
                background = PopupPalette.SurfaceHover;
            }
            using (SolidBrush brush = new SolidBrush(background))
            {
                e.Graphics.FillRectangle(brush, e.Bounds);
            }

            if (current)
            {
                using (GraphicsPath glow = Ui.RoundPath(new Rectangle(
                    e.Bounds.X + 2, e.Bounds.Y + 2,
                    e.Bounds.Width - 4, e.Bounds.Height - 4), 8))
                using (Pen glowPen = new Pen(Color.FromArgb(Ui.Dark ? 128 : 90, PopupPalette.Cyan), 3f))
                {
                    glowPen.LineJoin = LineJoin.Round;
                    e.Graphics.DrawPath(glowPen, glow);
                }
                using (GraphicsPath glowInner = Ui.RoundPath(new Rectangle(
                    e.Bounds.X + 3, e.Bounds.Y + 3,
                    e.Bounds.Width - 6, e.Bounds.Height - 6), 8))
                using (Pen glowPen2 = new Pen(Color.FromArgb(Ui.Dark ? 70 : 55, PopupPalette.Purple), 2f))
                {
                    glowPen2.LineJoin = LineJoin.Round;
                    e.Graphics.DrawPath(glowPen2, glowInner);
                }
            }

            if (current)
            {
                string glyph = paused ? "\uE769" : (loading ? "\uE895" : "\uE768");
                Color glyphColor = paused ? PopupPalette.Paused : PopupPalette.Cyan;
                TextRenderer.DrawText(
                    e.Graphics,
                    glyph,
                    _listGlyph,
                    new Rectangle(e.Bounds.X + 7, e.Bounds.Y, 24, e.Bounds.Height),
                    glyphColor,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
            }

            Rectangle textBounds = new Rectangle(
                e.Bounds.X + 34,
                e.Bounds.Y,
                e.Bounds.Width - 44,
                e.Bounds.Height);
            Color textColor = current ? PopupPalette.Text : PopupPalette.SubText;
            TextRenderer.DrawText(
                e.Graphics,
                st.Name,
                current ? _listBold : _listFont,
                textBounds,
                textColor,
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis |
                TextFormatFlags.NoPrefix | TextFormatFlags.Left);

            using (Pen pen = new Pen(PopupPalette.Divider))
            {
                int y = e.Bounds.Bottom - 1;
                e.Graphics.DrawLine(pen, e.Bounds.Left + 10, y,
                    e.Bounds.Right - 10, y);
            }
        }

        private bool IsCurrent(Station st)
        {
            return st != null && !string.IsNullOrEmpty(st.Url) &&
                   string.Equals(st.Url, _app.Player.CurrentUrl, StringComparison.OrdinalIgnoreCase);
        }

        public void RefreshAll()
        {
            RefreshPlayback();
            RefreshStations();
        }

        public void ApplyTheme()
        {
            BackColor = PopupPalette.Bg;
            ApplyPaletteToControl(this);
            if (_list != null)
            {
                _list.BackColor = PopupPalette.Surface;
                _list.ForeColor = PopupPalette.Text;
                _list.Invalidate();
            }
            if (_listScroll != null)
            {
                _listScroll.BackColor = PopupPalette.Surface;
                _listScroll.Invalidate();
            }
            if (_emptyLabel != null)
            {
                _emptyLabel.BackColor = PopupPalette.Surface;
                _emptyLabel.ForeColor = PopupPalette.SubText;
            }
            RefreshPlayback();
            Invalidate(true);
        }

        private void ApplyPaletteToControl(Control c)
        {
            if (c == null) return;
            if (c is LinkLabel)
            {
                LinkLabel link = (LinkLabel)c;
                link.LinkColor = PopupPalette.SubText;
                link.ActiveLinkColor = PopupPalette.Cyan;
                link.VisitedLinkColor = PopupPalette.SubText;
                link.BackColor = Color.Transparent;
            }
            else if (c is NeonGlyphButton)
            {
                // styled by control itself
            }
            else if (c is NeonVolumeBar)
            {
                c.BackColor = PopupPalette.Bg;
            }
            else if (c is Panel || c is FlowLayoutPanel || c is TableLayoutPanel)
            {
                c.BackColor = (_list != null && c == _list.Parent)
                    ? PopupPalette.Surface
                    : PopupPalette.Bg;
            }
            else if (c is Label)
            {
                Label l = (Label)c;
                if (l == _stationLabel) l.ForeColor = PopupPalette.Text;
                else if (l == _titleLabel || l == _volumeLabel) l.ForeColor = PopupPalette.SubText;
                else if (l == _statusLabel) l.ForeColor = StateColor(_app.Player.State);
                else if (l == _emptyLabel) { l.ForeColor = PopupPalette.SubText; l.BackColor = PopupPalette.Surface; }
                else if (l.Text == "Мои станции") { l.ForeColor = PopupPalette.SubText; l.BackColor = PopupPalette.Surface; }
                else l.ForeColor = PopupPalette.SubText;
                if (l != _emptyLabel && l.Text != "Мои станции") l.BackColor = Color.Transparent;
            }
            foreach (Control child in c.Controls)
            {
                ApplyPaletteToControl(child);
            }
        }

        public void RefreshPlayback()
        {
            _updating = true;
            try
            {
                PlaybackState state = _app.Player.State;
                string station = _app.CurrentStationName;
                string song = _app.CurrentSongTitle;

                _stationLabel.Text = string.IsNullOrEmpty(station) ? AppInfo.Name : station;
                _stationLabel.ForeColor = PopupPalette.Text;
                _titleLabel.Text = string.IsNullOrEmpty(song) ? "Прямой эфир" : song;
                _titleLabel.ForeColor = PopupPalette.SubText;
                _statusLabel.Text = _app.StatusText;
                _statusLabel.ForeColor = StateColor(state);

                bool active = _app.Player.IsActive;
                _playButton.Text = (state == PlaybackState.Playing || state == PlaybackState.Loading)
                    ? "\uE769"
                    : "\uE768";
                if (state == PlaybackState.Loading)
                {
                    _playButton.Text = "\uE769";
                }
                _tips.SetToolTip(_playButton, active ? "Пауза" : "Играть");
                _stopButton.Enabled = active;
                _copyButton.Enabled = song.Length > 0;
                _downloadButton.Enabled = song.Length > 0;
                _recordButton.Enabled = active || _app.IsRecording;
                _recordButton.Text = _app.IsRecording ? "\uE73B" : "\uE7C8";
                NeonGlyphButton recBtn = _recordButton as NeonGlyphButton;
                if (recBtn != null)
                {
                    recBtn.SetNeonColor(_app.IsRecording ? PopupPalette.Danger : PopupPalette.Cyan);
                }
                _tips.SetToolTip(_recordButton, _app.IsRecording ? "Остановить запись" : "Записать эфир в файл (ffmpeg)");

                _volumeBar.Value = _app.Player.Volume;
                _volumeLabel.Text = _app.Player.Volume + "%";
                _volumeLabel.ForeColor = PopupPalette.SubText;
                _muteButton.Text = _app.Player.Muted ? "\uE74F" : "\uE767";
                _tips.SetToolTip(_muteButton, _app.Player.Muted ? "Включить звук" : "Выключить звук");

                _list.Invalidate();
            }
            finally
            {
                _updating = false;
            }
        }

        public void RefreshStations()
        {
            string currentUrl = _app.Player.CurrentUrl;
            List<Station> stations = _app.GetIncludedStations();

            _list.BeginUpdate();
            try
            {
                _list.Items.Clear();
                int currentIndex = -1;
                for (int i = 0; i < stations.Count; i++)
                {
                    Station st = stations[i];
                    _list.Items.Add(st);
                    if (currentIndex < 0 && currentUrl.Length > 0 &&
                        string.Equals(st.Url, currentUrl, StringComparison.OrdinalIgnoreCase))
                    {
                        currentIndex = i;
                    }
                }
                if (currentIndex >= 0)
                {
                    _list.SelectedIndex = currentIndex;
                }
                else if (_list.Items.Count > 0)
                {
                    _list.SelectedIndex = 0;
                }
            }
            finally
            {
                _list.EndUpdate();
            }

            bool empty = _list.Items.Count == 0;
            _list.Visible = !empty;
            if (_listScroll != null) _listScroll.Visible = !empty;
            _emptyLabel.Visible = empty;
            if (empty)
            {
                _emptyLabel.BringToFront();
            }
            SyncListScroll();
        }

        private void SyncListScroll()
        {
            if (_list == null || _listScroll == null || _list.IsDisposed || _listScroll.IsDisposed)
            {
                return;
            }
            int count = _list.Items.Count;
            int visible = Math.Max(1, _list.ClientSize.Height / Math.Max(1, _list.ItemHeight));
            int max = Math.Max(0, count - visible);
            _listScroll.Maximum = max;
            _listScroll.LargeChange = Math.Max(1, visible);
            int top = _list.TopIndex;
            if (top < 0) top = 0;
            if (top > max) top = max;
            _listScroll.Value = top;
            bool show = !(_emptyLabel != null && _emptyLabel.Visible) && max > 0;
            _listScroll.Visible = show;
        }

        public void AdjustVolumeFromWheel(int delta)
        {
            _app.AdjustVolume(delta > 0 ? _app.Settings.VolumeStep : -_app.Settings.VolumeStep);
        }

        private static Color StateColor(PlaybackState state)
        {
            switch (state)
            {
                case PlaybackState.Playing:
                    return PopupPalette.Cyan;
                case PlaybackState.Paused:
                    return PopupPalette.Paused;
                case PlaybackState.Loading:
                    return PopupPalette.Warning;
                case PlaybackState.Error:
                    return PopupPalette.Danger;
                default:
                    return PopupPalette.SubText;
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape)
            {
                Hide();
                return true;
            }
            if (keyData == Keys.Space && !_list.Focused)
            {
                _app.TogglePlayPause();
                return true;
            }
            if (keyData == (Keys.Control | Keys.Up))
            {
                _app.AdjustVolume(_app.Settings.VolumeStep);
                return true;
            }
            if (keyData == (Keys.Control | Keys.Down))
            {
                _app.AdjustVolume(-_app.Settings.VolumeStep);
                return true;
            }
            if (keyData == (Keys.Control | Keys.M))
            {
                _app.ToggleMute();
                return true;
            }
            if (keyData == (Keys.Control | Keys.C))
            {
                _app.CopyCurrentTitle();
                return true;
            }
            if (keyData == (Keys.Control | Keys.R))
            {
                _app.ToggleRecording();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            // Не прячем сразу после показа: клик по трею может дать Show+Deactivate.
            if (unchecked(Environment.TickCount - _shownAtTicks) < 250)
            {
                return;
            }
            Hide();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Visible)
            {
                _shownAtTicks = Environment.TickCount;
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Ui.RoundedRegion(this, 14);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle bounds = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = Ui.RoundPath(bounds, 14))
            {
                using (Pen glow = new Pen(Color.FromArgb(Ui.Dark ? 30 : 18, PopupPalette.Cyan), 3f))
                {
                    glow.LineJoin = LineJoin.Round;
                    e.Graphics.DrawPath(glow, path);
                }
                using (Pen pen = new Pen(PopupPalette.Border))
                {
                    e.Graphics.DrawPath(pen, path);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _tips.Dispose();
                _stationMenu.Dispose();
                _listFont.Dispose();
                _listBold.Dispose();
                _listGlyph.Dispose();
            }
            base.Dispose(disposing);
        }

        private enum WheelAction
        {
            None,
            ScrollStations
        }

        private class WheelLabel : Label
        {
            private const int WM_MOUSEWHEEL = 0x020A;
            private readonly WheelAction _action;
            private readonly PopupForm _owner;

            public WheelLabel(WheelAction action)
            {
                _action = action;
                _owner = null;
                SetStyle(ControlStyles.Selectable, false);
            }

            public WheelLabel(PopupForm owner, WheelAction action)
            {
                _owner = owner;
                _action = action;
                SetStyle(ControlStyles.Selectable, false);
            }

            protected override void WndProc(ref Message m)
            {
                // Не пускаем WM_MOUSEWHEEL дальше по родительской цепочке,
                // иначе сообщение дойдёт до формы и изменит громкость.
                if (m.Msg == WM_MOUSEWHEEL && _action == WheelAction.ScrollStations && _owner != null)
                {
                    int delta = unchecked((short)(((long)m.WParam) >> 16));
                    _owner.ScrollStationsByDelta(delta);
                    m.Result = IntPtr.Zero;
                    return;
                }
                base.WndProc(ref m);
            }
        }

        private class StationListBox : ListBox
        {
            private const int WS_VSCROLL = 0x00200000;
            private const int WM_VSCROLL = 0x0115;
            private const int WM_MOUSEWHEEL = 0x020A;
            private const int WM_KEYDOWN = 0x0100;
            public event EventHandler ScrollChanged;

            public StationListBox()
            {
                DoubleBuffered = true;
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            }

            protected override CreateParams CreateParams
            {
                get
                {
                    CreateParams cp = base.CreateParams;
                    cp.Style &= ~WS_VSCROLL;
                    return cp;
                }
            }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == WM_MOUSEWHEEL)
                {
                    int delta = unchecked((short)(((long)m.WParam) >> 16));
                    int direction = delta > 0 ? -1 : 1;
                    int visible = Math.Max(1, ClientSize.Height / Math.Max(1, ItemHeight));
                    int max = Math.Max(0, Items.Count - visible);
                    int top = TopIndex + direction * 3;
                    if (top < 0) top = 0;
                    if (top > max) top = max;
                    TopIndex = top;

                    EventHandler scrollHandler = ScrollChanged;
                    if (scrollHandler != null) scrollHandler(this, EventArgs.Empty);
                    m.Result = IntPtr.Zero;
                    return;
                }

                base.WndProc(ref m);
                if (m.Msg == WM_VSCROLL || m.Msg == WM_KEYDOWN)
                {
                    EventHandler handler = ScrollChanged;
                    if (handler != null) handler(this, EventArgs.Empty);
                }
            }
        }

        private class NeonVScrollBar : Control
        {
            private int _value;
            private int _maximum;
            private int _largeChange = 1;
            private bool _dragging;
            private int _dragOffset;
            public event EventHandler ValueChanged;

            public NeonVScrollBar()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                BackColor = PopupPalette.Surface;
                Cursor = Cursors.Hand;
                TabStop = false;
            }

            public int Maximum
            {
                get { return _maximum; }
                set { _maximum = Math.Max(0, value); if (_value > _maximum) _value = _maximum; Invalidate(); }
            }

            public int LargeChange
            {
                get { return _largeChange; }
                set { _largeChange = Math.Max(1, value); Invalidate(); }
            }

            public int Value
            {
                get { return _value; }
                set
                {
                    int v = Math.Max(0, Math.Min(_maximum, value));
                    if (_value == v) return;
                    _value = v;
                    Invalidate();
                    EventHandler handler = ValueChanged;
                    if (handler != null) handler(this, EventArgs.Empty);
                }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (SolidBrush bg = new SolidBrush(PopupPalette.Surface))
                {
                    e.Graphics.FillRectangle(bg, ClientRectangle);
                }
                if (_maximum <= 0 || Height <= 4) return;

                Rectangle thumb = GetThumbRect();
                Color c1 = Color.FromArgb(160, PopupPalette.Cyan);
                Color c2 = Color.FromArgb(160, PopupPalette.Purple);
                using (GraphicsPath path = Ui.RoundPath(thumb, 3))
                using (LinearGradientBrush brush = new LinearGradientBrush(thumb, c1, c2, LinearGradientMode.Vertical))
                {
                    e.Graphics.FillPath(brush, path);
                }
                using (GraphicsPath glowPath = Ui.RoundPath(new Rectangle(thumb.X - 1, thumb.Y, thumb.Width + 2, thumb.Height), 3))
                using (Pen glow = new Pen(Color.FromArgb(40, PopupPalette.Cyan), 2f))
                {
                    e.Graphics.DrawPath(glow, glowPath);
                }
            }

            private Rectangle GetThumbRect()
            {
                int trackH = Math.Max(1, Height - 4);
                int total = _maximum + _largeChange;
                int thumbH = Math.Max(18, (int)Math.Round(trackH * (_largeChange / (float)Math.Max(1, total))));
                if (thumbH > trackH) thumbH = trackH;
                int travel = Math.Max(1, trackH - thumbH);
                int y = 2 + (int)Math.Round(travel * (_value / (float)Math.Max(1, _maximum)));
                int w = Math.Max(4, Width - 4);
                return new Rectangle((Width - w) / 2, y, w, thumbH);
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left || _maximum <= 0) { base.OnMouseDown(e); return; }
                Rectangle thumb = GetThumbRect();
                if (thumb.Contains(e.Location))
                {
                    _dragging = true;
                    _dragOffset = e.Y - thumb.Y;
                    Capture = true;
                }
                else
                {
                    Value = e.Y < thumb.Y ? Value - _largeChange : Value + _largeChange;
                }
                base.OnMouseDown(e);
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                if (_dragging)
                {
                    int trackH = Math.Max(1, Height - 4);
                    int total = _maximum + _largeChange;
                    int thumbH = Math.Max(18, (int)Math.Round(trackH * (_largeChange / (float)Math.Max(1, total))));
                    int travel = Math.Max(1, trackH - thumbH);
                    int y = e.Y - _dragOffset - 2;
                    float ratio = y / (float)travel;
                    Value = (int)Math.Round(ratio * _maximum);
                }
                base.OnMouseMove(e);
            }

            protected override void OnMouseUp(MouseEventArgs e)
            {
                _dragging = false;
                Capture = false;
                base.OnMouseUp(e);
            }
        }

        private class NeonGlyphButton : Button
        {
            private readonly bool _primary;
            private Color _neon;
            private bool _hover;
            private bool _pressed;

            public NeonGlyphButton(string glyph, float fontSize, Size size,
                bool primary, Color neon, EventHandler onClick)
            {
                _primary = primary;
                _neon = neon;
                Text = glyph;
                Size = size;
                Font = Ui.GlyphFont(fontSize);
                FlatStyle = FlatStyle.Flat;
                FlatAppearance.BorderSize = 0;
                FlatAppearance.MouseOverBackColor = Color.Transparent;
                FlatAppearance.MouseDownBackColor = Color.Transparent;
                UseVisualStyleBackColor = false;
                TabStop = false;
                Cursor = Cursors.Hand;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                         ControlStyles.SupportsTransparentBackColor, true);
                BackColor = Color.Transparent;
                if (onClick != null)
                {
                    Click += onClick;
                }
            }

            public void SetNeonColor(Color color)
            {
                if (_neon == color) return;
                _neon = color;
                Invalidate();
            }

            protected override void OnPaintBackground(PaintEventArgs pevent)
            {
                // Фон рисуется в OnPaint, чтобы углы скруглённого контура не
                // оставляли артефакты цвета системного BackColor.
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                Color canvas = Parent != null ? Parent.BackColor : PopupPalette.Bg;
                e.Graphics.Clear(canvas);
                Rectangle r = new Rectangle(1, 1, Width - 2, Height - 2);
                Color neon = _neon.IsEmpty ? PopupPalette.Cyan : _neon;
                bool danger = neon.ToArgb() == PopupPalette.Danger.ToArgb();

                Color fill = PopupPalette.Bg;
                Color border = _primary ? neon : (Ui.Dark ? Color.FromArgb(110, 120, 132) : Color.FromArgb(150, 162, 178));
                Color foreground = _primary ? neon : PopupPalette.Icon;
                Color glow = Color.FromArgb(_primary ? (Ui.Dark ? 72 : 40) : (Ui.Dark ? 36 : 20), neon);

                if (!Enabled)
                {
                    border = Ui.Dark ? Color.FromArgb(60, 70, 82) : Color.FromArgb(190, 198, 208);
                    foreground = PopupPalette.Disabled;
                    glow = Color.Transparent;
                }
                else if (_pressed)
                {
                    fill = Ui.Dark ? Color.FromArgb(28, 34, 42) : Color.FromArgb(224, 232, 242);
                    border = Color.FromArgb(220, neon);
                    foreground = _primary ? Color.FromArgb(Ui.Dark ? 230 : 255, neon) : PopupPalette.Text;
                    glow = Color.FromArgb(Ui.Dark ? 92 : 55, neon);
                }
                else if (_hover)
                {
                    fill = Ui.Dark ? Color.FromArgb(22, 28, 36) : Color.FromArgb(232, 238, 246);
                    border = _primary ? Color.FromArgb(255, neon) : PopupPalette.Text;
                    foreground = _primary ? neon : PopupPalette.Text;
                    glow = Color.FromArgb(_primary ? (Ui.Dark ? 100 : 60) : (Ui.Dark ? 55 : 30), neon);
                }

                if (danger && Enabled && !_primary)
                {
                    border = Color.FromArgb(_hover || _pressed ? 230 : 150, neon);
                    foreground = _hover || _pressed ? neon : PopupPalette.Icon;
                    glow = Color.FromArgb(_hover || _pressed ? (Ui.Dark ? 70 : 40) : (Ui.Dark ? 24 : 14), neon);
                }

                using (GraphicsPath path = Ui.RoundPath(r, 10))
                {
                    using (SolidBrush brush = new SolidBrush(fill))
                    {
                        e.Graphics.FillPath(brush, path);
                    }
                    if (glow.A > 0)
                    {
                        using (Pen glowPen = new Pen(glow, _primary ? 3f : 2.2f))
                        {
                            glowPen.LineJoin = LineJoin.Round;
                            e.Graphics.DrawPath(glowPen, path);
                        }
                    }
                    using (Pen pen = new Pen(border, _primary ? 1.7f : 1f))
                    {
                        e.Graphics.DrawPath(pen, path);
                    }
                }

                TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, foreground,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            }

            protected override void OnMouseEnter(EventArgs e)
            {
                _hover = true; Invalidate(); base.OnMouseEnter(e);
            }
            protected override void OnMouseLeave(EventArgs e)
            {
                _hover = false; _pressed = false; Invalidate(); base.OnMouseLeave(e);
            }
            protected override void OnMouseDown(MouseEventArgs mevent)
            {
                if (mevent.Button == MouseButtons.Left) { _pressed = true; Invalidate(); }
                base.OnMouseDown(mevent);
            }
            protected override void OnMouseUp(MouseEventArgs mevent)
            {
                _pressed = false; Invalidate(); base.OnMouseUp(mevent);
            }
            protected override void OnEnabledChanged(EventArgs e)
            {
                if (!Enabled) { _hover = false; _pressed = false; }
                Invalidate(); base.OnEnabledChanged(e);
            }
        }

        private class NeonVolumeBar : Control
        {
            private int _value = 50;
            private bool _dragging;
            public event EventHandler ValueChanged;

            public NeonVolumeBar()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                         ControlStyles.Selectable, true);
                BackColor = PopupPalette.Bg;
                Minimum = 0;
                Maximum = 100;
                Cursor = Cursors.Hand;
                TabStop = false;
            }

            public int Minimum { get; set; }
            public int Maximum { get; set; }

            public int Value
            {
                get { return _value; }
                set
                {
                    int v = value;
                    if (v < Minimum) v = Minimum;
                    if (v > Maximum) v = Maximum;
                    if (_value == v) return;
                    _value = v;
                    Invalidate();
                    EventHandler handler = ValueChanged;
                    if (handler != null) handler(this, EventArgs.Empty);
                }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                int pad = 10;
                int cy = Height / 2;
                int trackHeight = 4;
                Rectangle track = new Rectangle(pad, cy - trackHeight / 2, Math.Max(1, Width - pad * 2), trackHeight);
                int radius = 2;

                using (GraphicsPath trackPath = Ui.RoundPath(track, radius))
                using (SolidBrush trackBrush = new SolidBrush(Ui.Dark ? Color.FromArgb(44, 52, 64) : Color.FromArgb(210, 218, 228)))
                {
                    e.Graphics.FillPath(trackBrush, trackPath);
                }

                float range = Math.Max(1, Maximum - Minimum);
                float ratio = (_value - Minimum) / range;
                int fillWidth = (int)Math.Round(track.Width * ratio);
                if (fillWidth > 0)
                {
                    Rectangle fill = new Rectangle(track.X, track.Y, fillWidth, track.Height);
                    using (GraphicsPath fillPath = Ui.RoundPath(new Rectangle(track.X, track.Y, Math.Max(radius * 2 + 1, fillWidth), track.Height), radius))
                    using (LinearGradientBrush fillBrush = new LinearGradientBrush(
                        new Rectangle(track.X, 0, Math.Max(1, track.Width), Height),
                        PopupPalette.Cyan, PopupPalette.Purple, LinearGradientMode.Horizontal))
                    {
                        e.Graphics.FillPath(fillBrush, fillPath);
                    }
                    using (Pen glow = new Pen(Color.FromArgb(Ui.Dark ? 55 : 35, PopupPalette.Cyan), 3f))
                    {
                        e.Graphics.DrawLine(glow, track.X + 1, cy, track.X + fillWidth, cy);
                    }
                }

                int thumbX = track.X + (int)Math.Round(track.Width * ratio);
                int thumbR = 6;
                Rectangle thumb = new Rectangle(thumbX - thumbR, cy - thumbR, thumbR * 2, thumbR * 2);
                using (SolidBrush glowBrush = new SolidBrush(Color.FromArgb(Ui.Dark ? 60 : 35, PopupPalette.Cyan)))
                {
                    e.Graphics.FillEllipse(glowBrush, thumb.X - 3, thumb.Y - 3, thumb.Width + 6, thumb.Height + 6);
                }
                using (SolidBrush thumbBrush = new SolidBrush(Ui.Dark ? Color.FromArgb(230, 242, 248) : Color.White))
                {
                    e.Graphics.FillEllipse(thumbBrush, thumb);
                }
                using (Pen ring = new Pen(Color.FromArgb(Ui.Dark ? 170 : 190, PopupPalette.Cyan), 1.5f))
                {
                    e.Graphics.DrawEllipse(ring, thumb);
                }
            }

            private void SetFromPoint(int x)
            {
                int pad = 10;
                int width = Math.Max(1, Width - pad * 2);
                float ratio = (x - pad) / (float)width;
                if (ratio < 0) ratio = 0;
                if (ratio > 1) ratio = 1;
                int v = Minimum + (int)Math.Round((Maximum - Minimum) * ratio);
                Value = v;
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left)
                {
                    _dragging = true;
                    Capture = true;
                    SetFromPoint(e.X);
                }
                base.OnMouseDown(e);
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                if (_dragging)
                {
                    SetFromPoint(e.X);
                }
                base.OnMouseMove(e);
            }

            protected override void OnMouseUp(MouseEventArgs e)
            {
                _dragging = false;
                Capture = false;
                base.OnMouseUp(e);
            }
        }
    }
}
