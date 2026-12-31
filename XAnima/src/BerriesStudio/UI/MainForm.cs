using System.Drawing;
using System.Windows.Forms;
using System.Drawing.Imaging;
using System.Numerics;
using System.Globalization;
using BerriesStudio.Core;

namespace BerriesStudio.UI;

public sealed class MainForm : Form
{
    private SceneData? _scene;
    private string? _currentPath;
    private int _selectedMaterial;
    private readonly SoftwareViewport _viewport = new();
    private readonly TreeView _objectTree = new();
    private readonly ComboBox _materialCombo = new();
    private readonly Label _materialInfo = new();
    private readonly Button _materialColorButton = new();
    private readonly NumericUpDown _roughness = new();
    private readonly CheckBox _useTexture = new();
    private readonly TexturePaintControl _textureCanvas = new();
    private readonly Label _textureInfo = new();
    private readonly Button _brushColorButton = new();
    private readonly NumericUpDown _brushSize = new();
    private readonly Label _objectInfo = new();
    private readonly NumericUpDown _moveX = new();
    private readonly NumericUpDown _moveY = new();
    private readonly NumericUpDown _moveZ = new();
    private readonly NumericUpDown _rotateX = new();
    private readonly NumericUpDown _rotateY = new();
    private readonly NumericUpDown _rotateZ = new();
    private readonly NumericUpDown _scale = new();
    private readonly ToolStripStatusLabel _status = new("Готово");
    private readonly AnimationTimelineControl _timeline = new();
    private readonly TreeView _boneTree = new();
    private readonly NumericUpDown[] _rigValues = Enumerable.Range(0, 9).Select(_ => new NumericUpDown()).ToArray();
    private readonly CheckBox _showSkeletonCheck = new();
    private readonly Label _rigStatus = new();
    private bool _updatingRigControls;
    private readonly System.Windows.Forms.Timer _autoSaveTimer = new();
    private AnimationClip? _activeClip;
    private readonly TabControl _rightTabs = new();
    private readonly Dictionary<string, Button> _navigationButtons = new(StringComparer.OrdinalIgnoreCase);
    private bool _updatingControls;
    private char _transformMode;
    private char _transformAxis;
    private string _transformInput = "";
    private bool _createUnit01TestScene;

    private static Color Bg = Color.FromArgb(19, 24, 32);
    private static Color PanelBg = Color.FromArgb(27, 33, 43);
    private static Color Panel2 = Color.FromArgb(38, 47, 61);
    private static Color Accent = Color.FromArgb(45, 125, 196);
    private static Color UiText = Color.FromArgb(235, 239, 246);
    private static Color Muted = Color.FromArgb(157, 172, 190);

    private readonly string? _initialFile;
    private readonly bool _createNewProject;
    private readonly string? _projectName;

    public MainForm(string? initialFile = null, bool createNewProject = false, string? projectName = null, bool createUnit01TestScene = false)
    {
        _initialFile = initialFile;
        _createNewProject = createNewProject;
        _projectName = projectName;
        _createUnit01TestScene = createUnit01TestScene;
        ApplySavedTheme();
        _viewport.SetPreviewQuality(XAnimaSettings.Load().PreviewQuality);
        Text = "X Anima 0.5.0 — 3D & Animation Studio";
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(1120, 720);
        Size = new Size(1480, 920);
        BackColor = Bg;
        ForeColor = UiText;
        Font = new Font("Segoe UI", 9f);
        BuildInterface();
        ApplyThemeToControls(this);
        SetActiveNavigation("Home");
        UpdateUiForScene();
        _timeline.FrameChanged += frame =>
        {
            if (_scene == null || _activeClip == null) return;
            _activeClip.Apply(_scene, frame);
            _viewport.InvalidateFrame();
            UpdateObjectInfo();
            UpdateRigBoneControls();
        };
        _timeline.AddKeyframeRequested += AddAnimationKeyframe;
        _timeline.DeleteKeyframeRequested += DeleteAnimationKeyframe;
        _timeline.AddClipRequested += AddAnimationClip;
        _viewport.SelectedBoneChanged += (_, _) =>
        {
            _timeline.SelectedBoneIndex = _viewport.SelectedBoneIndex;
            SelectBoneTreeNode(_viewport.SelectedBoneIndex);
            UpdateRigBoneControls();
            _timeline.RefreshTimeline();
        };
        _autoSaveTimer.Tick += (_, _) => AutoSaveCurrentScene();
        ConfigureAutoSave();
        FormClosed += (_, _) => { _autoSaveTimer.Stop(); _autoSaveTimer.Dispose(); };
        Shown += (_, _) =>
        {
            if (!string.IsNullOrWhiteSpace(_initialFile) && File.Exists(_initialFile))
                LoadSceneFromPath(_initialFile);
            else if (_createUnit01TestScene)
            {
                StartUnit01Test();
            }
            else if (_createNewProject)
            {
                _scene = CreateConfiguredStarterScene(_projectName ?? "Untitled Project");
                _currentPath = null;
                UpdateUiForScene();
                SetStatus("Новый проект создан. Добавь ключевые кадры, чтобы оживить объект.");
            }
            else
            {
                _scene = CreateConfiguredStarterScene();
                UpdateUiForScene();
            }
        };
    }

