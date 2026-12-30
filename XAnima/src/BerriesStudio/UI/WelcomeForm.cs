using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using BerriesStudio.Core;

namespace BerriesStudio.UI;

public sealed class WelcomeForm : Form
{
    private XAnimaSettings _settings = XAnimaSettings.Load();
    private readonly ListBox _recent = new() { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, IntegralHeight = false, BackColor = Color.FromArgb(29, 36, 47), ForeColor = Color.FromArgb(227, 234, 244), Font = new Font("Segoe UI", 10f) };
    private readonly List<string> _recentPaths = new();
    private readonly Label _recentHint = new() { Text = "Недавно открытые проекты появятся здесь.", ForeColor = Color.FromArgb(145, 161, 181), AutoSize = true };

    public WelcomeForm()
    {
        Text = "X Anima";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(960, 620);
        Size = new Size(1120, 720);
        BackColor = Color.FromArgb(19, 24, 32);
        ForeColor = Color.FromArgb(235, 239, 246);
        Font = new Font("Segoe UI", 9.5f);
        BuildUi();
        RefreshRecent();
    }

    private void BuildUi()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = BackColor };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 420));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        Controls.Add(root);
        var left = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(24, 31, 42), Padding = new Padding(34) };
        root.Controls.Add(left, 0, 0);
        var brand = new BrandMark { Size = new Size(58, 58), Location = new Point(34, 36) };
        var name = new Label { Text = "X ANIMA", Font = new Font("Segoe UI Semibold", 24f), ForeColor = Color.White, AutoSize = true, Location = new Point(105, 38) };
        var subtitle = new Label { Text = "3D  •  CHARACTER  •  ANIMATION", Font = new Font("Segoe UI", 8.5f), ForeColor = Color.FromArgb(133, 166, 201), AutoSize = true, Location = new Point(108, 78) };
        left.Controls.Add(brand); left.Controls.Add(name); left.Controls.Add(subtitle);
        left.Controls.Add(new Label
        {
            Text = "Создавай персонажей.\nОживляй сцены.\nРассказывай истории.",
            Font = new Font("Segoe UI Semibold", 22f), ForeColor = Color.White, AutoSize = true, Location = new Point(36, 190)
        });
        left.Controls.Add(new Label
        {
            Text = "Рабочее пространство для 3D-моделей, материалов и анимации.",
            ForeColor = Color.FromArgb(157, 172, 190), Font = new Font("Segoe UI", 10f), AutoSize = true,
            MaximumSize = new Size(340, 0), Location = new Point(39, 320)
        });
        left.Controls.Add(new Label
        {
            Text = "EARLY ACCESS  •  VERSION 0.2.0", ForeColor = Color.FromArgb(112, 141, 174),
            Font = new Font("Segoe UI Semibold", 8f), AutoSize = true, Anchor = AnchorStyles.Left | AnchorStyles.Bottom,
            Location = new Point(39, 650)
        });

        var right = new Panel { Dock = DockStyle.Fill, Padding = new Padding(38, 42, 38, 30), BackColor = Color.FromArgb(19, 24, 32) };
        root.Controls.Add(right, 1, 0);
        right.Controls.Add(new Label { Text = "С чего начнём?", Font = new Font("Segoe UI Semibold", 20f), ForeColor = Color.White, AutoSize = true, Location = new Point(38, 40) });
        var newButton = MakeActionButton("＋   Новый проект", "Создать стартовую сцену и начать работу", Color.FromArgb(45, 125, 196));
        newButton.Location = new Point(38, 100); newButton.Size = new Size(285, 76);
        newButton.Click += (_, _) => RunEditor(null, true, "Untitled Project");
        var openButton = MakeActionButton("▣   Открыть проект", "Открыть файл .xanima или .berries3d", Color.FromArgb(42, 52, 68));
        openButton.Location = new Point(38, 188); openButton.Size = new Size(285, 76);
        openButton.Click += (_, _) => OpenFile(false);
        var importButton = MakeActionButton("⬡   Импортировать модель", "GLB, glTF, OBJ, FBX или Blender-файл", Color.FromArgb(42, 52, 68));
        importButton.Location = new Point(38, 276); importButton.Size = new Size(285, 76);
        importButton.Click += (_, _) => OpenFile(true);
        var settingsButton = MakeActionButton("⚙   Настройки", "Оформление и параметры проекта", Color.FromArgb(34, 43, 56));
        settingsButton.Location = new Point(38, 364); settingsButton.Size = new Size(285, 64);
        settingsButton.Click += (_, _) => OpenSettings();
        right.Controls.Add(newButton); right.Controls.Add(openButton); right.Controls.Add(importButton); right.Controls.Add(settingsButton);

        right.Controls.Add(new Label { Text = "Недавние проекты", Font = new Font("Segoe UI Semibold", 12f), ForeColor = Color.White, AutoSize = true, Location = new Point(370, 102) });
        _recent.Location = new Point(370, 140);
        _recent.Size = new Size(275, 300);
        _recent.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        _recent.DoubleClick += (_, _) => OpenRecent();
        _recent.DrawMode = DrawMode.OwnerDrawFixed; _recent.ItemHeight = 42;
        _recent.DrawItem += DrawRecentItem;
        right.Controls.Add(_recent);
        _recentHint.Location = new Point(370, 450); right.Controls.Add(_recentHint);
        right.Controls.Add(new Label { Text = "A SMALL STUDIO FOR BIG IDEAS", ForeColor = Color.FromArgb(105, 124, 147), Font = new Font("Segoe UI Semibold", 8f), AutoSize = true, Anchor = AnchorStyles.Left | AnchorStyles.Bottom, Location = new Point(40, 625) });
    }

    private Button MakeActionButton(string title, string subtitle, Color color)
    {
        var b = new Button { Text = title + Environment.NewLine + subtitle, TextAlign = ContentAlignment.MiddleLeft, FlatStyle = FlatStyle.Flat, BackColor = color, ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 10f), Cursor = Cursors.Hand, Padding = new Padding(14, 6, 8, 6) };
        b.FlatAppearance.BorderColor = Color.FromArgb(68, 89, 113);
        b.FlatAppearance.MouseOverBackColor = Color.FromArgb(61, 93, 128);
        return b;
    }

    private void RefreshRecent()
    {
        _settings = XAnimaSettings.Load();
        _recentPaths.Clear(); _recent.Items.Clear();
        foreach (var path in _settings.RecentProjects.Where(File.Exists).Take(10))
        {
            _recentPaths.Add(path);
            _recent.Items.Add(Path.GetFileName(path) + Environment.NewLine + Path.GetDirectoryName(path));
        }
        _recentHint.Visible = _recentPaths.Count == 0;
    }

    private void DrawRecentItem(object? sender, DrawItemEventArgs e)
    {
        e.DrawBackground();
        if (e.Index < 0 || e.Index >= _recent.Items.Count) return;
        string[] lines = _recent.Items[e.Index]?.ToString()?.Split(Environment.NewLine) ?? Array.Empty<string>();
        using var titleBrush = new SolidBrush(Color.White);
        using var subtitleBrush = new SolidBrush(Color.FromArgb(143, 162, 184));
        using var titleFont = new Font("Segoe UI Semibold", 9f);
        using var subtitleFont = new Font("Segoe UI", 7.5f);
        e.Graphics.DrawString(lines.ElementAtOrDefault(0) ?? "", titleFont, titleBrush, e.Bounds.Left + 8, e.Bounds.Top + 5);
        e.Graphics.DrawString(lines.ElementAtOrDefault(1) ?? "", subtitleFont, subtitleBrush, e.Bounds.Left + 8, e.Bounds.Top + 23);
        if ((e.State & DrawItemState.Selected) != 0)
        {
            using var pen = new Pen(Color.FromArgb(65, 137, 200));
            e.Graphics.DrawRectangle(pen, e.Bounds.Left, e.Bounds.Top, e.Bounds.Width - 1, e.Bounds.Height - 1);
        }
    }

    private void OpenRecent()
    {
        int index = _recent.SelectedIndex;
        if (index >= 0 && index < _recentPaths.Count) RunEditor(_recentPaths[index], false, null);
    }

    private void OpenFile(bool import)
    {
        using var dialog = new OpenFileDialog
        {
            Title = import ? "Импортировать 3D-модель" : "Открыть проект",
            Filter = import
                ? "3D-файлы|*.glb;*.gltf;*.obj;*.fbx;*.blend|Все файлы|*.*"
                : "Проекты X Anima|*.xanima;*.berries3d|Все поддерживаемые модели|*.xanima;*.berries3d;*.glb;*.gltf;*.obj;*.fbx;*.blend|Все файлы|*.*"
        };
        if (dialog.ShowDialog(this) == DialogResult.OK) RunEditor(dialog.FileName, false, null);
    }

    private void OpenSettings()
    {
        using var form = new SettingsForm(_settings);
        form.ShowDialog(this);
    }

    private void RunEditor(string? file, bool newProject, string? projectName)
    {
        Hide();
        try
        {
            using var editor = new MainForm(file, newProject, projectName);
            editor.ShowDialog(this);
        }
        finally
        {
            Show();
            Activate();
            RefreshRecent();
        }
    }
}

internal sealed class BrandMark : Control
{
    public BrandMark() { DoubleBuffered = true; }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var bg = new SolidBrush(Color.FromArgb(37, 69, 103));
        using var path = new GraphicsPath();
        int r = 12, w = Width - 1, h = Height - 1;
        path.AddArc(0, 0, r * 2, r * 2, 180, 90);
        path.AddArc(w - r * 2, 0, r * 2, r * 2, 270, 90);
        path.AddArc(w - r * 2, h - r * 2, r * 2, r * 2, 0, 90);
        path.AddArc(0, h - r * 2, r * 2, r * 2, 90, 90);
        path.CloseFigure();
        e.Graphics.FillPath(bg, path);
        using var a = new Pen(Color.FromArgb(225, 238, 250), 5f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var b = new Pen(Color.FromArgb(95, 190, 245), 5f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        e.Graphics.DrawLine(a, 17, 16, Width - 17, Height - 16);
        e.Graphics.DrawLine(b, Width - 17, 16, 17, Height - 16);
    }
}
