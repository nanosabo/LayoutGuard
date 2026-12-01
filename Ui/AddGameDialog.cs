using System.Drawing.Drawing2D;

namespace LayoutGuard;

internal sealed class AddGameDialog : Form
{
    private readonly ISet<string> _existingProcesses;
    private readonly TextBox _name;
    private readonly TextBox _process;
    private readonly TextBox _title;
    private readonly Label _error;

    private string _path = "";

    public AddGameDialog(ISet<string> existingProcesses)
    {
        _existingProcesses = existingProcesses;

        Text = Locale.T("games.add");
        Icon = AppIcon.Copy();
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(540, 486);
        BackColor = Theme.Background;
        ForeColor = Theme.Text;
        Font = Theme.Font(9.5f);

        var title = new Label
        {
            Text = Locale.T("games.add"),
            Font = Theme.Font(17f, FontStyle.Bold),
            ForeColor = Theme.Text,
            AutoSize = true,
            Location = new Point(28, 20)
        };

        var subtitle = new Label
        {
            Text = Locale.T("dlg.add.lead"),
            Font = Theme.Font(9f),
            ForeColor = Theme.Muted,
            AutoSize = true,
            Location = new Point(30, 56)
        };

        _name = AddField(Locale.T("dlg.name"), Locale.T("dlg.name.ph"), 96, 484);
        _process = AddField(Locale.T("dlg.process"), Locale.T("dlg.process.ph"), 172, 484);
        _title = AddField(Locale.T("dlg.title"), Locale.T("dlg.title.ph"), 248, 484);

        var pick = new RoundButton
        {
            Text = Locale.T("dlg.pick"),
            Location = new Point(28, 330),
            Size = new Size(190, 38)
        };
        pick.Click += (_, _) => PickRunningWindow();

        var browse = new RoundButton
        {
            Text = Locale.T("dlg.exe"),
            Location = new Point(230, 330),
            Size = new Size(186, 38)
        };
        browse.Click += (_, _) => BrowseExecutable();

        _error = new Label
        {
            ForeColor = Theme.Danger,
            Font = Theme.Font(8.75f),
            AutoSize = false,
            Location = new Point(28, 378),
            Size = new Size(484, 22),
            TextAlign = ContentAlignment.MiddleLeft
        };

        int right = ClientSize.Width - 28;
        var cancel = new RoundButton
        {
            Text = Locale.T("cancel"),
            Location = new Point(right - 136 - 8 - 124, 414),
            Size = new Size(124, 40)
        };
        cancel.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        var add = new RoundButton
        {
            Text = Locale.T("dlg.add"),
            Accent = true,
            Location = new Point(right - 136, 414),
            Size = new Size(136, 40)
        };
        add.Click += (_, _) => Accept();

        Controls.Add(title);
        Controls.Add(subtitle);
        Controls.Add(pick);
        Controls.Add(browse);
        Controls.Add(_error);
        Controls.Add(cancel);
        Controls.Add(add);

        KeyPreview = true;
        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
                Close();
            }
            else if (e.KeyCode == Keys.Enter)
            {
                Accept();
                e.Handled = true;
            }
        };
    }

    public GameRule? Result { get; private set; }

    private TextBox AddField(string caption, string placeholder, int y, int width)
    {
        var label = new Label
        {
            Text = caption,
            Font = Theme.Font(8.75f, FontStyle.Bold),
            ForeColor = Theme.Muted,
            AutoSize = true,
            Location = new Point(28, y)
        };

        var host = new Panel
        {
            Location = new Point(28, y + 22),
            Size = new Size(width, 40),
            BackColor = Theme.Surface,
            Padding = new Padding(12, 10, 12, 8)
        };

        host.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Ui.DrawRounded(
                e.Graphics,
                new RectangleF(0.5f, 0.5f, host.Width - 1.5f, host.Height - 1.5f),
                10,
                Theme.Border);
        };

        var box = new TextBox
        {
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Surface,
            ForeColor = Theme.Text,
            Font = Theme.Font(10f),
            Dock = DockStyle.Fill,
            PlaceholderText = placeholder
        };

        host.Controls.Add(box);
        Controls.Add(label);
        Controls.Add(host);

        return box;
    }

    private void PickRunningWindow()
    {
        using var picker = new WindowPickerForm();
        if (picker.ShowDialog(this) != DialogResult.OK || picker.Selected is not WindowPickerForm.WindowEntry entry)
            return;

        _path = entry.Path;
        _process.Text = entry.Process;

        if (_name.Text.Trim().Length == 0)
            _name.Text = entry.Title;
    }

    private void BrowseExecutable()
    {
        using var dialog = new OpenFileDialog
        {
            Title = Locale.T("dlg.fileTitle"),
            Filter = Locale.T("dlg.exeFilter")
        };

        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;

        _path = dialog.FileName;
        _process.Text = WindowInfo.NormalizeProcessName(_path);

        if (_name.Text.Trim().Length == 0)
            _name.Text = Path.GetFileNameWithoutExtension(_path);
    }

    private void Accept()
    {
        string process = WindowInfo.NormalizeProcessName(_process.Text);
        string title = _title.Text.Trim();
        string name = _name.Text.Trim();

        if (process.Length == 0 && title.Length == 0)
        {
            _error.Text = Locale.T("dlg.need");
            return;
        }

        if (process.Length > 0 && _existingProcesses.Contains(process))
        {
            _error.Text = Locale.T("dlg.dup");
            return;
        }

        if (name.Length == 0)
            name = process.Length > 0 ? process : title;

        Result = new GameRule
        {
            Name = name.Length > 80 ? name[..80] : name,
            ProcessName = process,
            WindowTitleContains = title,
            Enabled = true,
            AutoDetected = false,
            ProcessPath = _path
        };

        DialogResult = DialogResult.OK;
        Close();
    }
}
