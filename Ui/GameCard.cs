using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;

namespace LayoutGuard;

internal sealed class GameCard : Control
{
    private const int PosterX = 8;
    private const int PosterY = 8;

    private static readonly Font NameFont = Theme.Font(10f, FontStyle.Bold);
    private static readonly Font SourceFont = Theme.Font(8f);
    private static readonly Font MarkFont = Theme.Font(8f, FontStyle.Bold);
    private static readonly Font DeleteFont = Theme.Font(9f, FontStyle.Bold);
    private static readonly Font LaunchFont = Theme.Font(8.5f, FontStyle.Bold);
    private const int LaunchHeight = 28;

    private readonly GameRule _rule;
    private readonly Image? _icon;
    private readonly IDisposable _motion;

    private Image? _poster;
    private Bitmap? _fitted;
    private Bitmap? _frame;
    private Size _fittedSlot;
    private int _frameKey = int.MinValue;
    private bool _hover;
    private float _lift;
    private float _knob;
    private bool _hoverToggle;
    private bool _hoverDelete;
    private bool _hoverLaunch;
    private bool _running;
    private float _glow;
    private readonly bool _canLaunch;
    private Rectangle _posterRect;
    private Rectangle _nameRect;
    private Rectangle _toggleRect;
    private Rectangle _deleteRect;
    private Rectangle _launchRect;
    private TextBox? _editor;
    private bool _hoverName;

    public GameCard(GameRule rule)
    {
        _rule = rule;
        _icon = IconCache.Get(rule.ProcessPath);
        _poster = CoverArt.TryLoad(rule.PosterPath);
        _knob = rule.Enabled ? 1f : 0f;
        _canLaunch = rule.CanLaunch;

        Margin = new Padding(0, 0, 12, 14);
        ApplyWidth(176);

        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);