    private void BuildInterface()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, BackColor = Bg, Margin = Padding.Empty };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Controls.Add(root);

        var header = new Panel { Dock = DockStyle.Top, AutoSize = true, BackColor = PanelBg };
        header.Controls.Add(BuildMenu());
        header.Controls.Add(BuildToolbar());
        root.Controls.Add(header, 0, 0);

        var workspace = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = Bg, Padding = new Padding(6) };
        workspace.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 235));
        workspace.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        workspace.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 325));
        root.Controls.Add(workspace, 0, 1);

        workspace.Controls.Add(BuildObjectPanel(), 0, 0);
        var viewportHost = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Color.FromArgb(18, 22, 29), Padding = new Padding(1), Margin = new Padding(3) };
        viewportHost.RowStyles.Add(new RowStyle(SizeType.Percent, 76));
        viewportHost.RowStyles.Add(new RowStyle(SizeType.Percent, 24));
        _viewport.Dock = DockStyle.Fill;
        _viewport.ViewChanged += (_, _) => { };
        _viewport.AllowDrop = true;
        _viewport.DragEnter += (_, e) => e.Effect = e.Data?.GetDataPresent(DataFormats.FileDrop) == true ? DragDropEffects.Copy : DragDropEffects.None;
        _viewport.DragDrop += (_, e) =>
        {
            if (e.Data?.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0) LoadSceneFromPath(files[0]);
        };
        _timeline.Dock = DockStyle.Fill;
        viewportHost.Controls.Add(_viewport, 0, 0);
        viewportHost.Controls.Add(_timeline, 0, 1);
        workspace.Controls.Add(viewportHost, 1, 0);
        workspace.Controls.Add(BuildPropertiesPanel(), 2, 0);

        var status = new StatusStrip { Dock = DockStyle.Bottom, BackColor = PanelBg, ForeColor = Muted, SizingGrip = false };
        status.Items.Add(_status);
        status.Items.Add(new ToolStripStatusLabel { Spring = true });
        status.Items.Add(new ToolStripStatusLabel("X ANIMA  •  v0.5.0") { ForeColor = Color.FromArgb(95, 165, 225) });
        root.Controls.Add(status, 0, 2);
    }

    private MenuStrip BuildMenu()
    {
        var menu = new MenuStrip { BackColor = PanelBg, ForeColor = UiText, Dock = DockStyle.Top, Padding = new Padding(8, 4, 8, 4), Renderer = new DarkMenuRenderer() };
        var file = new ToolStripMenuItem("Файл");
        file.DropDownItems.Add(new ToolStripMenuItem("Новый проект", null, (_, _) => StartNewProject()) { ShortcutKeys = Keys.Control | Keys.N });
        file.DropDownItems.Add(new ToolStripMenuItem("Открыть модель / проект…", null, (_, _) => OpenScene()) { ShortcutKeys = Keys.Control | Keys.O });
        file.DropDownItems.Add(new ToolStripMenuItem("Создать тестовую анимацию UNIT_01", null, (_, _) => StartUnit01Test()) { ShortcutKeys = Keys.Control | Keys.Shift | Keys.U });
        file.DropDownItems.Add(new ToolStripMenuItem("Библиотека Rust Assets…", null, (_, _) => OpenRustAssets()));
        file.DropDownItems.Add(new ToolStripMenuItem("Импортировать карту Rust (.map)…", null, (_, _) => ImportRustMap()));
        file.DropDownItems.Add(new ToolStripMenuItem("Сохранить проект", null, (_, _) => SaveProject(false)) { ShortcutKeys = Keys.Control | Keys.S });
        file.DropDownItems.Add("Сохранить проект как…", null, (_, _) => SaveProject(true));
        file.DropDownItems.Add(new ToolStripSeparator());
        file.DropDownItems.Add("Экспортировать OBJ…", null, (_, _) => ExportObj());
        file.DropDownItems.Add("Экспортировать GLB…", null, (_, _) => ExportGlb());
        file.DropDownItems.Add("Экспортировать FBX…", null, (_, _) => ExportFbx());
        file.DropDownItems.Add("Сохранить как Blender .blend…", null, (_, _) => ExportBlend());
        file.DropDownItems.Add(new ToolStripSeparator());
        file.DropDownItems.Add(new ToolStripSeparator());
        file.DropDownItems.Add("Настройки…", null, (_, _) => OpenSettings());
        file.DropDownItems.Add("Выход", null, (_, _) => Close());
        var edit = new ToolStripMenuItem("Правка");
        edit.DropDownItems.Add("Пересчитать нормали граней", null, (_, _) => RecalculateNormals());
        edit.DropDownItems.Add("Сделать текущий материал непрозрачным", null, (_, _) => MakeMaterialOpaque());
        var view = new ToolStripMenuItem("Вид");
        view.DropDownItems.Add(new ToolStripMenuItem("Вписать модель в окно", null, (_, _) => _viewport.FitScene()) { ShortcutKeys = Keys.Control | Keys.F });
        view.DropDownItems.Add("Каркас", null, (_, _) => ToggleWireframe());
        var animation = new ToolStripMenuItem("Анимация");
        animation.DropDownItems.Add("Добавить ключевой кадр", null, (_, _) => AddAnimationKeyframe());
        animation.DropDownItems.Add("Удалить ключевой кадр", null, (_, _) => DeleteAnimationKeyframe());
        animation.DropDownItems.Add("Новый клип", null, (_, _) => AddAnimationClip());
        var help = new ToolStripMenuItem("Справка");
        help.DropDownItems.Add("Проверить обновления…", null, async (_, _) => await UpdateManager.CheckAndOfferAsync(this));
        help.DropDownItems.Add(new ToolStripSeparator());
        help.DropDownItems.Add("О X Anima", null, (_, _) => MessageBox.Show(this, "X Anima 0.5.0\n3D Scene & Animation Studio\nИздатель: Hyper X Tech", "О программе", MessageBoxButtons.OK, MessageBoxIcon.Information));
        menu.Items.AddRange(new ToolStripItem[] { file, edit, view, animation, help });
        return menu;
    }

    private Control BuildToolbar()
    {
        var bar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, WrapContents = true, AutoScroll = true,
            Padding = new Padding(8, 3, 8, 7), BackColor = PanelBg,
            FlowDirection = FlowDirection.LeftToRight, Margin = Padding.Empty
        };
        _navigationButtons.Clear();
        AddNavigationButton(bar, "Home", () => { _rightTabs.SelectedIndex = 0; _viewport.FitScene(); });
        AddNavigationButton(bar, "Materials", () => _rightTabs.SelectedIndex = 1);
        AddNavigationButton(bar, "UV & Texture", () => _rightTabs.SelectedIndex = 2);
        AddNavigationButton(bar, "Animation", () => { _timeline.Focus(); SetStatus("Выбери объект и кадр. G/R/S — трансформация, I — ключевой кадр."); });
        AddNavigationButton(bar, "Rust Assets", OpenRustAssets);
        AddNavigationButton(bar, "Rig", () => _rightTabs.SelectedIndex = 3);
        AddNavigationButton(bar, "Render", () => SetStatus("Качество предпросмотра меняется в Settings."));
        bar.Controls.Add(new Panel { Width = 1, Height = 28, BackColor = Color.FromArgb(70, 82, 98), Margin = new Padding(8, 4, 8, 0) });
        AddNavigationButton(bar, "Open", OpenScene);
        AddNavigationButton(bar, "Save", () => SaveProject(false));
        AddNavigationButton(bar, "Update", async () => await UpdateManager.CheckAndOfferAsync(this));
        AddNavigationButton(bar, "Settings", OpenSettings);
        SetActiveNavigation("Home");
        return bar;
    }

    private void AddNavigationButton(FlowLayoutPanel bar, string key, Action action)
    {
        var button = MakeButton(key, () =>
        {
            action();
            SetActiveNavigation(key);
        });
        button.AutoSize = false;
        button.Size = new Size(key == "UV & Texture" ? 112 : key == "Rust Assets" ? 104 : 94, 33);
        button.Margin = new Padding(3);
        _navigationButtons[key] = button;
        bar.Controls.Add(button);
    }

    private void SetActiveNavigation(string key)
    {
        foreach (var pair in _navigationButtons)
        {
            bool active = pair.Key.Equals(key, StringComparison.OrdinalIgnoreCase);
            pair.Value.BackColor = active ? Accent : Panel2;
            pair.Value.FlatAppearance.BorderColor = active ? Color.FromArgb(108, 175, 232) : Color.FromArgb(70, 75, 86);
        }
    }

    private Control BuildObjectPanel()
    {
        var panel = new Panel { Dock = DockStyle.Fill, BackColor = PanelBg, Padding = new Padding(8), Margin = new Padding(3) };
        var title = new Label { Text = "СЦЕНА И ОБЪЕКТЫ", Dock = DockStyle.Top, Height = 30, ForeColor = UiText, Font = new Font("Segoe UI Semibold", 9.5f), TextAlign = ContentAlignment.MiddleLeft };
        _objectTree.Dock = DockStyle.Fill;
        _objectTree.BackColor = PanelBg;
        _objectTree.ForeColor = UiText;
        _objectTree.BorderStyle = BorderStyle.None;
        _objectTree.HideSelection = false;
        _objectTree.FullRowSelect = true;
        _objectTree.CheckBoxes = true;
        _objectTree.AfterCheck += (_, e) =>
        {
            if (_updatingControls || _scene == null || e.Node?.Tag is not int index || index < 0 || index >= _scene.Objects.Count) return;
            _scene.Objects[index].Visible = e.Node.Checked;
            _viewport.InvalidateFrame();
        };
        _objectTree.AfterSelect += (_, e) =>
        {
            if (e.Node?.Tag is int index && _scene != null)
            {
                _viewport.SelectedObjectIndex = index;
                var obj = _scene.Objects[index];
                _selectedMaterial = Math.Clamp(obj.MaterialIndex, 0, Math.Max(0, _scene.Materials.Count - 1));
                UpdateMaterialControls();
                LoadObjectTransformControls(obj);
                _timeline.SelectedObjectIndex = index;
                _timeline.RefreshTimeline();
                UpdateObjectInfo();
                _viewport.InvalidateOverlay();
            }
        };
        var hint = new Label { Text = "Выбери объект, чтобы открыть его материал.", Dock = DockStyle.Bottom, Height = 42, ForeColor = Muted, Font = new Font("Segoe UI", 8.2f) };
        panel.Controls.Add(_objectTree);
        panel.Controls.Add(hint);
        panel.Controls.Add(title);
        return panel;
    }

    private Control BuildPropertiesPanel()
    {
        var panel = new Panel { Dock = DockStyle.Fill, BackColor = PanelBg, Padding = new Padding(8), Margin = new Padding(3) };
        var title = new Label { Text = "СВОЙСТВА", Dock = DockStyle.Top, Height = 30, ForeColor = UiText, Font = new Font("Segoe UI Semibold", 9.5f), TextAlign = ContentAlignment.MiddleLeft };
        _rightTabs.Dock = DockStyle.Fill;
        _rightTabs.Appearance = TabAppearance.Normal;
        _rightTabs.SizeMode = TabSizeMode.Fixed;
        _rightTabs.ItemSize = new Size(92, 28);
        _rightTabs.Controls.Add(BuildObjectTab());
        _rightTabs.Controls.Add(BuildMaterialTab());
        _rightTabs.Controls.Add(BuildTextureTab());
        _rightTabs.Controls.Add(BuildRigTab());
        _rightTabs.SelectedIndexChanged += (_, _) =>
        {
            string key = _rightTabs.SelectedIndex switch { 1 => "Materials", 2 => "UV & Texture", 3 => "Rig", _ => "Home" };
            SetActiveNavigation(key);
        };
        panel.Controls.Add(_rightTabs);
        panel.Controls.Add(title);
        return panel;
    }

    private TabPage BuildObjectTab()
    {
        var page = NewTab("Объект");
        var layout = VerticalLayout();
        _objectInfo.Text = "Модель не загружена";
        _objectInfo.ForeColor = Muted;
        _objectInfo.Dock = DockStyle.Top;
        _objectInfo.AutoSize = true;
        var recalc = MakeButton("Пересчитать нормали граней", RecalculateNormals, Accent);
        var fit = MakeButton("Вписать модель", () => _viewport.FitScene());
        var wire = MakeButton("Переключить каркас", ToggleWireframe);
        layout.Controls.Add(_objectInfo);
        layout.Controls.Add(recalc);
        layout.Controls.Add(fit);
        layout.Controls.Add(wire);
        layout.Controls.Add(MakeLabel("ПЕРЕМЕЩЕНИЕ ОБЪЕКТА"));
        var transformGrid = new TableLayoutPanel { ColumnCount = 2, RowCount = 7, Width = 270, AutoSize = true, BackColor = PanelBg };
        transformGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48));
        transformGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));
        ConfigureTransformInput(_moveX, -10000, 10000, 0, 2);
        ConfigureTransformInput(_moveY, -10000, 10000, 0, 2);
        ConfigureTransformInput(_moveZ, -10000, 10000, 0, 2);
        ConfigureTransformInput(_rotateX, -360, 360, 0, 0);
        ConfigureTransformInput(_rotateY, -360, 360, 0, 0);
        ConfigureTransformInput(_rotateZ, -360, 360, 0, 0);
        ConfigureTransformInput(_scale, 0.01m, 100m, 1m, 2);
        AddTransformRow(transformGrid, "Сдвиг X", _moveX, 0);
        AddTransformRow(transformGrid, "Сдвиг Y", _moveY, 1);
        AddTransformRow(transformGrid, "Сдвиг Z", _moveZ, 2);
        AddTransformRow(transformGrid, "Поворот X°", _rotateX, 3);
        AddTransformRow(transformGrid, "Поворот Y°", _rotateY, 4);
        AddTransformRow(transformGrid, "Поворот Z°", _rotateZ, 5);
        AddTransformRow(transformGrid, "Масштаб", _scale, 6);
        layout.Controls.Add(transformGrid);
        layout.Controls.Add(MakeButton("Применить к выбранному объекту", ApplyObjectTransform, Accent));
        page.Controls.Add(layout);
        return page;
    }

    private TabPage BuildRigTab()
    {
        var page = NewTab("Скелет");
        var layout = VerticalLayout();
        layout.Controls.Add(MakeLabel("РИГГИНГ ПЕРСОНАЖА"));
        layout.Controls.Add(MakeLabel("Создай скелет, выровняй суставы по модели и привяжи вершины. Кости выбираются прямо в 3D-окне."));
        layout.Controls.Add(MakeButton("Создать гуманоидный скелет", CreateHumanoidRig, Accent));
        layout.Controls.Add(MakeButton("Автопривязать модель к костям", BindMeshToRig, Accent));

        _showSkeletonCheck.Text = "Показывать кости поверх модели";
        _showSkeletonCheck.AutoSize = true;
        _showSkeletonCheck.ForeColor = UiText;
        _showSkeletonCheck.CheckedChanged += (_, _) =>
        {
            if (_updatingRigControls) return;
            _viewport.ShowSkeleton = _showSkeletonCheck.Checked;
            _viewport.InvalidateOverlay();
        };
        layout.Controls.Add(_showSkeletonCheck);

        layout.Controls.Add(MakeLabel("ИЕРАРХИЯ КОСТЕЙ"));
        _boneTree.Dock = DockStyle.Top;
        _boneTree.Height = 205;
        _boneTree.BackColor = Panel2;
        _boneTree.ForeColor = UiText;
        _boneTree.BorderStyle = BorderStyle.FixedSingle;
        _boneTree.HideSelection = false;
        _boneTree.AfterSelect += (_, e) =>
        {
            if (_updatingRigControls || e.Node?.Tag is not int index) return;
            _viewport.SelectedBoneIndex = index;
            _timeline.SelectedBoneIndex = index;
            UpdateRigBoneControls();
            _viewport.InvalidateOverlay();
            _timeline.RefreshTimeline();
        };
        layout.Controls.Add(_boneTree);

        layout.Controls.Add(MakeLabel("СУСТАВЫ И ПОВОРОТ"));
        var labels = new[]
        {
            "Голова X", "Голова Y", "Голова Z",
            "Хвост X", "Хвост Y", "Хвост Z",
            "Поворот X°", "Поворот Y°", "Поворот Z°"
        };
        var grid = new TableLayoutPanel
        {
            ColumnCount = 2,
            RowCount = labels.Length,
            Width = 270,
            AutoSize = true,
            BackColor = PanelBg
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));
        for (int i = 0; i < _rigValues.Length; i++)
        {
            ConfigureTransformInput(_rigValues[i], -1000m, 1000m, 0m, 3);
            _rigValues[i].Increment = 0.01m;
            _rigValues[i].Width = 105;
            AddTransformRow(grid, labels[i], _rigValues[i], i);
        }
        layout.Controls.Add(grid);
        layout.Controls.Add(MakeButton("Применить положение и поворот кости", ApplyBoneEditorValues, Accent));
        layout.Controls.Add(MakeButton("Создать клип «Поднять руку и помахать»", CreateArmWaveAnimation, Accent));
        layout.Controls.Add(MakeButton("Записать ключ выбранной кости (I)", AddAnimationKeyframe));
        _rigStatus.Text = "Скелет ещё не создан.";
        _rigStatus.AutoSize = true;
        _rigStatus.MaximumSize = new Size(270, 0);
        _rigStatus.ForeColor = Muted;
        layout.Controls.Add(_rigStatus);

        page.Controls.Add(layout);
        return page;
    }

    private TabPage BuildMaterialTab()
    {
        var page = NewTab("Материал");
        var layout = VerticalLayout();
        layout.Controls.Add(MakeLabel("АКТИВНЫЙ МАТЕРИАЛ"));
        _materialCombo.DropDownStyle = ComboBoxStyle.DropDownList;
        _materialCombo.Dock = DockStyle.Top;
        _materialCombo.BackColor = Panel2;
        _materialCombo.ForeColor = UiText;
        _materialCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_updatingControls) return;
            _selectedMaterial = _materialCombo.SelectedIndex;
            UpdateMaterialControls();
            _viewport.InvalidateFrame();
        };
        layout.Controls.Add(_materialCombo);
        layout.Controls.Add(MakeLabel("ЦВЕТ ОСНОВЫ"));
        _materialColorButton.Text = "Выбрать цвет…";
        StyleButton(_materialColorButton, Accent);
        _materialColorButton.Click += (_, _) => ChooseMaterialColor();
        layout.Controls.Add(_materialColorButton);
        layout.Controls.Add(MakeLabel("ШЕРОХОВАТОСТЬ"));
        _roughness.Minimum = 0; _roughness.Maximum = 1; _roughness.DecimalPlaces = 2; _roughness.Increment = 0.05m;
        _roughness.Dock = DockStyle.Top; _roughness.BackColor = Panel2; _roughness.ForeColor = UiText;
        _roughness.ValueChanged += (_, _) => { if (GetMaterial() is { } m && !_updatingControls) { m.Roughness = (float)_roughness.Value; _viewport.InvalidateFrame(); } };
        layout.Controls.Add(_roughness);
        _useTexture.Text = "Использовать текстуру";
        _useTexture.ForeColor = UiText; _useTexture.Checked = true; _useTexture.AutoSize = true;
        _useTexture.CheckedChanged += (_, _) => { if (GetMaterial() is { } m && !_updatingControls) { m.UseTexture = _useTexture.Checked; _viewport.InvalidateFrame(); } };
        layout.Controls.Add(_useTexture);
        layout.Controls.Add(MakeButton("Заменить текстуру…", LoadTexture, Accent));
        layout.Controls.Add(MakeButton("Затемнить текстуру (×0,35)", DarkenTexture));
        layout.Controls.Add(MakeButton("Сделать материал непрозрачным", MakeMaterialOpaque));
        _materialInfo.Text = "Текстура не назначена";
        _materialInfo.ForeColor = Muted; _materialInfo.AutoSize = true;
        layout.Controls.Add(_materialInfo);
        page.Controls.Add(layout);
        return page;
    }

    private TabPage BuildTextureTab()
    {
        var page = NewTab("Текстура");
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(5), BackColor = PanelBg };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var controls = new FlowLayoutPanel { Dock = DockStyle.Fill, Height = 38, WrapContents = true, AutoScroll = true, BackColor = PanelBg };
        _brushColorButton.Text = "Цвет кисти"; StyleButton(_brushColorButton, Panel2); _brushColorButton.Click += (_, _) => ChooseBrushColor();
        controls.Controls.Add(_brushColorButton);
        controls.Controls.Add(new Label { Text = "Размер", ForeColor = Muted, AutoSize = true, Padding = new Padding(4, 8, 0, 0) });
        _brushSize.Minimum = 1; _brushSize.Maximum = 300; _brushSize.Value = 18; _brushSize.Width = 58;
        _brushSize.ValueChanged += (_, _) => _textureCanvas.BrushSize = (int)_brushSize.Value;
        controls.Controls.Add(_brushSize);
        _textureInfo.AutoSize = true;
        _textureInfo.ForeColor = Muted;
        _textureCanvas.Dock = DockStyle.Fill;
        _textureCanvas.BrushSize = (int)_brushSize.Value;
        _textureCanvas.TextureModified += (_, _) => _viewport.InvalidateTexture();
        var bottom = new FlowLayoutPanel { Dock = DockStyle.Fill, Height = 38, WrapContents = true, AutoScroll = true, BackColor = PanelBg };
        bottom.Controls.Add(MakeButton("Открыть PNG", LoadTexture, Accent));
        bottom.Controls.Add(MakeButton("Сохранить PNG", SaveTexture));
        layout.Controls.Add(controls, 0, 0);
        layout.Controls.Add(_textureCanvas, 0, 1);
        layout.Controls.Add(_textureInfo, 0, 2);
        layout.Controls.Add(bottom, 0, 3);
        page.Controls.Add(layout);
        return page;
    }

    private void OpenScene()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Открыть 3D-модель или проект X Anima",
            Filter = "Поддерживаемые файлы|*.map;*.xanima;*.berries3d;*.glb;*.gltf;*.obj;*.blend;*.fbx|Карта Rust|*.map|Проект X Anima|*.xanima|Старый проект Berries Studio|*.berries3d|GLB|*.glb|glTF|*.gltf|Wavefront OBJ|*.obj|Blender Project|*.blend|Autodesk FBX|*.fbx|Все файлы|*.*"
        };
        if (dialog.ShowDialog(this) == DialogResult.OK) LoadSceneFromPath(dialog.FileName);
    }

    private void ImportRustMap()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Импортировать карту Rust",
            Filter = "Rust world map (*.map)|*.map|Все файлы|*.*",
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) == DialogResult.OK) LoadSceneFromPath(dialog.FileName);
    }

    private void LoadSceneFromPath(string path)
    {
        try
        {
            Cursor = Cursors.WaitCursor;
            SceneData loaded;
            if (Path.GetExtension(path).Equals(".map", StringComparison.OrdinalIgnoreCase)) loaded = RustMapImporter.Import(path);
            else if (Path.GetExtension(path).Equals(".berries3d", StringComparison.OrdinalIgnoreCase) || Path.GetExtension(path).Equals(".xanima", StringComparison.OrdinalIgnoreCase)) loaded = SceneExporter.OpenProject(path);
            else if (Path.GetExtension(path).Equals(".blend", StringComparison.OrdinalIgnoreCase))
            {
                string converted = BlenderBridge.ConvertBlendToGlb(path);
                try { loaded = SceneImporter.Import(converted); }
                finally { try { File.Delete(converted); } catch { } }
                loaded.SourcePath = path;
                loaded.DisplayName = Path.GetFileNameWithoutExtension(path);
            }
            else if (Path.GetExtension(path).Equals(".fbx", StringComparison.OrdinalIgnoreCase))
            {
                string converted = BlenderBridge.ConvertFbxToGlb(path);
                try { loaded = SceneImporter.Import(converted); }
                finally { try { File.Delete(converted); } catch { } }
                loaded.SourcePath = path;
                loaded.DisplayName = Path.GetFileNameWithoutExtension(path);
            }
            else loaded = SceneImporter.Import(path);
            _scene = loaded;
            _currentPath = path;
            UpdateUiForScene();
            XAnimaSettings.Load().AddRecent(path);
            SetStatus($"Загружено: {Path.GetFileName(path)} • {_scene.Objects.Count} объектов • {_scene.TriangleCount:N0} треугольников");
        }
        catch (Exception ex) { ShowError("Не удалось открыть модель", ex); }
        finally { Cursor = Cursors.Default; }
    }

    private void SaveProject(bool saveAs)
    {
        if (_scene == null) { MessageBox.Show(this, "Сначала открой 3D-модель.", "X Anima", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
        string? path = _currentPath;
        if (saveAs || string.IsNullOrWhiteSpace(path) || !(path.EndsWith(".berries3d", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".xanima", StringComparison.OrdinalIgnoreCase)))
        {
            using var dialog = new SaveFileDialog { Title = "Сохранить проект X Anima", Filter = "X Anima Project|*.xanima", FileName = SafeFileName(_scene.DisplayName) + ".xanima" };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            path = dialog.FileName;
        }
        try
        {
            SceneExporter.SaveProject(_scene, path!);
            _currentPath = path;
            XAnimaSettings.Load().AddRecent(path);
            SetStatus("Проект сохранён: " + Path.GetFileName(path));
        }
        catch (Exception ex) { ShowError("Не удалось сохранить проект", ex); }
    }

    private void ExportObj()
    {
        if (_scene == null) return;
        using var dialog = new SaveFileDialog { Filter = "Wavefront OBJ|*.obj", FileName = SafeFileName(_scene.DisplayName) + ".obj" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try { SceneExporter.ExportObj(_scene, dialog.FileName); SetStatus("OBJ экспортирован: " + dialog.FileName); }
        catch (Exception ex) { ShowError("Ошибка экспорта OBJ", ex); }
    }

    private void ExportGlb()
    {
        if (_scene == null) return;
        using var dialog = new SaveFileDialog { Filter = "glTF Binary|*.glb", FileName = SafeFileName(_scene.DisplayName) + ".glb" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try { Cursor = Cursors.WaitCursor; BlenderBridge.ExportAsGlb(_scene, dialog.FileName); SetStatus("GLB экспортирован."); }
        catch (Exception ex) { ShowError("Ошибка экспорта GLB", ex); }
        finally { Cursor = Cursors.Default; }
    }

    private void ExportFbx()
    {
        if (_scene == null) return;
        using var dialog = new SaveFileDialog { Filter = "Autodesk FBX|*.fbx", FileName = SafeFileName(_scene.DisplayName) + ".fbx" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try { Cursor = Cursors.WaitCursor; BlenderBridge.ExportAsFbx(_scene, dialog.FileName); SetStatus("FBX экспортирован."); }
        catch (Exception ex) { ShowError("Ошибка экспорта FBX", ex); }
        finally { Cursor = Cursors.Default; }
    }

    private void ExportBlend()
    {
        if (_scene == null) return;
        using var dialog = new SaveFileDialog { Filter = "Blender Project|*.blend", FileName = SafeFileName(_scene.DisplayName) + ".blend" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try { Cursor = Cursors.WaitCursor; BlenderBridge.ExportAsBlend(_scene, dialog.FileName); SetStatus("Проект Blender сохранён."); }
        catch (Exception ex) { ShowError("Ошибка экспорта Blender", ex); }
        finally { Cursor = Cursors.Default; }
    }

    private void LoadTexture()
    {
        if (GetMaterial() is not { } material) { MessageBox.Show(this, "Сначала выбери материал."); return; }
        using var dialog = new OpenFileDialog { Title = "Открыть изображение текстуры", Filter = "Изображения|*.png;*.jpg;*.jpeg;*.bmp|PNG|*.png|Все файлы|*.*" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            using var source = new Bitmap(dialog.FileName);
            material.Texture?.Dispose();
            material.Texture = ToArgbBitmap(source);
            material.TexturePath = dialog.FileName;
            material.UseTexture = true;
            UpdateMaterialControls();
            _viewport.InvalidateTexture();
            SetStatus($"Текстура загружена: {Path.GetFileName(dialog.FileName)} ({material.Texture.Width}×{material.Texture.Height})");
        }
        catch (Exception ex) { ShowError("Не удалось открыть текстуру", ex); }
    }

    private void SaveTexture()
    {
        if (GetMaterial()?.Texture is not { } texture) { MessageBox.Show(this, "У текущего материала нет текстуры."); return; }
        using var dialog = new SaveFileDialog { Filter = "PNG Image|*.png", FileName = "Berries_Texture.png" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try { texture.Save(dialog.FileName, ImageFormat.Png); SetStatus("Текстура сохранена: " + dialog.FileName); }
        catch (Exception ex) { ShowError("Не удалось сохранить текстуру", ex); }
    }

    private void ConfigureAutoSave()
    {
        _autoSaveTimer.Stop();
        var settings = XAnimaSettings.Load();
        if (!settings.AutoSaveEnabled) return;
        _autoSaveTimer.Interval = Math.Clamp(settings.AutoSaveMinutes, 1, 60) * 60 * 1000;
        _autoSaveTimer.Start();
    }

    private void AutoSaveCurrentScene()
    {
        if (_scene == null || _scene.Objects.Count == 0) return;
        try
        {
            string folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "XAnima", "Autosaves");
            Directory.CreateDirectory(folder);
            string file = SafeFileName(_scene.DisplayName) + "_autosave.xanima";
            string path = Path.Combine(folder, file);
            SceneExporter.SaveProject(_scene, path);
            _status.Text = "Автосохранение выполнено: " + DateTime.Now.ToString("HH:mm:ss");
        }
        catch (Exception ex)
        {
            _status.Text = "Автосохранение не удалось: " + ex.Message;
        }
    }

    private static void ApplySavedTheme()
    {
        var settings = XAnimaSettings.Load();
        if (settings.Theme == "Light")
        {
            Bg = Color.FromArgb(239, 243, 248);
            PanelBg = Color.FromArgb(250, 252, 255);
            Panel2 = Color.FromArgb(225, 233, 243);
            UiText = Color.FromArgb(31, 41, 55);
            Muted = Color.FromArgb(95, 110, 128);
        }
        else
        {
            Bg = Color.FromArgb(19, 24, 32);
            PanelBg = Color.FromArgb(27, 33, 43);
            Panel2 = Color.FromArgb(38, 47, 61);
            UiText = Color.FromArgb(235, 239, 246);
            Muted = Color.FromArgb(157, 172, 190);
        }
        try { Accent = ColorTranslator.FromHtml(settings.AccentColor); }
        catch { Accent = Color.FromArgb(45, 125, 196); }
    }

    private void ApplyThemeToControls(Control parent)
    {
        if (parent is SoftwareViewport)
        {
            parent.BackColor = Color.FromArgb(24, 29, 37);
            parent.ForeColor = UiText;
            return;
        }
        if (parent is AnimationTimelineControl timeline)
        {
            timeline.ApplyTheme(XAnimaSettings.Load().Theme != "Light");
            return;
        }
        if (parent == this) parent.BackColor = Bg;
        else if (parent is ToolStrip strip)
        {
            strip.BackColor = PanelBg;
            strip.ForeColor = UiText;
            ApplyThemeToToolStripItems(strip.Items);
        }
        else if (parent is Panel or GroupBox)
            parent.BackColor = PanelBg;
        else if (parent is ComboBox or NumericUpDown or TextBoxBase or TreeView or ListBox or ListView)
        {
            parent.BackColor = Panel2;
            parent.ForeColor = UiText;
        }
        else if (parent is Button button)
        {
            button.BackColor = string.Equals(button.Tag as string, "Accent", StringComparison.Ordinal) ? Accent : Panel2;
            button.ForeColor = UiText;
            button.FlatAppearance.BorderColor = Color.FromArgb(105, 120, 139);
            button.FlatAppearance.MouseOverBackColor = Color.FromArgb(75, 112, 150);
        }
        else if (parent is Label)
        {
            parent.BackColor = Color.Transparent;
            parent.ForeColor = UiText;
        }
        else parent.ForeColor = UiText;

        foreach (Control child in parent.Controls) ApplyThemeToControls(child);
    }

    private static void ApplyThemeToToolStripItems(ToolStripItemCollection items)
    {
        foreach (ToolStripItem item in items)
        {
            item.BackColor = PanelBg;
            item.ForeColor = UiText;
            if (item is ToolStripDropDownItem dropDown) ApplyThemeToToolStripItems(dropDown.DropDownItems);
        }
    }

    private static void ConfigureTransformInput(NumericUpDown input, decimal min, decimal max, decimal value, int decimals)
    {
        input.Minimum = min; input.Maximum = max; input.Value = value;
        input.DecimalPlaces = decimals; input.Increment = decimals == 0 ? 1m : 0.1m;
        input.Width = 105; input.BackColor = Panel2; input.ForeColor = UiText;
        input.Margin = new Padding(2, 2, 2, 2);
    }

    private static void AddTransformRow(TableLayoutPanel table, string label, Control input, int row)
    {
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        table.Controls.Add(new Label { Text = label, AutoSize = true, ForeColor = Muted, Anchor = AnchorStyles.Left, TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(3, 5, 3, 3) }, 0, row);
        table.Controls.Add(input, 1, row);
    }

    private void ApplyObjectTransform()
    {
        if (_scene == null || _viewport.SelectedObjectIndex < 0 || _viewport.SelectedObjectIndex >= _scene.Objects.Count)
        {
            SetStatus("Сначала выбери объект в списке слева."); return;
        }
        var obj = _scene.Objects[_viewport.SelectedObjectIndex];
        obj.Position = new Vector3((float)_moveX.Value, (float)_moveY.Value, (float)_moveZ.Value);
        obj.RotationDegrees = new Vector3((float)_rotateX.Value, (float)_rotateY.Value, (float)_rotateZ.Value);
        obj.Scale = new Vector3((float)_scale.Value);
        _viewport.FitScene();
        _timeline.RefreshTimeline();
        UpdateObjectInfo();
        SetStatus("Трансформация обновлена. Добавь ключевой кадр, чтобы записать её в анимацию.");
    }

    private void LoadObjectTransformControls(SceneObject obj)
    {
        _updatingControls = true;
        try
        {
            _moveX.Value = ClampDecimal((decimal)obj.Position.X, _moveX.Minimum, _moveX.Maximum);
            _moveY.Value = ClampDecimal((decimal)obj.Position.Y, _moveY.Minimum, _moveY.Maximum);
            _moveZ.Value = ClampDecimal((decimal)obj.Position.Z, _moveZ.Minimum, _moveZ.Maximum);
            _rotateX.Value = ClampDecimal((decimal)obj.RotationDegrees.X, _rotateX.Minimum, _rotateX.Maximum);
            _rotateY.Value = ClampDecimal((decimal)obj.RotationDegrees.Y, _rotateY.Minimum, _rotateY.Maximum);
            _rotateZ.Value = ClampDecimal((decimal)obj.RotationDegrees.Z, _rotateZ.Minimum, _rotateZ.Maximum);
            _scale.Value = ClampDecimal((decimal)obj.Scale.X, _scale.Minimum, _scale.Maximum);
        }
        finally { _updatingControls = false; }
    }

    private static decimal ClampDecimal(decimal value, decimal min, decimal max) => Math.Min(max, Math.Max(min, value));

    private void AddAnimationKeyframe()
    {
        if (_scene?.Skeleton != null && _viewport.SelectedBoneIndex >= 0 &&
            _viewport.SelectedBoneIndex < _scene.Skeleton.Bones.Count)
        {
            _activeClip ??= _scene.Animations.FirstOrDefault();
            if (_activeClip == null)
            {
                AddAnimationClip();
                _activeClip = _scene.Animations.FirstOrDefault();
            }
            if (_activeClip == null) return;
            var bone = _scene.Skeleton.Bones[_viewport.SelectedBoneIndex];
            _activeClip.AddOrReplaceBoneKeyframe(_viewport.SelectedBoneIndex, bone, _timeline.CurrentFrame);
            _timeline.RefreshTimeline();
            SetStatus($"Ключ кости записан: {bone.Name}, кадр {_timeline.CurrentFrame}.");
            return;
        }

        if (_scene == null || _viewport.SelectedObjectIndex < 0 || _viewport.SelectedObjectIndex >= _scene.Objects.Count)
        {
            SetStatus("Выбери объект или кость, чтобы записать ключевой кадр."); return;
        }
        _activeClip ??= _scene.Animations.FirstOrDefault();
        if (_activeClip == null)
        {
            AddAnimationClip();
            _activeClip = _scene.Animations.FirstOrDefault();
        }
        if (_activeClip == null) return;
        var obj = _scene.Objects[_viewport.SelectedObjectIndex];
        _activeClip.AddOrReplaceKeyframe(_viewport.SelectedObjectIndex, obj, _timeline.CurrentFrame);
        _timeline.RefreshTimeline();
        SetStatus($"Ключевой кадр записан: {obj.Name}, кадр {_timeline.CurrentFrame}.");
    }

    private void DeleteAnimationKeyframe()
    {
        if (_activeClip == null) { SetStatus("Сначала выбери анимационный клип."); return; }
        if (_scene?.Skeleton != null && _viewport.SelectedBoneIndex >= 0 &&
            _viewport.SelectedBoneIndex < _scene.Skeleton.Bones.Count)
        {
            bool boneRemoved = _activeClip.RemoveBoneKeyframe(_viewport.SelectedBoneIndex, _timeline.CurrentFrame);
            _timeline.RefreshTimeline();
            SetStatus(boneRemoved ? "Ключ кости удалён." : "На текущем кадре нет ключа выбранной кости.");
            return;
        }
        if (_viewport.SelectedObjectIndex < 0) { SetStatus("Нет выбранного объекта или кости."); return; }
        bool removed = _activeClip.RemoveKeyframe(_viewport.SelectedObjectIndex, _timeline.CurrentFrame);
        _timeline.RefreshTimeline();
        SetStatus(removed ? "Ключевой кадр удалён." : "На текущем кадре нет ключевого кадра выбранного объекта.");
    }

    private void AddAnimationClip()
    {
        if (_scene == null) { SetStatus("Сначала создай или открой сцену."); return; }
        int number = _scene.Animations.Count + 1;
        var settings = XAnimaSettings.Load();
        var clip = new AnimationClip { Name = $"Animation {number:00}", FramesPerSecond = settings.DefaultFps, DurationFrames = settings.DefaultDurationFrames };
        _scene.Animations.Add(clip);
        _activeClip = clip;
        _timeline.SetActiveClip(clip);
        SetStatus($"Создан новый клип: {clip.Name}.");
    }

    private void OpenSettings()
    {
        var settings = XAnimaSettings.Load();
        using var form = new SettingsForm(settings);
        if (form.ShowDialog(this) == DialogResult.OK)
        {
            ApplySavedTheme();
            BackColor = Bg;
            ApplyThemeToControls(this);
            SetActiveNavigation(_rightTabs.SelectedIndex switch { 1 => "Materials", 2 => "UV & Texture", _ => "Home" });
            var saved = XAnimaSettings.Load();
            _viewport.SetPreviewQuality(saved.PreviewQuality);
            ConfigureAutoSave();
            SetStatus("Настройки применены: тема обновлена, качество предпросмотра изменено.");
        }
    }

    private void StartUnit01Test()
    {
        _scene = SceneFactory.CreateUnit01TestScene();
        _currentPath = null;
        UpdateUiForScene();
        _activeClip = _scene.Animations.FirstOrDefault();
        if (_activeClip != null) _timeline.SetActiveClip(_activeClip);
        SetStatus("UNIT_01 готов: запусти Wave Test или выбери часть персонажа и нажми G/R/S.");
    }

    private void OpenRustAssets()
    {
        var settings = XAnimaSettings.Load();
        using var browser = new RustAssetBrowserForm(settings);
        browser.ShowDialog(this);
    }

    private static SceneData CreateConfiguredStarterScene(string name = "Untitled Project")
    {
        var scene = SceneFactory.CreateStarterScene(name);
        var settings = XAnimaSettings.Load();
        foreach (var clip in scene.Animations)
        {
            clip.FramesPerSecond = settings.DefaultFps;
            clip.DurationFrames = settings.DefaultDurationFrames;
        }
        return scene;
    }

    private void StartNewProject()
    {
        if (MessageBox.Show(this, "Создать новую сцену? Несохранённые изменения останутся в текущем окне до его закрытия.", "Новый проект", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
            return;
        _scene = CreateConfiguredStarterScene("Untitled Project");
        _currentPath = null;
        UpdateUiForScene();
        SetStatus("Новый проект создан.");
    }


    private void DarkenTexture()
    {
        var material = GetMaterial();
        if (material?.Texture == null) { SetStatus("У выбранного материала нет текстуры."); return; }
        var old = material.Texture;
        var bmp = ToArgbBitmap(old);
        old.Dispose();
        material.Texture = bmp;
        var rect = new Rectangle(0, 0, bmp.Width, bmp.Height);
        var data = bmp.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        try
        {
            int[] row = new int[bmp.Width];
            for (int y = 0; y < bmp.Height; y++)
            {
                IntPtr ptr = IntPtr.Add(data.Scan0, y * data.Stride);
                System.Runtime.InteropServices.Marshal.Copy(ptr, row, 0, row.Length);
                for (int x = 0; x < row.Length; x++)
                {
                    uint px = unchecked((uint)row[x]);
                    int a = (int)((px >> 24) & 255);
                    int r = (int)(((px >> 16) & 255) * 0.35f);
                    int g = (int)(((px >> 8) & 255) * 0.35f);
                    int b = (int)((px & 255) * 0.35f);
                    row[x] = unchecked((int)((uint)(a << 24 | r << 16 | g << 8 | b)));
                }
                System.Runtime.InteropServices.Marshal.Copy(row, 0, ptr, row.Length);
            }
        }
        finally { bmp.UnlockBits(data); }
        UpdateMaterialControls();
        _viewport.InvalidateTexture();
        SetStatus("Текстура затемнена до 35% с сохранением рисунка и альфа-канала.");
    }

    private void ChooseMaterialColor()
    {
        var material = GetMaterial(); if (material == null) return;
        using var dialog = new ColorDialog { Color = material.BaseColor, FullOpen = true, AnyColor = true };
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            material.BaseColor = Color.FromArgb(material.BaseColor.A, dialog.Color.R, dialog.Color.G, dialog.Color.B);
            UpdateMaterialControls(); _viewport.InvalidateFrame();
        }
    }

    private void ChooseBrushColor()
    {
        using var dialog = new ColorDialog { Color = _textureCanvas.BrushColor, FullOpen = true, AnyColor = true };
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            _textureCanvas.BrushColor = Color.FromArgb(255, dialog.Color.R, dialog.Color.G, dialog.Color.B);
            _brushColorButton.BackColor = dialog.Color;
            _brushColorButton.ForeColor = Color.Black;
        }
    }

    private void MakeMaterialOpaque()
    {
        var material = GetMaterial();
        if (material == null) { SetStatus("Сначала выбери материал."); return; }
        material.BaseColor = Color.FromArgb(255, material.BaseColor.R, material.BaseColor.G, material.BaseColor.B);
        if (material.Texture != null)
        {
            var old = material.Texture;
            var bmp = ToArgbBitmap(old);
            old.Dispose();
            material.Texture = bmp;
            var rect = new Rectangle(0, 0, bmp.Width, bmp.Height);
            var data = bmp.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            try
            {
                int[] row = new int[bmp.Width];
                for (int y = 0; y < bmp.Height; y++)
                {
                    IntPtr ptr = IntPtr.Add(data.Scan0, y * data.Stride);
                    System.Runtime.InteropServices.Marshal.Copy(ptr, row, 0, row.Length);
                    for (int x = 0; x < row.Length; x++) row[x] |= unchecked((int)0xFF000000);
                    System.Runtime.InteropServices.Marshal.Copy(row, 0, ptr, row.Length);
                }
            }
            finally { bmp.UnlockBits(data); }
        }
        UpdateMaterialControls(); _viewport.InvalidateTexture();
        SetStatus("Материал принудительно сделан непрозрачным. Сохрани проект, чтобы оставить изменение.");
    }

    private void RecalculateNormals()
    {
        if (_scene == null) return;
        _scene.RebuildNormals();
        _viewport.InvalidateFrame();
        SetStatus("Нормали треугольников пересчитаны по их winding. Проверь внешний вид модели.");
    }

    private void ToggleWireframe()
    {
        _viewport.Wireframe = !_viewport.Wireframe;
        _viewport.InvalidateFrame();
        SetStatus(_viewport.Wireframe ? "Каркас включён." : "Каркас выключен.");
    }

    private void UpdateUiForScene()
    {
        _updatingControls = true;
        try
        {
            _objectTree.BeginUpdate(); _objectTree.Nodes.Clear();
            if (_scene != null && _scene.Animations.Count == 0) _scene.Animations.Add(new AnimationClip());
            if (_scene != null)
            {
                foreach (var obj in _scene.Objects)
                {
                    var node = new TreeNode(obj.Name) { Tag = _objectTree.Nodes.Count, ForeColor = obj.Visible ? UiText : Muted, Checked = obj.Visible };
                    _objectTree.Nodes.Add(node);
                }
                if (_objectTree.Nodes.Count > 0) _objectTree.SelectedNode = _objectTree.Nodes[0];
                Text = $"{_scene.DisplayName} — X Anima 0.5.0";
            }
            else Text = "X Anima 0.5.0 — 3D & Animation Studio";
            _objectTree.EndUpdate();
            _viewport.SetScene(_scene);
            _viewport.SelectedBoneIndex = -1;
            _viewport.ShowSkeleton = _scene?.Skeleton != null;
            _timeline.SetScene(_scene);
            _activeClip = _scene?.Animations.FirstOrDefault();
            _timeline.SelectedObjectIndex = _viewport.SelectedObjectIndex;
            _timeline.SelectedBoneIndex = -1;
            _updatingRigControls = true;
            try { _showSkeletonCheck.Checked = _viewport.ShowSkeleton; }
            finally { _updatingRigControls = false; }
            RefreshBoneTree();
            _selectedMaterial = 0;
            _materialCombo.Items.Clear();
            if (_scene != null)
                foreach (var material in _scene.Materials) _materialCombo.Items.Add(material.Name);
            if (_materialCombo.Items.Count > 0) _materialCombo.SelectedIndex = 0;
            UpdateMaterialControls(); UpdateObjectInfo();
        }
        finally { _updatingControls = false; }
    }

    private void CreateHumanoidRig()
    {
        if (_scene == null) { SetStatus("Сначала открой модель персонажа."); return; }
        try
        {
            _scene.Skeleton = SkeletonRig.CreateHumanoid(_scene);
            foreach (var obj in _scene.Objects)
            {
                obj.BoneIndices = Array.Empty<int>();
                obj.BoneWeights = Array.Empty<float>();
            }

            // Large, flat imported ground planes can make the character tiny in the viewport.
            // Hide only those environment surfaces for rigging; they remain in the scene tree
            // and can be re-enabled by checking their row on the left.
            string[] hiddenSurfaces = SkeletonRig.HideGroundSurfaces(_scene);
            _updatingControls = true;
            try
            {
                for (int i = 0; i < _scene.Objects.Count && i < _objectTree.Nodes.Count; i++)
                {
                    _objectTree.Nodes[i].Checked = _scene.Objects[i].Visible;
                    _objectTree.Nodes[i].ForeColor = _scene.Objects[i].Visible ? UiText : Muted;
                }
                _showSkeletonCheck.Checked = true;
            }
            finally { _updatingControls = false; }

            _viewport.ShowSkeleton = true;
            _viewport.SelectedBoneIndex = -1;
            _viewport.FitScene();
            RefreshBoneTree();
            _rigStatus.Text = $"Создано костей: {_scene.Skeleton.Bones.Count}. Проверь положение суставов, затем нажми «Автопривязать».";
            string hiddenNote = hiddenSurfaces.Length > 0
                ? $" Скрыто плоских объектов окружения: {string.Join(", ", hiddenSurfaces)} (их можно включить слева)."
                : "";
            SetStatus("Гуманоидный скелет создан. Кости можно выбирать кликом в окне 3D и редактировать справа." + hiddenNote);
            UpdateObjectInfo();
            _viewport.InvalidateFrame();
        }
        catch (Exception ex) { ShowError("Не удалось создать скелет", ex); }
    }

    private void BindMeshToRig()
    {
        if (_scene?.Skeleton == null) { SetStatus("Сначала создай скелет."); return; }
        try
        {
            int count = SkeletonRig.AutoBind(_scene);
            _viewport.InvalidateFrame();
            _rigStatus.Text = $"Привязано вершин: {count:N0}. После перемещения костей привязку можно пересчитать.";
            SetStatus($"Автопривязка завершена: {count:N0} вершин. Проверь плечи, локти и бёдра.");
        }
        catch (Exception ex) { ShowError("Не удалось привязать модель", ex); }
    }

    private void CreateArmWaveAnimation()
    {
        if (_scene?.Skeleton == null) { SetStatus("Сначала создай скелет."); return; }
        try
        {
            bool hasWeights = _scene.Objects.Any(o => o.BoneWeights.Length == o.Vertices.Length * 4);
            if (!hasWeights) SkeletonRig.AutoBind(_scene);
            var clip = SkeletonRig.CreateArmWaveClip(_scene);
            _scene.Animations.Add(clip);
            _activeClip = clip;
            _timeline.SetActiveClip(clip);
            _timeline.SelectedBoneIndex = _viewport.SelectedBoneIndex;
            _viewport.InvalidateFrame();
            SetStatus("Создан клип на 3 секунды: поднятие правой руки, взмахи кистью и опускание.");
        }
        catch (Exception ex) { ShowError("Не удалось создать анимацию руки", ex); }
    }

    private void ApplyBoneEditorValues()
    {
        if (_scene?.Skeleton == null || _viewport.SelectedBoneIndex < 0 ||
            _viewport.SelectedBoneIndex >= _scene.Skeleton.Bones.Count)
        {
            SetStatus("Выбери кость в списке или щёлкни по ней в 3D-окне.");
            return;
        }
        if (_updatingRigControls) return;
        var bone = _scene.Skeleton.Bones[_viewport.SelectedBoneIndex];
        bone.Head = new Vector3((float)_rigValues[0].Value, (float)_rigValues[1].Value, (float)_rigValues[2].Value);
        bone.Tail = new Vector3((float)_rigValues[3].Value, (float)_rigValues[4].Value, (float)_rigValues[5].Value);
        bone.RotationDegrees = new Vector3((float)_rigValues[6].Value, (float)_rigValues[7].Value, (float)_rigValues[8].Value);
        _viewport.InvalidateFrame();
        _timeline.RefreshTimeline();
        SetStatus($"Кость обновлена: {bone.Name}. После изменения суставов пересчитай автопривязку.");
    }

    private void RefreshBoneTree()
    {
        _boneTree.BeginUpdate();
        try
        {
            _boneTree.Nodes.Clear();
            if (_scene?.Skeleton is not { Bones.Count: > 0 } rig)
            {
                _rigStatus.Text = "Скелет ещё не создан.";
                UpdateRigBoneControls();
                return;
            }

            var nodes = rig.Bones.Select((bone, index) => new TreeNode(bone.Name) { Tag = index }).ToArray();
            var root = new TreeNode(rig.Name);
            for (int i = 0; i < nodes.Length; i++)
            {
                int parent = rig.Bones[i].ParentIndex;
                if (parent >= 0 && parent < nodes.Length && parent != i) nodes[parent].Nodes.Add(nodes[i]);
                else root.Nodes.Add(nodes[i]);
            }
            _boneTree.Nodes.Add(root);
            root.ExpandAll();
            if (rig.Bones.Count > 0)
                SelectBoneTreeNode(_viewport.SelectedBoneIndex >= 0 ? _viewport.SelectedBoneIndex : 0);
            _rigStatus.Text = $"Костей: {rig.Bones.Count}. Синий — кости, оранжевый — выбранная.";
            UpdateRigBoneControls();
        }
        finally { _boneTree.EndUpdate(); }
    }

    private void SelectBoneTreeNode(int index)
    {
        if (index < 0) return;
        TreeNode? Find(TreeNodeCollection collection)
        {
            foreach (TreeNode node in collection)
            {
                if (node.Tag is int value && value == index) return node;
                TreeNode? child = Find(node.Nodes);
                if (child != null) return child;
            }
            return null;
        }
        TreeNode? selected = Find(_boneTree.Nodes);
        if (selected != null) _boneTree.SelectedNode = selected;
    }

    private void UpdateRigBoneControls()
    {
        _updatingRigControls = true;
        try
        {
            bool valid = _scene?.Skeleton != null &&
                _viewport.SelectedBoneIndex >= 0 &&
                _viewport.SelectedBoneIndex < _scene.Skeleton.Bones.Count;
            for (int i = 0; i < _rigValues.Length; i++) _rigValues[i].Enabled = valid;
            if (!valid)
            {
                if (_scene?.Skeleton == null) _rigStatus.Text = "Скелет ещё не создан.";
                return;
            }

            var bone = _scene!.Skeleton!.Bones[_viewport.SelectedBoneIndex];
            decimal[] values =
            {
                (decimal)bone.Head.X, (decimal)bone.Head.Y, (decimal)bone.Head.Z,
                (decimal)bone.Tail.X, (decimal)bone.Tail.Y, (decimal)bone.Tail.Z,
                (decimal)bone.RotationDegrees.X, (decimal)bone.RotationDegrees.Y, (decimal)bone.RotationDegrees.Z
            };
            for (int i = 0; i < values.Length; i++)
                _rigValues[i].Value = ClampDecimal(values[i], _rigValues[i].Minimum, _rigValues[i].Maximum);
        }
        finally { _updatingRigControls = false; }
    }

    private void UpdateMaterialControls()
    {
        _updatingControls = true;
        try
        {
            var material = GetMaterial();
            if (material == null)
            {
                _materialInfo.Text = "Материал не выбран";
                _materialColorButton.BackColor = Panel2;
                _textureCanvas.Image = null;
                _textureInfo.Text = "Нет текстуры";
                return;
            }
            if (_selectedMaterial >= 0 && _selectedMaterial < _materialCombo.Items.Count && _materialCombo.SelectedIndex != _selectedMaterial)
                _materialCombo.SelectedIndex = _selectedMaterial;
            _materialColorButton.BackColor = material.BaseColor;
            _materialColorButton.ForeColor = material.BaseColor.GetBrightness() < 0.48f ? Color.White : Color.Black;
            _roughness.Value = (decimal)Math.Clamp(material.Roughness, 0f, 1f);
            _useTexture.Checked = material.UseTexture;
            _materialInfo.Text = material.Texture == null ? "Текстура: не назначена" : $"Текстура: {material.Texture.Width}×{material.Texture.Height}";
            _textureCanvas.Image = material.Texture;
            _textureInfo.Text = material.Texture == null ? "Открой PNG или JPG, чтобы рисовать." : $"{material.Name} • {material.Texture.Width}×{material.Texture.Height} • ЛКМ рисует кистью";
        }
        finally { _updatingControls = false; }
    }

    private void UpdateObjectInfo()
    {
        if (_scene == null || _viewport.SelectedObjectIndex < 0 || _viewport.SelectedObjectIndex >= _scene.Objects.Count)
        {
            _objectInfo.Text = "Модель не загружена"; return;
        }
        var obj = _scene.Objects[_viewport.SelectedObjectIndex];
        _objectInfo.Text = $"Имя: {obj.Name}\n\nВершин: {obj.Vertices.Length:N0}\nТреугольников: {obj.Indices.Length / 3:N0}\nМатериал: {(_scene.Materials.Count > obj.MaterialIndex ? _scene.Materials[obj.MaterialIndex].Name : "—")}\n\nПозиция: {obj.Position.X:0.##}, {obj.Position.Y:0.##}, {obj.Position.Z:0.##}\nПоворот: {obj.RotationDegrees.X:0.#}°, {obj.RotationDegrees.Y:0.#}°, {obj.RotationDegrees.Z:0.#}°\nМасштаб: {obj.Scale.X:0.##}\n\nЛКМ — вращение вида\nПКМ — перемещение вида\nКолесо — масштаб";
    }

    private MaterialData? GetMaterial() => _scene != null && _selectedMaterial >= 0 && _selectedMaterial < _scene.Materials.Count ? _scene.Materials[_selectedMaterial] : null;
    private void SetStatus(string message) => _status.Text = message;
    private void ShowError(string title, Exception ex) => MessageBox.Show(this, ex.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Error);
    private static Bitmap ToArgbBitmap(Bitmap source)
    {
        var result = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(result)) g.DrawImage(source, 0, 0, source.Width, source.Height);
        return result;
    }

    private static string SafeFileName(string name) { foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_'); return string.IsNullOrWhiteSpace(name) ? "XAnimaScene" : name; }

    private static TabPage NewTab(string text) => new(text) { BackColor = PanelBg, ForeColor = UiText, Padding = new Padding(3) };
    private static FlowLayoutPanel VerticalLayout() => new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(5), BackColor = PanelBg };
    private static Label MakeLabel(string text) => new() { Text = text, AutoSize = true, ForeColor = Muted, Font = new Font("Segoe UI Semibold", 8f), Margin = new Padding(2, 12, 2, 3) };

    private Button MakeButton(string text, Action action, Color? color = null)
    {
        var button = new Button { Text = text, AutoSize = true, Height = 32, Margin = new Padding(3), Padding = new Padding(8, 2, 8, 2) };
        button.Tag = color.HasValue && color.Value.ToArgb() == Accent.ToArgb() ? "Accent" : "Secondary";
        StyleButton(button, color ?? Panel2);
        button.Click += (_, _) => action();
        return button;
    }

    private static void StyleButton(Button button, Color back)
    {
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderColor = Color.FromArgb(70, 75, 86);
        button.FlatAppearance.MouseOverBackColor = Color.FromArgb(55, 87, 120);
        button.BackColor = back;
        button.ForeColor = UiText;
        button.Cursor = Cursors.Hand;
        button.Font = new Font("Segoe UI", 8.5f, FontStyle.Regular);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.N)) { StartNewProject(); return true; }
        if (keyData == (Keys.Control | Keys.O)) { OpenScene(); return true; }
        if (keyData == (Keys.Control | Keys.K)) { AddAnimationKeyframe(); return true; }
        if (keyData == (Keys.Control | Keys.S)) { SaveProject(false); return true; }
        if (keyData == (Keys.Control | Keys.Shift | Keys.U)) { StartUnit01Test(); return true; }
        if (keyData == Keys.F || keyData == (Keys.Control | Keys.F)) { _viewport.FitScene(); return true; }

        if (_viewport.Focused || _viewport.ContainsFocus)
        {
            Keys code = keyData & Keys.KeyCode;
            if (_transformMode != '\0')
            {
                if (HandleTransformInputKey(code)) return true;
            }
            else
            {
                if (code == Keys.G) { BeginTransform('G'); return true; }
                if (code == Keys.R) { BeginTransform('R'); return true; }
                if (code == Keys.S) { BeginTransform('S'); return true; }
                if (code == Keys.I) { AddAnimationKeyframe(); return true; }
            }
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void BeginTransform(char mode)
    {
        if (_scene == null || _viewport.SelectedObjectIndex < 0 || _viewport.SelectedObjectIndex >= _scene.Objects.Count)
        {
            SetStatus("Сначала выбери объект в списке сцены.");
            return;
        }
        _transformMode = mode;
        _transformAxis = '\0';
        _transformInput = "";
        string action = mode switch { 'G' => "перемещение", 'R' => "вращение", _ => "масштаб" };
        SetStatus($"{action}: нажми X, Y или Z, введи число и Enter. Esc — отмена.");
    }

    private bool HandleTransformInputKey(Keys key)
    {
        if (key == Keys.Escape)
        {
            _transformMode = '\0'; _transformAxis = '\0'; _transformInput = "";
            SetStatus("Трансформация отменена.");
            return true;
        }
        if (key == Keys.Enter)
        {
            if (_transformInput.Length == 0 && _transformMode != 'S')
            {
                SetStatus("Введи числовое значение, затем Enter.");
                return true;
            }
            if (!float.TryParse(_transformInput.Length == 0 ? "1" : _transformInput.Replace(',', '.'),
                NumberStyles.Float, CultureInfo.InvariantCulture, out float value))
            {
                SetStatus("Не удалось распознать число. Esc — отмена, Backspace — исправить.");
                return true;
            }
            ApplyKeyboardTransform(value);
            _transformMode = '\0'; _transformAxis = '\0'; _transformInput = "";
            return true;
        }
        if (key == Keys.Back)
        {
            if (_transformInput.Length > 0) _transformInput = _transformInput[..^1];
            SetStatus($"Режим {_transformMode}{(_transformAxis == '\0' ? "" : " " + _transformAxis)}: {_transformInput}_");
            return true;
        }
        if (key == Keys.X || key == Keys.Y || key == Keys.Z)
        {
            _transformAxis = key == Keys.X ? 'X' : key == Keys.Y ? 'Y' : 'Z';
            SetStatus($"Режим {_transformMode} по оси {_transformAxis}: введи число и Enter.");
            return true;
        }

        char inputChar = '\0';
        if (key >= Keys.D0 && key <= Keys.D9) inputChar = (char)('0' + (int)key - (int)Keys.D0);
        else if (key >= Keys.NumPad0 && key <= Keys.NumPad9) inputChar = (char)('0' + (int)key - (int)Keys.NumPad0);
        else if (key == Keys.OemMinus || key == Keys.Subtract) inputChar = '-';
        else if (key == Keys.OemPeriod || key == Keys.Decimal) inputChar = '.';
        else if (key == Keys.Oemcomma) inputChar = ',';

        if (inputChar != '\0' && _transformInput.Length < 14)
        {
            _transformInput += inputChar;
            SetStatus($"Режим {_transformMode}{(_transformAxis == '\0' ? "" : " " + _transformAxis)}: {_transformInput}_");
        }
        return true;
    }

    private void ApplyKeyboardTransform(float value)
    {
        if (_scene == null || _viewport.SelectedObjectIndex < 0 || _viewport.SelectedObjectIndex >= _scene.Objects.Count) return;
        var obj = _scene.Objects[_viewport.SelectedObjectIndex];
        if (_transformMode == 'G')
        {
            Vector3 delta = _transformAxis switch
            {
                'X' => new Vector3(value, 0, 0),
                'Y' => new Vector3(0, value, 0),
                _ => new Vector3(0, 0, value)
            };
            obj.Position += delta;
        }
        else if (_transformMode == 'R')
        {
            Vector3 delta = _transformAxis switch
            {
                'X' => new Vector3(value, 0, 0),
                'Y' => new Vector3(0, value, 0),
                _ => new Vector3(0, 0, value)
            };
            obj.RotationDegrees += delta;
        }
        else if (_transformMode == 'S')
        {
            float scale = Math.Max(0.001f, value);
            if (_transformAxis == 'X') obj.Scale = new Vector3(obj.Scale.X * scale, obj.Scale.Y, obj.Scale.Z);
            else if (_transformAxis == 'Y') obj.Scale = new Vector3(obj.Scale.X, obj.Scale.Y * scale, obj.Scale.Z);
            else if (_transformAxis == 'Z') obj.Scale = new Vector3(obj.Scale.X, obj.Scale.Y, obj.Scale.Z * scale);
            else obj.Scale *= scale;
        }
        LoadObjectTransformControls(obj);
        UpdateObjectInfo();
        _viewport.InvalidateFrame();
        _timeline.RefreshTimeline();
        SetStatus("Трансформация применена. Нажми I, чтобы записать ключевой кадр.");
    }

    private sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { using var b = new SolidBrush(PanelBg); e.Graphics.FillRectangle(b, e.AffectedBounds); }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (e.Item.Selected || e.Item.Pressed) using (var b = new SolidBrush(Color.FromArgb(48, 77, 108))) e.Graphics.FillRectangle(b, new Rectangle(Point.Empty, e.Item.Size));
        }
        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2; using var p = new Pen(Color.FromArgb(65, 70, 80)); e.Graphics.DrawLine(p, 8, y, e.Item.Width - 8, y);
        }
    }
}
