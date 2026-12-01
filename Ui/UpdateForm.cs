using System.Drawing.Drawing2D;

namespace LayoutGuard;

internal sealed class UpdateForm : Form
{
    private readonly bool _refreshOnOpen;
    private readonly CancellationTokenSource _lifetime = new();
    private readonly Label _kicker;
    private readonly Label _title;
    private readonly Label _lead;
    private readonly VersionCard _card;
    private readonly Label _notesCaption;
    private readonly Panel _notesHost;
    private readonly PrettyScroll _notesScroll;
    private readonly Label _notes;
    private readonly Label _status;
    private readonly UpdateMeter _meter;
    private readonly RoundButton _restart;
    private readonly RoundButton _download;
    private readonly RoundButton _next;
    private readonly RoundButton _later;
    private bool _arranging;

    public UpdateForm(bool refreshOnOpen)
    {
        _refreshOnOpen = refreshOnOpen;

        Text = "Layout Guard";
        Icon = AppIcon.Copy();
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = true;
        ShowInTaskbar = true;
        BackColor = Theme.Background;
        ForeColor = Theme.Text;
        Font = Theme.Font(9.5f);
        DoubleBuffered = true;
        AutoScaleMode = AutoScaleMode.Dpi;
        KeyPreview = true;

        _kicker = new Label
        {
            AutoSize = true,
            Font = Theme.Font(8.25f, FontStyle.Bold),
            ForeColor = Ui.Mix(Theme.Muted, Theme.Accent, 0.72f),
            BackColor = Theme.Background,
            UseMnemonic = false
        };
        _title = new Label
        {
            AutoSize = true,
            Font = Theme.Font(20f, FontStyle.Bold),
            ForeColor = Theme.Text,
            BackColor = Theme.Background,
            UseMnemonic = false
        };
        _lead = new Label
        {
            AutoSize = true,
            Font = Theme.Font(9.5f),
            ForeColor = Theme.Muted,
            BackColor = Theme.Background,
            UseMnemonic = false
        };
        _card = new VersionCard();
        _notesCaption = new Label
        {
            AutoSize = true,
            Font = Theme.Font(8.25f, FontStyle.Bold),
            ForeColor = Ui.Mix(Theme.Muted, Theme.Accent, 0.72f),
            BackColor = Theme.Background,
            UseMnemonic = false
        };
        _notes = new Label
        {
            AutoSize = true,
            Font = Theme.Font(9f),
            ForeColor = Theme.Text,
            BackColor = Theme.Surface,
            Padding = new Padding(16, 14, 22, 14),
            UseMnemonic = false
        };
        _notesScroll = new PrettyScroll { Dock = DockStyle.Fill, BackColor = Theme.Surface };
        _notesScroll.Controls.Add(_notes);
        _notesHost = new Panel { BackColor = Theme.Surface };
        _notesHost.Controls.Add(_notesScroll);
        _status = new Label
        {
            AutoSize = false,
            Font = Theme.Font(8.75f),
            ForeColor = Theme.Muted,
            BackColor = Theme.Background,
            UseMnemonic = false
        };
        _meter = new UpdateMeter { Visible = false };
        _restart = new RoundButton { Accent = true };
        _download = new RoundButton();
        _next = new RoundButton();
        _later = new RoundButton();

        _restart.Click += async (_, _) => await OnPrimaryAsync();
        _download.Click += async (_, _) => await OnDownloadAsync();
        _next.Click += async (_, _) => await OnNextAsync();
        _later.Click += (_, _) => Close();

        Controls.Add(_kicker);
        Controls.Add(_title);
        Controls.Add(_lead);
        Controls.Add(_card);
        Controls.Add(_notesCaption);
        Controls.Add(_notesHost);
        Controls.Add(_status);
        Controls.Add(_meter);
        Controls.Add(_restart);
        Controls.Add(_download);
        Controls.Add(_next);
        Controls.Add(_later);

        KeyDown += (_, e) =>
        {
            if (UpdateCenter.Busy)
                return;

            if (e.KeyCode == Keys.Escape)
            {
                Close();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Enter && _restart.Visible && _restart.Enabled)
            {
                _ = OnPrimaryAsync();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
        };

        UpdateCenter.Changed += OnStateChanged;
        Locale.Changed += OnStateChanged;
        ClientSize = new Size(560, 420);
    }

    public async Task RefreshReleaseAsync()
    {
        await UpdateCenter.CheckAsync();
        ApplyView();
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        ApplyView();
        if (_refreshOnOpen || UpdateCenter.Availability == UpdateAvailability.Unknown)
            await UpdateCenter.CheckAsync();
        ApplyView();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        LayoutContent();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (UpdateCenter.Busy && e.CloseReason == CloseReason.UserClosing)
            _lifetime.Cancel();

        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            UpdateCenter.Changed -= OnStateChanged;
            Locale.Changed -= OnStateChanged;
            _lifetime.Cancel();
            _lifetime.Dispose();
        }

        base.Dispose(disposing);
    }

