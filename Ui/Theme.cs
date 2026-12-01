using System.Drawing.Drawing2D;

namespace LayoutGuard;

internal static class Theme
{
    public static readonly Color Background = Color.FromArgb(14, 16, 22);
    public static readonly Color Sidebar = Color.FromArgb(20, 22, 31);
    public static readonly Color Surface = Color.FromArgb(28, 31, 42);
    public static readonly Color SurfaceHover = Color.FromArgb(38, 42, 56);
    public static readonly Color Border = Color.FromArgb(52, 56, 72);
    public static readonly Color Text = Color.FromArgb(244, 245, 248);
    public static readonly Color Muted = Color.FromArgb(154, 161, 180);
    public static readonly Color Accent = Color.FromArgb(108, 92, 230);
    public static readonly Color AccentHover = Color.FromArgb(134, 120, 244);
    public static readonly Color OnAccent = Color.White;
    public static readonly Color Danger = Color.FromArgb(227, 107, 122);

    public const string Family = "Segoe UI";

    public static Font Font(float size, FontStyle style = FontStyle.Regular)
        => new(Family, size, style, GraphicsUnit.Point);
}

internal static class Ui
{
    public static GraphicsPath Rounded(RectangleF rect, float radius)
    {
        var path = new GraphicsPath();
        float diameter = Math.Min(radius * 2, Math.Min(rect.Width, rect.Height));

        if (diameter <= 0)
        {
            path.AddRectangle(rect);
            return path;
        }

        path.AddArc(rect.X, rect.Y, diameter, diameter, 180, 90);
        path.AddArc(rect.Right - diameter, rect.Y, diameter, diameter, 270, 90);
        path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(rect.X, rect.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void FillRounded(Graphics g, RectangleF rect, float radius, Color color)
    {
        using GraphicsPath path = Rounded(rect, radius);
        using var brush = new SolidBrush(color);
        g.FillPath(brush, path);
    }

    public static void FillRoundedGradient(
        Graphics g,
        RectangleF rect,
        float radius,
        Color start,
        Color end,
        LinearGradientMode mode = LinearGradientMode.ForwardDiagonal)
    {
        if (rect.Width < 1f || rect.Height < 1f)
            return;

        using GraphicsPath path = Rounded(rect, radius);
        using var brush = new LinearGradientBrush(rect, start, end, mode);
        g.FillPath(brush, path);
    }

    public static void DrawRounded(
        Graphics g, RectangleF rect, float radius, Color color, float width = 1f)
    {
        using GraphicsPath path = Rounded(rect, radius);
        using var pen = new Pen(color, width);
        g.DrawPath(pen, path);
    }

    public static Color Mix(Color from, Color to, float amount)
    {
        amount = Math.Clamp(amount, 0f, 1f);
        return Color.FromArgb(
            (int)(from.R + (to.R - from.R) * amount),
            (int)(from.G + (to.G - from.G) * amount),
            (int)(from.B + (to.B - from.B) * amount));
    }

    public static bool IsDark(Color color)
        => color.R * 0.299 + color.G * 0.587 + color.B * 0.114 < 128;
}
