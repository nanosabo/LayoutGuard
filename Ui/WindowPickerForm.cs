using System.Drawing.Drawing2D;

namespace LayoutGuard;

internal sealed class WindowPickerForm : Form
{
    internal sealed record WindowEntry(string Title, string Process, string Path, long Handle);

    private static readonly Font TitleFont = Theme.Font(10f, FontStyle.Bold);
    private static readonly Font SubtitleFont = Theme.Font(8.75f);
    private static readonly Font AvatarFont = Theme.Font(14f, FontStyle.Bold);

    private readonly ListBox _list;
    private List<WindowEntry> _entries = [];

    public WindowPickerForm()
    {
        Text = Locale.T("pick.title");
        Icon = AppIcon.Copy();
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(620, 520);
        BackColor = Theme.Background;
        ForeColor = Theme.Text;
        Font = Theme.Font(9.5f);

        var title = new Label
        {
            Text = Locale.T("pick.title"),
            Font = Theme.Font(16f, FontStyle.Bold),
            ForeColor = Theme.Text,
            AutoSize = true,
            Location = new Point(26, 20)
        };

        var subtitle = new Label
        {
            Text = Locale.T("pick.lead"),
            Font = Theme.Font(9f),
            ForeColor = Theme.Muted,
            AutoSize = true,
            Location = new Point(28, 50)
        };

        var listHost = new Panel
        {
            Location = new Point(26, 84),
            Size = new Size(568, 344),
            BackColor = Theme.Surface,
            Padding = new Padding(1)
        };

        listHost.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Ui.DrawRounded(
                e.Graphics,
                new RectangleF(0.5f, 0.5f, listHost.Width - 1.5f, listHost.Height - 1.5f),
                10,
                Theme.Border);
        };

        _list = new ListBox
        {
            Dock = DockStyle.Fill,
            DrawMode = DrawMode.OwnerDrawFixed,
            ItemHeight = 56,
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Surface,
            ForeColor = Theme.Text,
            IntegralHeight = false,
            Font = Theme.Font(9.5f)
        };

        _list.DrawItem += DrawItem;
        _list.DoubleClick += (_, _) => Accept();
        listHost.Controls.Add(_list);

        var cancel = new RoundButton
        {
            Text = Locale.T("cancel"),
            Location = new Point(26, 452),
            Size = new Size(110, 40)
        };
        cancel.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        var select = new RoundButton
        {
            Text = Locale.T("pick.choose"),
            Accent = true,
            Location = new Point(464, 452),
            Size = new Size(130, 40)
        };
        select.Click += (_, _) => Accept();

        Controls.Add(title);
        Controls.Add(subtitle);
        Controls.Add(listHost);
        Controls.Add(cancel);
        Controls.Add(select);

        _entries = CollectWindows();
        foreach (WindowEntry entry in _entries)
            _list.Items.Add(entry);

        if (_list.Items.Count > 0)
            _list.SelectedIndex = 0;
        else
            subtitle.Text = Locale.T("pick.empty");

        KeyPreview = true;
        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
                Close();
            }
        };
    }

    public WindowEntry? Selected { get; private set; }

    private void Accept()
    {
        if (_list.SelectedIndex < 0 || _list.SelectedIndex >= _entries.Count)
            return;

        Selected = _entries[_list.SelectedIndex];
        DialogResult = DialogResult.OK;
        Close();
    }

    private void DrawItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _entries.Count)
            return;

        WindowEntry entry = _entries[e.Index];
        bool selected = (e.State & DrawItemState.Selected) != 0;

        using (var background = new SolidBrush(
                   selected
                       ? Ui.Mix(Theme.Surface, Theme.Accent, 0.16f)
                       : e.Index % 2 == 0
                           ? Theme.Surface
                           : Ui.Mix(Theme.Surface, Theme.Background, 0.35f)))
        {
            e.Graphics.FillRectangle(background, e.Bounds);
        }

        var iconRect = new Rectangle(e.Bounds.X + 12, e.Bounds.Y + 10, 36, 36);
        Image? icon = IconCache.Get(entry.Path);

        if (icon is not null)
        {
            e.Graphics.DrawImage(icon, iconRect);
        }
        else
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Ui.FillRounded(e.Graphics, iconRect, 9, Ui.Mix(Theme.Accent, Theme.Surface, 0.35f));
            TextRenderer.DrawText(
                e.Graphics,
                entry.Process[..1].ToUpperInvariant(),
                AvatarFont,
                iconRect,
                Theme.OnAccent,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        int textLeft = iconRect.Right + 12;
        int textWidth = Math.Max(40, e.Bounds.Right - textLeft - 12);

        TextRenderer.DrawText(
            e.Graphics,
            entry.Title,
            TitleFont,
            new Rectangle(textLeft, e.Bounds.Y + 8, textWidth, 22),
            Theme.Text,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        TextRenderer.DrawText(
            e.Graphics,
            $"{entry.Process}.exe",
            SubtitleFont,
            new Rectangle(textLeft, e.Bounds.Y + 30, textWidth, 18),
            selected ? Theme.Accent : Theme.Muted,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        if (selected)
        {
            using var pen = new Pen(Ui.Mix(Theme.Accent, Color.White, 0.2f), 2f);
            e.Graphics.DrawLine(pen, e.Bounds.Left, e.Bounds.Top, e.Bounds.Left, e.Bounds.Bottom);
        }
    }

    private static List<WindowEntry> CollectWindows()
    {
        var result = new List<WindowEntry>();
        uint self = (uint)Environment.ProcessId;

        NativeMethods.EnumWindows((hwnd, _) =>
        {
            if (!NativeMethods.IsWindowVisible(hwnd))
                return true;

            if (NativeMethods.GetWindowTextLength(hwnd) == 0)
                return true;

            int exStyle = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE);
            if ((exStyle & NativeMethods.WS_EX_TOOLWINDOW) != 0)
                return true;

            NativeMethods.GetWindowThreadProcessId(hwnd, out uint pid);
            if (pid == 0 || pid == self)
                return true;

            string title = WindowInfo.Title(hwnd).Trim();
            if (title.Length == 0)
                return true;

            string process = WindowInfo.ProcessName(pid);
            if (process.Length == 0)
                return true;

            if (result.Any(entry =>
                    entry.Process.Equals(process, StringComparison.OrdinalIgnoreCase) &&
                    entry.Title.Equals(title, StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }

            result.Add(new WindowEntry(
                title,
                process,
                WindowInfo.ProcessPath(pid) ?? "",
                hwnd.ToInt64()));

            return true;
        }, IntPtr.Zero);

        return result
            .OrderBy(entry => entry.Process, StringComparer.OrdinalIgnoreCase)
            .ThenBy(entry => entry.Title, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
