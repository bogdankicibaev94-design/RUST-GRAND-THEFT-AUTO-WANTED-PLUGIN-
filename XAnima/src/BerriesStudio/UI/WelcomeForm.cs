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
        ApplyWelcomeTheme();
        RefreshRecent();
    }

    private void BuildUi()
    {
        AutoScaleMode = AutoScaleMode.Dpi;
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = BackColor };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 64));
        Controls.Add(root);

        var left = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4,
            Padding = new Padding(28, 30, 26, 24), BackColor = Color.FromArgb(24, 31, 42)
        };
        left.RowStyles.Add(new RowStyle(SizeType.Absolute, 90));
        left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.Controls.Add(left, 0, 0);

        var brand = new Panel { Dock = DockStyle.Fill, Height = 82, BackColor = Color.Transparent };
        brand.Controls.Add(new BrandMark { Size = new Size(58, 58), Location = new Point(0, 4) });
        brand.Controls.Add(new Label { Text = "X ANIMA", Font = new Font("Segoe UI Semibold", 23f), ForeColor = Color.White, AutoSize = true, Location = new Point(72, 4) });
        brand.Controls.Add(new Label { Text = "3D  •  SCENE  •  ANIMATION", Font = new Font("Segoe UI", 8f), ForeColor = Color.FromArgb(133, 166, 201), AutoSize = true, Location = new Point(76, 43) });
        left.Controls.Add(brand, 0, 0);

        var slogan = new Label
        {
            Text = "Создавай миры.\nОживляй персонажей.\nРассказывай истории.",
            Dock = DockStyle.Top, AutoSize = true, ForeColor = Color.White,
            Font = new Font("Segoe UI Semibold", 21f), MaximumSize = new Size(310, 0),
            Margin = new Padding(0, 28, 0, 22)
        };
        left.Controls.Add(slogan, 0, 1);

        var description = new Label
        {
            Text = "Рабочее пространство для 3D-сцен, моделей, материалов и анимации. Загружай карты, собирай окружение и ставь кадры.",
            Dock = DockStyle.Top, AutoSize = true, ForeColor = Color.FromArgb(157, 172, 190),
            Font = new Font("Segoe UI", 10f), MaximumSize = new Size(305, 0),
            Margin = new Padding(0, 10, 0, 0)
        };
        left.Controls.Add(description, 0, 2);
        left.Controls.Add(new Label
        {
            Text = "EARLY ACCESS  •  VERSION 0.4.0", Dock = DockStyle.Bottom, AutoSize = true,
            ForeColor = Color.FromArgb(112, 141, 174), Font = new Font("Segoe UI Semibold", 8f),
            Margin = new Padding(0, 12, 0, 0)
        }, 0, 3);

        var right = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2,
            Padding = new Padding(28, 30, 28, 24), BackColor = Color.FromArgb(19, 24, 32)
        };
        right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48));
        right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));
        right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.Controls.Add(right, 1, 0);

        var heading = new Label
        {
            Text = "С чего начнём?", Font = new Font("Segoe UI Semibold", 20f),
            ForeColor = Color.White, AutoSize = true, Margin = new Padding(4, 6, 0, 24)
        };
        right.Controls.Add(heading, 0, 0);
        right.SetColumnSpan(heading, 2);

        var actions = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, BackColor = Color.Transparent };
        for (int row = 0; row < 6; row++) actions.RowStyles.Add(new RowStyle(SizeType.Percent, 16.66f));
        right.Controls.Add(actions, 0, 1);

        var newButton = MakeActionButton("＋   Новый проект", "Создать стартовую сцену и начать работу", Color.FromArgb(45, 125, 196));
        newButton.Dock = DockStyle.Fill;
        newButton.Click += (_, _) => RunEditor(null, true, "Untitled Project");
        actions.Controls.Add(newButton, 0, 0);

        var openButton = MakeActionButton("▣   Открыть проект", "Открыть файл .xanima или .berries3d", Color.FromArgb(42, 52, 68));
        openButton.Dock = DockStyle.Fill;
        openButton.Click += (_, _) => OpenFile(false);
        actions.Controls.Add(openButton, 0, 1);

        var importButton = MakeActionButton("⬡   Импорт карты / модели", "Rust .map, GLB, glTF, OBJ, FBX или Blender", Color.FromArgb(42, 52, 68));
        importButton.Dock = DockStyle.Fill;
        importButton.Click += (_, _) => OpenFile(true);
        actions.Controls.Add(importButton, 0, 2);

        var unitButton = MakeActionButton("◉   UNIT_01 — Тестовая анимация", "Открыть готовую сцену с анимацией поднятия руки", Color.FromArgb(34, 73, 107));
        unitButton.Dock = DockStyle.Fill;
        unitButton.Click += (_, _) => RunEditor(null, false, "UNIT_01", true);
        actions.Controls.Add(unitButton, 0, 3);

        var settingsButton = MakeActionButton("⚙   Настройки", "Оформление и параметры проекта", Color.FromArgb(34, 43, 56));
        settingsButton.Dock = DockStyle.Fill;
        settingsButton.Click += (_, _) => OpenSettings();
        actions.Controls.Add(settingsButton, 0, 4);

        var updateButton = MakeActionButton("↻   Проверить обновления", "Скачать новую версию без переустановки", Color.FromArgb(34, 43, 56));
        updateButton.Dock = DockStyle.Fill;
        updateButton.Click += async (_, _) => await UpdateManager.CheckAndOfferAsync(this);
        actions.Controls.Add(updateButton, 0, 5);

        var recentPanel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(20, 2, 0, 0), BackColor = Color.Transparent };
        recentPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        recentPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        recentPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        right.Controls.Add(recentPanel, 1, 1);

        recentPanel.Controls.Add(new Label
        {
            Text = "Недавние проекты", Font = new Font("Segoe UI Semibold", 12f),
            ForeColor = Color.White, AutoSize = true, Margin = new Padding(0, 5, 0, 12)
        }, 0, 0);
        _recent.Dock = DockStyle.Fill;
        _recent.Margin = Padding.Empty;
        _recent.DoubleClick += (_, _) => OpenRecent();
        _recent.DrawMode = DrawMode.OwnerDrawFixed;
        _recent.ItemHeight = 48;
        _recent.DrawItem += DrawRecentItem;
        recentPanel.Controls.Add(_recent, 0, 1);
        _recentHint.Dock = DockStyle.Top;
        _recentHint.Margin = new Padding(0, 10, 0, 0);
        recentPanel.Controls.Add(_recentHint, 0, 2);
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
        bool dark = _settings.Theme != "Light";
        using var titleBrush = new SolidBrush(dark ? Color.White : Color.FromArgb(31, 41, 55));
        using var subtitleBrush = new SolidBrush(dark ? Color.FromArgb(143, 162, 184) : Color.FromArgb(95, 110, 128));
        using var titleFont = new Font("Segoe UI Semibold", 9f);
        using var subtitleFont = new Font("Segoe UI", 7.5f);
        using var format = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
        var titleRect = new RectangleF(e.Bounds.Left + 8, e.Bounds.Top + 4, Math.Max(0, e.Bounds.Width - 16), 18);
        var pathRect = new RectangleF(e.Bounds.Left + 8, e.Bounds.Top + 24, Math.Max(0, e.Bounds.Width - 16), 17);
        e.Graphics.DrawString(lines.ElementAtOrDefault(0) ?? "", titleFont, titleBrush, titleRect, format);
        e.Graphics.DrawString(lines.ElementAtOrDefault(1) ?? "", subtitleFont, subtitleBrush, pathRect, format);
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
                ? "Карты Rust и 3D-файлы|*.map;*.glb;*.gltf;*.obj;*.fbx;*.blend|Карта Rust|*.map|3D-модели|*.glb;*.gltf;*.obj;*.fbx;*.blend|Все файлы|*.*"
                : "Проекты X Anima|*.xanima;*.berries3d|Все поддерживаемые модели|*.xanima;*.berries3d;*.glb;*.gltf;*.obj;*.fbx;*.blend|Все файлы|*.*"
        };
        if (dialog.ShowDialog(this) == DialogResult.OK) RunEditor(dialog.FileName, false, null);
    }

    private void OpenSettings()
    {
        using var form = new SettingsForm(_settings);
        form.ShowDialog(this);
        _settings = XAnimaSettings.Load();
        ApplyWelcomeTheme();
    }

    private void ApplyWelcomeTheme()
    {
        bool dark = _settings.Theme != "Light";
        Color bg = dark ? Color.FromArgb(19, 24, 32) : Color.FromArgb(242, 245, 249);
        Color panel = dark ? Color.FromArgb(24, 31, 42) : Color.FromArgb(255, 255, 255);
        Color surface = dark ? Color.FromArgb(34, 43, 56) : Color.FromArgb(229, 235, 243);
        Color text = dark ? Color.FromArgb(235, 239, 246) : Color.FromArgb(31, 41, 55);
        Color muted = dark ? Color.FromArgb(157, 172, 190) : Color.FromArgb(95, 110, 128);
        BackColor = bg;
        ForeColor = text;
        ApplyWelcomeThemeToControl(this, bg, panel, surface, text, muted);
        _recent.Invalidate();
    }

    private static void ApplyWelcomeThemeToControl(Control control, Color bg, Color panel, Color surface, Color text, Color muted)
    {
        if (control is ListBox or ListView or TextBoxBase or ComboBox)
        {
            control.BackColor = surface;
            control.ForeColor = text;
        }
        else if (control is Button button)
        {
            // Keep the blue primary action, recolour secondary buttons and their text.
            if (button.BackColor != Color.FromArgb(45, 125, 196) && button.BackColor != Color.FromArgb(34, 73, 107))
                button.BackColor = surface;
            button.ForeColor = text;
        }
        else if (control is Label label)
        {
            label.ForeColor = label.Text.Contains("EARLY ACCESS", StringComparison.OrdinalIgnoreCase) ? muted : text;
        }
        else if (control == null) return;
        else if (control is Panel)
        {
            if (control.BackColor != Color.Transparent)
                control.BackColor = control.Parent == null ? bg : panel;
        }
        foreach (Control child in control.Controls)
            ApplyWelcomeThemeToControl(child, bg, panel, surface, text, muted);
    }

    private void RunEditor(string? file, bool newProject, string? projectName, bool unitTest = false)
    {
        Hide();
        try
        {
            using var editor = new MainForm(file, newProject, projectName, unitTest);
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
