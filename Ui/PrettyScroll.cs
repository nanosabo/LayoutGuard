namespace LayoutGuard;

internal sealed class PrettyScroll : Control
{
    private const int BarWidth = 12;

    private readonly Thumb _thumb;
    private readonly WheelFilter _filter;
    private readonly IDisposable _motion;

    private int _offset;
    private float _reveal;
    private bool _layout;
    private bool _drag;

    public PrettyScroll()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);

        BackColor = Theme.Background;
        _thumb = new Thumb(this);
        _filter = new WheelFilter(this);
        Controls.Add(_thumb);
        _motion = Motion.Every(Tick);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Application.AddMessageFilter(_filter);
    }

    private void Tick()
    {
        if (_layout || IsDisposed)
            return;

        bool hot = _drag || ClientRectangle.Contains(PointToClient(Cursor.Position));
        float goal = hot ? 1f : MaxOffset() > 0 ? 0.42f : 0f;
        float next = Motion.Towards(_reveal, goal, 0.16f);
        if (next == _reveal)
            return;

        _reveal = next;
        _thumb.Invalidate();
    }

    public void ScrollBy(int delta)
    {
        SetOffset(_offset + delta);
    }

    private void SetOffset(int value)
    {
        int next = Math.Clamp(value, 0, MaxOffset());
        if (next == _offset)
            return;

        _offset = next;
        PerformLayout();
        _thumb.Invalidate();
    }

    private int MaxOffset()
    {
        int content = 0;
        foreach (Control child in Controls)
        {
            if (ReferenceEquals(child, _thumb) || child.Dock == DockStyle.Fill || !child.Visible)
                continue;

            content += Math.Max(child.Height, child.Margin.Vertical);
        }

        return Math.Max(0, content - ClientSize.Height);
    }

    internal Rectangle ThumbBounds()
    {
        int max = MaxOffset();
        int view = Math.Max(1, ClientSize.Height);
        if (max <= 0)
            return Rectangle.Empty;

        int content = view + max;
        float ratio = Math.Clamp(view / (float)content, 0.12f, 1f);
        int thumb = Math.Max(42, (int)(view * ratio));
        int travel = Math.Max(1, view - thumb - 8);
        int y = 4 + (int)(travel * (_offset / (float)max));
        return new Rectangle(Width - 8, y, 6, thumb);
    }

    internal float Reveal => _reveal;

    internal void DragTo(int thumbLocalY, int grab)
    {
        int max = MaxOffset();
        Rectangle thumb = ThumbBounds();
        int travel = Math.Max(1, ClientSize.Height - thumb.Height - 8);
        float t = Math.Clamp((thumbLocalY - grab - 4) / (float)travel, 0f, 1f);
        _drag = true;
        SetOffset((int)(t * max));
    }

    internal void EndDrag() => _drag = false;

    protected override void OnLayout(LayoutEventArgs levent)
    {
        if (_layout)
            return;

        _layout = true;
        try
        {
            int width = ClientSize.Width;
            if (width < 1 || ClientSize.Height < 1)
                return;

            _offset = Math.Clamp(_offset, 0, MaxOffset());
            int y = -_offset;

            foreach (Control child in Controls)
            {
                if (ReferenceEquals(child, _thumb))
                    continue;

                if (child.Dock == DockStyle.Fill)
                {
                    child.SetBounds(0, 0, width, ClientSize.Height);
                    continue;
                }

                if (!child.Visible)
                    continue;

                int height = Measure(child, width);
                child.SetBounds(0, y, width, height);
                y += height;
            }

            _thumb.SetBounds(Width - BarWidth, 0, BarWidth, Math.Max(0, Height));
            _thumb.BringToFront();
            _thumb.Visible = MaxOffset() > 0;
        }
        finally
        {
            _layout = false;
        }
    }

    private static int Measure(Control child, int width)
    {
        child.MinimumSize = Size.Empty;
        child.MaximumSize = new Size(width, int.MaxValue);
        if (child is FlowLayoutPanel)
            return Math.Max(1, child.GetPreferredSize(new Size(width, int.MaxValue)).Height);

        return Math.Max(1, child.Height);
    }

    protected override void OnControlAdded(ControlEventArgs e)
    {
        base.OnControlAdded(e);
        if (e.Control is { } added && !ReferenceEquals(added, _thumb))
            added.Resize += (_, _) =>
            {
                if (!_layout)
                    PerformLayout();
            };
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Application.RemoveMessageFilter(_filter);
            _motion.Dispose();
        }

        base.Dispose(disposing);
    }

    private sealed class Thumb : Control
    {
        private readonly PrettyScroll _owner;
        private int _grab;
        private bool _over;

        public Thumb(PrettyScroll owner)
        {
            _owner = owner;
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.SupportsTransparentBackColor,
                true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (_owner.Reveal < 0.02f)
                return;

            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            int trackAlpha = (int)(55 * _owner.Reveal);
            Ui.FillRounded(
                e.Graphics,
                new RectangleF(Width - 7, 8, 3, Math.Max(0, Height - 16)),
                2,
                Color.FromArgb(trackAlpha, Theme.Muted));

            Rectangle bar = _owner.ThumbBounds();
            if (bar.IsEmpty)
                return;

            var local = new RectangleF(bar.X - Left, bar.Y, bar.Width, bar.Height);
            int alpha = (int)((_over ? 235 : 170) * _owner.Reveal);
            Color color = _over ? Theme.AccentHover : Theme.Accent;
            Ui.FillRounded(e.Graphics, RectangleF.Inflate(local, 1.5f, 2f), 4, Color.FromArgb(alpha / 3, color));
            Ui.FillRounded(e.Graphics, local, 3, Color.FromArgb(alpha, color));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Rectangle bar = _owner.ThumbBounds();
            _grab = e.Y - (bar.Y - Top);
            _owner.DragTo(e.Y, _grab);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (e.Button == MouseButtons.Left)
                _owner.DragTo(e.Y, _grab);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _over = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _over = false;
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _owner.EndDrag();
        }

        protected override void WndProc(ref Message m)
        {
            const int WM_NCHITTEST = 0x0084;
            const int HTTRANSPARENT = -1;
            if (m.Msg == WM_NCHITTEST && !_owner._drag)
            {
                Rectangle bar = _owner.ThumbBounds();
                Point local = PointToClient(Cursor.Position);
                var hit = new Rectangle(bar.X - Left - 4, bar.Y - 4, bar.Width + 8, bar.Height + 8);
                if (!hit.Contains(local))
                {
                    m.Result = (IntPtr)HTTRANSPARENT;
                    return;
                }
            }

            base.WndProc(ref m);
        }
    }

    private sealed class WheelFilter(PrettyScroll owner) : IMessageFilter
    {
        public bool PreFilterMessage(ref Message m)
        {
            const int WM_MOUSEWHEEL = 0x020A;
            if (m.Msg != WM_MOUSEWHEEL || owner.IsDisposed || !owner.IsHandleCreated || !owner.Visible)
                return false;

            Point screen = Cursor.Position;
            if (!owner.RectangleToScreen(owner.ClientRectangle).Contains(screen))
                return false;

            int delta = (short)((m.WParam.ToInt64() >> 16) & 0xFFFF);
            if (FindStepper(owner, screen) is NumberRow row)
            {
                row.Wheel(delta);
                return true;
            }

            owner.ScrollBy((int)(-delta * 0.72f));
            return true;
        }

        private static NumberRow? FindStepper(Control root, Point screen)
        {
            Control current = root;
            for (int i = 0; i < 8; i++)
            {
                if (!current.IsHandleCreated)
                    return null;

                if (current is NumberRow row && row.HitsStepper(screen))
                    return row;

                Point local = current.PointToClient(screen);
                Control? child = current.GetChildAtPoint(local, GetChildAtPointSkip.Invisible);
                if (child is null)
                    return null;

                current = child;
            }

            return null;
        }
    }
}
