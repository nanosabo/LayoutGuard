using System.Drawing.Drawing2D;

namespace LayoutGuard;

internal sealed class OptionRow : Control
{
    private static readonly Font TitleFont = Theme.Font(10f, FontStyle.Bold);
    private static readonly Font DescriptionFont = Theme.Font(8.75f);

    private readonly ToggleSwitch _toggle;
    private readonly bool _emphasis;
    private readonly IDisposable _motion;
    private string _title;
    private string _description;
    private bool _hover;
    private bool _hoverToggle;
    private float _hoverMix;
    private float _knob;

    public OptionRow(string title, string description, ToggleSwitch toggle, bool emphasis = false)
    {
        _title = title;
        _description = description;
        _toggle = toggle;
        _emphasis = emphasis;
        Height = emphasis ? 90 : 78;
        Margin = new Padding(0, 0, 0, 8);

        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.SupportsTransparentBackColor |
            ControlStyles.ResizeRedraw,
            true);

        BackColor = Color.Transparent;
        _knob = toggle.Checked ? 1f : 0f;

        _toggle.CheckedChanged += (_, _) => Invalidate();
        _motion = Motion.Every(Tick);
    }

    public ToggleSwitch Toggle => _toggle;

    public void SetText(string title, string description)
    {
        _title = title;
        _description = description;
        Invalidate();
    }

    private void Tick()
    {
        float hover = Motion.Towards(_hoverMix, _hover ? 1f : 0f);
        float knob = Motion.Towards(_knob, _toggle.Checked ? 1f : 0f, 0.28f);
        if (hover == _hoverMix && knob == _knob)
            return;

        _hoverMix = hover;
        _knob = knob;
        Invalidate();
    }

    private RectangleF ToggleBounds
        => new(Width - 18 - 44, (Height - 22) / 2f, 44, 22);

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        Color top = Ui.Mix(Theme.Surface, Theme.SurfaceHover, 0.4f + 0.6f * _hoverMix);
        Color bottom = Ui.Mix(Theme.Surface, Theme.Background, 0.18f);
        if (_emphasis && _toggle.Checked)
            top = Ui.Mix(top, Theme.Accent, 0.14f);

        Ui.FillRoundedGradient(g, rect, 14, top, bottom, LinearGradientMode.Vertical);

        Color border = _emphasis && _toggle.Checked
            ? Ui.Mix(Theme.Border, Theme.Accent, 0.85f)
            : Ui.Mix(Theme.Border, Theme.Accent, _hoverMix * 0.45f);
        Ui.DrawRounded(g, rect, 14, border);

        if (_emphasis)
        {
            Color bar = _toggle.Checked ? Theme.Accent : Ui.Mix(Theme.Border, Theme.Muted, 0.4f);
            Ui.FillRounded(g, new RectangleF(0, 18, 3, Height - 36), 1.5f, bar);
        }

        int textLeft = _emphasis ? 22 : 18;
        int textWidth = Math.Max(80, Width - textLeft - 44 - 28);

        TextRenderer.DrawText(
            g,
            _title,
            TitleFont,
            new Rectangle(textLeft, 14, textWidth, 22),
            Theme.Text,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        TextRenderer.DrawText(
            g,
            _description,
            DescriptionFont,
            new Rectangle(textLeft, 38, textWidth, 32),
            Theme.Muted,
            TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak |
            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        DrawToggle(g);
    }

    private void DrawToggle(Graphics g)
    {
        RectangleF track = ToggleBounds;
        Color off = Ui.Mix(Color.FromArgb(46, 49, 62), Color.FromArgb(64, 68, 84), _hoverToggle ? 1f : 0f);
        Color on = _hoverToggle ? Theme.AccentHover : Theme.Accent;
        Ui.FillRounded(g, track, 11, Ui.Mix(off, on, _knob));

        const float knob = 16;
        float x = track.X + 3 + (track.Width - knob - 6) * _knob;
        float y = track.Y + (track.Height - knob) / 2f;
        using var brush = new SolidBrush(Color.White);
        g.FillEllipse(brush, x, y, knob, knob);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        bool over = ToggleBounds.Contains(e.Location);
        Cursor = over ? Cursors.Hand : Cursors.Default;
        if (over == _hoverToggle)
            return;

        _hoverToggle = over;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left && ToggleBounds.Contains(e.Location))
            _toggle.Checked = !_toggle.Checked;
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _hover = true;
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        Point cursor = PointToClient(Cursor.Position);
        if (ClientRectangle.Contains(cursor))
            return;

        _hover = false;
        _hoverToggle = false;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _motion.Dispose();

        base.Dispose(disposing);
    }
}

