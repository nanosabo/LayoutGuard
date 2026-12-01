using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace LayoutGuard;

internal sealed class ToggleSwitch : Control
{
    private readonly IDisposable _motion;
    private bool _checked;
    private bool _hover;
    private float _knob;
    private float _hoverMix;

    public event EventHandler? CheckedChanged;

    public ToggleSwitch()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.SupportsTransparentBackColor |
            ControlStyles.Selectable,
            true);

        Size = new Size(48, 26);
        Cursor = Cursors.Hand;
        TabStop = true;
        BackColor = Color.Transparent;
        AccessibleRole = AccessibleRole.CheckButton;
        _motion = Motion.Every(Tick);
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Checked
    {
        get => _checked;
        set
        {
            if (_checked == value)
                return;

            _checked = value;
            if (!IsHandleCreated)
                _knob = value ? 1f : 0f;
            CheckedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void Tick()
    {
        float knob = Motion.Towards(_knob, _checked ? 1f : 0f, 0.28f);
        float hover = Motion.Towards(_hoverMix, _hover ? 1f : 0f);
        if (knob == _knob && hover == _hoverMix)
            return;

        _knob = knob;
        _hoverMix = hover;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var track = new RectangleF(1, (Height - 22) / 2f, Width - 2, 22);

        Color off = Ui.Mix(Color.FromArgb(50, 53, 66), Color.FromArgb(68, 72, 88), _hoverMix);
        Color on = Ui.Mix(Theme.Accent, Theme.AccentHover, _hoverMix);
        Color fill = Ui.Mix(off, on, _knob);

        if (!Enabled)
            fill = Ui.Mix(fill, Theme.Background, 0.55f);

        Ui.FillRounded(g, track, 11, fill);

        const float knobSize = 16;
        float travel = Width - knobSize - 8;
        float x = 4 + travel * _knob;
        float y = (Height - knobSize) / 2f;

        using var brush = new SolidBrush(Enabled ? Color.White : Color.FromArgb(180, 184, 190));
        g.FillEllipse(brush, x, y, knobSize, knobSize);

        if (Focused)
        {
            using var pen = new Pen(Ui.Mix(Theme.Accent, Color.White, 0.35f), 1.5f);
            g.DrawEllipse(pen, track.X - 1.5f, track.Y - 1.5f, track.Width + 3, track.Height + 3);
        }
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        Checked = !Checked;
        Focus();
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

    protected override bool IsInputKey(Keys keyData)
        => keyData == Keys.Space || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Space)
        {
            Checked = !Checked;
            e.Handled = true;
            return;
        }

        base.OnKeyDown(e);
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _motion.Dispose();

        base.Dispose(disposing);
    }
}
