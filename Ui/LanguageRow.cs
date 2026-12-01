using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace LayoutGuard;

internal sealed class LanguageRow : Control
{
    private static readonly Font TitleFont = Theme.Font(10f, FontStyle.Bold);
    private static readonly Font DescriptionFont = Theme.Font(8.75f);
    private static readonly Font SegmentFont = Theme.Font(9f, FontStyle.Bold);

    private static readonly string[] Codes = [Locale.Russian, Locale.English, Locale.Ukrainian];
    private static readonly string[] Labels = ["Русский", "English", "Українська"];

    private const float SlideSeconds = 0.34f;

    private static readonly StringFormat Centered = new()
    {
        Alignment = StringAlignment.Center,
        LineAlignment = StringAlignment.Center,
        Trimming = StringTrimming.EllipsisCharacter,
        FormatFlags = StringFormatFlags.NoWrap
    };

    private readonly IDisposable _motion;
    private readonly bool _compact;
    private int _selected;
    private float _slide;
    private float _from;
    private long _started;
    private bool _moving;
    private bool _hover;

    public LanguageRow(bool compact = false)
    {
        _compact = compact;
        Height = compact ? 36 : 86;
        Margin = new Padding(0, 0, 0, compact ? 0 : 8);
        Cursor = Cursors.Hand;
        _selected = Math.Max(0, Array.IndexOf(Codes, Locale.Language));
        _slide = _selected;

        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.Opaque |
            ControlStyles.ResizeRedraw,
            true);

        BackColor = compact ? Theme.Sidebar : Theme.Background;
        AccessibleName = Locale.T("opt.language");
        AccessibleRole = AccessibleRole.Grouping;
        _motion = Motion.Every(Tick);
    }

    public event EventHandler? Picked;

    public string Code => Codes[_selected];

    public void Sync()
    {
        AccessibleName = Locale.T("opt.language");
        int index = Array.IndexOf(Codes, Locale.Language);
        if (index >= 0 && index != _selected)
            StartSlide(index);
        else
            Invalidate();
    }

    private void StartSlide(int index)
    {
        _from = _slide;
        _selected = index;
        _started = System.Diagnostics.Stopwatch.GetTimestamp();
        _moving = Math.Abs(_slide - index) > 0.001f;
        Invalidate(TrackPixels());
    }

    private void Tick()
    {
        if (!_moving)
            return;

        float t = (System.Diagnostics.Stopwatch.GetTimestamp() - _started)
            / (float)System.Diagnostics.Stopwatch.Frequency
            / SlideSeconds;
        if (t >= 1f)
        {
            _slide = _selected;
            _moving = false;
        }
        else
        {
            float eased = t * t * (3f - 2f * t);
            _slide = _from + (_selected - _from) * eased;
        }

        Invalidate(TrackPixels());
    }

    private RectangleF TrackBounds()
    {
        float trackW = _compact ? Width - 1 : 292;
        float trackH = _compact ? Height - 1 : 36;
        return _compact
            ? new RectangleF(0.5f, 0.5f, trackW, trackH)
            : new RectangleF(Width - 18 - trackW, (Height - trackH) / 2f, trackW, trackH);
    }

    private Rectangle TrackPixels()
        => Rectangle.Inflate(Rectangle.Round(TrackBounds()), 2, 2);

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        if (!_compact)
        {
            Color top = _hover ? Theme.SurfaceHover : Ui.Mix(Theme.Surface, Theme.SurfaceHover, 0.35f);
            Color bottom = Ui.Mix(Theme.Surface, Theme.Background, 0.22f);
            Ui.FillRoundedGradient(g, rect, 12, top, bottom, LinearGradientMode.Vertical);
            Ui.DrawRounded(g, rect, 12, Theme.Border);
        }

        RectangleF track = TrackBounds();
        int textWidth = Math.Max(80, (int)track.X - 28);

        if (!_compact)
        {

        TextRenderer.DrawText(
            g,
            Locale.T("opt.language"),
            TitleFont,
            new Rectangle(18, 16, textWidth, 22),
            Theme.Text,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        TextRenderer.DrawText(
            g,
            Locale.T("opt.language.desc"),
            DescriptionFont,
            new Rectangle(18, 40, textWidth, 32),
            Theme.Muted,
            TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak |
            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        Ui.FillRounded(g, track, _compact ? 10 : 12, Ui.Mix(Theme.Background, Theme.SurfaceHover, 0.65f));

        float segment = (track.Width - 6) / Labels.Length;
        var pill = new RectangleF(track.X + 3 + _slide * segment, track.Y + 3, segment, track.Height - 6);
        Ui.FillRoundedGradient(g, pill, 9, Theme.AccentHover, Theme.Accent, LinearGradientMode.Vertical);

        for (int i = 0; i < Labels.Length; i++)
        {
            float distance = Math.Clamp(Math.Abs(_slide - i), 0f, 1f);
            Color color = Ui.Mix(Theme.OnAccent, Theme.Muted, distance);
            string label = _compact ? Codes[i].ToUpperInvariant() : Labels[i];
            var cell = new Rectangle(
                (int)(track.X + 3 + i * segment),
                (int)track.Y,
                (int)segment,
                (int)track.Height);

            using var brush = new SolidBrush(color);
            g.DrawString(label, SegmentFont, brush, cell, Centered);
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        RectangleF track = TrackBounds();
        if (!track.Contains(e.Location))
            return;

        int index = (int)((e.X - track.X) / (track.Width / Labels.Length));
        index = Math.Clamp(index, 0, Labels.Length - 1);
        if (index == _selected)
            return;

        _from = _slide;
        _selected = index;
        Picked?.Invoke(this, EventArgs.Empty);
        _started = System.Diagnostics.Stopwatch.GetTimestamp();
        _moving = Math.Abs(_from - _selected) > 0.001f;
        Invalidate(TrackPixels());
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
        Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _motion.Dispose();

        base.Dispose(disposing);
    }
}
