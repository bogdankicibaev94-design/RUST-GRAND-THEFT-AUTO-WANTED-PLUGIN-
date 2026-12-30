using System.Drawing;
using System.Windows.Forms;
using BerriesStudio.Core;

namespace BerriesStudio.UI;

public sealed class SettingsForm : Form
{
    private readonly XAnimaSettings _settings;
    private readonly ComboBox _theme = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220 };
    private readonly ComboBox _fps = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220 };
    private readonly ComboBox _quality = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220 };
    private readonly bool _darkTheme;
    private readonly NumericUpDown _autosaveMinutes = new() { Minimum = 1, Maximum = 60, Width = 100 };
    private readonly CheckBox _autosave = new() { Text = "Включить автосохранение", AutoSize = true };

    public SettingsForm(XAnimaSettings settings)
    {
        _settings = settings;
        _darkTheme = settings.Theme != "Light";
        Text = "X Anima — Настройки";
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false;
        Size = new Size(540, 440);
        BackColor = _darkTheme ? Color.FromArgb(24, 29, 38) : Color.FromArgb(242, 245, 249);
        ForeColor = _darkTheme ? Color.FromArgb(235, 239, 246) : Color.FromArgb(32, 43, 58);
        Font = new Font("Segoe UI", 9.5f);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(22), ColumnCount = 2, RowCount = 7, BackColor = BackColor };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
        var title = new Label { Text = "Параметры приложения", Font = new Font("Segoe UI Semibold", 16f), ForeColor = _darkTheme ? Color.White : Color.FromArgb(24, 36, 52), AutoSize = true };
        root.Controls.Add(title); root.SetColumnSpan(title, 2);
        _theme.Items.AddRange(new object[] { "Dark", "Light" });
        _theme.SelectedItem = _settings.Theme == "Light" ? "Light" : "Dark";
        _fps.Items.AddRange(new object[] { "24", "25", "30", "48", "50", "60" });
        _fps.SelectedItem = _settings.DefaultFps.ToString();
        _quality.Items.AddRange(new object[] { "Экономия ресурсов", "Сбалансированное", "Высокое", "Максимальное" });
        _quality.SelectedIndex = _settings.PreviewQuality switch { "Performance" => 0, "Balanced" => 1, "Ultra" => 3, _ => 2 };
        _autosave.Checked = _settings.AutoSaveEnabled;
        _autosaveMinutes.Value = Math.Clamp(_settings.AutoSaveMinutes, 1, 60);

        AddRow(root, "Оформление", _theme, 1);
        AddRow(root, "FPS по умолчанию", _fps, 2);
        AddRow(root, "Качество предпросмотра", _quality, 3);
        AddRow(root, "Автосохранение", _autosave, 4);
        AddRow(root, "Интервал, минут", _autosaveMinutes, 5);
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));

        var actions = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, WrapContents = false };
        var save = new Button { Text = "Сохранить", Width = 110, Height = 34, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(45, 122, 190), ForeColor = Color.White };
        var cancel = new Button { Text = "Отмена", Width = 90, Height = 34, FlatStyle = FlatStyle.Flat, BackColor = _darkTheme ? Color.FromArgb(45, 54, 68) : Color.FromArgb(225, 232, 241), ForeColor = _darkTheme ? Color.White : Color.FromArgb(32, 43, 58), DialogResult = DialogResult.Cancel };
        save.Click += (_, _) =>
        {
            _settings.Theme = _theme.SelectedItem?.ToString() ?? "Dark";
            _settings.DefaultFps = int.TryParse(_fps.SelectedItem?.ToString(), out int fps) ? fps : 30;
            _settings.PreviewQuality = _quality.SelectedIndex switch { 0 => "Performance", 1 => "Balanced", 3 => "Ultra", _ => "High" };
            _settings.AutoSaveEnabled = _autosave.Checked;
            _settings.AutoSaveMinutes = (int)_autosaveMinutes.Value;
            _settings.Save();
            DialogResult = DialogResult.OK;
            Close();
        };
        actions.Controls.Add(save); actions.Controls.Add(cancel);
        root.Controls.Add(actions, 0, 6); root.SetColumnSpan(actions, 2);
        Controls.Add(root);
    }

    private void AddRow(TableLayoutPanel root, string caption, Control input, int row)
    {
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        Color labelColor = _darkTheme ? Color.FromArgb(170, 184, 202) : Color.FromArgb(93, 108, 126);
        Color surfaceColor = _darkTheme ? Color.FromArgb(38, 47, 61) : Color.FromArgb(229, 235, 243);
        Color textColor = _darkTheme ? Color.White : Color.FromArgb(32, 43, 58);
        root.Controls.Add(new Label { Text = caption, AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = labelColor }, 0, row);
        input.Anchor = AnchorStyles.Left; input.Margin = new Padding(0, 2, 0, 2);
        if (input is ComboBox c) { c.BackColor = surfaceColor; c.ForeColor = textColor; }
        if (input is NumericUpDown n) { n.BackColor = surfaceColor; n.ForeColor = textColor; }
        if (input is CheckBox chk) chk.ForeColor = textColor;
        root.Controls.Add(input, 1, row);
    }
}
