using System.Drawing.Drawing2D;

namespace LayoutGuard;

internal sealed class UpdateRow : Control
{
    private static readonly Font TitleFont = Theme.Font(10f, FontStyle.Bold);
    private static readonly Font DescriptionFont = Theme.Font(8.75f);

    private readonly RoundButton _button;
    private readonly IDisposable _motion;
    private string _title = "";
    private string _description = "";
    private bool _hover;
    private bool _emphasis;
    private float _hoverMix;

    public UpdateRow()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.SupportsTransparentBackColor |
            ControlStyles.ResizeRedraw,
            true);
        BackColor = Color.Transparent;
        Cursor = Cursors.Hand;
        Margin = new Padding(0, 0, 0, 8);

        _button = new RoundButton { Accent = true, Text = Locale.T("update.check") };
        _button.Click += (_, _) => Open();
        Controls.Add(_button);
        Height = 86;

        _motion = Motion.Every(Tick);
        UpdateCenter.Changed += OnUpdate;
        Locale.Changed += OnUpdate;
        Apply();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (_button is null)
            return;

        _button.SetBounds(Width - 18 - 136, (Height - 36) / 2, 136, 36);
        Invalidate();
    }

    private void Tick()
    {
        float hover = Motion.Towards(_hoverMix, _hover ? 1f : 0f);
        if (hover == _hoverMix)
            return;

        _hoverMix = hover;
        Invalidate();
    }

    private void OnUpdate()
    {
        if (IsDisposed)
            return;

        if (InvokeRequired)
        {
            BeginInvoke(Apply);
            return;
        }

        Apply();
    }

    private void Apply()
    {
        string current = AppVersion.Text(AppVersion.Current);
        if (UpdateCenter.Offer is { } offer)
        {
            _emphasis = true;
            _title = string.Format(Locale.T("update.row"), current);
            _description = UpdateStore.IsScheduled(offer.Version)
                ? string.Format(Locale.T("update.row.scheduled"), AppVersion.Text(offer.Version))
                : string.Format(Locale.T("update.row.ready"), AppVersion.Text(offer.Version));
            _button.Text = Locale.T("update.open");
            _button.Accent = true;
        }
        else if (UpdateCenter.Problem == UpdateProblem.Replace)
        {
            _emphasis = false;
            _title = string.Format(Locale.T("update.row"), current);
            _description = Locale.T("update.row.fail");
            _button.Text = Locale.T("update.open");
            _button.Accent = true;
        }
        else
        {
            _emphasis = false;
            _title = string.Format(Locale.T("update.row"), current);
            _description = Locale.T("update.row.desc");
            _button.Text = Locale.T("update.check");
            _button.Accent = false;
        }

        Invalidate();
    }

    private void Open()
    {
        bool refresh = UpdateCenter.Offer is null && UpdateCenter.Problem != UpdateProblem.Replace;
        UpdateCenter.Show(FindForm(), refresh);
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        Open();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _hover = true;
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hover = ClientRectangle.Contains(PointToClient(Cursor.Position));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        Color top = Ui.Mix(Theme.Surface, Theme.SurfaceHover, 0.4f + 0.6f * _hoverMix);
        Color bottom = Ui.Mix(Theme.Surface, Theme.Background, 0.18f);
        if (_emphasis)
            top = Ui.Mix(top, Theme.Accent, 0.14f);

        Ui.FillRoundedGradient(g, rect, 14, top, bottom, LinearGradientMode.Vertical);
        Ui.DrawRounded(
            g,
            rect,
            14,
            _emphasis
                ? Ui.Mix(Theme.Border, Theme.Accent, 0.85f)
                : Ui.Mix(Theme.Border, Theme.Accent, _hoverMix * 0.45f));

        if (_emphasis)
            Ui.FillRounded(g, new RectangleF(0, 18, 3, Height - 36), 1.5f, Theme.Accent);

        int textWidth = Math.Max(80, _button.Left - 36);
        TextRenderer.DrawText(
            g,
            _title,
            TitleFont,
            new Rectangle(22, 14, textWidth, 22),
            Theme.Text,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(
            g,
            _description,
            DescriptionFont,
            new Rectangle(22, 38, textWidth, 36),
            Theme.Muted,
            TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _motion.Dispose();
            UpdateCenter.Changed -= OnUpdate;
            Locale.Changed -= OnUpdate;
        }

        base.Dispose(disposing);
    }
}
