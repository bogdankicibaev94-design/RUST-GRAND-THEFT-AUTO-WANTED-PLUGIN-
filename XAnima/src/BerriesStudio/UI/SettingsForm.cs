using System.Drawing;
using System.Windows.Forms;
using BerriesStudio.Core;

namespace BerriesStudio.UI;

public sealed class SettingsForm : Form
{
    private readonly XAnimaSettings _settings;
    private readonly ComboBox _theme = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220 };
    private readonly ComboBox _fps = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220 };
    private readonly NumericUpDown _autosaveMinutes = new() { Minimum = 1, Maximum = 60, Width = 100 };
    private readonly CheckBox _autosave = new() { Text = "Включить автосохранение", AutoSize = true };

    public SettingsForm(XAnimaSettings settings)
    {
        _settings = settings;
        Text = "X Anima — Настройки";
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false;
        Size = new Size(520, 390);
        BackColor = Color.FromArgb(24, 29, 38);
        ForeColor = Color.FromArgb(235, 239, 246);
        Font = new Font("Segoe UI", 9.5f);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(22), ColumnCount = 2, RowCount = 6, BackColor = BackColor };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
        var title = new Label { Text = "Параметры приложения", Font = new Font("Segoe UI Semibold", 16f), ForeColor = Color.White, AutoSize = true };
        root.Controls.Add(title); root.SetColumnSpan(title, 2);
        _theme.Items.AddRange(new object[] { "Dark", "Light" });
        _theme.SelectedItem = _settings.Theme == "Light" ? "Light" : "Dark";
        _fps.Items.AddRange(new object[] { "24", "25", "30", "48", "50", "60" });
        _fps.SelectedItem = _settings.DefaultFps.ToString();
        _autosave.Checked = _settings.AutoSaveEnabled;
        _autosaveMinutes.Value = Math.Clamp(_settings.AutoSaveMinutes, 1, 60);

        AddRow(root, "Оформление", _theme, 1);
        AddRow(root, "FPS по умолчанию", _fps, 2);
        AddRow(root, "Автосохранение", _autosave, 3);
        AddRow(root, "Интервал, минут", _autosaveMinutes, 4);

        var actions = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, WrapContents = false };
        var save = new Button { Text = "Сохранить", Width = 110, Height = 34, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(45, 122, 190), ForeColor = Color.White };
        var cancel = new Button { Text = "Отмена", Width = 90, Height = 34, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(45, 54, 68), ForeColor = Color.White, DialogResult = DialogResult.Cancel };
        save.Click += (_, _) =>
        {
            _settings.Theme = _theme.SelectedItem?.ToString() ?? "Dark";
            _settings.DefaultFps = int.TryParse(_fps.SelectedItem?.ToString(), out int fps) ? fps : 30;
            _settings.AutoSaveEnabled = _autosave.Checked;
            _settings.AutoSaveMinutes = (int)_autosaveMinutes.Value;
            _settings.Save();
            DialogResult = DialogResult.OK;
            Close();
        };
        actions.Controls.Add(save); actions.Controls.Add(cancel);
        root.Controls.Add(actions, 0, 5); root.SetColumnSpan(actions, 2);
        Controls.Add(root);
    }

    private static void AddRow(TableLayoutPanel root, string caption, Control input, int row)
    {
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        root.Controls.Add(new Label { Text = caption, AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = Color.FromArgb(170, 184, 202) }, 0, row);
        input.Anchor = AnchorStyles.Left; input.Margin = new Padding(0, 2, 0, 2);
        if (input is ComboBox c) { c.BackColor = Color.FromArgb(38, 47, 61); c.ForeColor = Color.White; }
        if (input is NumericUpDown n) { n.BackColor = Color.FromArgb(38, 47, 61); n.ForeColor = Color.White; }
        if (input is CheckBox chk) chk.ForeColor = Color.White;
        root.Controls.Add(input, 1, row);
    }
}
