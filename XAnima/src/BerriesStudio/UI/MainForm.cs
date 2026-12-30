using System.Drawing;
using System.Windows.Forms;
using System.Drawing.Imaging;
using System.Numerics;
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
    private readonly TabControl _rightTabs = new();
    private bool _updatingControls;

    private static readonly Color Bg = Color.FromArgb(25, 27, 32);
    private static readonly Color PanelBg = Color.FromArgb(34, 37, 44);
    private static readonly Color Panel2 = Color.FromArgb(43, 46, 54);
    private static readonly Color Accent = Color.FromArgb(174, 45, 55);
    private static readonly Color UiText = Color.FromArgb(232, 234, 239);
    private static readonly Color Muted = Color.FromArgb(162, 168, 180);

    private readonly string? _initialFile;

    public MainForm(string? initialFile = null)
    {
        _initialFile = initialFile;
        Text = "Berries Studio 0.1.1 — редактор 3D-моделей";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(1120, 720);
        Size = new Size(1480, 920);
        BackColor = Bg;
        ForeColor = UiText;
        Font = new Font("Segoe UI", 9f);
        BuildInterface();
        UpdateUiForScene();
        Shown += (_, _) =>
        {
            if (!string.IsNullOrWhiteSpace(_initialFile) && File.Exists(_initialFile)) LoadSceneFromPath(_initialFile);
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
        var viewportHost = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(18, 20, 24), Padding = new Padding(1), Margin = new Padding(3) };
        _viewport.Dock = DockStyle.Fill;
        _viewport.ViewChanged += (_, _) => { };
        _viewport.AllowDrop = true;
        _viewport.DragEnter += (_, e) => e.Effect = e.Data?.GetDataPresent(DataFormats.FileDrop) == true ? DragDropEffects.Copy : DragDropEffects.None;
        _viewport.DragDrop += (_, e) =>
        {
            if (e.Data?.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0) LoadSceneFromPath(files[0]);
        };
        viewportHost.Controls.Add(_viewport);
        workspace.Controls.Add(viewportHost, 1, 0);
        workspace.Controls.Add(BuildPropertiesPanel(), 2, 0);

        var status = new StatusStrip { Dock = DockStyle.Bottom, BackColor = PanelBg, ForeColor = Muted, SizingGrip = false };
        status.Items.Add(_status);
        status.Items.Add(new ToolStripStatusLabel { Spring = true });
        status.Items.Add(new ToolStripStatusLabel("BERRIES STUDIO  •  v0.1.1") { ForeColor = Color.FromArgb(207, 123, 130) });
        root.Controls.Add(status, 0, 2);
    }

    private MenuStrip BuildMenu()
    {
        var menu = new MenuStrip { BackColor = PanelBg, ForeColor = UiText, Dock = DockStyle.Top, Padding = new Padding(8, 4, 8, 4), Renderer = new DarkMenuRenderer() };
        var file = new ToolStripMenuItem("Файл");
        file.DropDownItems.Add(new ToolStripMenuItem("Открыть модель…", null, (_, _) => OpenScene()) { ShortcutKeys = Keys.Control | Keys.O });
        file.DropDownItems.Add(new ToolStripMenuItem("Сохранить проект", null, (_, _) => SaveProject(false)) { ShortcutKeys = Keys.Control | Keys.S });
        file.DropDownItems.Add("Сохранить проект как…", null, (_, _) => SaveProject(true));
        file.DropDownItems.Add(new ToolStripSeparator());
        file.DropDownItems.Add("Экспортировать OBJ…", null, (_, _) => ExportObj());
        file.DropDownItems.Add("Экспортировать GLB…", null, (_, _) => ExportGlb());
        file.DropDownItems.Add("Экспортировать FBX…", null, (_, _) => ExportFbx());
        file.DropDownItems.Add("Сохранить как Blender .blend…", null, (_, _) => ExportBlend());
        file.DropDownItems.Add(new ToolStripSeparator());
        file.DropDownItems.Add("Выход", null, (_, _) => Close());
        var edit = new ToolStripMenuItem("Правка");
        edit.DropDownItems.Add("Пересчитать нормали граней", null, (_, _) => RecalculateNormals());
        edit.DropDownItems.Add("Сделать текущий материал непрозрачным", null, (_, _) => MakeMaterialOpaque());
        var view = new ToolStripMenuItem("Вид");
        view.DropDownItems.Add(new ToolStripMenuItem("Вписать модель в окно", null, (_, _) => _viewport.FitScene()) { ShortcutKeys = Keys.Control | Keys.F });
        view.DropDownItems.Add("Каркас", null, (_, _) => ToggleWireframe());
        menu.Items.AddRange(new ToolStripItem[] { file, edit, view });
        return menu;
    }

    private Control BuildToolbar()
    {
        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = false, Padding = new Padding(8, 3, 8, 8), BackColor = PanelBg, FlowDirection = FlowDirection.LeftToRight };
        bar.Controls.Add(MakeButton("Открыть модель", OpenScene, Accent));
        bar.Controls.Add(MakeButton("Сохранить проект", () => SaveProject(false)));
        bar.Controls.Add(MakeButton("Экспорт OBJ", ExportObj));
        bar.Controls.Add(new Panel { Width = 1, Height = 28, BackColor = Color.FromArgb(70, 74, 84), Margin = new Padding(8, 4, 8, 0) });
        bar.Controls.Add(MakeButton("Вписать", () => _viewport.FitScene()));
        bar.Controls.Add(MakeButton("Каркас", ToggleWireframe));
        bar.Controls.Add(MakeButton("Пересчитать нормали", RecalculateNormals));
        bar.Controls.Add(MakeButton("Непрозрачность", MakeMaterialOpaque));
        return bar;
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
                UpdateObjectInfo();
                _viewport.InvalidateFrame();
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
        var controls = new FlowLayoutPanel { Dock = DockStyle.Fill, Height = 38, WrapContents = false, BackColor = PanelBg };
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
        var bottom = new FlowLayoutPanel { Dock = DockStyle.Fill, Height = 38, WrapContents = false, BackColor = PanelBg };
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
            Title = "Открыть 3D-модель или проект Berries Studio",
            Filter = "Поддерживаемые файлы|*.glb;*.gltf;*.obj;*.blend;*.fbx;*.berries3d|GLB|*.glb|glTF|*.gltf|Wavefront OBJ|*.obj|Blender Project|*.blend|Autodesk FBX|*.fbx|Berries Studio Project|*.berries3d|Все файлы|*.*"
        };
        if (dialog.ShowDialog(this) == DialogResult.OK) LoadSceneFromPath(dialog.FileName);
    }

    private void LoadSceneFromPath(string path)
    {
        try
        {
            Cursor = Cursors.WaitCursor;
            SceneData loaded;
            if (Path.GetExtension(path).Equals(".berries3d", StringComparison.OrdinalIgnoreCase)) loaded = SceneExporter.OpenProject(path);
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
            SetStatus($"Загружено: {Path.GetFileName(path)} • {_scene.Objects.Count} объектов • {_scene.TriangleCount:N0} треугольников");
        }
        catch (Exception ex) { ShowError("Не удалось открыть модель", ex); }
        finally { Cursor = Cursors.Default; }
    }

    private void SaveProject(bool saveAs)
    {
        if (_scene == null) { MessageBox.Show(this, "Сначала открой 3D-модель.", "Berries Studio", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
        string? path = _currentPath;
        if (saveAs || string.IsNullOrWhiteSpace(path) || !path.EndsWith(".berries3d", StringComparison.OrdinalIgnoreCase))
        {
            using var dialog = new SaveFileDialog { Title = "Сохранить проект Berries Studio", Filter = "Berries Studio Project|*.berries3d", FileName = SafeFileName(_scene.DisplayName) + ".berries3d" };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            path = dialog.FileName;
        }
        try
        {
            SceneExporter.SaveProject(_scene, path!);
            _currentPath = path;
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
        if (obj.Vertices.Length == 0) return;
        Vector3 center = Vector3.Zero;
        foreach (var vertex in obj.Vertices) center += vertex.Position;
        center /= obj.Vertices.Length;
        float radians = MathF.PI / 180f;
        Quaternion rotation = Quaternion.CreateFromYawPitchRoll((float)_rotateY.Value * radians, (float)_rotateX.Value * radians, (float)_rotateZ.Value * radians);
        float scale = (float)_scale.Value;
        Vector3 move = new((float)_moveX.Value, (float)_moveY.Value, (float)_moveZ.Value);
        for (int i = 0; i < obj.Vertices.Length; i++)
        {
            var vertex = obj.Vertices[i];
            vertex.Position = center + Vector3.Transform((vertex.Position - center) * scale, rotation) + move;
            Vector3 normal = Vector3.Transform(vertex.Normal, rotation);
            vertex.Normal = normal.LengthSquared() > 0.0001f ? Vector3.Normalize(normal) : Vector3.UnitY;
            obj.Vertices[i] = vertex;
        }
        _moveX.Value = _moveY.Value = _moveZ.Value = 0;
        _rotateX.Value = _rotateY.Value = _rotateZ.Value = 0;
        _scale.Value = 1;
        _viewport.FitScene();
        UpdateObjectInfo();
        SetStatus("Трансформация применена к выбранному объекту.");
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
            if (_scene != null)
            {
                foreach (var obj in _scene.Objects)
                {
                    var node = new TreeNode(obj.Name) { Tag = _objectTree.Nodes.Count, ForeColor = obj.Visible ? UiText : Muted, Checked = obj.Visible };
                    _objectTree.Nodes.Add(node);
                }
                if (_objectTree.Nodes.Count > 0) _objectTree.SelectedNode = _objectTree.Nodes[0];
                Text = $"{_scene.DisplayName} — Berries Studio 0.1";
            }
            else Text = "Berries Studio 0.1.1 — редактор 3D-моделей";
            _objectTree.EndUpdate();
            _viewport.SetScene(_scene);
            _selectedMaterial = 0;
            _materialCombo.Items.Clear();
            if (_scene != null)
                foreach (var material in _scene.Materials) _materialCombo.Items.Add(material.Name);
            if (_materialCombo.Items.Count > 0) _materialCombo.SelectedIndex = 0;
            UpdateMaterialControls(); UpdateObjectInfo();
        }
        finally { _updatingControls = false; }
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
        _objectInfo.Text = $"Имя: {obj.Name}\n\nВершин: {obj.Vertices.Length:N0}\nТреугольников: {obj.Indices.Length / 3:N0}\nМатериал: {(_scene.Materials.Count > obj.MaterialIndex ? _scene.Materials[obj.MaterialIndex].Name : "—")}\n\nУправление:\nЛКМ — вращение\nПКМ — перемещение\nКолесо — масштаб";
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

    private static string SafeFileName(string name) { foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_'); return string.IsNullOrWhiteSpace(name) ? "BerriesScene" : name; }

    private static TabPage NewTab(string text) => new(text) { BackColor = PanelBg, ForeColor = UiText, Padding = new Padding(3) };
    private static FlowLayoutPanel VerticalLayout() => new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(5), BackColor = PanelBg };
    private static Label MakeLabel(string text) => new() { Text = text, AutoSize = true, ForeColor = Muted, Font = new Font("Segoe UI Semibold", 8f), Margin = new Padding(2, 12, 2, 3) };

    private Button MakeButton(string text, Action action, Color? color = null)
    {
        var button = new Button { Text = text, AutoSize = true, Height = 32, Margin = new Padding(3), Padding = new Padding(8, 2, 8, 2) };
        StyleButton(button, color ?? Panel2);
        button.Click += (_, _) => action();
        return button;
    }

    private static void StyleButton(Button button, Color back)
    {
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderColor = Color.FromArgb(70, 75, 86);
        button.FlatAppearance.MouseOverBackColor = Color.FromArgb(72, 53, 60);
        button.BackColor = back;
        button.ForeColor = UiText;
        button.Cursor = Cursors.Hand;
        button.Font = new Font("Segoe UI", 8.5f, FontStyle.Regular);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.O)) { OpenScene(); return true; }
        if (keyData == (Keys.Control | Keys.S)) { SaveProject(false); return true; }
        if (keyData == Keys.F) { _viewport.FitScene(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { using var b = new SolidBrush(PanelBg); e.Graphics.FillRectangle(b, e.AffectedBounds); }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (e.Item.Selected || e.Item.Pressed) using (var b = new SolidBrush(Color.FromArgb(73, 43, 50))) e.Graphics.FillRectangle(b, new Rectangle(Point.Empty, e.Item.Size));
        }
        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2; using var p = new Pen(Color.FromArgb(65, 70, 80)); e.Graphics.DrawLine(p, 8, y, e.Item.Width - 8, y);
        }
    }
}