        BackColor = Theme.Background;
        UpdateRegions();
        _motion = Motion.Every(Tick);
    }

    private void Tick()
    {
        float lift = Motion.Towards(_lift, _hover ? 1f : 0f, 0.18f);
        float knob = Motion.Towards(_knob, _rule.Enabled ? 1f : 0f, 0.28f);
        float glow = Motion.Towards(_glow, _running ? 1f : 0f, 0.12f);
        bool live = _running || glow > 0.004f;
        if (lift == _lift && knob == _knob && glow == _glow && !live)
            return;

        _lift = lift;
        _knob = knob;
        _glow = glow;
        Invalidate();
    }

    public void SetRunning(bool running)
    {
        if (IsDisposed || _running == running)
            return;

        _running = running;
        Invalidate();
    }

    private string SourceLabel()
    {
        string store = _rule.Store.Trim();
        if (store.Length > 0)
            return store;

        return _rule.AutoDetected ? Locale.T("source.auto") : Locale.T("source.manual");
    }

    public GameRule Rule => _rule;

    public event EventHandler? Changed;

    public event EventHandler? Renamed;

    public event EventHandler? RemoveRequested;

    public void NotifyPoster()
    {
        if (IsDisposed)
            return;

        _poster = CoverArt.TryLoad(_rule.PosterPath);
        ClearPosterFrames();
        Invalidate();
    }

    public void ApplyWidth(int width)
    {
        width = Math.Clamp(width, 156, 240);
        int posterW = width - PosterX * 2;
        int posterH = (int)Math.Round(posterW * 1.45);
        int height = posterH + PosterY + 10 + 40 + 28 + 8 + LaunchHeight;
        if (Width == width && Height == height && _posterRect.Width == posterW)
            return;

        Size = new Size(width, height);
        UpdateRegions(posterW, posterH);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        int posterW = Math.Max(1, Width - PosterX * 2);
        int posterH = (int)Math.Round(posterW * 1.45);
        UpdateRegions(posterW, posterH);
    }

    private void UpdateRegions()
        => UpdateRegions(Math.Max(1, Width - PosterX * 2), Math.Max(1, _posterRect.Height));

    private void UpdateRegions(int posterW, int posterH)
    {
        _posterRect = new Rectangle(PosterX, PosterY, posterW, posterH);
        _nameRect = new Rectangle(12, _posterRect.Bottom + 8, Math.Max(20, Width - 24), 38);
        int metaTop = _posterRect.Bottom + 48;
        _toggleRect = new Rectangle(Width - 12 - 42, metaTop, 42, 20);
        _deleteRect = new Rectangle(_posterRect.Right - 30, _posterRect.Y + 8, 24, 24);
        _launchRect = new Rectangle(12, metaTop + 28, Math.Max(20, Width - 24), LaunchHeight);
        PlaceEditor();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        float phase = ShimmerPhase();
        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        Color top = Ui.Mix(Theme.Surface, Theme.SurfaceHover, 0.45f + 0.55f * _lift);
        Color bottom = Ui.Mix(Theme.Surface, Theme.Background, 0.28f);
        if (_glow > 0.01f)
        {
            float breathe = 0.7f + 0.3f * (0.5f + 0.5f * MathF.Sin(phase * MathF.Tau));
            top = Ui.Mix(top, ShimmerColor(phase), 0.2f * _glow * breathe);
            bottom = Ui.Mix(bottom, ShimmerColor(phase + 0.45f), 0.14f * _glow * breathe);
        }

        Ui.FillRoundedGradient(g, rect, 16, top, bottom, LinearGradientMode.Vertical);
        Ui.DrawRounded(g, rect, 16, Ui.Mix(Theme.Border, Theme.Accent, 0.35f + 0.65f * _lift), 1.25f);

        DrawPoster(g);
        DrawShimmer(g, phase);

        int textRight = _toggleRect.Left - 28;
        if (_editor is null)
        {
            TextRenderer.DrawText(
                g,
                _rule.DisplayName(),
                NameFont,
                _nameRect,
                _hoverName || _rule.Enabled ? Theme.Text : Theme.Muted,
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        TextRenderer.DrawText(
            g,
            SourceLabel(),
            SourceFont,
            new Rectangle(12, _toggleRect.Top - 1, Math.Max(20, textRight - 12), 22),
            Theme.Muted,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        TextRenderer.DrawText(
            g,
            "EN",
            MarkFont,
            new Rectangle(_toggleRect.Left - 24, _toggleRect.Top - 1, 22, 22),
            _rule.Enabled ? Theme.Accent : Theme.Muted,
            TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

        DrawToggle(g);
        DrawLaunch(g);
        if (_lift > 0.08f)
            DrawDelete(g);
    }

    private void DrawPoster(Graphics g)
    {
        Bitmap frame = PosterFrame(_lift);
        GraphicsState state = g.Save();
        g.SmoothingMode = SmoothingMode.None;
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        using (GraphicsPath clip = Ui.Rounded(_posterRect, 12))
            g.SetClip(clip);

        g.DrawImageUnscaled(frame, _posterRect.Location);
        g.Restore(state);
        Ui.DrawRounded(
            g,
            _posterRect,
            12,
            Ui.Mix(Color.FromArgb(90, Theme.Accent), Theme.AccentHover, _lift));
    }

    /// <summary>
    /// Zoom is a center crop of a once-fitted poster, blitted 1:1.
    /// A live ScaleTransform resamples the photo on every frame and the picture shivers.
    /// </summary>
    private Bitmap PosterFrame(float lift)
    {
        EnsureFitted();
        int key = ZoomKey(lift);
        if (_frame is not null && _frameKey == key && _frame.Size == _posterRect.Size)
            return _frame;

        _frame?.Dispose();
        var frame = new Bitmap(_posterRect.Width, _posterRect.Height, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(frame))
        {
            g.Clear(Theme.Surface);
            g.SmoothingMode = SmoothingMode.None;
            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.CompositingMode = CompositingMode.SourceCopy;

            if (_fitted is not null)
            {
                Rectangle crop = ZoomCrop(_fitted.Size, lift);
                using var attributes = new ImageAttributes();
                attributes.SetWrapMode(WrapMode.TileFlipXY);
                g.DrawImage(
                    _fitted,
                    new Rectangle(0, 0, frame.Width, frame.Height),
                    crop.X,
                    crop.Y,
                    crop.Width,
                    crop.Height,
                    GraphicsUnit.Pixel,
                    attributes);
            }

            g.CompositingMode = CompositingMode.SourceOver;
            var shadeRect = new RectangleF(0, frame.Height * 0.55f, frame.Width, frame.Height * 0.45f);
            using var shade = new LinearGradientBrush(
                shadeRect,
                Color.FromArgb(0, 8, 6, 16),
                Color.FromArgb(90, 8, 6, 18),
                LinearGradientMode.Vertical);
            g.FillRectangle(shade, shadeRect);
        }

        _frame = frame;
        _frameKey = key;
        return frame;
    }

    private void EnsureFitted()
    {
        var slot = _posterRect.Size;
        if (slot.Width < 2 || slot.Height < 2)
            return;

        if (_fitted is not null && _fittedSlot == slot)
            return;

        _fitted?.Dispose();
        _frame?.Dispose();
        _frame = null;
        _frameKey = int.MinValue;

        var fitted = new Bitmap(slot.Width * 2, slot.Height * 2, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(fitted))
        {
            g.Clear(Theme.Surface);
            g.SmoothingMode = SmoothingMode.None;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.CompositingMode = CompositingMode.SourceCopy;
            PaintCover(g, new Rectangle(0, 0, fitted.Width, fitted.Height));
        }

        _fitted = fitted;
        _fittedSlot = slot;
    }

    private void PaintCover(Graphics g, Rectangle slot)
    {
        if (_poster is not null)
        {
            DrawCover(g, _poster, slot);
            return;
        }

        using var brush = new LinearGradientBrush(
            slot,
            Color.FromArgb(96, 72, 180),
            Color.FromArgb(22, 18, 42),
            LinearGradientMode.ForwardDiagonal);
        g.FillRectangle(brush, slot);

        if (_icon is not null)
        {
            float icon = slot.Width * (64f / Math.Max(1, _posterRect.Width));
            float top = slot.Height * (78f / Math.Max(1, _posterRect.Height));
            var iconRect = new RectangleF(slot.X + (slot.Width - icon) / 2f, slot.Y + top, icon, icon);
            g.DrawImage(_icon, iconRect);
            return;
        }

        float scale = slot.Width / (float)Math.Max(1, _posterRect.Width);
        using Font font = Theme.Font(22f * scale, FontStyle.Bold);
        TextRenderer.DrawText(
            g,
            Initial(),
            font,
            slot,
            Theme.Accent,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    private static int ZoomKey(float lift)
    {
        var crop = ZoomCrop(new Size(10_000, 10_000), lift);
        return crop.Y;
    }

    private static Rectangle ZoomCrop(Size size, float lift)
    {
        float zoom = 1f + 0.07f * Math.Clamp(lift, 0f, 1f);
        int insetX = (int)Math.Round(size.Width * (1f - 1f / zoom) / 2f);
        int insetY = (int)Math.Round(size.Height * (1f - 1f / zoom) / 2f);
        insetX = Math.Clamp(insetX, 0, Math.Max(0, size.Width / 2 - 1));
        insetY = Math.Clamp(insetY, 0, Math.Max(0, size.Height / 2 - 1));
        return new Rectangle(insetX, insetY, size.Width - insetX * 2, size.Height - insetY * 2);
    }

    private void ClearPosterFrames()
    {
        _fitted?.Dispose();
        _fitted = null;
        _fittedSlot = Size.Empty;
        _frame?.Dispose();
        _frame = null;
        _frameKey = int.MinValue;
    }

    private static void DrawCover(Graphics g, Image image, RectangleF destination)
    {
        float destinationAspect = destination.Width / destination.Height;
        float sourceAspect = image.Width / (float)image.Height;
        RectangleF source;
        if (sourceAspect > destinationAspect)
        {
            float width = image.Height * destinationAspect;
            source = new RectangleF((image.Width - width) / 2f, 0, width, image.Height);
        }
        else
        {
            float height = image.Width / destinationAspect;
            source = new RectangleF(0, (image.Height - height) / 2f, image.Width, height);
        }

        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.DrawImage(image, destination, source, GraphicsUnit.Pixel);
    }

    private void DrawToggle(Graphics g)
    {
        Color off = _hoverToggle ? Color.FromArgb(68, 72, 88) : Color.FromArgb(50, 53, 66);
        Color on = _hoverToggle ? Theme.AccentHover : Theme.Accent;
        Ui.FillRounded(g, _toggleRect, 10, Ui.Mix(off, on, _knob));

        const float knob = 14;
        float travel = _toggleRect.Width - knob - 6;
        float x = _toggleRect.Left + 3 + travel * _knob;
        float y = _toggleRect.Top + 3;
        using var brush = new SolidBrush(Color.White);
        g.FillEllipse(brush, x, y, knob, knob);
    }

    private void DrawShimmer(Graphics g, float phase)
    {
        if (_glow < 0.02f || _posterRect.Width < 4 || _posterRect.Height < 4)
            return;

        GraphicsState state = g.Save();
        using (GraphicsPath clip = Ui.Rounded(_posterRect, 12))
            g.SetClip(clip);

        int wash = (int)(42 * _glow * (0.65f + 0.35f * MathF.Sin(phase * MathF.Tau)));
        using (var washBrush = new SolidBrush(Color.FromArgb(wash, ShimmerColor(phase + 0.2f))))
            g.FillRectangle(washBrush, _posterRect);

        float band = Math.Max(36f, _posterRect.Width * 0.5f);
        float travel = (phase * 1.15f) % 1f;
        float x = _posterRect.Left - band + (_posterRect.Width + band) * travel;
        var bandRect = new RectangleF(x, _posterRect.Top - 4, band, _posterRect.Height + 8);
        using (var sheen = new LinearGradientBrush(
                   bandRect,
                   Color.FromArgb(0, 180, 150, 255),
                   Color.FromArgb(1, 230, 210, 255),
                   LinearGradientMode.Horizontal))
        {
            int peak = (int)(120 * _glow);
            sheen.InterpolationColors = new ColorBlend
            {
                Colors =
                [
                    Color.FromArgb(0, 140, 110, 230),
                    Color.FromArgb(peak / 3, 168, 130, 255),
                    Color.FromArgb(peak, 236, 226, 255),
                    Color.FromArgb(peak / 2, 196, 120, 230),
                    Color.FromArgb(0, 120, 80, 210)
                ],
                Positions = [0f, 0.28f, 0.48f, 0.68f, 1f]
            };
            g.FillRectangle(sheen, bandRect);
        }

        g.Restore(state);

        float inset = 1.35f;
        var rim = new RectangleF(inset, inset, Width - inset * 2f, Height - inset * 2f);
        if (rim.Width < 4f || rim.Height < 4f)
            return;

        Color c1 = ShimmerColor(phase);
        Color c2 = ShimmerColor(phase + 0.33f);
        Color c3 = ShimmerColor(phase + 0.66f);
        using var rimBrush = new LinearGradientBrush(rim, c1, c2, phase * 360f);
        rimBrush.InterpolationColors = new ColorBlend
        {
            Colors = [c1, c2, c3, c1],
            Positions = [0f, 0.36f, 0.7f, 1f]
        };
        using var pen = new Pen(rimBrush, 1.6f + 1.3f * _glow);
        using GraphicsPath path = Ui.Rounded(rim, 15);
        g.DrawPath(pen, path);
    }

    private static float ShimmerPhase()
    {
        const double periodMs = 4200d;
        return (float)((Environment.TickCount64 % periodMs) / periodMs);
    }

    private static Color ShimmerColor(float phase)
    {
        phase = ((phase % 1f) + 1f) % 1f;
        (float At, Color Color)[] stops =
        [
            (0f, Color.FromArgb(108, 92, 230)),
            (0.22f, Color.FromArgb(176, 146, 255)),
            (0.46f, Color.FromArgb(86, 62, 196)),
            (0.68f, Color.FromArgb(206, 126, 214)),
            (0.84f, Color.FromArgb(132, 104, 240)),
            (1f, Color.FromArgb(108, 92, 230))
        ];

        for (int i = 1; i < stops.Length; i++)
        {
            if (phase > stops[i].At)
                continue;

            float span = stops[i].At - stops[i - 1].At;
            float amount = span <= 0.0001f ? 0f : (phase - stops[i - 1].At) / span;
            return Ui.Mix(stops[i - 1].Color, stops[i].Color, amount);
        }

        return stops[^1].Color;
    }

    private void DrawLaunch(Graphics g)
    {
        bool running = _running;
        bool enabled = running || _canLaunch;
        Color fill = !enabled
            ? Color.FromArgb(32, 34, 44)
            : running
                ? (_hoverLaunch
                    ? Color.FromArgb(176, 84, 132)
                    : Ui.Mix(Color.FromArgb(78, 40, 92), Theme.Accent, 0.48f))
                : (_hoverLaunch
                    ? Theme.Accent
                    : Ui.Mix(Theme.SurfaceHover, Theme.Accent, 0.28f));
        Ui.FillRounded(g, _launchRect, 8, fill);

        string label = Locale.T(running ? "card.stop" : "card.launch");
        Color text = !enabled
            ? Theme.Muted
            : running || _hoverLaunch ? Color.White : Theme.Text;

        Size size = TextRenderer.MeasureText(
            label,
            LaunchFont,
            new Size(_launchRect.Width, _launchRect.Height),
            TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        const int mark = 8;
        const int gap = 6;
        int total = mark + gap + size.Width;
        int x = _launchRect.X + Math.Max(0, (_launchRect.Width - total) / 2);
        int mid = _launchRect.Y + _launchRect.Height / 2;
        if (running)
            Ui.FillRounded(g, new RectangleF(x, mid - 4, mark, mark), 2f, text);
        else
        {
            using var brush = new SolidBrush(text);
            g.FillPolygon(
                brush,
                [
                    new Point(x, mid - 4),
                    new Point(x + 7, mid),
                    new Point(x, mid + 4)
                ]);
        }

        TextRenderer.DrawText(
            g,
            label,
            LaunchFont,
            new Rectangle(x + mark + gap, _launchRect.Y, Math.Max(8, _launchRect.Right - (x + mark + gap) - 4), _launchRect.Height),
            text,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
    }

    private void Launch()
    {
        if (!_canLaunch)
            return;

        try
        {
            if (!string.IsNullOrWhiteSpace(_rule.ProcessPath) && File.Exists(_rule.ProcessPath))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = _rule.ProcessPath,
                    UseShellExecute = true,
                    WorkingDirectory = Path.GetDirectoryName(_rule.ProcessPath) ?? ""
                });
                return;
            }

            string? steamId = _rule.LaunchSteamId;
            if (steamId is null)
                return;

            Process.Start(new ProcessStartInfo
            {
                FileName = "steam://rungameid/" + steamId,
                UseShellExecute = true
            });
        }
        catch
        {
        }
    }

    private void StopGame()
    {
        if (!_running)
            return;

        GameRule rule = _rule;
        _ = Task.Run(() => GameRun.Stop(rule));
    }

    private void DrawDelete(Graphics g)
    {
        int veil = (int)(150 + 70 * _lift);
        Ui.FillRounded(
            g,
            _deleteRect,
            8,
            _hoverDelete
                ? Color.FromArgb(veil, 150, 32, 48)
                : Color.FromArgb((int)(120 * _lift), 12, 10, 20));

        TextRenderer.DrawText(
            g,
            "✕",
            DeleteFont,
            _deleteRect,
            Color.FromArgb((int)(255 * Math.Clamp(_lift, 0.35f, 1f)), _hoverDelete ? Color.White : Theme.Text),
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
            TextFormatFlags.NoPrefix);
    }

    private string Initial()
    {
        string name = _rule.DisplayName();
        char letter = char.ToUpper(name[0], CultureInfo.CurrentCulture);
        return letter.ToString();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);

        bool hoverToggle = _toggleRect.Contains(e.Location);
        bool hoverDelete = _hover && _deleteRect.Contains(e.Location);
        bool hoverLaunch = (_running || _canLaunch) && _launchRect.Contains(e.Location);
        bool hoverName = _editor is null && _nameRect.Contains(e.Location);
        Cursor cursor = hoverToggle || hoverDelete || hoverLaunch
            ? Cursors.Hand
            : hoverName ? Cursors.IBeam : Cursors.Default;

        if (_hoverToggle != hoverToggle || _hoverDelete != hoverDelete ||
            _hoverLaunch != hoverLaunch || _hoverName != hoverName || Cursor != cursor)
        {
            _hoverToggle = hoverToggle;
            _hoverDelete = hoverDelete;
            _hoverLaunch = hoverLaunch;
            _hoverName = hoverName;
            Cursor = cursor;
            Invalidate();
        }
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _hover = true;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hover = false;
        _hoverToggle = false;
        _hoverDelete = false;
        _hoverLaunch = false;
        _hoverName = false;
        Cursor = Cursors.Default;
        Invalidate();
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            if (_toggleRect.Contains(e.Location))
            {
                _rule.Enabled = !_rule.Enabled;
                Changed?.Invoke(this, EventArgs.Empty);
                Invalidate();
                return;
            }

            if (_hover && _deleteRect.Contains(e.Location))
            {
                RemoveRequested?.Invoke(this, EventArgs.Empty);
                return;
            }

            if (_launchRect.Contains(e.Location))
            {
                if (_running)
                    StopGame();
                else
                    Launch();
                return;
            }

            if (_nameRect.Contains(e.Location))
            {
                BeginRename();
                return;
            }
        }

        base.OnMouseClick(e);
    }

    private void BeginRename()
    {
        if (_editor is not null || IsDisposed)
            return;

        string current = _rule.Name.Trim();
        var box = new TextBox
        {
            BorderStyle = BorderStyle.None,
            Font = NameFont,
            ForeColor = Theme.Text,
            BackColor = Theme.SurfaceHover,
            Text = current.Length > 0 ? current : _rule.DisplayName(),
            MaxLength = 80
        };
        box.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                EndRename(commit: true);
            }
            else if (e.KeyCode == Keys.Escape)
            {
                e.SuppressKeyPress = true;
                EndRename(commit: false);
            }
        };
        box.Leave += (_, _) => EndRename(commit: true);

        _editor = box;
        Controls.Add(box);
        PlaceEditor();
        box.Focus();
        box.SelectAll();
        Invalidate();
    }

    private void PlaceEditor()
    {
        if (_editor is null)
            return;

        int height = Math.Max(16, _editor.PreferredHeight);
        _editor.SetBounds(_nameRect.X, _nameRect.Y + 2, _nameRect.Width, height);
    }

    private void EndRename(bool commit)
    {
        if (_editor is null)
            return;

        TextBox box = _editor;
        _editor = null;
        string text = box.Text;
        Controls.Remove(box);
        box.Dispose();

        if (commit)
            ApplyName(text);

        Invalidate();
    }

    private void ApplyName(string text)
    {
        string name = text.Trim();
        if (name.Length > 80)
            name = name[..80];
        if (name.Length == 0 || name == _rule.Name.Trim())
            return;

        _rule.Name = name;
        _rule.ClearFailedPosterSearch();

        Changed?.Invoke(this, EventArgs.Empty);
        Renamed?.Invoke(this, EventArgs.Empty);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _editor?.Dispose();
            _editor = null;
            _motion.Dispose();
            ClearPosterFrames();
        }

        base.Dispose(disposing);
    }
}

internal sealed class GameGrid : FlowLayoutPanel
{
    private bool _fitting;
    private int _fitWidth;

    public GameGrid()
    {
        FlowDirection = FlowDirection.LeftToRight;
        WrapContents = true;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        AutoScroll = false;
        Dock = DockStyle.Top;
        BackColor = Theme.Background;
        Padding = new Padding(0, 8, 4, 16);
        SetStyle(ControlStyles.ResizeRedraw, true);
        Margin = Padding.Empty;
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        if (!_fitting && Parent is not null)
        {
            int width = Parent.ClientSize.Width;
            if (width > 1 && width != _fitWidth)
            {
                _fitting = true;
                _fitWidth = width;
                MaximumSize = new Size(width, 100000);
                Width = width;
                _fitting = false;
            }
        }

        base.OnLayout(levent);
    }

}
