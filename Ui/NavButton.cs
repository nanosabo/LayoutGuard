using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace LayoutGuard;

internal sealed class NavButton : Control
{
    private static readonly Font GlyphFont = new("Segoe MDL2 Assets", 12f, FontStyle.Regular, GraphicsUnit.Point);
    private static readonly Font TextFont = Theme.Font(10f, FontStyle.Regular);
    private static readonly Font SelectedFont = Theme.Font(10f, FontStyle.Bold);

    private readonly string _glyph;
    private readonly IDisposable _motion;
    private bool _selected;
    private bool _hover;
    private float _selectMix;
    private float _hoverMix;

    public NavButton(string text, string glyph)
    {
        Text = text;
        _glyph = glyph;
        Height = 46;
        Cursor = Cursors.Hand;
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.SupportsTransparentBackColor |
            ControlStyles.StandardClick |
            ControlStyles.Selectable |
            ControlStyles.ResizeRedraw,
            true);
        BackColor = Color.Transparent;
        _motion = Motion.Every(Tick);
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Selected
    {
        get => _selected;
        set
        {
            if (_selected == value)
                return;

            _selected = value;
            if (!IsHandleCreated)
                _selectMix = value ? 1f : 0f;
        }
    }

    private void Tick()
    {
        float select = Motion.Towards(_selectMix, _selected ? 1f : 0f, 0.26f);
        float hover = Motion.Towards(_hoverMix, _hover && !_selected ? 1f : 0f);
        if (select == _selectMix && hover == _hoverMix)
            return;

        _selectMix = select;
        _hoverMix = hover;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var rect = new RectangleF(10, 2, Width - 20, Height - 4);
        if (_selectMix > 0.02f)
        {
            Ui.FillRoundedGradient(
                g,
                rect,
                10,
                Ui.Mix(Theme.Sidebar, Theme.SurfaceHover, _selectMix),
                Ui.Mix(Theme.Sidebar, Theme.Surface, _selectMix),
                LinearGradientMode.Vertical);
        }
        else if (_hoverMix > 0.02f)
        {
            Ui.FillRounded(g, rect, 10, Ui.Mix(Theme.Sidebar, Color.White, 0.045f * _hoverMix));
        }

        if (_selectMix > 0.02f)
        {
            Ui.FillRounded(
                g,
                new RectangleF(0, 12, 3, Height - 24),
                1.5f,
                Ui.Mix(Theme.Sidebar, Theme.Accent, _selectMix));
        }

        Color glyphColor = Ui.Mix(Theme.Muted, Theme.Accent, Math.Max(_selectMix, _hoverMix * 0.7f));
        Color textColor = Ui.Mix(Theme.Muted, Theme.Text, Math.Max(_selectMix, _hoverMix * 0.85f));

        TextRenderer.DrawText(
            g,
            _glyph,
            GlyphFont,
            new Rectangle(24, 0, 24, Height),
            glyphColor,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

        TextRenderer.DrawText(
            g,
            Text,
            _selectMix > 0.55f ? SelectedFont : TextFont,
            new Rectangle(58, 0, Width - 70, Height),
            textColor,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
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
    }

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _motion.Dispose();

        base.Dispose(disposing);
    }
}
