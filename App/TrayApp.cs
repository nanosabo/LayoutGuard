using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace LayoutGuard;

internal sealed class TrayApp : ApplicationContext
{
    private readonly AppSettings _settings;
    private readonly LayoutManager _manager;
    private readonly NotifyIcon _tray;
    private readonly System.Windows.Forms.Timer _layoutTimer;
    private SettingsForm? _openSettings;
    private Icon _icon;
    private string _layoutLabel = "";

    public TrayApp()
    {
        _settings = SettingsStore.Load();
        Locale.Use(_settings.Language);
        Startup.Apply(_settings.StartWithWindows);
        _manager = new LayoutManager(_settings);
        _manager.StatusChanged += OnStatusChanged;

        _layoutLabel = KeyboardLayout.Abbreviation();
        _icon = CreateIcon(_settings.Enabled, _layoutLabel);

        _layoutTimer = new System.Windows.Forms.Timer { Interval = 250 };
        _layoutTimer.Tick += (_, _) => RefreshLayoutMark();
        _layoutTimer.Start();

        _tray = new NotifyIcon
        {
            Icon = _icon,
            Text = Locale.T("tray.tooltip"),
            Visible = true,
            ContextMenuStrip = new ContextMenuStrip()
        };

        _tray.ContextMenuStrip.Opening += (_, _) => RebuildMenu();
        _tray.MouseUp += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
                OpenSettings();
        };

