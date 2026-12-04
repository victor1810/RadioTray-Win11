using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RadioTrayWin11
{
    public class SettingsForm : Form
    {
        private readonly AppSettings _draft;
        private DataGridView _stationsGrid;
        private ThemedTextBoxHost _searchBox;
        private ThemedComboBoxHost _searchCountry;
        private ThemedComboBoxHost _searchGenre;
        private ThemedComboBoxHost _searchSort;
        private DataGridView _searchGrid;
        private Label _searchStatus;
        private Button _searchButton;
        private Button _addButton;
        private List<SearchResult> _allSearchResults;
        private bool _searchFacetsLoaded;
        private bool _updatingSearchFilters;
        private ThemedTabControl _tabs;
        private CheckBox _keepVolume;
        private NumericUpDown _initialVolume;
        private NumericUpDown _volumeStep;
        private CheckBox _showStation;
        private CheckBox _notifyTrack;
        private CheckBox _startWithWindows;
        private CheckBox _autoPlay;
        private CheckBox _checkUpdates;
        private ThemedComboBoxHost _themeMode;
        private CheckBox _globalHotkeys;
        private ThemedTextBoxHost _hkPlayPause;
        private ThemedTextBoxHost _hkStop;
        private ThemedTextBoxHost _hkVolUp;
        private ThemedTextBoxHost _hkVolDown;
        private ThemedTextBoxHost _hkShow;
        private ThemedTextBoxHost _ytDlpPath;
        private ThemedTextBoxHost _downloadDir;
        private ThemedTextBoxHost _proxyUrl;
        private ThemedComboBoxHost _searchSource;
        private Label _ytStatus;
        private Button _ytCheckButton;
        private Button _ytDownloadButton;
        private Button _ffmpegDownloadButton;
        private bool _searching;
        private bool _closing;

        public event Action<AppSettings> Saved;

        public SettingsForm(AppSettings source, bool openSearchTab)
        {
            _draft = source.Clone();
            Text = AppInfo.Name + " — настройки";
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(780, 620);
            MinimumSize = new Size(700, 520);
            Font = new Font("Segoe UI", 9f, FontStyle.Regular, GraphicsUnit.Point);
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96f, 96f);
            ShowInTaskbar = true;
            MaximizeBox = false;
            Icon = IconFactory.CreateAppIcon();

            _tabs = new ThemedTabControl();
            _tabs.Dock = DockStyle.Fill;
            _tabs.Padding = new Point(14, 6);

            TabPage stationsPage = new TabPage("Мои станции");
            stationsPage.Padding = new Padding(12);
            BuildStationsPage(stationsPage);
            _tabs.TabPages.Add(stationsPage);

            TabPage searchPage = new TabPage("Поиск станций");
            searchPage.Padding = new Padding(12);
            BuildSearchPage(searchPage);
            _tabs.TabPages.Add(searchPage);

            TabPage behaviorPage = new TabPage("Поведение");
            behaviorPage.Padding = new Padding(12);
            behaviorPage.AutoScroll = true;
            BuildBehaviorPage(behaviorPage);
            _tabs.TabPages.Add(behaviorPage);

            TabPage hotkeysPage = new TabPage("Горячие клавиши");
            hotkeysPage.Padding = new Padding(12);
            hotkeysPage.AutoScroll = true;
            BuildHotkeysPage(hotkeysPage);
            _tabs.TabPages.Add(hotkeysPage);

            TabPage youtubePage = new TabPage("Загрузка");
            youtubePage.Padding = new Padding(12);
            BuildYoutubePage(youtubePage);
            _tabs.TabPages.Add(youtubePage);

            Panel bottom = new Panel();
            bottom.Dock = DockStyle.Bottom;
            bottom.Height = 54;
            bottom.Padding = new Padding(0, 10, 12, 10);

            Button save = new ThemedButton();
            save.Text = "Сохранить";
            save.Size = new Size(108, 32);
            save.Click += delegate { ApplyChanges(true); };

            Button apply = new ThemedButton();
            apply.Text = "Применить";
            apply.Size = new Size(108, 32);
            apply.Click += delegate { ApplyChanges(false); };

            Button cancel = new ThemedButton();
            cancel.Text = "Отмена";
            cancel.Size = new Size(96, 32);
            cancel.Click += delegate { Close(); };

            FlowLayoutPanel bottomButtons = new FlowLayoutPanel();
            bottomButtons.Dock = DockStyle.Right;
            bottomButtons.Width = 342;
            bottomButtons.FlowDirection = FlowDirection.RightToLeft;
            bottomButtons.WrapContents = false;
            bottomButtons.Padding = new Padding(0);
            bottomButtons.Controls.Add(save);
            bottomButtons.Controls.Add(apply);
            bottomButtons.Controls.Add(cancel);
            bottom.Controls.Add(bottomButtons);

            Controls.Add(_tabs);
            Controls.Add(bottom);
            AcceptButton = save;
            CancelButton = cancel;
            _tabs.SelectedIndex = openSearchTab ? 1 : 0;
            Ui.AttachWindowTheme(this);
            Ui.ApplyTheme(this);
            Ui.ThemeChanged += OnThemeChanged;
        }

        private void OnThemeChanged()
        {
            if (IsDisposed || Disposing) return;
            try
            {
                if (InvokeRequired) { BeginInvoke(new Action(delegate { Ui.ApplyTheme(this); Invalidate(true); })); }
                else { Ui.ApplyTheme(this); Invalidate(true); }
            }
            catch { }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                try { Ui.ThemeChanged -= OnThemeChanged; } catch { }
                try
                {
                    Icon icon = Icon;
                    Icon = null;
                    if (icon != null) icon.Dispose();
                }
                catch { }
            }
            base.Dispose(disposing);
        }

        public void SelectTab(int index)
        {
            if (index >= 0 && index < _tabs.TabPages.Count)
            {
                _tabs.SelectedIndex = index;
            }
        }

        private void BuildStationsPage(TabPage page)
        {
            Label hint = new Label();
            hint.Dock = DockStyle.Top;
            hint.Height = 42;
            hint.Text = "Отметьте станции, которые должны отображаться в меню. " +
                        "Адрес — прямая ссылка на аудиопоток (MP3, AAC, OGG).";
            hint.ForeColor = SystemColors.GrayText;
            hint.TextAlign = ContentAlignment.MiddleLeft;

            Panel buttons = new Panel();
            buttons.Dock = DockStyle.Bottom;
            buttons.Height = 44;
            FlowLayoutPanel flow = new FlowLayoutPanel();
            flow.Dock = DockStyle.Fill;
            flow.FlowDirection = FlowDirection.LeftToRight;
            flow.WrapContents = false;
            flow.Padding = new Padding(0, 8, 0, 0);

            Button add = new ThemedButton();
            add.Text = "Добавить";
            add.Size = new Size(96, 28);
            add.Click += delegate { AddStationRow(); };

            Button remove = new ThemedButton();
            remove.Text = "Удалить";
            remove.Size = new Size(96, 28);
            remove.Click += delegate { RemoveStationRows(); };

            Button up = new ThemedButton();
            up.Text = "Вверх";
            up.Size = new Size(80, 28);
            up.Click += delegate { MoveStationRows(-1); };

            Button down = new ThemedButton();
            down.Text = "Вниз";
            down.Size = new Size(80, 28);
            down.Click += delegate { MoveStationRows(1); };

            Button reset = new ThemedButton();
            reset.Text = "Сбросить к стандартным";
            reset.Size = new Size(180, 28);
            reset.Click += delegate { ResetStations(); };

            flow.Controls.Add(add);
            flow.Controls.Add(remove);
            flow.Controls.Add(up);
            flow.Controls.Add(down);
            flow.Controls.Add(reset);
            buttons.Controls.Add(flow);

            _stationsGrid = new ThemedDataGridView();
            _stationsGrid.Dock = DockStyle.Fill;
            _stationsGrid.AllowUserToAddRows = false;
            _stationsGrid.AllowUserToDeleteRows = false;
            _stationsGrid.AllowUserToResizeRows = false;
            _stationsGrid.RowHeadersVisible = false;
            _stationsGrid.MultiSelect = true;
            _stationsGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _stationsGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            _stationsGrid.BackgroundColor = SystemColors.Window;
            _stationsGrid.BorderStyle = BorderStyle.FixedSingle;
            _stationsGrid.RowTemplate.Height = 28;

            DataGridViewCheckBoxColumn incColumn = new DataGridViewCheckBoxColumn();
            incColumn.HeaderText = "Вкл";
            incColumn.Name = "inc";
            incColumn.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            incColumn.Width = 44;
            incColumn.FillWeight = 1;

            DataGridViewTextBoxColumn nameColumn = new DataGridViewTextBoxColumn();
            nameColumn.HeaderText = "Название";
            nameColumn.Name = "name";
            nameColumn.FillWeight = 35;

            DataGridViewTextBoxColumn urlColumn = new DataGridViewTextBoxColumn();
            urlColumn.HeaderText = "Адрес потока";
            urlColumn.Name = "url";
            urlColumn.FillWeight = 65;

            _stationsGrid.Columns.Add(incColumn);
            _stationsGrid.Columns.Add(nameColumn);
            _stationsGrid.Columns.Add(urlColumn);

            foreach (Station st in _draft.Stations)
            {
                _stationsGrid.Rows.Add(st.Inc, st.Name, st.Url);
            }

            page.Controls.Add(_stationsGrid);
            page.Controls.Add(buttons);
            page.Controls.Add(hint);
        }

        private void BuildSearchPage(TabPage page)
        {
            _allSearchResults = new List<SearchResult>();

            Panel top = new Panel();
            top.Dock = DockStyle.Top;
            top.Height = 78;

            Label label = new Label();
            label.Text = "Название станции:";
            label.AutoSize = true;
            label.Location = new Point(0, 12);

            _searchBox = new ThemedTextBoxHost();
            _searchBox.Location = new Point(124, 8);
            _searchBox.Width = 420;
            _searchBox.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
            _searchBox.TextBox.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter)
                {
                    StartSearch();
                    e.SuppressKeyPress = true;
                }
            };

            _searchButton = new ThemedButton();
            _searchButton.Text = "Найти";
            _searchButton.Size = new Size(90, 27);
            _searchButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _searchButton.Location = new Point(page.ClientSize.Width - 90, 7);
            _searchButton.Click += delegate { StartSearch(); };

            Label countryLabel = new Label();
            countryLabel.Text = "Страна:";
            countryLabel.AutoSize = true;
            countryLabel.Location = new Point(0, 48);

            _searchCountry = new ThemedComboBoxHost();
            _searchCountry.Location = new Point(58, 44);
            _searchCountry.Width = 170;
            _searchCountry.DropDownStyle = ComboBoxStyle.DropDownList;
            _searchCountry.Items.Add("Все страны");
            _searchCountry.SelectedIndex = 0;
            _searchCountry.ComboBox.SelectedIndexChanged += delegate { if (!_updatingSearchFilters && !_searching) StartSearch(); };

            Label genreLabel = new Label();
            genreLabel.Text = "Жанр:";
            genreLabel.AutoSize = true;
            genreLabel.Location = new Point(238, 48);

            _searchGenre = new ThemedComboBoxHost();
            _searchGenre.Location = new Point(282, 44);
            _searchGenre.Width = 170;
            _searchGenre.DropDownStyle = ComboBoxStyle.DropDownList;
            _searchGenre.Items.Add("Все жанры");
            _searchGenre.SelectedIndex = 0;
            _searchGenre.ComboBox.SelectedIndexChanged += delegate { if (!_updatingSearchFilters && !_searching) StartSearch(); };

            Label sortLabel = new Label();
            sortLabel.Text = "Сортировка:";
            sortLabel.AutoSize = true;
            sortLabel.Location = new Point(462, 48);

            _searchSort = new ThemedComboBoxHost();
            _searchSort.Location = new Point(542, 44);
            _searchSort.Width = 150;
            _searchSort.DropDownStyle = ComboBoxStyle.DropDownList;
            _searchSort.Items.Add("По популярности");
            _searchSort.Items.Add("По алфавиту");
            _searchSort.SelectedIndex = 0;
            _searchSort.ComboBox.SelectedIndexChanged += delegate { if (!_updatingSearchFilters) ApplySearchFilters(); };

            top.Controls.Add(label);
            top.Controls.Add(_searchBox);
            top.Controls.Add(_searchButton);
            top.Controls.Add(countryLabel);
            top.Controls.Add(_searchCountry);
            top.Controls.Add(genreLabel);
            top.Controls.Add(_searchGenre);
            top.Controls.Add(sortLabel);
            top.Controls.Add(_searchSort);
            top.Resize += delegate
            {
                _searchBox.Width = Math.Max(160, top.Width - 124 - 110);
                _searchButton.Left = Math.Max(130, top.Width - 90);
                int available = Math.Max(300, top.Width - 542 - 10);
                _searchSort.Width = Math.Min(180, Math.Max(120, available));
            };

            _searchGrid = new ThemedDataGridView();
            _searchGrid.Dock = DockStyle.Fill;
            _searchGrid.ReadOnly = true;
            _searchGrid.AllowUserToAddRows = false;
            _searchGrid.AllowUserToDeleteRows = false;
            _searchGrid.AllowUserToResizeRows = false;
            _searchGrid.RowHeadersVisible = false;
            _searchGrid.MultiSelect = false;
            _searchGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _searchGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            _searchGrid.BackgroundColor = SystemColors.Window;
            _searchGrid.BorderStyle = BorderStyle.FixedSingle;
            _searchGrid.RowTemplate.Height = 28;
            _searchGrid.SelectionChanged += delegate { UpdateAddButton(); };
            _searchGrid.CellDoubleClick += delegate { AddSelectedSearchResult(); };

            AddSearchColumn("Название", 40);
            AddSearchColumn("Страна", 16);
            AddSearchColumn("Жанр", 28);
            AddSearchColumn("Битрейт", 8);
            AddSearchColumn("Кодек", 8);

            Panel bottom = new Panel();
            bottom.Dock = DockStyle.Bottom;
            bottom.Height = 46;

            _searchStatus = new Label();
            _searchStatus.Dock = DockStyle.Fill;
            _searchStatus.TextAlign = ContentAlignment.MiddleLeft;
            _searchStatus.ForeColor = SystemColors.GrayText;
            _searchStatus.Text = "Введите название, выберите фильтры и нажмите «Найти». Пустой запрос покажет популярные станции.";

            _addButton = new ThemedButton();
            _addButton.Text = "Добавить в мои станции";
            _addButton.Dock = DockStyle.Right;
            _addButton.Width = 196;
            _addButton.Enabled = false;
            _addButton.Click += delegate { AddSelectedSearchResult(); };

            bottom.Controls.Add(_searchStatus);
            bottom.Controls.Add(_addButton);

            page.Controls.Add(_searchGrid);
            page.Controls.Add(bottom);
            page.Controls.Add(top);
            EnsureSearchFacetsLoaded();
            top.HandleCreated += delegate
            {
                if (!_searching && (_allSearchResults == null || _allSearchResults.Count == 0))
                {
                    StartSearch();
                }
            };
        }

        private void EnsureSearchFacetsLoaded()
        {
            if (_searchFacetsLoaded) return;
            _searchFacetsLoaded = true;
            Task<Tuple<List<string>, List<string>>> task = Task.Factory.StartNew(delegate
            {
                List<string> countries = SearchService.GetCountries();
                List<string> tags = SearchService.GetTags();
                return new Tuple<List<string>, List<string>>(countries, tags);
            });
            task.ContinueWith(delegate(Task<Tuple<List<string>, List<string>>> completed)
            {
                if (IsDisposed || Disposing) return;
                if (completed.IsFaulted)
                {
                    _searchFacetsLoaded = false; // allow retry
                    Log.Write("Не удалось загрузить справочники стран/жанров: " + completed.Exception.GetBaseException());
                    // fallback: fill from already loaded results
                    _updatingSearchFilters = true;
                    try { PopulateSearchFilterOptions(_allSearchResults ?? new List<SearchResult>()); }
                    finally { _updatingSearchFilters = false; }
                    return;
                }
                Tuple<List<string>, List<string>> data = completed.Result;
                _updatingSearchFilters = true;
                try
                {
                    PopulateFilterCombo(_searchCountry, "Все страны", data.Item1 ?? new List<string>());
                    PopulateFilterCombo(_searchGenre, "Все жанры", data.Item2 ?? new List<string>());
                }
                finally
                {
                    _updatingSearchFilters = false;
                }
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private void AddSearchColumn(string title, int weight)
        {
            DataGridViewTextBoxColumn column = new DataGridViewTextBoxColumn();
            column.HeaderText = title;
            column.FillWeight = weight;
            column.SortMode = DataGridViewColumnSortMode.NotSortable;
            _searchGrid.Columns.Add(column);
        }

        private void BuildBehaviorPage(TabPage page)
        {
            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Top;
            root.AutoSize = true;
            root.ColumnCount = 1;
            root.RowCount = 3;
            root.Padding = new Padding(0);
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            GroupBox volumeGroup = new ThemedGroupBox();
            volumeGroup.Text = "Громкость";
            volumeGroup.AutoSize = true;
            volumeGroup.Dock = DockStyle.Fill;
            volumeGroup.Padding = new Padding(12, 8, 12, 12);

            TableLayoutPanel volumeLayout = new TableLayoutPanel();
            volumeLayout.Dock = DockStyle.Top;
            volumeLayout.AutoSize = true;
            volumeLayout.ColumnCount = 2;
            volumeLayout.RowCount = 3;
            volumeLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
            volumeLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));

            _keepVolume = new CheckBox();
            _keepVolume.Text = "Запоминать громкость между сеансами";
            _keepVolume.AutoSize = true;
            _keepVolume.Checked = _draft.KeepVolume;
            volumeLayout.Controls.Add(_keepVolume, 0, 0);
            volumeLayout.SetColumnSpan(_keepVolume, 2);

            Label initialLabel = new Label();
            initialLabel.Text = "Начальная громкость:";
            initialLabel.AutoSize = true;
            initialLabel.Anchor = AnchorStyles.Left;
            _initialVolume = new NumericUpDown();
            _initialVolume.Minimum = 5;
            _initialVolume.Maximum = 100;
            _initialVolume.Increment = 5;
            _initialVolume.Value = Math.Max(5, Math.Min(100, _draft.InitialVolume));
            _initialVolume.Width = 80;
            volumeLayout.Controls.Add(initialLabel, 0, 1);
            volumeLayout.Controls.Add(_initialVolume, 1, 1);

            Label stepLabel = new Label();
            stepLabel.Text = "Шаг изменения громкости:";
            stepLabel.AutoSize = true;
            stepLabel.Anchor = AnchorStyles.Left;
            _volumeStep = new NumericUpDown();
            _volumeStep.Minimum = 1;
            _volumeStep.Maximum = 25;
            _volumeStep.Increment = 1;
            _volumeStep.Value = Math.Max(1, Math.Min(25, _draft.VolumeStep));
            _volumeStep.Width = 80;
            volumeLayout.Controls.Add(stepLabel, 0, 2);
            volumeLayout.Controls.Add(_volumeStep, 1, 2);

            volumeGroup.Controls.Add(volumeLayout);

            GroupBox interfaceGroup = new ThemedGroupBox();
            interfaceGroup.Text = "Интерфейс";
            interfaceGroup.AutoSize = true;
            interfaceGroup.Dock = DockStyle.Fill;
            interfaceGroup.Padding = new Padding(12, 8, 12, 12);

            FlowLayoutPanel interfaceLayout = new FlowLayoutPanel();
            interfaceLayout.Dock = DockStyle.Top;
            interfaceLayout.AutoSize = true;
            interfaceLayout.FlowDirection = FlowDirection.TopDown;
            interfaceLayout.WrapContents = false;

            _showStation = new CheckBox();
            _showStation.Text = "Показывать название станции в подсказке значка";
            _showStation.AutoSize = true;
            _showStation.Checked = _draft.ShowStationInTooltip;

            _notifyTrack = new CheckBox();
            _notifyTrack.Text = "Уведомлять о смене песни";
            _notifyTrack.AutoSize = true;
            _notifyTrack.Checked = _draft.NotifyOnTrackChange;

            _checkUpdates = new CheckBox();
            _checkUpdates.Text = "Проверять обновления при запуске";
            _checkUpdates.AutoSize = true;
            _checkUpdates.Checked = _draft.CheckForUpdates;

            FlowLayoutPanel themeRow = new FlowLayoutPanel();
            themeRow.AutoSize = true;
            themeRow.FlowDirection = FlowDirection.LeftToRight;
            themeRow.WrapContents = false;
            themeRow.Margin = new Padding(0, 6, 0, 0);
            Label themeLabel = new Label();
            themeLabel.Text = "Тема:";
            themeLabel.AutoSize = true;
            themeLabel.TextAlign = ContentAlignment.MiddleLeft;
            themeLabel.Padding = new Padding(0, 6, 6, 0);
            _themeMode = new ThemedComboBoxHost();
            _themeMode.DropDownStyle = ComboBoxStyle.DropDownList;
            _themeMode.Width = 180;
            _themeMode.Items.Add("Как в системе");
            _themeMode.Items.Add("Тёмная");
            _themeMode.Items.Add("Светлая");
            string tm = (_draft.ThemeMode ?? "system").ToLowerInvariant();
            _themeMode.SelectedIndex = tm == "dark" ? 1 : (tm == "light" ? 2 : 0);
            themeRow.Controls.Add(themeLabel);
            themeRow.Controls.Add(_themeMode);

            interfaceLayout.Controls.Add(_showStation);
            interfaceLayout.Controls.Add(_notifyTrack);
            interfaceLayout.Controls.Add(_checkUpdates);
            interfaceLayout.Controls.Add(themeRow);
            interfaceGroup.Controls.Add(interfaceLayout);

            GroupBox startupGroup = new ThemedGroupBox();
            startupGroup.Text = "Запуск";
            startupGroup.AutoSize = true;
            startupGroup.Dock = DockStyle.Fill;
            startupGroup.Padding = new Padding(12, 8, 12, 12);

            FlowLayoutPanel startupLayout = new FlowLayoutPanel();
            startupLayout.Dock = DockStyle.Top;
            startupLayout.AutoSize = true;
            startupLayout.FlowDirection = FlowDirection.TopDown;
            startupLayout.WrapContents = false;

            _startWithWindows = new CheckBox();
            _startWithWindows.Text = "Запускать вместе с Windows";
            _startWithWindows.AutoSize = true;
            _startWithWindows.Checked = _draft.StartWithWindows;

            _autoPlay = new CheckBox();
            _autoPlay.Text = "Автоматически включать последнюю станцию при запуске";
            _autoPlay.AutoSize = true;
            _autoPlay.Checked = _draft.AutoPlayLastStation;

            startupLayout.Controls.Add(_startWithWindows);
            startupLayout.Controls.Add(_autoPlay);
            startupGroup.Controls.Add(startupLayout);

            root.Controls.Add(volumeGroup, 0, 0);
            root.Controls.Add(interfaceGroup, 0, 1);
            root.Controls.Add(startupGroup, 0, 2);
            page.Controls.Add(root);
        }

        private void BuildHotkeysPage(TabPage page)
        {
            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Top;
            root.AutoSize = true;
            root.ColumnCount = 2;
            root.RowCount = 7;
            root.Padding = new Padding(0);
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 220));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            _globalHotkeys = new CheckBox();
            _globalHotkeys.Text = "Включить глобальные горячие клавиши (работают даже когда окно свёрнуто)";
            _globalHotkeys.AutoSize = true;
            _globalHotkeys.Checked = _draft.GlobalHotkeysEnabled;
            root.Controls.Add(_globalHotkeys, 0, 0);
            root.SetColumnSpan(_globalHotkeys, 2);

            Label hint = new Label();
            hint.AutoSize = true;
            hint.ForeColor = SystemColors.GrayText;
            hint.Text = "Формат: Ctrl+Alt+P, Ctrl+Alt+Up и т.п. Горячие клавиши применяются после сохранения.";
            hint.Margin = new Padding(0, 0, 0, 8);
            root.Controls.Add(hint, 0, 1);
            root.SetColumnSpan(hint, 2);

            _hkPlayPause = AddHotkeyRow(root, 2, "Играть/пауза:", _draft.HotkeyPlayPause);
            _hkStop = AddHotkeyRow(root, 3, "Стоп:", _draft.HotkeyStop);
            _hkVolUp = AddHotkeyRow(root, 4, "Громче:", _draft.HotkeyVolumeUp);
            _hkVolDown = AddHotkeyRow(root, 5, "Тише:", _draft.HotkeyVolumeDown);
            _hkShow = AddHotkeyRow(root, 6, "Показать панель:", _draft.HotkeyShowPopup);

            page.Controls.Add(root);
        }

        private ThemedTextBoxHost AddHotkeyRow(TableLayoutPanel root, int row, string labelText, string value)
        {
            Label label = new Label();
            label.Text = labelText;
            label.AutoSize = true;
            label.Anchor = AnchorStyles.Left;
            ThemedTextBoxHost box = new ThemedTextBoxHost();
            box.Text = value;
            box.Width = 180;
            root.Controls.Add(label, 0, row);
            root.Controls.Add(box, 1, row);
            return box;
        }

        private void BuildYoutubePage(TabPage page)
        {
            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Top;
            root.AutoSize = true;
            root.ColumnCount = 3;
            root.RowCount = 7;
            root.Padding = new Padding(0);
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100));

            Label hint = new Label();
            hint.AutoSize = false;
            hint.Height = 56;
            hint.Dock = DockStyle.Fill;
            hint.ForeColor = SystemColors.GrayText;
            hint.Text = "Кнопка «Скачать» в панели " + AppInfo.Name +
                        " ищет текущую песню через yt-dlp. " +
                        "YouTube в РФ часто недоступен — выберите источник Rutube. " +
                        "Для записи эфира и конвертации в mp3 нужен ffmpeg. " +
                        "Соблюдайте авторские права.";
            root.Controls.Add(hint, 0, 0);
            root.SetColumnSpan(hint, 3);

            Label ytLabel = new Label();
            ytLabel.Text = "Путь к yt-dlp:";
            ytLabel.AutoSize = true;
            ytLabel.Anchor = AnchorStyles.Left;
            _ytDlpPath = new ThemedTextBoxHost();
            _ytDlpPath.Text = _draft.YtDlpPath;
            _ytDlpPath.Dock = DockStyle.Fill;
            Button ytBrowse = new ThemedButton();
            ytBrowse.Text = "Обзор...";
            ytBrowse.Dock = DockStyle.Fill;
            ytBrowse.Click += delegate { BrowseYtDlp(); };
            root.Controls.Add(ytLabel, 0, 1);
            root.Controls.Add(_ytDlpPath, 1, 1);
            root.Controls.Add(ytBrowse, 2, 1);

            Label dirLabel = new Label();
            dirLabel.Text = "Папка загрузки:";
            dirLabel.AutoSize = true;
            dirLabel.Anchor = AnchorStyles.Left;
            _downloadDir = new ThemedTextBoxHost();
            _downloadDir.Text = _draft.DownloadDir;
            _downloadDir.Dock = DockStyle.Fill;
            Button dirBrowse = new ThemedButton();
            dirBrowse.Text = "Обзор...";
            dirBrowse.Dock = DockStyle.Fill;
            dirBrowse.Click += delegate { BrowseDownloadDir(); };
            root.Controls.Add(dirLabel, 0, 2);
            root.Controls.Add(_downloadDir, 1, 2);
            root.Controls.Add(dirBrowse, 2, 2);

            Label proxyLabel = new Label();
            proxyLabel.Text = "Прокси (http/socks5):";
            proxyLabel.AutoSize = true;
            proxyLabel.Anchor = AnchorStyles.Left;
            _proxyUrl = new ThemedTextBoxHost();
            _proxyUrl.Text = _draft.ProxyUrl;
            _proxyUrl.Dock = DockStyle.Fill;
            root.Controls.Add(proxyLabel, 0, 3);
            root.Controls.Add(_proxyUrl, 1, 3);
            root.SetColumnSpan(_proxyUrl, 2);

            Label sourceLabel = new Label();
            sourceLabel.Text = "Источник поиска:";
            sourceLabel.AutoSize = true;
            sourceLabel.Anchor = AnchorStyles.Left;
            _searchSource = new ThemedComboBoxHost();
            _searchSource.DropDownStyle = ComboBoxStyle.DropDownList;
            _searchSource.Width = 220;
            _searchSource.Items.Add("YouTube (нужен доступ)");
            _searchSource.Items.Add("Rutube (работает в РФ)");
            _searchSource.SelectedIndex = string.Equals(_draft.SearchSource, "rutube",
                StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            root.Controls.Add(sourceLabel, 0, 4);
            root.Controls.Add(_searchSource, 1, 4);

            _ytCheckButton = new ThemedButton();
            _ytCheckButton.Text = "Проверить yt-dlp";
            _ytCheckButton.Size = new Size(150, 28);
            _ytCheckButton.Click += delegate { CheckYtDlp(); };

            _ytDownloadButton = new ThemedButton();
            _ytDownloadButton.Text = "Скачать yt-dlp";
            _ytDownloadButton.Size = new Size(150, 28);
            _ytDownloadButton.Click += delegate { DownloadYtDlp(); };

            _ffmpegDownloadButton = new ThemedButton();
            _ffmpegDownloadButton.Text = "Скачать ffmpeg";
            _ffmpegDownloadButton.Size = new Size(150, 28);
            _ffmpegDownloadButton.Click += delegate { DownloadFfmpeg(); };

            FlowLayoutPanel ytButtons = new FlowLayoutPanel();
            ytButtons.AutoSize = true;
            ytButtons.WrapContents = false;
            ytButtons.Margin = new Padding(0, 4, 0, 0);
            ytButtons.Controls.Add(_ytCheckButton);
            ytButtons.Controls.Add(_ytDownloadButton);
            ytButtons.Controls.Add(_ffmpegDownloadButton);
            root.Controls.Add(ytButtons, 1, 5);
            root.SetColumnSpan(ytButtons, 2);

            _ytStatus = new Label();
            _ytStatus.AutoSize = true;
            _ytStatus.ForeColor = SystemColors.GrayText;
            _ytStatus.Text = "";
            root.Controls.Add(_ytStatus, 1, 6);

            page.Controls.Add(root);
        }

        private void AddStationRow()
        {
            int index = _stationsGrid.Rows.Add(true, "Новая станция", "");
            _stationsGrid.ClearSelection();
            _stationsGrid.Rows[index].Selected = true;
            _stationsGrid.CurrentCell = _stationsGrid.Rows[index].Cells[1];
            _stationsGrid.BeginEdit(true);
            _stationsGrid.FirstDisplayedScrollingRowIndex = index;
        }

        private void RemoveStationRows()
        {
            if (_stationsGrid.SelectedRows.Count == 0)
            {
                return;
            }
            List<int> indexes = new List<int>();
            foreach (DataGridViewRow row in _stationsGrid.SelectedRows)
            {
                if (!row.IsNewRow)
                {
                    indexes.Add(row.Index);
                }
            }
            indexes.Sort();
            for (int i = indexes.Count - 1; i >= 0; i--)
            {
                _stationsGrid.Rows.RemoveAt(indexes[i]);
            }
        }

        private void MoveStationRows(int direction)
        {
            if (_stationsGrid.SelectedRows.Count == 0)
            {
                return;
            }
            List<int> indexes = new List<int>();
            foreach (DataGridViewRow row in _stationsGrid.SelectedRows)
            {
                if (!row.IsNewRow)
                {
                    indexes.Add(row.Index);
                }
            }
            if (indexes.Count == 0)
            {
                return;
            }
            indexes.Sort();
            if (direction < 0 && indexes[0] <= 0)
            {
                return;
            }
            if (direction > 0 && indexes[indexes.Count - 1] >= _stationsGrid.Rows.Count - 1)
            {
                return;
            }

            // Снимаем выделение, чтобы при вставке не оставались лишние выбранные строки.
            _stationsGrid.ClearSelection();
            _stationsGrid.CurrentCell = null;

            if (direction > 0)
            {
                for (int i = indexes.Count - 1; i >= 0; i--)
                {
                    int index = indexes[i];
                    MoveOneRow(index, index + 1);
                    indexes[i] = index + 1;
                }
            }
            else
            {
                for (int i = 0; i < indexes.Count; i++)
                {
                    int index = indexes[i];
                    MoveOneRow(index, index - 1);
                    indexes[i] = index - 1;
                }
            }

            foreach (int idx in indexes)
            {
                if (idx >= 0 && idx < _stationsGrid.Rows.Count)
                {
                    _stationsGrid.Rows[idx].Selected = true;
                }
            }
            if (indexes.Count > 0)
            {
                int focus = indexes[0];
                if (focus >= 0 && focus < _stationsGrid.Rows.Count)
                {
                    _stationsGrid.CurrentCell = _stationsGrid.Rows[focus].Cells[1];
                    _stationsGrid.FirstDisplayedScrollingRowIndex = Math.Max(0, focus);
                }
            }
        }

        private void MoveOneRow(int from, int to)
        {
            DataGridViewRow row = _stationsGrid.Rows[from];
            object inc = row.Cells[0].Value;
            object name = row.Cells[1].Value;
            object url = row.Cells[2].Value;
            _stationsGrid.Rows.RemoveAt(from);
            _stationsGrid.Rows.Insert(to, inc, name, url);
        }

        private void ResetStations()
        {
            DialogResult result = MessageBox.Show(
                "Заменить текущий список станций стандартным?",
                AppInfo.Name,
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (result != DialogResult.Yes)
            {
                return;
            }
            _stationsGrid.Rows.Clear();
            foreach (Station st in AppSettings.CreateDefaultStations())
            {
                _stationsGrid.Rows.Add(st.Inc, st.Name, st.Url);
            }
        }

        private void StartSearch()
        {
            if (_searching)
            {
                return;
            }
            string query = _searchBox.Text.Trim();
            string country = GetSelectedFilter(_searchCountry, "Все страны");
            string genre = GetSelectedFilter(_searchGenre, "Все жанры");
            string order = _searchSort != null && _searchSort.SelectedIndex == 1 ? "name" : "clickcount";

            _searching = true;
            _searchButton.Enabled = false;
            _addButton.Enabled = false;
            _searchStatus.Text = "Поиск на Radio Browser...";
            Cursor = Cursors.WaitCursor;

            Task<List<SearchResult>> task = Task.Factory.StartNew(
                delegate { return SearchService.Search(query, country, genre, order); });

            task.ContinueWith(delegate(Task<List<SearchResult>> completed)
            {
                if (IsDisposed || Disposing)
                {
                    return;
                }
                Cursor = Cursors.Default;
                _searching = false;
                _searchButton.Enabled = true;

                if (completed.IsFaulted)
                {
                    Exception error = completed.Exception == null
                        ? new Exception("Неизвестная ошибка")
                        : completed.Exception.GetBaseException();
                    _searchStatus.Text = "Ошибка поиска: " + error.Message;
                    Log.Write("Ошибка поиска станций: " + error);
                    return;
                }

                _allSearchResults = completed.Result ?? new List<SearchResult>();
                PopulateSearchFilterOptions(_allSearchResults);
                ApplySearchFilters();
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private static string GetSelectedFilter(ThemedComboBoxHost host, string allLabel)
        {
            if (host == null || host.SelectedIndex <= 0) return "";
            string value = Convert.ToString(host.ComboBox.SelectedItem);
            if (string.IsNullOrEmpty(value) || string.Equals(value, allLabel, StringComparison.Ordinal))
            {
                return "";
            }
            return value;
        }

        private void PopulateSearchFilterOptions(List<SearchResult> results)
        {
            // Если справочники стран/жанров уже загружены с сервера, не сужаем их результатами поиска.
            if (_searchCountry == null || _searchCountry.Items.Count <= 1)
                PopulateFilterCombo(_searchCountry, "Все страны", CollectCountries(results));
            if (_searchGenre == null || _searchGenre.Items.Count <= 1)
                PopulateFilterCombo(_searchGenre, "Все жанры", CollectGenres(results));
        }

        private static void PopulateFilterCombo(ThemedComboBoxHost host, string allLabel, List<string> values)
        {
            if (host == null) return;
            string selected = host.SelectedIndex > 0 ? Convert.ToString(host.ComboBox.SelectedItem) : "";
            host.ComboBox.BeginUpdate();
            try
            {
                host.Items.Clear();
                host.Items.Add(allLabel);
                foreach (string value in values)
                {
                    host.Items.Add(value);
                }
                int index = 0;
                if (!string.IsNullOrEmpty(selected))
                {
                    for (int i = 1; i < host.Items.Count; i++)
                    {
                        if (string.Equals(Convert.ToString(host.Items[i]), selected, StringComparison.OrdinalIgnoreCase))
                        {
                            index = i;
                            break;
                        }
                    }
                }
                host.SelectedIndex = index;
            }
            finally
            {
                host.ComboBox.EndUpdate();
            }
        }

        private static List<string> CollectCountries(List<SearchResult> results)
        {
            Dictionary<string, string> seen = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (SearchResult r in results)
            {
                string c = r.Country == null ? "" : r.Country.Trim();
                if (c.Length == 0) continue;
                if (!seen.ContainsKey(c)) seen[c] = c;
            }
            List<string> list = new List<string>(seen.Values);
            list.Sort(StringComparer.CurrentCultureIgnoreCase);
            return list;
        }

        private static List<string> CollectGenres(List<SearchResult> results)
        {
            Dictionary<string, string> seen = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (SearchResult r in results)
            {
                string tags = r.Tags == null ? "" : r.Tags;
                if (tags.Length == 0) continue;
                string[] parts = tags.Split(',');
                foreach (string part in parts)
                {
                    string tag = part.Trim();
                    if (tag.Length == 0 || tag.Length > 32) continue;
                    if (!seen.ContainsKey(tag)) seen[tag] = tag;
                }
            }
            List<string> list = new List<string>(seen.Values);
            list.Sort(StringComparer.CurrentCultureIgnoreCase);
            if (list.Count > 200) list = list.GetRange(0, 200);
            return list;
        }

        private void ApplySearchFilters()
        {
            if (_searchGrid == null) return;
            List<SearchResult> results = FilterAndSortSearchResults();
            _searchGrid.Rows.Clear();
            foreach (SearchResult r in results)
            {
                int index = _searchGrid.Rows.Add(
                    r.Name,
                    r.Country,
                    r.Tags,
                    string.IsNullOrEmpty(r.Bitrate) || r.Bitrate == "0" ? "" : r.Bitrate + " кбит/с",
                    r.Codec);
                _searchGrid.Rows[index].Tag = r;
            }

            if (_allSearchResults == null || _allSearchResults.Count == 0)
            {
                _searchStatus.Text = "Ничего не найдено. Попробуйте другой запрос или фильтры.";
            }
            else if (results.Count == 0)
            {
                _searchStatus.Text = "По текущим фильтрам ничего не найдено. Сбросьте фильтр страны или жанра.";
            }
            else
            {
                string suffix = results.Count != _allSearchResults.Count
                    ? " (из " + _allSearchResults.Count + " по запросу)"
                    : "";
                _searchStatus.Text = "Найдено станций: " + results.Count + suffix +
                                     ". Выберите станцию и нажмите «Добавить».";
                _searchGrid.Rows[0].Selected = true;
                _searchGrid.CurrentCell = _searchGrid.Rows[0].Cells[0];
            }
            UpdateAddButton();
        }

        private List<SearchResult> FilterAndSortSearchResults()
        {
            List<SearchResult> list = new List<SearchResult>();
            if (_allSearchResults == null) return list;

            string country = GetSelectedFilter(_searchCountry, "Все страны");
            string genre = GetSelectedFilter(_searchGenre, "Все жанры");
            bool byName = _searchSort != null && _searchSort.SelectedIndex == 1;

            foreach (SearchResult r in _allSearchResults)
            {
                if (!string.IsNullOrEmpty(country) &&
                    !string.Equals(r.Country, country, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                if (!string.IsNullOrEmpty(genre) && !ContainsTag(r.Tags, genre))
                {
                    continue;
                }
                list.Add(r);
            }

            if (byName)
            {
                list.Sort(delegate(SearchResult a, SearchResult b)
                {
                    int cmp = StringComparer.CurrentCultureIgnoreCase.Compare(a.Name, b.Name);
                    if (cmp != 0) return cmp;
                    return b.Clicks.CompareTo(a.Clicks);
                });
            }
            else
            {
                list.Sort(delegate(SearchResult a, SearchResult b)
                {
                    int cmp = b.Clicks.CompareTo(a.Clicks);
                    if (cmp != 0) return cmp;
                    return StringComparer.CurrentCultureIgnoreCase.Compare(a.Name, b.Name);
                });
            }
            return list;
        }

        private static bool ContainsTag(string tags, string needle)
        {
            if (string.IsNullOrEmpty(tags) || string.IsNullOrEmpty(needle)) return false;
            string[] parts = tags.Split(',');
            foreach (string part in parts)
            {
                if (string.Equals(part.Trim(), needle, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }
        private void UpdateAddButton()
        {
            _addButton.Enabled = _searchGrid != null && _searchGrid.SelectedRows.Count > 0;
        }

        private void AddSelectedSearchResult()
        {
            if (_searchGrid == null || _searchGrid.SelectedRows.Count == 0)
            {
                return;
            }
            SearchResult result = _searchGrid.SelectedRows[0].Tag as SearchResult;
            if (result == null || string.IsNullOrEmpty(result.Url))
            {
                return;
            }

            for (int i = 0; i < _stationsGrid.Rows.Count; i++)
            {
                string existingUrl = Convert.ToString(_stationsGrid.Rows[i].Cells[2].Value);
                if (string.Equals(existingUrl, result.Url, StringComparison.OrdinalIgnoreCase))
                {
                    _searchStatus.Text = "Эта станция уже есть в списке.";
                    _stationsGrid.ClearSelection();
                    _stationsGrid.Rows[i].Selected = true;
                    _stationsGrid.FirstDisplayedScrollingRowIndex = i;
                    return;
                }
            }

            int index = _stationsGrid.Rows.Add(true, result.Name, result.Url);
            _searchStatus.Text = "Добавлено: " + result.Name;
            _stationsGrid.ClearSelection();
            _stationsGrid.Rows[index].Selected = true;
            _stationsGrid.FirstDisplayedScrollingRowIndex = index;
        }

        private void BrowseYtDlp()
        {
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Title = "Укажите yt-dlp.exe";
                dialog.Filter = "yt-dlp.exe|yt-dlp.exe|Исполняемые файлы (*.exe)|*.exe|Все файлы (*.*)|*.*";
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    _ytDlpPath.Text = dialog.FileName;
                }
            }
        }

        private void BrowseDownloadDir()
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = "Папка для сохранения песен";
                dialog.SelectedPath = _downloadDir.Text;
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    _downloadDir.Text = dialog.SelectedPath;
                }
            }
        }

        private void DownloadYtDlp()
        {
            _ytCheckButton.Enabled = false;
            _ytDownloadButton.Enabled = false;
            if (_ffmpegDownloadButton != null) _ffmpegDownloadButton.Enabled = false;
            _ytStatus.Text = "Скачивание yt-dlp...";
            Task<string> task = Task.Factory.StartNew(delegate { return YtDlp.DownloadLatest(); });
            task.ContinueWith(delegate(Task<string> completed)
            {
                if (IsDisposed || Disposing)
                {
                    return;
                }
                _ytCheckButton.Enabled = true;
                _ytDownloadButton.Enabled = true;
                if (_ffmpegDownloadButton != null) _ffmpegDownloadButton.Enabled = true;
                if (completed.IsFaulted)
                {
                    Exception error = completed.Exception == null
                        ? new Exception("Неизвестная ошибка")
                        : completed.Exception.GetBaseException();
                    _ytStatus.Text = "Не удалось скачать yt-dlp: " + error.Message;
                    return;
                }
                _ytDlpPath.Text = completed.Result;
                _ytStatus.Text = "yt-dlp скачан: " + completed.Result;
                CheckYtDlp();
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private void DownloadFfmpeg()
        {
            _ytCheckButton.Enabled = false;
            _ytDownloadButton.Enabled = false;
            if (_ffmpegDownloadButton != null) _ffmpegDownloadButton.Enabled = false;
            _ytStatus.Text = "Скачивание ffmpeg (около 100 МБ)...";
            Task<string> task = Task.Factory.StartNew(delegate { return YtDlp.DownloadLatestFfmpeg(); });
            task.ContinueWith(delegate(Task<string> completed)
            {
                if (IsDisposed || Disposing)
                {
                    return;
                }
                _ytCheckButton.Enabled = true;
                _ytDownloadButton.Enabled = true;
                if (_ffmpegDownloadButton != null) _ffmpegDownloadButton.Enabled = true;
                if (completed.IsFaulted)
                {
                    Exception error = completed.Exception == null
                        ? new Exception("Неизвестная ошибка")
                        : completed.Exception.GetBaseException();
                    _ytStatus.Text = "Не удалось скачать ffmpeg: " + error.Message;
                    return;
                }
                _ytStatus.Text = "ffmpeg установлен: " + completed.Result;
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private void CheckYtDlp()
        {
            string path = _ytDlpPath.Text.Trim();
            _ytCheckButton.Enabled = false;
            _ytStatus.Text = "Проверка...";
            Task<string> task = Task.Factory.StartNew(delegate { return YtDlp.Check(path); });
            task.ContinueWith(delegate(Task<string> completed)
            {
                if (IsDisposed || Disposing)
                {
                    return;
                }
                _ytCheckButton.Enabled = true;
                if (completed.IsFaulted)
                {
                    Exception error = completed.Exception == null
                        ? new Exception("Неизвестная ошибка")
                        : completed.Exception.GetBaseException();
                    _ytStatus.Text = "yt-dlp не найден: " + error.Message;
                }
                else
                {
                    _ytStatus.Text = "yt-dlp работает: " + completed.Result;
                }
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private void ApplyChanges(bool closeAfterApply)
        {
            try
            {
                _stationsGrid.EndEdit();
            }
            catch
            {
            }

            List<Station> stations = new List<Station>();
            Dictionary<string, bool> urls = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < _stationsGrid.Rows.Count; i++)
            {
                DataGridViewRow row = _stationsGrid.Rows[i];
                if (row.IsNewRow)
                {
                    continue;
                }
                bool inc = false;
                object incValue = row.Cells[0].Value;
                if (incValue != null)
                {
                    try
                    {
                        inc = Convert.ToBoolean(incValue);
                    }
                    catch
                    {
                    }
                }
                string name = Convert.ToString(row.Cells[1].Value).Trim();
                string url = Convert.ToString(row.Cells[2].Value).Trim();
                if (name.Length == 0 && url.Length == 0)
                {
                    continue;
                }
                if (name.Length == 0 || url.Length == 0)
                {
                    _tabs.SelectedIndex = 0;
                    _stationsGrid.ClearSelection();
                    row.Selected = true;
                    _stationsGrid.CurrentCell = row.Cells[name.Length == 0 ? 1 : 2];
                    MessageBox.Show(this, "У станции должны быть заполнены название и адрес.",
                        AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (urls.ContainsKey(url))
                {
                    _tabs.SelectedIndex = 0;
                    _stationsGrid.ClearSelection();
                    row.Selected = true;
                    _stationsGrid.CurrentCell = row.Cells[2];
                    MessageBox.Show(this, "Адрес потока повторяется:\n" + url,
                        AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                urls[url] = true;
                Station station = new Station(name, url);
                station.Inc = inc;
                stations.Add(station);
            }

            bool hasIncluded = false;
            foreach (Station st in stations)
            {
                if (st.Inc)
                {
                    hasIncluded = true;
                    break;
                }
            }
            if (!hasIncluded)
            {
                _tabs.SelectedIndex = 0;
                MessageBox.Show(this, "Отметьте хотя бы одну станцию, которая будет видна в меню.",
                    AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            _draft.Stations = stations;
            _draft.KeepVolume = _keepVolume.Checked;
            _draft.InitialVolume = (int)_initialVolume.Value;
            _draft.VolumeStep = (int)_volumeStep.Value;
            _draft.ShowStationInTooltip = _showStation.Checked;
            _draft.NotifyOnTrackChange = _notifyTrack.Checked;
            _draft.CheckForUpdates = _checkUpdates.Checked;
            _draft.ThemeMode = _themeMode != null && _themeMode.SelectedIndex == 1 ? "dark" : (_themeMode != null && _themeMode.SelectedIndex == 2 ? "light" : "system");
            _draft.StartWithWindows = _startWithWindows.Checked;
            _draft.AutoPlayLastStation = _autoPlay.Checked;
            _draft.GlobalHotkeysEnabled = _globalHotkeys.Checked;
            _draft.HotkeyPlayPause = _hkPlayPause.Text.Trim();
            _draft.HotkeyStop = _hkStop.Text.Trim();
            _draft.HotkeyVolumeUp = _hkVolUp.Text.Trim();
            _draft.HotkeyVolumeDown = _hkVolDown.Text.Trim();
            _draft.HotkeyShowPopup = _hkShow.Text.Trim();
            _draft.YtDlpPath = _ytDlpPath.Text.Trim();
            _draft.DownloadDir = _downloadDir.Text.Trim();
            _draft.ProxyUrl = _proxyUrl == null ? "" : _proxyUrl.Text.Trim();
            _draft.SearchSource = _searchSource != null && _searchSource.SelectedIndex == 1
                ? "rutube"
                : "youtube";
            if (_draft.YtDlpPath.Length == 0)
            {
                _draft.YtDlpPath = "yt-dlp";
            }
            if (_draft.DownloadDir.Length == 0)
            {
                _draft.DownloadDir = AppSettings.Load().DownloadDir;
            }

            Action<AppSettings> handler = Saved;
            if (handler != null)
            {
                handler(_draft);
            }
            if (closeAfterApply)
            {
                _closing = true;
                Close();
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_closing && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = false;
            }
            base.OnFormClosing(e);
        }
    }
}
