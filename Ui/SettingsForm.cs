using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace LayoutGuard;

internal sealed class SettingsForm : Form
{
    private static readonly Font PageTitleFont = Theme.Font(21f, FontStyle.Bold);
    private static readonly Font PageSubtitleFont = Theme.Font(9.5f);
    private static readonly Font SectionFont = Theme.Font(9.25f, FontStyle.Bold);
    private static readonly Font BrandTitleFont = Theme.Font(12.5f, FontStyle.Bold);
    private static readonly Font BrandSubtitleFont = Theme.Font(8.5f);
    private static readonly Font BrandLogoFont = Theme.Font(13f, FontStyle.Bold);
    private static readonly Font StatusTitleFont = Theme.Font(9.5f, FontStyle.Bold);
    private static readonly Font StatusSubtitleFont = Theme.Font(8.25f);

    private readonly AppSettings _settings;

    private readonly Panel _gamesPage;
    private readonly Panel _settingsPage;
    private readonly GameGrid _gamesList;
    private readonly PrettyScroll _gamesHost;
    private readonly Label _emptyLabel;
    private readonly Label _gamesSubtitle;
    private readonly TextBox _search;
    private Panel _optionsList = null!;
    private PrettyScroll _optionsScroll = null!;
    private bool _fittingOptions;

    private readonly ToggleSwitch _swEnabled;
    private readonly ToggleSwitch _swAuto;
    private readonly ToggleSwitch _swFallback;
    private readonly ToggleSwitch _swDefaultEnglish;
    private readonly ToggleSwitch _swStartup;
    private readonly ToggleSwitch _swOpenWindow;
    private readonly NumberRow _numPoll;

    private NavButton _navGames = null!;
    private NavButton _navSettings = null!;
    private Panel? _statusPanel;
    private Panel _brand = null!;

    private Label _gamesTitle = null!;
    private RoundButton _addButton = null!;
    private Label _settingsTitle = null!;
    private Label _settingsLead = null!;
    private Label _sectionProtect = null!;
    private Label _sectionStart = null!;
    private Label _sectionLook = null!;
    private Label _sectionCheck = null!;
    private Label _sectionUpdate = null!;
    private OptionRow _rowProtect = null!;
    private OptionRow _rowDetect = null!;
    private OptionRow _rowFallback = null!;
    private OptionRow _rowDefault = null!;
    private OptionRow _rowStartup = null!;
    private OptionRow _rowOpenWindow = null!;
    private LanguageRow _languageRow = null!;
    private LanguageRow _languageCompact = null!;
    private bool _searchFocused;

    private readonly ToolTip _tips = new() { ShowAlways = true, InitialDelay = 400 };
    private readonly CancellationTokenSource _libraryCts = new();
    private readonly System.Windows.Forms.Timer _runTimer = new() { Interval = 700 };
    private int _runPoll;

    private string _filter = "";
    private bool _scanning = true;
    private bool _loadingCovers;

    public SettingsForm(AppSettings settings, bool openSettingsPage = false)
    {
        _settings = settings;

        Text = "LayoutGuard";
        Icon = AppIcon.Copy();
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(980, 660);
        ClientSize = new Size(1080, 710);
        BackColor = Theme.Background;
        ForeColor = Theme.Text;
        Font = Theme.Font(9.5f);
        DoubleBuffered = true;
        AutoScaleMode = AutoScaleMode.Dpi;

        _swEnabled = new ToggleSwitch { Checked = settings.Enabled };
        _swAuto = new ToggleSwitch { Checked = settings.AutoDetectFullscreen };
        _swFallback = new ToggleSwitch { Checked = settings.UseAltShiftFallback };
        _swDefaultEnglish = new ToggleSwitch { Checked = settings.SetEnglishAsDefaultOnStart };
        _swStartup = new ToggleSwitch { Checked = settings.StartWithWindows };
        _swOpenWindow = new ToggleSwitch { Checked = settings.OpenWindowOnStart };

        _numPoll = new NumberRow(
            Locale.T("opt.poll"),
            Locale.T("opt.poll.desc"),
            50,
            2000,
            50,
            settings.PollIntervalMs);

        (_gamesPage, _gamesHost, _gamesList, _emptyLabel, _gamesSubtitle, _search) = BuildGamesPage();
        _settingsPage = BuildSettingsPage();
        Panel sidebar = BuildSidebar();

        var main = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Background,
            Padding = new Padding(34, 26, 34, 0)
        };

