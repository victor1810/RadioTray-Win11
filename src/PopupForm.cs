using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace RadioTrayWin11
{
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
        private TrackBar _volumeBar;
        private Label _volumeLabel;
        private StationListBox _list;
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
            BackColor = Ui.Bg;
            Padding = new Padding(14);
            DoubleBuffered = true;
            KeyPreview = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            this.MouseWheel += PopupMouseWheel;

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.BackColor = Ui.Bg;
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
            panel.BackColor = Ui.Bg;
            panel.ColumnCount = 1;
            panel.RowCount = 3;
            panel.Margin = new Padding(0);
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));

            Label station = Ui.Label(AppInfo.Name, 13f, true, Ui.Text);
            station.Font = Ui.SemiboldFont(13f);
            station.Dock = DockStyle.Fill;
            station.Margin = new Padding(0);

            Label title = Ui.Label("", 9.5f, false, Ui.SubText);
            title.Dock = DockStyle.Fill;
            title.Margin = new Padding(0);

            Label status = Ui.Label("Остановлено", 8.5f, false, Ui.SubText);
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
            panel.BackColor = Ui.Bg;
            panel.FlowDirection = FlowDirection.LeftToRight;
            panel.WrapContents = false;
            panel.Margin = new Padding(0);
            panel.Padding = new Padding(0, 6, 0, 0);

            _playButton = Ui.GlyphButton("\uE768", null, delegate { _app.TogglePlayPause(); }, true);
            _playButton.Margin = new Padding(0, 0, 8, 0);
            _stopButton = Ui.GlyphButton("\uE71A", null, delegate { _app.StopPlayback(); }, false);
            _stopButton.Margin = new Padding(0, 3, 8, 0);
            _copyButton = Ui.GlyphButton("\uE8C8", null, delegate { _app.CopyCurrentTitle(); }, false);
            _copyButton.Margin = new Padding(0, 3, 8, 0);
            _downloadButton = Ui.GlyphButton("\uE896", null, delegate { _app.DownloadCurrentTitle(); }, false);
            _downloadButton.Margin = new Padding(0, 3, 8, 0);
            _recordButton = Ui.GlyphButton("\uE7C8", null, delegate { _app.ToggleRecording(); }, false);
            _recordButton.Margin = new Padding(0, 3, 8, 0);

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
            panel.BackColor = Ui.Bg;
            panel.ColumnCount = 3;
            panel.RowCount = 1;
            panel.Margin = new Padding(0);
            panel.Padding = new Padding(0, 3, 0, 0);
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 38));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 44));

            _muteButton = Ui.GlyphButton("\uE767", null, delegate { _app.ToggleMute(); }, false);
            _muteButton.Size = new Size(34, 30);
            _muteButton.Dock = DockStyle.Fill;
            _muteButton.Margin = new Padding(0);

            _volumeBar = new TrackBar();
            _volumeBar.Minimum = 0;
            _volumeBar.Maximum = 100;
            _volumeBar.TickFrequency = 5;
            _volumeBar.SmallChange = 5;
            _volumeBar.LargeChange = 10;
            _volumeBar.TickStyle = TickStyle.None;
            _volumeBar.AutoSize = false;
            _volumeBar.Dock = DockStyle.Fill;
            _volumeBar.Height = 28;
            _volumeBar.BackColor = Ui.Bg;
            _volumeBar.Margin = new Padding(4, 2, 4, 2);
            _volumeBar.ValueChanged += delegate
            {
                if (!_updating)
                {
                    _app.SetVolume(_volumeBar.Value);
                }
            };

            _volumeLabel = Ui.Label("50%", 8.5f, false, Ui.SubText);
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
            panel.BackColor = Ui.Surface;
            panel.Margin = new Padding(0, 8, 0, 8);

            Label header = Ui.Label("Мои станции", 9f, false, Ui.SubText);
            header.Dock = DockStyle.Top;
            header.Height = 24;
            header.Padding = new Padding(8, 0, 0, 0);
            header.BackColor = Ui.Surface;

            _list = new StationListBox();
            _list.Dock = DockStyle.Fill;
            _list.BackColor = Ui.Surface;
            _list.ForeColor = Ui.Text;
            _list.BorderStyle = BorderStyle.None;
            _list.DrawMode = DrawMode.OwnerDrawFixed;
            _list.ItemHeight = 34;
            _list.IntegralHeight = false;
            _list.Margin = new Padding(0);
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

            _emptyLabel = Ui.Label("Список станций пуст.\nОткройте настройки и добавьте станции.", 9f, false, Ui.SubText);
            _emptyLabel.Dock = DockStyle.Fill;
            _emptyLabel.TextAlign = ContentAlignment.MiddleCenter;
            _emptyLabel.BackColor = Ui.Surface;
            _emptyLabel.Visible = false;

            panel.Controls.Add(_list);
            panel.Controls.Add(_emptyLabel);
            panel.Controls.Add(header);
            _emptyLabel.BringToFront();
            return panel;
        }

        private Control BuildFooter()
        {
            TableLayoutPanel panel = new TableLayoutPanel();
            panel.Dock = DockStyle.Fill;
            panel.BackColor = Ui.Bg;
            panel.ColumnCount = 3;
            panel.RowCount = 1;
            panel.Margin = new Padding(0);
            panel.Padding = new Padding(0, 4, 0, 0);
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33));

            LinkLabel settings = Ui.Link("Настройки", delegate { OpenSettings(false); });
            settings.Anchor = AnchorStyles.Left;
            LinkLabel search = Ui.Link("Поиск станций", delegate { OpenSettings(true); });
            search.Anchor = AnchorStyles.None;
            LinkLabel exit = Ui.Link("Выход", delegate { _app.ExitApp(); });
            exit.Anchor = AnchorStyles.Right;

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

        private void PopupMouseWheel(object sender, MouseEventArgs e)
        {
            if (_volumeBar == null) return;
            int step = _app.Settings.VolumeStep;
            int delta = e.Delta > 0 ? step : -step;
            _app.AdjustVolume(delta);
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

            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            bool current = IsCurrent(st);
            Color background = selected ? Ui.SurfaceHover : Ui.Surface;
            using (SolidBrush brush = new SolidBrush(background))
            {
                e.Graphics.FillRectangle(brush, e.Bounds);
            }

            if (current)
            {
                bool paused = _app.Player.State == PlaybackState.Paused;
                string glyph = paused ? "\uE769" : "\uE768";
                TextRenderer.DrawText(
                    e.Graphics,
                    glyph,
                    _listGlyph,
                    new Rectangle(e.Bounds.X + 7, e.Bounds.Y, 22, e.Bounds.Height),
                    Ui.Accent,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
            }

            Rectangle textBounds = new Rectangle(
                e.Bounds.X + 32,
                e.Bounds.Y,
                e.Bounds.Width - 42,
                e.Bounds.Height);
            TextRenderer.DrawText(
                e.Graphics,
                st.Name,
                current ? _listBold : _listFont,
                textBounds,
                current ? Ui.Accent : Ui.Text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis |
                TextFormatFlags.NoPrefix | TextFormatFlags.Left);

            using (Pen pen = new Pen(Ui.Border))
            {
                e.Graphics.DrawLine(pen, e.Bounds.Left + 8, e.Bounds.Bottom - 1,
                    e.Bounds.Right - 8, e.Bounds.Bottom - 1);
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
            BackColor = Ui.Bg;
            this.Invalidate();
            foreach (Control c in Controls)
            {
                ApplyThemeToControl(c);
            }
            if (_list != null)
            {
                _list.BackColor = Ui.Surface;
                _list.ForeColor = Ui.Text;
                _list.Invalidate();
            }
            if (_stationLabel != null) _stationLabel.ForeColor = Ui.Text;
            if (_titleLabel != null) _titleLabel.ForeColor = Ui.SubText;
            if (_statusLabel != null) _statusLabel.ForeColor = StateColor(_app.Player.State);
            Ui.ApplyGlyphButtonStyle(_playButton, true);
            Ui.ApplyGlyphButtonStyle(_stopButton, false);
            Ui.ApplyGlyphButtonStyle(_copyButton, false);
            Ui.ApplyGlyphButtonStyle(_downloadButton, false);
            Ui.ApplyGlyphButtonStyle(_recordButton, false);
            Ui.ApplyGlyphButtonStyle(_muteButton, false);
            if (_volumeBar != null) _volumeBar.BackColor = Ui.Bg;
            if (_volumeLabel != null) _volumeLabel.ForeColor = Ui.SubText;
            if (_emptyLabel != null) { _emptyLabel.BackColor = Ui.Surface; _emptyLabel.ForeColor = Ui.SubText; }
            RefreshPlayback();
        }

        private void ApplyThemeToControl(Control c)
        {
            if (c == null) return;
            if (c is LinkLabel)
            {
                LinkLabel link = (LinkLabel)c;
                link.LinkColor = Ui.Dark ? Color.FromArgb(120, 210, 160) : Color.FromArgb(30, 130, 80);
                link.ActiveLinkColor = Ui.Accent;
                link.VisitedLinkColor = link.LinkColor;
                link.BackColor = Color.Transparent;
            }
            else if (c is Button)
            {
                // glyph buttons styled explicitly
            }
            else if (c is TrackBar)
            {
                c.BackColor = Ui.Bg;
            }
            else if (c is Panel || c is FlowLayoutPanel || c is TableLayoutPanel)
            {
                if (c == _list.Parent)
                {
                    c.BackColor = Ui.Surface;
                }
                else
                {
                    c.BackColor = Ui.Bg;
                }
            }
            else if (c is Label)
            {
                Label l = (Label)c;
                if (l == _stationLabel) l.ForeColor = Ui.Text;
                else if (l == _titleLabel || l == _volumeLabel) l.ForeColor = Ui.SubText;
                else if (l == _statusLabel) l.ForeColor = StateColor(_app.Player.State);
                else if (l == _emptyLabel) { l.ForeColor = Ui.SubText; l.BackColor = Ui.Surface; }
                else if (l.Text == "Мои станции") { l.ForeColor = Ui.SubText; l.BackColor = Ui.Surface; }
                else l.ForeColor = Ui.SubText;
                if (l != _emptyLabel && l.Text != "Мои станции") l.BackColor = Color.Transparent;
            }
            foreach (Control child in c.Controls)
            {
                ApplyThemeToControl(child);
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
                _titleLabel.Text = string.IsNullOrEmpty(song) ? "Прямой эфир" : song;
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
                _recordButton.ForeColor = _app.IsRecording ? Ui.Danger : (_recordButton.Enabled ? Ui.Text : Ui.SubText);
                _tips.SetToolTip(_recordButton, _app.IsRecording ? "Остановить запись" : "Записать эфир в файл (ffmpeg)");

                _volumeBar.Value = _app.Player.Volume;
                _volumeLabel.Text = _app.Player.Volume + "%";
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
            _emptyLabel.Visible = empty;
            if (empty)
            {
                _emptyLabel.BringToFront();
            }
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
                    return Ui.Accent;
                case PlaybackState.Paused:
                    return Ui.AccentPaused;
                case PlaybackState.Loading:
                    return Ui.Warning;
                case PlaybackState.Error:
                    return Ui.Danger;
                default:
                    return Ui.SubText;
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
            using (GraphicsPath path = Ui.RoundPath(new Rectangle(0, 0, Width - 1, Height - 1), 14))
            using (Pen pen = new Pen(Ui.Border))
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.DrawPath(pen, path);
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

        private class StationListBox : ListBox
        {
            public StationListBox()
            {
                DoubleBuffered = true;
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            }
        }
    }
}
