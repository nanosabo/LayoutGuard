using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace LayoutGuard;

internal sealed class RoundButton : Control
{
    private readonly IDisposable _motion;
    private bool _hover;
    private bool _pressed;
    private bool _accent;
    private bool _plus;
    private int _radius = 10;
    private float _hoverMix;

    public RoundButton()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.SupportsTransparentBackColor |
            ControlStyles.StandardClick |
            ControlStyles.Selectable |
            ControlStyles.ResizeRedraw,
            true);

        Height = 38;
        Cursor = Cursors.Hand;
        TabStop = true;
        BackColor = Color.Transparent;
        Font = Theme.Font(9.5f, FontStyle.Bold);
        _motion = Motion.Every(Tick);
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Accent
    {
        get => _accent;
        set
        {
            _accent = value;
            Invalidate();
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Plus
    {
        get => _plus;
        set
        {
            _plus = value;
            Invalidate();
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Radius
    {
        get => _radius;
        set
        {
            _radius = value;
            Invalidate();
        }
    }

    private void Tick()
    {
        float hover = Motion.Towards(_hoverMix, _hover ? 1f : 0f, 0.3f);
        if (hover == _hoverMix)
            return;

        _hoverMix = hover;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        Color foreground = _accent
            ? Theme.OnAccent
            : Ui.Mix(Ui.Mix(Theme.Text, Theme.Muted, 0.45f), Theme.Text, _hoverMix);

        if (!Enabled)
            foreground = Ui.Mix(foreground, Theme.Background, 0.5f);

        if (_accent)
        {
            Color start = Ui.Mix(Theme.AccentHover, Color.White, 0.06f + 0.08f * _hoverMix);
            Color end = Theme.Accent;
            if (_pressed)
            {
                start = Ui.Mix(start, Color.Black, 0.12f);
                end = Ui.Mix(end, Color.Black, 0.12f);
            }

            Ui.FillRoundedGradient(g, rect, _radius, start, end, LinearGradientMode.Vertical);
        }
        else
        {
            Color start = Ui.Mix(Theme.Surface, Theme.SurfaceHover, 0.4f + 0.6f * _hoverMix);
            Color end = Ui.Mix(Theme.Surface, Theme.Background, 0.2f);
            if (_pressed)
            {
                start = Ui.Mix(start, Color.Black, 0.08f);
                end = Ui.Mix(end, Color.Black, 0.08f);
            }

            Ui.FillRoundedGradient(g, rect, _radius, start, end, LinearGradientMode.Vertical);
        }

        if (!_accent)
        {
            Color border = Ui.Mix(Ui.Mix(Theme.Border, Theme.Background, 0.25f), Theme.Accent, _hoverMix * 0.55f);
            Ui.DrawRounded(g, rect, _radius, border);
        }

        if (!_plus)
        {
            TextRenderer.DrawText(
                g,
                Text,
                Font,
                ClientRectangle,
                foreground,
                TextFormatFlags.HorizontalCenter |
                TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis |
                TextFormatFlags.NoPrefix);
            return;
        }

        var flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        Size text = TextRenderer.MeasureText(g, Text, Font, new Size(Width, Height), flags);
        const int plus = 16;
        const int gap = 9;
        int total = plus + gap + text.Width;
        float x = (Width - total) / 2f;
        float y = Height / 2f;

        using var pen = new Pen(foreground, 2.6f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        };
        g.DrawLine(pen, x, y, x + plus, y);
        g.DrawLine(pen, x + plus / 2f, y - plus / 2f, x + plus / 2f, y + plus / 2f);

        TextRenderer.DrawText(
            g,
            Text,
            Font,
            new Rectangle((int)(x + plus + gap), 0, text.Width + 6, Height),
            foreground,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _hover = true;
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hover = false;
        _pressed = false;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        _pressed = true;
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        _pressed = false;
        Invalidate();
    }

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        Invalidate();
    }

    protected override bool IsInputKey(Keys keyData)
        => keyData == Keys.Space || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Space)
        {
            e.Handled = true;
            OnClick(EventArgs.Empty);
            return;
        }

        base.OnKeyDown(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _motion.Dispose();

        base.Dispose(disposing);
    }
}