internal sealed class NumberRow : Control
{
    private const int WellWidth = 156;
    private const int WellHeight = 36;

    private static readonly Font TitleFont = Theme.Font(10f, FontStyle.Bold);
    private static readonly Font DescriptionFont = Theme.Font(8.75f);
    private static readonly Font ValueFont = Theme.Font(11f, FontStyle.Bold);
    private static readonly Font UnitFont = Theme.Font(8f, FontStyle.Bold);

    private readonly int _minimum;
    private readonly int _maximum;
    private readonly int _increment;
    private readonly System.Windows.Forms.Timer _repeat;

    private string _title;
    private string _description;
    private int _value;
    private int _repeatDir;
    private bool _hoverWell;
    private bool _hoverMinus;
    private bool _hoverPlus;

    public NumberRow(
        string title, string description, int minimum, int maximum, int increment, int value)
    {
        _title = title;
        _description = description;
        _minimum = minimum;
        _maximum = maximum;
        _increment = Math.Max(1, increment);
        _value = Math.Clamp(value, minimum, maximum);
        Height = 78;
        Margin = new Padding(0, 0, 0, 8);
        TabStop = true;

        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.Opaque |
            ControlStyles.Selectable |
            ControlStyles.ResizeRedraw,
            true);

        BackColor = Theme.Background;
        _repeat = new System.Windows.Forms.Timer { Interval = 380 };
        _repeat.Tick += (_, _) =>
        {
            if (_repeat.Interval > 100)
                _repeat.Interval = 55;

            Step(_repeatDir);
        };
    }

    public decimal Value => _value;

    public void SetText(string title, string description)
    {
        _title = title;
        _description = description;
        Invalidate();
    }

    internal bool HitsStepper(Point screen)
        => IsHandleCreated && Well.Contains(PointToClient(screen));

    internal void Wheel(int delta)
    {
        int notches = delta / 120;
        if (notches == 0)
            notches = Math.Sign(delta);

        Step(notches);
    }

    private Rectangle Well
        => new(Math.Max(18, Width - 18 - WellWidth), (Height - WellHeight) / 2, WellWidth, WellHeight);

    private Rectangle MinusZone
    {
        get
        {
            Rectangle well = Well;
            return new Rectangle(well.X + 3, well.Y + 3, 30, well.Height - 6);
        }
    }

    private Rectangle PlusZone
    {
        get
        {
            Rectangle well = Well;
            return new Rectangle(well.Right - 33, well.Y + 3, 30, well.Height - 6);
        }
    }

    private void Step(int direction)
    {
        if (direction == 0)
            return;

        int next = Math.Clamp(_value + direction * _increment, _minimum, _maximum);
        if (next == _value)
        {
            StopRepeat();
            return;
        }

        _value = next;
        Invalidate(Well);
        ValueChanged?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? ValueChanged;

    private void StopRepeat()
    {
        _repeat.Stop();
        _repeat.Interval = 380;
        _repeatDir = 0;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        Ui.FillRoundedGradient(
            g,
            rect,
            14,
            Ui.Mix(Theme.Surface, Theme.SurfaceHover, 0.35f),
            Ui.Mix(Theme.Surface, Theme.Background, 0.18f),
            LinearGradientMode.Vertical);
        Ui.DrawRounded(g, rect, 14, Theme.Border);

        Rectangle well = Well;
        int textWidth = Math.Max(80, well.Left - 28);

        TextRenderer.DrawText(
            g,
            _title,
            TitleFont,
            new Rectangle(18, 14, textWidth, 22),
            Theme.Text,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        TextRenderer.DrawText(
            g,
            _description,
            DescriptionFont,
            new Rectangle(18, 38, textWidth, 32),
            Theme.Muted,
            TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak |
            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        DrawWell(g, well);
    }

    private void DrawWell(Graphics g, Rectangle well)
    {
        bool hot = _hoverWell || Focused;
        Ui.FillRoundedGradient(
            g,
            well,
            11,
            Color.FromArgb(24, 26, 36),
            Color.FromArgb(14, 16, 24),
            LinearGradientMode.Vertical);
        Ui.DrawRounded(
            g,
            well,
            11,
            hot ? Ui.Mix(Theme.Border, Theme.Accent, 0.9f) : Theme.Border);

        DrawStepButton(g, MinusZone, _hoverMinus, _value > _minimum, plus: false);
        DrawStepButton(g, PlusZone, _hoverPlus, _value < _maximum, plus: true);

        string unit = Locale.T("opt.poll.unit");
        var number = new Rectangle(well.X + 34, well.Y, well.Width - 68, well.Height);
        TextRenderer.DrawText(
            g,
            _value.ToString(),
            ValueFont,
            number,
            Theme.Text,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

        Size unitSize = TextRenderer.MeasureText(g, unit, UnitFont, Size.Empty, TextFormatFlags.NoPadding);
        Size valueSize = TextRenderer.MeasureText(g, _value.ToString(), ValueFont, Size.Empty, TextFormatFlags.NoPadding);
        int unitX = number.X + (number.Width + valueSize.Width) / 2 + 2;
        var unitRect = new Rectangle(unitX, well.Y, unitSize.Width + 2, well.Height);
        if (unitRect.Right < PlusZone.Left)
        {
            TextRenderer.DrawText(
                g,
                unit,
                UnitFont,
                unitRect,
                Theme.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }
    }

    private static void DrawStepButton(Graphics g, Rectangle zone, bool hover, bool enabled, bool plus)
    {
        if (hover && enabled)
            Ui.FillRounded(g, zone, 8, Color.FromArgb(48, Theme.Accent));

        Color color = enabled
            ? hover ? Theme.AccentHover : Theme.Text
            : Color.FromArgb(70, Theme.Muted);
        using var pen = new Pen(color, 1.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        float cx = zone.X + zone.Width / 2f;
        float cy = zone.Y + zone.Height / 2f;
        g.DrawLine(pen, cx - 5.5f, cy, cx + 5.5f, cy);
        if (plus)
            g.DrawLine(pen, cx, cy - 5.5f, cx, cy + 5.5f);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        bool well = Well.Contains(e.Location);
        bool minus = MinusZone.Contains(e.Location);
        bool plus = PlusZone.Contains(e.Location);
        Cursor = minus || plus ? Cursors.Hand : Cursors.Default;
        if (well == _hoverWell && minus == _hoverMinus && plus == _hoverPlus)
            return;

        _hoverWell = well;
        _hoverMinus = minus;
        _hoverPlus = plus;
        Invalidate(Well);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left)
            return;

        if (MinusZone.Contains(e.Location) && _value > _minimum)
            BeginRepeat(-1);
        else if (PlusZone.Contains(e.Location) && _value < _maximum)
            BeginRepeat(1);
        else if (Well.Contains(e.Location))
            Focus();
    }

    private void BeginRepeat(int direction)
    {
        Focus();
        Capture = true;
        Step(direction);
        _repeatDir = direction;
        _repeat.Interval = 380;
        _repeat.Start();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        StopRepeat();
        Capture = false;
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hoverWell = false;
        _hoverMinus = false;
        _hoverPlus = false;
        Cursor = Cursors.Default;
        if (!Capture)
            StopRepeat();
        Invalidate(Well);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (!Well.Contains(e.Location))
        {
            base.OnMouseWheel(e);
            return;
        }

        Wheel(e.Delta);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Up or Keys.Add or Keys.Oemplus)
        {
            Step(1);
            e.Handled = true;
            return;
        }

        if (e.KeyCode is Keys.Down or Keys.Subtract or Keys.OemMinus)
        {
            Step(-1);
            e.Handled = true;
            return;
        }

        base.OnKeyDown(e);
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        Invalidate(Well);
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        Invalidate(Well);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _repeat.Dispose();

        base.Dispose(disposing);
    }
}