    private void OnStateChanged()
    {
        if (IsDisposed)
            return;

        if (InvokeRequired)
        {
            BeginInvoke(ApplyView);
            return;
        }

        ApplyView();
    }

    private async Task OnPrimaryAsync()
    {
        if (UpdateCenter.Availability == UpdateAvailability.Failed)
        {
            await UpdateCenter.CheckAsync();
            return;
        }

        if (!await EnsurePackageAsync())
            return;

        _status.Text = Locale.T("update.restarting");
        _status.ForeColor = Theme.Accent;
        if (!UpdateCenter.ApplyNow())
            ApplyView();
    }

    private async Task OnDownloadAsync()
    {
        await EnsurePackageAsync();
    }

    private async Task OnNextAsync()
    {
        if (!await EnsurePackageAsync())
            return;

        UpdateCenter.ScheduleCurrent();
        Close();
    }

    private async Task<bool> EnsurePackageAsync()
    {
        ReleaseInfo? offer = UpdateCenter.Offer;
        if (offer is null)
            return false;
        if (UpdateStore.IsReady(offer.Version))
            return true;

        _meter.Visible = true;
        _meter.Indeterminate = false;
        _meter.Value = 0;
        LayoutContent();

        var progress = new Progress<double>(value =>
        {
            if (IsDisposed)
                return;

            _meter.Value = value;
            _status.Text = string.Format(
                Locale.T("update.downloading"),
                Math.Clamp((int)Math.Round(value * 100), 0, 100));
            _status.ForeColor = Theme.Muted;
        });

        bool ok = await UpdateCenter.DownloadAsync(progress, _lifetime.Token);
        ApplyView();
        return ok;
    }

    private void ApplyView()
    {
        if (IsDisposed)
            return;

        string current = AppVersion.Text(AppVersion.Current);
        ReleaseInfo? offer = UpdateCenter.Offer;
        bool busy = UpdateCenter.Busy;
        bool available = offer is not null && UpdateCenter.Availability == UpdateAvailability.Available;
        bool ready = available && UpdateStore.IsReady(offer!.Version);
        bool scheduled = available && UpdateStore.IsScheduled(offer!.Version);
        bool failed = UpdateCenter.Availability == UpdateAvailability.Failed;
        bool checking = UpdateCenter.Availability is UpdateAvailability.Unknown or UpdateAvailability.Checking;

        _kicker.Text = Locale.T("update.kicker");
        _notesCaption.Text = Locale.T("update.notes");

        if (checking)
        {
            _title.Text = Locale.T("update.checkingTitle");
            _lead.Text = Locale.T("update.checking");
        }
        else if (available)
        {
            _title.Text = Locale.T("update.title");
            _lead.Text = Locale.T("update.lead");
        }
        else if (UpdateCenter.Availability == UpdateAvailability.None)
        {
            _title.Text = Locale.T("update.none.title");
            _lead.Text = string.Format(Locale.T("update.none.lead"), current);
        }
        else if (failed && UpdateCenter.Problem == UpdateProblem.NoAsset)
        {
            _title.Text = Locale.T("update.failedTitle");
            _lead.Text = Locale.T("update.noAsset");
        }
        else if (failed)
        {
            _title.Text = Locale.T("update.failedTitle");
            _lead.Text = Locale.T("update.failed");
        }
        else
        {
            _title.Text = Locale.T("update.current.title");
            _lead.Text = string.Format(Locale.T("update.current.lead"), current);
        }

        _card.SetVersions(
            AppVersion.Current,
            available ? offer!.Version : null,
            Locale.T(available ? "update.now" : "update.installed"),
            Locale.T("update.next"));

        _notesHost.Visible = available;
        _notesCaption.Visible = available;
        if (available)
        {
            _notes.Text = string.IsNullOrWhiteSpace(offer!.Notes)
                ? Locale.T("update.noNotes")
                : offer.Notes;
        }

        _meter.Visible = checking || busy;
        if (!busy)
            _meter.Indeterminate = true;

        if (busy)
        {
            _status.Text = string.Format(
                Locale.T("update.downloading"),
                Math.Clamp((int)Math.Round(_meter.Value * 100), 0, 100));
            _status.ForeColor = Theme.Muted;
        }
        else if (available && UpdateCenter.Problem == UpdateProblem.Rejected)
        {
            _status.Text = Locale.T("update.badfile");
            _status.ForeColor = Theme.Danger;
        }
        else if (available && UpdateCenter.Problem == UpdateProblem.Offline)
        {
            _status.Text = Locale.T("update.failed");
            _status.ForeColor = Theme.Danger;
        }
        else if (UpdateCenter.Problem == UpdateProblem.Replace)
        {
            _status.Text = Locale.T("update.replaceFailed");
            _status.ForeColor = Theme.Danger;
        }
        else if (scheduled)
        {
            _status.Text = Locale.T("update.scheduled");
            _status.ForeColor = Theme.Accent;
        }
        else if (ready)
        {
            _status.Text = Locale.T("update.ready");
            _status.ForeColor = Theme.Accent;
        }
        else
        {
            _status.Text = "";
        }

        bool actions = available && !checking;
        _restart.Visible = actions || failed;
        _download.Visible = actions;
        _next.Visible = actions;
        _later.Visible = true;

        _restart.Accent = true;
        _later.Accent = !actions && !failed;
        _restart.Text = failed ? Locale.T("update.retry") : Locale.T("update.restart");
        _download.Text = ready ? Locale.T("update.downloaded") : Locale.T("update.download");
        _next.Text = scheduled ? Locale.T("update.scheduledButton") : Locale.T("update.nextLaunch");
        _later.Text = actions ? Locale.T("update.notNow") : Locale.T("update.close");

        _restart.Enabled = !busy;
        _download.Enabled = actions && !busy && !ready;
        _next.Enabled = actions && !busy && !scheduled;
        _later.Enabled = !busy;

        LayoutContent();
    }

