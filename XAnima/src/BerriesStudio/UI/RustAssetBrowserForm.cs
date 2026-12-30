using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using BerriesStudio.Core;

namespace BerriesStudio.UI;

public sealed class RustAssetBrowserForm : Form
{
    private sealed record BundleEntry(string FullPath, string RelativePath, long Length);

    private readonly XAnimaSettings _settings;
    private readonly TextBox _path = new() { Dock = DockStyle.Fill };
    private readonly TextBox _search = new() { Dock = DockStyle.Fill, PlaceholderText = "Поиск по названию bundle или пути…" };
    private readonly ListView _list = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true, HideSelection = false };
    private readonly Label _status = new() { Dock = DockStyle.Fill, AutoSize = true, TextAlign = ContentAlignment.MiddleLeft };
    private readonly Button _scan = new() { Text = "Просканировать Bundles", AutoSize = true };
    private readonly Button _openSelected = new() { Text = "Открыть выбранный bundle", AutoSize = true };
    private readonly Button _openAll = new() { Text = "Открыть всю библиотеку", AutoSize = true };
    private List<BundleEntry> _entries = new();
    private string _bundlesFolder = "";

    public RustAssetBrowserForm(XAnimaSettings settings)
    {
        _settings = settings;
        Text = "X Anima — Rust Assets";
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(820, 560);
        Size = new Size(1050, 700);
        AutoScaleMode = AutoScaleMode.Dpi;

        bool dark = settings.Theme != "Light";
        Color bg = dark ? Color.FromArgb(19, 24, 32) : Color.FromArgb(242, 245, 249);
        Color panel = dark ? Color.FromArgb(27, 33, 43) : Color.White;
        Color surface = dark ? Color.FromArgb(38, 47, 61) : Color.FromArgb(230, 235, 243);
        Color text = dark ? Color.FromArgb(235, 239, 246) : Color.FromArgb(31, 41, 55);
        BackColor = bg;
        ForeColor = text;
        Font = new Font("Segoe UI", 9f);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(12), BackColor = bg };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Controls.Add(root);

        var header = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 3, RowCount = 2, AutoSize = true, BackColor = panel, Padding = new Padding(10) };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var intro = new Label
        {
            Text = "ЛОКАЛЬНАЯ БИБЛИОТЕКА RUST ASSETS\nВыбери папку установленного Rust. X Anima найдёт Bundles и покажет игровые файлы.",
            AutoSize = true,
            ForeColor = text,
            Font = new Font("Segoe UI Semibold", 10f),
            Dock = DockStyle.Fill
        };
        header.Controls.Add(intro, 0, 0);
        header.SetColumnSpan(intro, 3);

        _path.Text = settings.RustInstallPath;
        _path.BackColor = surface;
        _path.ForeColor = text;
        _path.Margin = new Padding(0, 8, 8, 4);
        header.Controls.Add(_path, 0, 1);

        var browse = MakeButton("Выбрать папку…", surface, text);
        browse.Click += (_, _) => BrowseRustFolder();
        header.Controls.Add(browse, 1, 1);

        _scan.BackColor = Color.FromArgb(45, 122, 190);
        _scan.ForeColor = Color.White;
        _scan.Click += async (_, _) => await ScanBundlesAsync();
        header.Controls.Add(_scan, 2, 1);
        root.Controls.Add(header, 0, 0);

        var searchPanel = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 2, RowCount = 1, AutoSize = true, BackColor = bg, Padding = new Padding(0, 8, 0, 8) };
        searchPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        searchPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        searchPanel.Controls.Add(new Label { Text = "Фильтр:", AutoSize = true, ForeColor = text, Anchor = AnchorStyles.Left, Margin = new Padding(0, 7, 8, 0) }, 0, 0);
        _search.BackColor = surface;
        _search.ForeColor = text;
        _search.TextChanged += (_, _) => RefreshList();
        searchPanel.Controls.Add(_search, 1, 0);
        root.Controls.Add(searchPanel, 0, 1);

        _list.BackColor = surface;
        _list.ForeColor = text;
        _list.Columns.Add("Bundle / файл", 470);
        _list.Columns.Add("Папка / категория", 260);
        _list.Columns.Add("Размер", 100);
        _list.DoubleClick += (_, _) => OpenSelectedBundle();
        root.Controls.Add(_list, 0, 2);

        var footer = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, AutoSize = true, BackColor = bg, Padding = new Padding(0, 8, 0, 0) };
        footer.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        footer.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _status.Text = "Файлы Rust не загружены и не отправляются в интернет.";
        _status.ForeColor = text;
        footer.Controls.Add(_status, 0, 0);

        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true, BackColor = bg };
        _openSelected.BackColor = surface;
        _openSelected.ForeColor = text;
        _openSelected.Click += (_, _) => OpenSelectedBundle();
        _openAll.BackColor = Color.FromArgb(45, 122, 190);
        _openAll.ForeColor = Color.White;
        _openAll.Click += (_, _) => OpenAllBundles();
        var note = new Label
        {
            Text = "В Rust Asset Studio ищи GameObject/Prefab, Mesh, Material, Texture2D и Animator. Для переноса целого объекта используй Export Model/FBX.",
            AutoSize = true,
            MaximumSize = new Size(950, 0),
            ForeColor = dark ? Color.FromArgb(160, 178, 199) : Color.FromArgb(83, 101, 122),
            Margin = new Padding(8, 8, 8, 4)
        };
        actions.Controls.Add(_openSelected);
        actions.Controls.Add(_openAll);
        actions.Controls.Add(note);
        footer.Controls.Add(actions, 0, 1);
        root.Controls.Add(footer, 0, 3);

        if (string.IsNullOrWhiteSpace(_path.Text))
        {
            string candidate = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam", "steamapps", "common", "Rust");
            if (Directory.Exists(Path.Combine(candidate, "Bundles"))) _path.Text = candidate;
        }
        if (!string.IsNullOrWhiteSpace(_path.Text)) Shown += async (_, _) => await ScanBundlesAsync();
    }

    private static Button MakeButton(string caption, Color back, Color fore) => new()
    {
        Text = caption,
        AutoSize = true,
        Height = 31,
        BackColor = back,
        ForeColor = fore,
        FlatStyle = FlatStyle.Flat,
        Cursor = Cursors.Hand,
        Margin = new Padding(3, 7, 3, 3)
    };

    private void BrowseRustFolder()
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "Выбери корневую папку установленной игры Rust (не C:\\RustServer).",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = false
        };
        if (!string.IsNullOrWhiteSpace(_path.Text) && Directory.Exists(_path.Text))
            dialog.SelectedPath = _path.Text;
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            _path.Text = dialog.SelectedPath;
            _ = ScanBundlesAsync();
        }
    }

    private async Task ScanBundlesAsync()
    {
        string selectedPath = _path.Text.Trim().Trim('"');
        if (string.IsNullOrWhiteSpace(selectedPath) || !Directory.Exists(selectedPath))
        {
            MessageBox.Show(this, "Укажи существующую папку установленного Rust.", "Rust Assets", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        string bundles = Directory.Exists(Path.Combine(selectedPath, "Bundles"))
            ? Path.Combine(selectedPath, "Bundles")
            : Path.GetFileName(selectedPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)).Equals("Bundles", StringComparison.OrdinalIgnoreCase)
                ? selectedPath
                : "";
        if (string.IsNullOrWhiteSpace(bundles) || !Directory.Exists(bundles))
        {
            MessageBox.Show(this, "В выбранной папке не найдена Bundles. Нужна папка игрового клиента Rust, а не папка сервера C:\\RustServer.", "Rust Assets", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _scan.Enabled = false;
        _status.Text = "Сканирую локальные bundle-файлы…";
        _bundlesFolder = bundles;
        try
        {
            var found = await Task.Run(() =>
                Directory.EnumerateFiles(bundles, "*.bundle", new EnumerationOptions
                {
                    RecurseSubdirectories = true,
                    IgnoreInaccessible = true,
                    AttributesToSkip = FileAttributes.System | FileAttributes.ReparsePoint
                })
                .Select(file => new BundleEntry(file, Path.GetRelativePath(bundles, file), new FileInfo(file).Length))
                .OrderBy(item => item.RelativePath, StringComparer.OrdinalIgnoreCase)
                .ToList());

            _entries = found;
            _settings.RustInstallPath = selectedPath;
            _settings.Save();
            RefreshList();
            long totalBytes = _entries.Sum(x => x.Length);
            _status.Text = $"Найдено bundle: {_entries.Count:N0} • общий размер: {totalBytes / 1024d / 1024d / 1024d:0.0} ГБ • путь: {bundles}";
        }
        catch (Exception ex)
        {
            _status.Text = "Ошибка при чтении Bundles.";
            MessageBox.Show(this, ex.Message, "Не удалось просканировать Rust Bundles", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _scan.Enabled = true;
        }
    }

    private void RefreshList()
    {
        string filter = _search.Text.Trim();
        _list.BeginUpdate();
        try
        {
            _list.Items.Clear();
            IEnumerable<BundleEntry> entries = _entries;
            if (!string.IsNullOrWhiteSpace(filter))
                entries = entries.Where(item => item.RelativePath.Contains(filter, StringComparison.OrdinalIgnoreCase));

            foreach (var entry in entries.Take(3000))
            {
                var item = new ListViewItem(Path.GetFileName(entry.FullPath)) { Tag = entry.FullPath };
                item.SubItems.Add(Path.GetDirectoryName(entry.RelativePath) ?? "");
                item.SubItems.Add($"{entry.Length / 1024d / 1024d:0.0} MB");
                _list.Items.Add(item);
            }
            if (_list.Items.Count == 0 && _entries.Count > 0)
                _status.Text = $"По фильтру «{filter}» ничего не найдено.";
            else if (_entries.Count > 3000)
                _status.Text = $"Показаны первые 3 000 из {_entries.Count:N0} bundle. Уточни фильтр.";
        }
        finally { _list.EndUpdate(); }
    }

    private void OpenSelectedBundle()
    {
        if (_list.SelectedItems.Count == 0 || _list.SelectedItems[0].Tag is not string path)
        {
            MessageBox.Show(this, "Сначала выбери bundle в списке.", "Rust Assets", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        LaunchAssetStudio(path);
    }

    private void OpenAllBundles()
    {
        if (string.IsNullOrWhiteSpace(_bundlesFolder) || !Directory.Exists(_bundlesFolder))
        {
            MessageBox.Show(this, "Сначала просканируй папку Bundles.", "Rust Assets", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var answer = MessageBox.Show(this,
            "Будет запущена загрузка всех Unity Bundles Rust. Это может занять время и потребовать несколько гигабайт оперативной памяти.\r\n\r\nДля первого знакомства лучше открыть один выбранный bundle.\r\n\r\nПродолжить?",
            "Загрузка всей библиотеки", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (answer == DialogResult.Yes) LaunchAssetStudio(_bundlesFolder);
    }

    private void LaunchAssetStudio(string path)
    {
        string toolsRoot = Path.Combine(AppContext.BaseDirectory, "Tools", "RustAssetStudio");
        string? tool = Directory.Exists(toolsRoot)
            ? Directory.EnumerateFiles(toolsRoot, "AssetStudio.GUI.exe", SearchOption.AllDirectories).FirstOrDefault()
            : null;
        if (tool == null)
        {
            MessageBox.Show(this,
                "Комплект Rust Asset Studio не найден. Установи официальную сборку X Anima 0.4.0, в которую он включён, или восстанови папку Tools\\RustAssetStudio.",
                "Rust Asset Studio отсутствует", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        try
        {
            var start = new ProcessStartInfo
            {
                FileName = tool,
                WorkingDirectory = Path.GetDirectoryName(tool)!,
                UseShellExecute = true
            };
            start.ArgumentList.Add(path);
            Process.Start(start);
            _status.Text = "Rust Asset Studio запущен. Библиотека читается локально.";
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Не удалось запустить Rust Asset Studio", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