        RebuildMenu();
        StartLibraryScan();
        UpdateCenter.Prompted += OnUpdateReady;
        UpdateCenter.RestartRequested += RestartForUpdate;
        UpdateCenter.Start();
    }

    public bool OpenWindowOnStart => _settings.OpenWindowOnStart;

    public void OpenUpdatesOnStartup()
    {
        var timer = new System.Windows.Forms.Timer { Interval = 400 };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            timer.Dispose();
            UpdateCenter.Show(null, refresh: true);
        };
        timer.Start();
    }

    public void OpenSettingsOnStartup()
    {
        var timer = new System.Windows.Forms.Timer { Interval = 150 };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            timer.Dispose();
            OpenSettings();
        };
        timer.Start();
    }

    private void StartLibraryScan()
    {
        var timer = new System.Windows.Forms.Timer { Interval = 700 };
        timer.Tick += async (_, _) =>
        {
            timer.Stop();
            timer.Dispose();

            try
            {
                List<DetectedGame> found = await Task.Run(GameLibrary.Scan);
                int added = GameLibrary.Merge(_settings, found);
                bool covers = await CoverArt.DownloadMissingAsync(
                    _settings.Games, null, CancellationToken.None);

                if (added > 0 || covers)
                {
                    SettingsStore.Save(_settings);
                    RebuildMenu();
                }
            }
            catch (Exception ex)
            {
                Log.Write($"library scan failed: {ex.Message}");
            }
        };
        timer.Start();
    }

    private void OnStatusChanged(string status)
    {
        string text = $"LayoutGuard — {status}";
        if (text.Length > 63)
            text = text[..60] + "...";

        _tray.Text = text;
    }

    private void RebuildMenu()
    {
        ContextMenuStrip menu = _tray.ContextMenuStrip!;
        menu.Items.Clear();

        if (UpdateCenter.Offer is { } offer)
        {
            menu.Items.Add(new ToolStripMenuItem(
                string.Format(Locale.T("tray.update"), AppVersion.Text(offer.Version)),
                null,
                (_, _) => UpdateCenter.Show(_openSettings)));
            menu.Items.Add(new ToolStripSeparator());
        }

        menu.Items.Add(new ToolStripMenuItem(
            _settings.Enabled ? Locale.T("tray.on") : Locale.T("tray.off"),
            null,
            (_, _) => ToggleEnabled()));

        menu.Items.Add(new ToolStripMenuItem(
            Locale.T("tray.add"),
            null,
            (_, _) => AddCurrentWindow()));

        var gamesMenu = new ToolStripMenuItem(string.Format(Locale.T("tray.games"), _settings.Games.Count));

        if (_settings.Games.Count == 0)
        {
            gamesMenu.DropDownItems.Add(new ToolStripMenuItem(Locale.T("tray.empty")) { Enabled = false });
        }
        else
        {
            foreach (GameRule game in _settings.Games)
            {
                GameRule captured = game;
                string state = captured.Enabled ? "English ✓" : "English ✗";

                var item = new ToolStripMenuItem(
                    $"{state}  {captured.DisplayName(maxLength: 45)}",
                    null,
                    (_, _) =>
                    {
                        captured.Enabled = !captured.Enabled;
                        SettingsStore.Save(_settings);
                        RebuildMenu();
                    });

                item.ToolTipText = captured.Enabled
                    ? Locale.T("tray.tip.on")
                    : Locale.T("tray.tip.off");

                gamesMenu.DropDownItems.Add(item);
            }
        }

        menu.Items.Add(gamesMenu);
        menu.Items.Add(new ToolStripMenuItem(Locale.T("tray.settings"), null, (_, _) => OpenSettings(settingsPage: true)));
        if (UpdateCenter.Offer is null)
        {
            menu.Items.Add(new ToolStripMenuItem(
                Locale.T("tray.check"),
                null,
                (_, _) => UpdateCenter.Show(_openSettings, refresh: true)));
        }

        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem(Locale.T("tray.exit"), null, (_, _) => ExitApp()));
    }

    private void ToggleEnabled()
    {
        _settings.Enabled = !_settings.Enabled;
        SettingsStore.Save(_settings);
        UpdateIcon();
        RebuildMenu();
    }

    private void AddCurrentWindow()
    {
        IntPtr hwnd = _manager.LastExternalWindow;
        if (hwnd == IntPtr.Zero)
            hwnd = NativeMethods.GetForegroundWindow();

        if (hwnd == IntPtr.Zero)
        {
            ShowInfo(Locale.T("tray.noWindow"));
            return;
        }

        NativeMethods.GetWindowThreadProcessId(hwnd, out uint pid);
        if (pid == (uint)Environment.ProcessId)
        {
            ShowInfo(Locale.T("tray.switchFirst"));
            return;
        }

        string process = WindowInfo.NormalizeProcessName(WindowInfo.ProcessName(pid));
        if (process.Length == 0)
            return;

        if (_settings.OwnsProcess(process))
        {
            ShowInfo(string.Format(Locale.T("tray.exists"), process));
            return;
        }

        string title = WindowInfo.Title(hwnd).Trim();
        string name = title.Length > 0 ? title : process;
        if (name.Length > 60)
            name = name[..60];

        var rule = new GameRule
        {
            Name = name,
            ProcessName = process,
            WindowTitleContains = "",
            Enabled = true,
            AutoDetected = false,
            ProcessPath = WindowInfo.ProcessPath(pid) ?? ""
        };

        if (_openSettings is { IsDisposed: false })
        {
            _openSettings.IncludeGame(rule);
        }
        else
        {
            GameLibrary.UnignoreProcess(_settings, process);
            _settings.Games.Add(rule);
            SettingsStore.Save(_settings);
            RebuildMenu();
        }

        ShowInfo(string.Format(Locale.T("tray.added"), rule.DisplayName(maxLength: 45)));
    }

    private int _openingSettings;

    private void OpenSettings(bool settingsPage = false)
    {
        if (Interlocked.Exchange(ref _openingSettings, 1) == 1)
            return;

        SettingsForm? opened = null;
        try
        {
            if (_openSettings is { IsDisposed: false } open)
            {
                open.Activate();
                return;
            }

            AppSettings draft = SettingsStore.Clone(_settings);
            using var form = new SettingsForm(draft, settingsPage);
            opened = form;
            _openSettings = form;
            form.Committed += (_, _) =>
            {
                SettingsStore.Apply(_settings, draft);
                SettingsStore.Save(_settings);
                Startup.Apply(_settings.StartWithWindows);
                _manager.ApplySettings();
                UpdateIcon();
                RebuildMenu();
            };
            form.ShowDialog();
        }
        catch (Exception ex)
        {
            Log.Crash(ex, "settings window failed");
        }
        finally
        {
            if (opened is not null)
                _openSettings = null;
            Interlocked.Exchange(ref _openingSettings, 0);
        }
    }

    private void RefreshLayoutMark()
    {
        string next = KeyboardLayout.Abbreviation();
        if (next == _layoutLabel)
            return;

        _layoutLabel = next;
        UpdateIcon();
    }

    private void UpdateIcon()
    {
        Icon next = CreateIcon(_settings.Enabled, _layoutLabel);
        Icon previous = _icon;
        _icon = next;
        _tray.Icon = next;
        previous.Dispose();
    }

    private void ExitApp()
    {
        SettingsStore.Save(_settings);
        _layoutTimer.Stop();
        _layoutTimer.Dispose();
        _tray.Visible = false;
        _manager.Dispose();
        _tray.Dispose();
        _icon.Dispose();
        ExitThread();
    }

    private void OnUpdateReady(ReleaseInfo offer)
    {
        ShowInfo(string.Format(Locale.T("tray.updateReady"), AppVersion.Text(offer.Version)));
        UpdateCenter.Show(_openSettings);
    }

    private void RestartForUpdate()
    {
        SettingsStore.Save(_settings);
        Environment.Exit(0);
    }

    private void ShowInfo(string text)
    {
        _tray.ShowBalloonTip(3000, "LayoutGuard", text, ToolTipIcon.Info);
    }

    private static Icon CreateIcon(bool enabled, string layout)
    {
        int size = NativeMethods.GetSystemMetrics(NativeMethods.SmCxSmIcon);
        if (size < 16)
            size = 16;

        var bitmap = new Bitmap(size, size);
        try
        {
            using (Graphics graphics = Graphics.FromImage(bitmap))
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                graphics.Clear(enabled
                    ? Theme.Accent
                    : Color.FromArgb(72, 74, 84));

                DrawLayoutLabel(graphics, layout, size);
            }

            IntPtr handle = bitmap.GetHicon();
            try
            {
                return (Icon)Icon.FromHandle(handle).Clone();
            }
            finally
            {
                NativeMethods.DestroyIcon(handle);
            }
        }
        finally
        {
            bitmap.Dispose();
        }
    }

    private static void DrawLayoutLabel(Graphics graphics, string layout, int size)
    {
        if (string.IsNullOrEmpty(layout))
            layout = "—";

        using var font = new Font("Segoe UI", 64f, FontStyle.Bold, GraphicsUnit.Pixel);
        using var format = new StringFormat(StringFormat.GenericTypographic)
        {
            FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip
        };

        float margin = Math.Max(0.5f, size * 0.04f);
        int count = layout.Length;
        float gap = count > 1 ? Math.Max(0.4f, size * 0.02f) : 0f;
        float cellW = (size - margin * 2f - gap * (count - 1)) / count;
        float cellH = size - margin * 2f;
        using var brush = new SolidBrush(Color.White);

        for (int i = 0; i < count; i++)
        {
            RectangleF bounds = GlyphBounds(graphics, layout[i].ToString(), font, format);
            float scale = Math.Min(cellW / bounds.Width, cellH / bounds.Height);
            float width = bounds.Width * scale;
            float height = bounds.Height * scale;
            float x = margin + i * (cellW + gap) + (cellW - width) / 2f;
            float y = margin + (cellH - height) / 2f;

            GraphicsState state = graphics.Save();
            graphics.TranslateTransform(x, y);
            graphics.ScaleTransform(scale, scale);
            graphics.TranslateTransform(-bounds.X, -bounds.Y);
            graphics.DrawString(layout[i].ToString(), font, brush, 0f, 0f, format);
            graphics.Restore(state);
        }
    }

    private static RectangleF GlyphBounds(Graphics graphics, string letter, Font font, StringFormat format)
    {
        format.SetMeasurableCharacterRanges([new CharacterRange(0, letter.Length)]);
        Region[] regions = graphics.MeasureCharacterRanges(
            letter, font, new RectangleF(0, 0, 400, 160), format);

        try
        {
            if (regions.Length == 0)
                return new RectangleF(0, 0, 40, 48);

            RectangleF bounds = regions[0].GetBounds(graphics);
            if (bounds.Width < 1f || bounds.Height < 1f)
                return new RectangleF(0, 0, 40, 48);

            bounds.Inflate(1f, 1f);
            return bounds;
        }
        finally
        {
            foreach (Region region in regions)
                region.Dispose();
        }
    }
}