    private void LayoutContent()
    {
        if (_arranging || IsDisposed || _kicker is null)
            return;

        int pad = 28;
        int width = ClientSize.Width - pad * 2;
        if (width < 280)
            return;

        _arranging = true;
        try
        {
            int y = 22;
            Place(_kicker, pad, ref y, width, 8);
            Place(_title, pad, ref y, width, 6);
            Place(_lead, pad, ref y, width, 16);

            _card.SetBounds(pad, y, width, 96);
            y = _card.Bottom + 16;

            if (_notesCaption.Visible)
            {
                Place(_notesCaption, pad, ref y, width, 8);
                _notesHost.SetBounds(pad, y, width, 148);
                _notes.MaximumSize = new Size(Math.Max(40, _notesHost.Width - 6), 0);
                _notesScroll.PerformLayout();
                using GraphicsPath path = Ui.Rounded(new RectangleF(0, 0, _notesHost.Width, _notesHost.Height), 14);
                _notesHost.Region?.Dispose();
                _notesHost.Region = new Region(path);
                y = _notesHost.Bottom + 14;
            }

            _status.SetBounds(pad, y, width, string.IsNullOrEmpty(_status.Text) ? 0 : 22);
            y = _status.Bottom + (_status.Height == 0 ? 0 : 10);

            if (_meter.Visible)
            {
                _meter.SetBounds(pad, y, width, 8);
                y = _meter.Bottom + 16;
            }
            else
            {
                y += 6;
            }

            PlaceButton(_restart, pad, width, ref y);
            PlaceButton(_download, pad, width, ref y);
            PlaceButton(_next, pad, width, ref y);
            if (_later.Visible)
            {
                _later.SetBounds(pad, y, width, 36);
                y = _later.Bottom;
            }

            int height = y + 24;
            if (ClientSize.Height != height)
            {
                ClientSize = new Size(ClientSize.Width, height);
                if (Visible)
                {
                    if (Owner is not null)
                        CenterToParent();
                    else
                        CenterToScreen();
                }
            }
        }
        finally
        {
            _arranging = false;
        }
    }

    private static void Place(Label label, int x, ref int y, int width, int gap)
    {
        label.MaximumSize = new Size(width, 0);
        label.Location = new Point(x, y);
        y = label.Bottom + gap;
    }

    private static void PlaceButton(Control button, int x, int width, ref int y)
    {
        if (!button.Visible)
            return;

        button.SetBounds(x, y, width, 40);
        y = button.Bottom + 8;
    }

    private sealed class VersionCard : Control
    {
        private readonly Font _captionFont = Theme.Font(8.25f);
        private readonly Font _versionFont = Theme.Font(18f, FontStyle.Bold);
        private readonly IDisposable _motion;
        private Version _from = AppVersion.Current;
        private Version? _to;
        private string _left = "";
        private string _right = "";
        private float _glow;

        public VersionCard()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            BackColor = Theme.Background;
            Height = 96;
            _motion = Motion.Every(Tick);
        }

        public void SetVersions(Version from, Version? to, string left, string right)
        {
            _from = from;
            _to = to;
            _left = left;
            _right = right;
            Invalidate();
        }