        var pages = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background };
        _gamesPage.Dock = DockStyle.Fill;
        _settingsPage.Dock = DockStyle.Fill;

        pages.Controls.Add(_gamesPage);
        pages.Controls.Add(_settingsPage);
        main.Controls.Add(pages);

        Controls.Add(main);
        Controls.Add(sidebar);

        _swEnabled.CheckedChanged += (_, _) =>
        {
            _statusPanel?.Invalidate();
            UpdateGamesHeader();
            Push();
        };
        _swAuto.CheckedChanged += (_, _) => Push();
        _swFallback.CheckedChanged += (_, _) => Push();
        _swDefaultEnglish.CheckedChanged += (_, _) => Push();
        _swStartup.CheckedChanged += (_, _) => Push();
        _swOpenWindow.CheckedChanged += (_, _) => Push();
        _numPoll.ValueChanged += (_, _) => Push();

        _search.TextChanged += (_, _) =>
        {
            _filter = _search.Text.Trim();
            RebuildGames();
        };

        _gamesHost.Resize += (_, _) => LayoutCards();
        _optionsScroll.Resize += (_, _) => FitOptions();
        _languageRow.Picked += (_, _) => Locale.Use(_languageRow.Code);
        _languageCompact.Picked += (_, _) => Locale.Use(_languageCompact.Code);
        Locale.Changed += OnLanguageChanged;

        RebuildGames();
        FitOptions();
        ShowPage(!openSettingsPage);
        _runTimer.Tick += (_, _) => _ = PollRunningAsync();
        _runTimer.Start();
        _ = LoadLibraryAsync();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        _ = PollRunningAsync();
    }

    private void OnLanguageChanged()
    {
        if (IsDisposed || !IsHandleCreated)
            return;

        if (InvokeRequired)
        {
            BeginInvoke(ApplyLanguage);
            return;
        }

        ApplyLanguage();
    }

    private void ApplyLanguage()
    {
        _gamesTitle.Text = Locale.T("games.title");
        _addButton.Text = Locale.T("games.add");
        _search.PlaceholderText = Locale.T("games.search");
        _settingsTitle.Text = Locale.T("settings.title");
        _settingsLead.Text = Locale.T("settings.lead");
        _sectionProtect.Text = Locale.T("section.protect");
        _sectionStart.Text = Locale.T("section.start");
        _sectionLook.Text = Locale.T("section.look");
        _sectionCheck.Text = Locale.T("section.check");
        _sectionUpdate.Text = Locale.T("section.update");
        _rowProtect.SetText(Locale.T("opt.protect"), Locale.T("opt.protect.desc"));
        _rowDetect.SetText(Locale.T("opt.detect"), Locale.T("opt.detect.desc"));
        _rowFallback.SetText(Locale.T("opt.fallback"), Locale.T("opt.fallback.desc"));
        _rowDefault.SetText(Locale.T("opt.defaultEn"), Locale.T("opt.defaultEn.desc"));
        _rowStartup.SetText(Locale.T("opt.startup"), Locale.T("opt.startup.desc"));
        _rowOpenWindow.SetText(Locale.T("opt.open"), Locale.T("opt.open.desc"));
        _numPoll.SetText(Locale.T("opt.poll"), Locale.T("opt.poll.desc"));
        _languageRow.Sync();
        _languageCompact.Sync();
        FitOptions();
        _navGames.Text = Locale.T("nav.games");
        _navSettings.Text = Locale.T("nav.settings");
        _brand.Invalidate();
        _statusPanel?.Invalidate();

        foreach (Control control in _gamesList.Controls)
        {
            if (control is not GameCard card)
                continue;

            card.Invalidate();
            _tips.SetToolTip(card, Tip(card.Rule));
        }

        RefreshEmptyState();
        UpdateGamesHeader();
        Push();
    }

    public event EventHandler? Committed;

    private void Push()
    {
        if (IsDisposed)
            return;

        CommitSettings();
        Committed?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        Push();
        base.OnFormClosing(e);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        Locale.Changed -= OnLanguageChanged;
        _runTimer.Stop();
        _runTimer.Dispose();
        _libraryCts.Cancel();
        _tips.Dispose();
        base.OnFormClosed(e);
    }

    private (Panel Page, PrettyScroll Host, GameGrid List, Label Empty, Label Subtitle, TextBox Search) BuildGamesPage()
    {
        var page = new Panel { BackColor = Theme.Background };

        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Theme.Background
        };
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            ColumnCount = 2,
            RowCount = 2,
            AutoSize = true,
            BackColor = Theme.Background,
            Margin = Padding.Empty
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        _gamesTitle = new Label
        {
            Text = Locale.T("games.title"),
            Font = PageTitleFont,
            ForeColor = Theme.Text,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 2)
        };

        var subtitle = new Label
        {
            Text = "",
            Font = PageSubtitleFont,
            ForeColor = Theme.Muted,
            AutoSize = true,
            Margin = new Padding(2, 0, 0, 0)
        };

        _addButton = new RoundButton
        {
            Text = Locale.T("games.add"),
            Plus = true,
            Accent = true,
            Width = 196,
            Height = 40,
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Margin = new Padding(12, 2, 0, 0)
        };
        _addButton.Click += (_, _) => AddGame();

        Panel search = BuildSearchBox(out TextBox searchBox);

        header.Controls.Add(_gamesTitle, 0, 0);
        header.Controls.Add(_addButton, 1, 0);
        header.Controls.Add(subtitle, 0, 1);
        header.Controls.Add(search, 1, 1);

        var listHost = new PrettyScroll
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Background,
            Margin = new Padding(0, 10, 0, 0)
        };

        var list = new GameGrid();

        var empty = new Label
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Background,
            ForeColor = Theme.Muted,
            Font = Theme.Font(10f),
            TextAlign = ContentAlignment.MiddleCenter,
            Visible = false,
            Padding = new Padding(20, 0, 20, 0),
            Text = Locale.T("games.empty.scanning")
        };

        listHost.Controls.Add(list);
        listHost.Controls.Add(empty);

        grid.Controls.Add(header, 0, 0);
        grid.Controls.Add(listHost, 0, 1);
        page.Controls.Add(grid);

        return (page, listHost, list, empty, subtitle, searchBox);
    }

    private Panel BuildSearchBox(out TextBox box)
    {
        var host = new Panel
        {
            Width = 252,
            Height = 36,
            BackColor = Theme.Surface,
            Padding = new Padding(12, 9, 12, 7),
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Margin = new Padding(12, 8, 0, 0)
        };

        host.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Ui.DrawRounded(
                e.Graphics,
                new RectangleF(0.5f, 0.5f, host.Width - 1.5f, host.Height - 1.5f),
                10,
                _searchFocused ? Theme.Accent : Theme.Border);
        };

        box = new TextBox
        {
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Surface,
            ForeColor = Theme.Text,
            Font = Theme.Font(9.5f),
            Dock = DockStyle.Fill,
            PlaceholderText = Locale.T("games.search")
        };
        box.GotFocus += (_, _) =>
        {
            _searchFocused = true;
            host.Invalidate();
        };
        box.LostFocus += (_, _) =>
        {
            _searchFocused = false;
            host.Invalidate();
        };

        host.Controls.Add(box);
        return host;
    }

    private Panel BuildSettingsPage()
    {
        var page = new Panel { BackColor = Theme.Background };

        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Theme.Background
        };
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var header = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            BackColor = Theme.Background,
            Margin = Padding.Empty
        };

        _settingsTitle = new Label
        {
            Text = Locale.T("settings.title"),
            Font = PageTitleFont,
            ForeColor = Theme.Text,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 2)
        };

        _settingsLead = new Label
        {
            Text = Locale.T("settings.lead"),
            Font = PageSubtitleFont,
            ForeColor = Theme.Muted,
            AutoSize = true,
            MaximumSize = new Size(760, 0),
            Margin = new Padding(2, 0, 0, 0)
        };

        header.Controls.Add(_settingsTitle);
        header.Controls.Add(_settingsLead);

        _optionsList = new Panel
        {
            BackColor = Theme.Background,
            Margin = Padding.Empty
        };
        NativeMethods.UseClipChildren(_optionsList);

        _optionsScroll = new PrettyScroll
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Background
        };
        _optionsScroll.Controls.Add(_optionsList);

        _sectionProtect = SectionLabel("section.protect");
        _rowProtect = new OptionRow(Locale.T("opt.protect"), Locale.T("opt.protect.desc"), _swEnabled, emphasis: true);
        _rowDetect = new OptionRow(Locale.T("opt.detect"), Locale.T("opt.detect.desc"), _swAuto);
        _rowFallback = new OptionRow(Locale.T("opt.fallback"), Locale.T("opt.fallback.desc"), _swFallback);

        _sectionStart = SectionLabel("section.start");
        _rowDefault = new OptionRow(Locale.T("opt.defaultEn"), Locale.T("opt.defaultEn.desc"), _swDefaultEnglish);
        _rowOpenWindow = new OptionRow(Locale.T("opt.open"), Locale.T("opt.open.desc"), _swOpenWindow);
        _rowStartup = new OptionRow(Locale.T("opt.startup"), Locale.T("opt.startup.desc"), _swStartup);

        _sectionLook = SectionLabel("section.look", first: true);
        _languageRow = new LanguageRow();

        _sectionCheck = SectionLabel("section.check");

        _optionsList.Controls.Add(_sectionLook);
        _optionsList.Controls.Add(_languageRow);
        _optionsList.Controls.Add(_sectionProtect);
        _optionsList.Controls.Add(_rowProtect);
        _optionsList.Controls.Add(_rowDetect);
        _optionsList.Controls.Add(_rowFallback);
        _optionsList.Controls.Add(_sectionStart);
        _optionsList.Controls.Add(_rowOpenWindow);
        _optionsList.Controls.Add(_rowDefault);
        _optionsList.Controls.Add(_rowStartup);
        _optionsList.Controls.Add(_sectionCheck);
        _optionsList.Controls.Add(_numPoll);
        _sectionUpdate = SectionLabel("section.update");
        _optionsList.Controls.Add(_sectionUpdate);
        _optionsList.Controls.Add(new UpdateRow());

        grid.Controls.Add(header, 0, 0);
        grid.Controls.Add(_optionsScroll, 0, 1);
        page.Controls.Add(grid);

        return page;
    }

    private static Label SectionLabel(string key, bool first = false)
        => new()
        {
            Text = Locale.T(key),
            Font = SectionFont,
            ForeColor = Ui.Mix(Theme.Muted, Theme.Accent, 0.55f),
            AutoSize = true,
            Margin = new Padding(4, first ? 2 : 16, 0, 8)
        };

    private Panel BuildSidebar()
    {
        var sidebar = new TableLayoutPanel
        {
            Dock = DockStyle.Left,
            Width = 260,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = Theme.Sidebar,
            Margin = Padding.Empty
        };

        sidebar.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        sidebar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        sidebar.RowStyles.Add(new RowStyle(SizeType.Absolute, 96));

        sidebar.Paint += (_, e) =>
        {
            using var pen = new Pen(Theme.Border);
            e.Graphics.DrawLine(pen, sidebar.Width - 1, 0, sidebar.Width - 1, sidebar.Height);
        };

        _brand = new Panel { Width = 260, Height = 96, BackColor = Theme.Sidebar };
        _brand.Paint += (_, e) =>
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Ui.FillRounded(g, new RectangleF(18, 22, 52, 52), 16, Color.FromArgb(48, Theme.Accent));
            var logo = new RectangleF(24, 28, 40, 40);
            Ui.FillRoundedGradient(
                g,
                logo,
                12,
                Theme.AccentHover,
                Theme.Accent,
                LinearGradientMode.Vertical);
            TextRenderer.DrawText(
                g, "EN", BrandLogoFont, Rectangle.Round(logo), Theme.OnAccent,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

            TextRenderer.DrawText(
                g, "LayoutGuard", BrandTitleFont, new Point(78, 30), Theme.Text,
                TextFormatFlags.NoPrefix);

            TextRenderer.DrawText(
                g, Locale.T("brand.tag"), BrandSubtitleFont, new Rectangle(78, 52, 172, 20), Theme.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        };

        _navGames = new NavButton(Locale.T("nav.games"), "\uE7FC")
        {
            Width = 232,
            Margin = new Padding(0, 0, 0, 4)
        };
        _navGames.Click += (_, _) => ShowPage(games: true);

        _navSettings = new NavButton(Locale.T("nav.settings"), "\uE713")
        {
            Width = 232,
            Margin = new Padding(0, 0, 0, 12)
        };
        _navSettings.Click += (_, _) => ShowPage(games: false);

        var nav = new FlowLayoutPanel
        {
            Width = 260,
            Height = 156,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = Theme.Sidebar,
            Padding = new Padding(14, 0, 14, 0),
            Margin = Padding.Empty
        };
        NativeMethods.UseClipChildren(nav);
        _languageCompact = new LanguageRow(compact: true)
        {
            Width = 232,
            Margin = new Padding(0, 2, 0, 0)
        };

        nav.Controls.Add(_navGames);
        nav.Controls.Add(_navSettings);
        nav.Controls.Add(_languageCompact);
        _tips.SetToolTip(_languageCompact, "Русский  ·  English  ·  Українська");

        var top = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = Theme.Sidebar,
            Margin = Padding.Empty
        };
        top.Controls.Add(_brand);
        top.Controls.Add(nav);

        _statusPanel = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Sidebar };
        _statusPanel.Paint += (_, e) =>
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            bool enabled = _swEnabled.Checked;
            Color dot = enabled ? Theme.Accent : Theme.Muted;

            using (var brush = new SolidBrush(dot))
                g.FillEllipse(brush, 26, 28, 8, 8);

            TextRenderer.DrawText(
                g,
                enabled ? Locale.T("status.on") : Locale.T("status.off"),
                StatusTitleFont,
                new Point(42, 18),
                enabled ? Theme.Text : Theme.Muted,
                TextFormatFlags.NoPrefix);

            TextRenderer.DrawText(
                g,
                enabled ? Locale.T("status.on.sub") : Locale.T("status.off.sub"),
                StatusSubtitleFont,
                new Rectangle(42, 40, 200, 36),
                Theme.Muted,
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        };

        sidebar.Controls.Add(top, 0, 0);
        sidebar.Controls.Add(_statusPanel, 0, 2);

        return sidebar;
    }

    private void ShowPage(bool games)
    {
        _gamesPage.Visible = games;
        _settingsPage.Visible = !games;
        _navGames.Selected = games;
        _navSettings.Selected = !games;

        if (games)
            RebuildGames();
        else
            FitOptions();
    }

    private void AddGame()
    {
        var existing = new HashSet<string>(
            _settings.Games.Select(game => game.ProcessKey).Where(process => process.Length > 0),
            StringComparer.OrdinalIgnoreCase);

        using var dialog = new AddGameDialog(existing);
        if (dialog.ShowDialog(this) != DialogResult.OK || dialog.Result is null)
            return;

        GameRule added = dialog.Result;
        IncludeGame(added);
    }

    public void IncludeGame(GameRule rule)
    {
        if (IsDisposed)
            return;

        if (InvokeRequired)
        {
            BeginInvoke(() => IncludeGame(rule));
            return;
        }

        if (_settings.OwnsProcess(rule.ProcessName))
        {
            return;
        }

        GameLibrary.UnignoreProcess(_settings, rule.ProcessName);
        _settings.Games.Insert(0, rule);
        Push();

        if (_filter.Length > 0)
        {
            _search.Text = "";
            _filter = "";
        }

        RebuildGames();
        _ = FetchCoversAsync([rule]);
    }

    private async Task FetchCoversAsync(IReadOnlyList<GameRule> games)
    {
        try
        {
            await CoverArt.DownloadMissingAsync(
                games,
                rule =>
                {
                    if (IsDisposed || !IsHandleCreated)
                        return;

                    try
                    {
                        BeginInvoke(() =>
                        {
                            if (IsDisposed)
                                return;

                            UpdatePoster(rule);
                            Push();
                        });
                    }
                    catch (InvalidOperationException)
                    {
                    }
                },
                _libraryCts.Token);
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task RematchCoverAsync(GameRule rule)
    {
        try
        {
            bool changed = await CoverArt.RematchAsync(rule, _libraryCts.Token);
            if (!changed || IsDisposed || !IsHandleCreated)
                return;

            BeginInvoke(() =>
            {
                if (IsDisposed)
                    return;

                UpdatePoster(rule);
                Push();
            });
        }
        catch (OperationCanceledException)
        {
        }
        catch (InvalidOperationException)
        {
        }
    }

    private void RebuildGames()
    {
        _gamesList.SuspendLayout();

        var old = _gamesList.Controls.Cast<Control>().ToList();
        _gamesList.Controls.Clear();

        foreach (Control control in old)
            control.Dispose();

        List<GameRule> games = GetOrderedGames().Where(MatchesFilter).ToList();

        foreach (GameRule rule in games)
        {
            GameRule captured = rule;
            var card = new GameCard(rule);

            card.Changed += (_, _) =>
            {
                UpdateGamesHeader();
                Push();
                if (!File.Exists(captured.PosterPath))
                    _ = FetchCoversAsync([captured]);
            };
            card.Renamed += (_, _) => _ = RematchCoverAsync(captured);
            card.RemoveRequested += (_, _) => BeginInvoke(new Action(() =>
            {
                GameLibrary.Ignore(_settings, captured);
                _settings.Games.Remove(captured);
                RebuildGames();
                Push();
            }));

            _tips.SetToolTip(card, Tip(captured));
            _gamesList.Controls.Add(card);
        }

        LayoutCards();

        _emptyLabel.Visible = games.Count == 0;
        if (_emptyLabel.Visible)
            _emptyLabel.BringToFront();

        RefreshEmptyState();
        UpdateGamesHeader();
        _gamesList.ResumeLayout();
        _ = PollRunningAsync();
    }

    private async Task PollRunningAsync()
    {
        if (IsDisposed || Interlocked.Exchange(ref _runPoll, 1) == 1)
            return;

        try
        {
            GameRule[] rules = _settings.Games.ToArray();
            bool[] running = await Task.Run(() =>
            {
                var flags = new bool[rules.Length];
                for (int i = 0; i < rules.Length; i++)
                    flags[i] = GameRun.IsRunning(rules[i]);
                return flags;
            });

            if (IsDisposed || !IsHandleCreated)
                return;

            BeginInvoke(() =>
            {
                if (IsDisposed)
                    return;

                var byRule = new Dictionary<GameRule, bool>(rules.Length);
                for (int i = 0; i < rules.Length; i++)
                    byRule[rules[i]] = running[i];

                foreach (Control control in _gamesList.Controls)
                {
                    if (control is GameCard card && byRule.TryGetValue(card.Rule, out bool on))
                        card.SetRunning(on);
                }
            });
        }
        catch (ObjectDisposedException)
        {
        }
        catch (InvalidOperationException)
        {
        }
        finally
        {
            Interlocked.Exchange(ref _runPoll, 0);
        }
    }

    private IEnumerable<GameRule> GetOrderedGames()
    {
        return _settings.Games
            .OrderBy(rule => rule.DisplayName(useUntitled: false), StringComparer.CurrentCultureIgnoreCase);
    }

    private bool MatchesFilter(GameRule rule)
    {
        if (_filter.Length == 0)
            return true;

        string name = rule.Name ?? "";
        string process = rule.ProcessKey;
        string title = rule.WindowTitleContains ?? "";
        string store = rule.Store ?? "";

        return name.Contains(_filter, StringComparison.OrdinalIgnoreCase) ||
               process.Contains(_filter, StringComparison.OrdinalIgnoreCase) ||
               title.Contains(_filter, StringComparison.OrdinalIgnoreCase) ||
               store.Contains(_filter, StringComparison.OrdinalIgnoreCase);
    }

    private void LayoutCards()
    {
        if (_gamesHost is null || _gamesList.Controls.Count == 0)
            return;

        int available = _gamesHost.ClientSize.Width - _gamesList.Padding.Horizontal;
        available -= 14;
        if (available < 180)
            return;

        const int gap = 12;
        const int minCard = 168;
        int columns = Math.Max(1, (available + gap) / (minCard + gap));
        int cardWidth = (available - gap * (columns - 1)) / columns;
        cardWidth = Math.Clamp(cardWidth, minCard, 220);

        foreach (Control control in _gamesList.Controls)
        {
            if (control is GameCard card)
                card.ApplyWidth(cardWidth);
        }
    }

    private void FitOptions()
    {
        if (_fittingOptions || _optionsScroll is null || _optionsList is null)
            return;

        int host = _optionsScroll.ClientSize.Width;
        if (host < 200)
            return;

        _fittingOptions = true;
        try
        {
            int width = Math.Max(320, host - 18);
            int y = 10;

            foreach (Control control in _optionsList.Controls)
            {
                int top = y + control.Margin.Top;
                if (control.AutoSize)
                {
                    control.Location = new Point(control.Margin.Left, top);
                }
                else
                {
                    int row = Math.Max(40, width - control.Margin.Horizontal);
                    control.SetBounds(control.Margin.Left, top, row, control.Height);
                }

                y = control.Bottom + control.Margin.Bottom;
            }

            _optionsList.MinimumSize = Size.Empty;
            _optionsList.MaximumSize = new Size(host, int.MaxValue);
            _optionsList.SetBounds(0, _optionsList.Top, host, y + 12);
        }
        finally
        {
            _fittingOptions = false;
        }
    }

    private void RefreshEmptyState()
    {
        _emptyLabel.Text = _settings.Games.Count == 0
            ? _scanning ? Locale.T("games.empty.scanning") : Locale.T("games.empty.none")
            : Locale.T("games.empty.filter");
    }

    private void UpdateGamesHeader()
    {
        _gamesSubtitle.Text = Locale.GamesHeader(
            _settings.Games.Count,
            _settings.Games.Count(game => game.Enabled),
            _scanning,
            _loadingCovers);
    }

    private void CommitSettings()
    {
        _settings.Enabled = _swEnabled.Checked;
        _settings.AutoDetectFullscreen = _swAuto.Checked;
        _settings.UseAltShiftFallback = _swFallback.Checked;
        _settings.SetEnglishAsDefaultOnStart = _swDefaultEnglish.Checked;
        _settings.StartWithWindows = _swStartup.Checked;
        _settings.OpenWindowOnStart = _swOpenWindow.Checked;
        _settings.Language = Locale.Language;
        _settings.PollIntervalMs = (int)_numPoll.Value;
    }

    private async Task LoadLibraryAsync()
    {
        try
        {
            List<DetectedGame> found = await Task.Run(GameLibrary.Scan, _libraryCts.Token);
            _libraryCts.Token.ThrowIfCancellationRequested();
            if (IsDisposed)
                return;

            GameLibrary.Merge(_settings, found);
            _scanning = false;
            _loadingCovers = true;
            RebuildGames();

            await CoverArt.DownloadMissingAsync(
                _settings.Games,
                rule =>
                {
                    if (IsDisposed || !IsHandleCreated)
                        return;

                    try
                    {
                        BeginInvoke(() => UpdatePoster(rule));
                    }
                    catch (InvalidOperationException)
                    {
                    }
                },
                _libraryCts.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception ex)
        {
            Log.Write($"library scan failed: {ex.Message}");
        }
        finally
        {
            _scanning = false;
            _loadingCovers = false;
            if (!IsDisposed)
                UpdateGamesHeader();
        }
    }

    private void UpdatePoster(GameRule rule)
    {
        if (IsDisposed)
            return;

        foreach (Control control in _gamesList.Controls)
        {
            if (control is GameCard card && ReferenceEquals(card.Rule, rule))
            {
                card.NotifyPoster();
                _tips.SetToolTip(card, Tip(rule));
                return;
            }
        }
    }

    private static string Tip(GameRule rule)
    {
        string name = rule.DisplayName(useUntitled: false);
        string process = rule.ProcessKey;
        string text = name;
        if (rule.Store.Length > 0)
            text += "\n" + rule.Store;
        if (process.Length > 0)
            text += "\n" + process + ".exe";
        if (rule.ProcessPath.Length > 0)
            text += "\n" + rule.ProcessPath;
        text += rule.Enabled ? "\n" + Locale.T("tip.on") : "\n" + Locale.T("tip.off");
        text += "\n" + Locale.T("tip.rename");
        return text;
    }
}