        private void Tick()
        {
            float goal = _to is null ? 0.35f : 0.5f + 0.5f * MathF.Sin((float)(Environment.TickCount64 / 700.0));
            float next = Motion.Towards(_glow, goal, 0.08f);
            if (next == _glow)
                return;

            _glow = next;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Color top = Ui.Mix(Theme.Surface, Theme.SurfaceHover, 0.45f);
            Color bottom = Ui.Mix(Theme.Surface, Theme.Background, 0.22f);
            if (_to is not null)
                top = Ui.Mix(top, Theme.Accent, 0.08f + 0.06f * _glow);

            Ui.FillRoundedGradient(g, rect, 16, top, bottom, LinearGradientMode.Vertical);
            Ui.DrawRounded(
                g,
                rect,
                16,
                Ui.Mix(Theme.Border, Theme.Accent, _to is null ? 0.25f : 0.45f + 0.4f * _glow));

            if (_to is null)
            {
                DrawColumn(g, rect, _left, AppVersion.Text(_from), Theme.Muted, Theme.Text);
                return;
            }

            float pillX = Width * 0.52f;
            var pill = new RectangleF(pillX, 14, Width - pillX - 14, Height - 28);
            Color pillTop = Ui.Mix(Theme.AccentHover, Color.White, 0.08f + 0.06f * _glow);
            Ui.FillRoundedGradient(g, pill, 12, pillTop, Theme.Accent, LinearGradientMode.Vertical);

            var left = new RectangleF(8, 8, pillX - 16, Height - 16);
            DrawColumn(g, left, _left, AppVersion.Text(_from), Theme.Muted, Theme.Text);
            DrawColumn(g, pill, _right, AppVersion.Text(_to), Color.FromArgb(232, 228, 255), Color.White);

            float cy = Height / 2f;
            float cx = pillX - 8;
            using var pen = new Pen(Ui.Mix(Theme.Muted, Theme.Accent, 0.7f), 1.8f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round
            };
            g.DrawLine(pen, cx - 8, cy - 5, cx, cy);
            g.DrawLine(pen, cx - 8, cy + 5, cx, cy);
        }

        private void DrawColumn(Graphics g, RectangleF area, string caption, string version, Color captionColor, Color versionColor)
        {
            var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
            TextRenderer.DrawText(
                g,
                caption,
                _captionFont,
                new Rectangle((int)area.X, (int)area.Y + 6, (int)area.Width, 18),
                captionColor,
                flags);
            TextRenderer.DrawText(
                g,
                version,
                _versionFont,
                new Rectangle((int)area.X, (int)area.Y + 26, (int)area.Width, 36),
                versionColor,
                flags);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _motion.Dispose();
                _captionFont.Dispose();
                _versionFont.Dispose();
            }

            base.Dispose(disposing);
        }
    }

    private sealed class UpdateMeter : Control
    {
        private readonly IDisposable _motion;
        private double _value;
        private bool _indeterminate = true;
        private float _phase;

        public UpdateMeter()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            Height = 8;
            BackColor = Theme.Background;
            _motion = Motion.Every(Tick);
        }

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public double Value
        {
            get => _value;
            set
            {
                double next = Math.Clamp(value, 0d, 1d);
                if (Math.Abs(next - _value) < 0.001)
                    return;

                _value = next;
                Invalidate();
            }
        }

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool Indeterminate
        {
            get => _indeterminate;
            set
            {
                _indeterminate = value;
                Invalidate();
            }
        }

        private void Tick()
        {
            if (!_indeterminate || !Visible)
                return;

            _phase += 0.012f;
            if (_phase > 1f)
                _phase -= 1f;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var track = new RectangleF(0, 0, Width, Height);
            float radius = Height / 2f;
            Ui.FillRounded(g, track, radius, Ui.Mix(Theme.Border, Theme.Background, 0.35f));

            using GraphicsPath clip = Ui.Rounded(track, radius);
            g.SetClip(clip);

            if (_indeterminate)
            {
                float blob = Math.Max(36f, Width * 0.34f);
                float x = -blob + (Width + blob) * _phase;
                Ui.FillRoundedGradient(
                    g,
                    new RectangleF(x, 0, blob, Height),
                    radius,
                    Theme.AccentHover,
                    Theme.Accent,
                    LinearGradientMode.Horizontal);
            }
            else if (_value > 0)
            {
                Ui.FillRoundedGradient(
                    g,
                    new RectangleF(0, 0, Math.Max(radius * 2, (float)(Width * _value)), Height),
                    radius,
                    Theme.AccentHover,
                    Theme.Accent,
                    LinearGradientMode.Horizontal);
            }

            g.ResetClip();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                _motion.Dispose();

            base.Dispose(disposing);
        }
    }
}
