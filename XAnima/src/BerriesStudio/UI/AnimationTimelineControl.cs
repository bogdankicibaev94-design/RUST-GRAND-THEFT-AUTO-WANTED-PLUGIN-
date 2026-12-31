using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using BerriesStudio.Core;

namespace BerriesStudio.UI;

public sealed class AnimationTimelineControl : UserControl
{
    private readonly NumericUpDown _frame = new() { Minimum = 0, Maximum = 100000, Value = 0, Width = 74 };
    private readonly NumericUpDown _duration = new() { Minimum = 1, Maximum = 100000, Value = 150, Width = 74 };
    private readonly NumericUpDown _fps = new() { Minimum = 1, Maximum = 120, Value = 30, Width = 55 };
    private readonly Button _play = new() { Text = "▶ Play", AutoSize = true };
    private readonly Panel _track = new() { Dock = DockStyle.Fill, BackColor = Color.FromArgb(17, 22, 30), Margin = new Padding(4, 2, 4, 4) };
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 33 };
    private SceneData? _scene;
    private AnimationClip? _activeClip;
    private bool _sync;
    private bool _playing;
    private int _selectedObjectIndex = -1;
    private int _selectedBoneIndex = -1;
    private bool _darkTheme = true;

    public event Action<int>? FrameChanged;
    public event Action? AddKeyframeRequested;
    public event Action? DeleteKeyframeRequested;
    public event Action? AddClipRequested;
    public int CurrentFrame => (int)_frame.Value;
    public int SelectedObjectIndex { get => _selectedObjectIndex; set { _selectedObjectIndex = value; _track.Invalidate(); } }
    public int SelectedBoneIndex { get => _selectedBoneIndex; set { _selectedBoneIndex = value; _track.Invalidate(); } }
    public AnimationClip? ActiveClip => _activeClip;

    public AnimationTimelineControl()
    {
        Dock = DockStyle.Fill;
        BackColor = Color.FromArgb(27, 33, 43);
        MinimumSize = new Size(200, 125);
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(6, 4, 6, 4), BackColor = BackColor };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true, AutoScroll = true, FlowDirection = FlowDirection.LeftToRight, BackColor = BackColor, Margin = Padding.Empty };
        bar.Controls.Add(MakeLabel("ANIMATION TIMELINE"));
        bar.Controls.Add(MakeLabel("Frame")); StyleNumeric(_frame); bar.Controls.Add(_frame);
        bar.Controls.Add(MakeLabel("Duration")); StyleNumeric(_duration); bar.Controls.Add(_duration);
        bar.Controls.Add(MakeLabel("FPS")); StyleNumeric(_fps); bar.Controls.Add(_fps);
        StyleButton(_play, Color.FromArgb(36, 104, 170)); bar.Controls.Add(_play);
        var add = MakeButton("+ Key", Color.FromArgb(40, 112, 183));
        var remove = MakeButton("− Key", Color.FromArgb(48, 57, 70));
        var clip = MakeButton("+ Clip", Color.FromArgb(48, 57, 70));
        bar.Controls.Add(add); bar.Controls.Add(remove); bar.Controls.Add(clip);

        _track.Paint += DrawTrack;
        _track.MouseDown += (_, e) =>
        {
            if (_activeClip == null || e.Button != MouseButtons.Left) return;
            int x = Math.Clamp(e.X - 12, 0, Math.Max(1, _track.ClientSize.Width - 24));
            int usable = Math.Max(1, _track.ClientSize.Width - 24);
            int f = (int)Math.Round(x / (double)usable * _activeClip.DurationFrames);
            _frame.Value = Math.Clamp(f, (int)_frame.Minimum, (int)_frame.Maximum);
        };
        _frame.ValueChanged += (_, _) => { if (_sync) return; _track.Invalidate(); FrameChanged?.Invoke(CurrentFrame); };
        _duration.ValueChanged += (_, _) =>
        {
            if (_sync || _activeClip == null) return;
            _activeClip.DurationFrames = (int)_duration.Value;
            if (_frame.Value > _duration.Value) _frame.Value = _duration.Value;
            _track.Invalidate();
        };
        _fps.ValueChanged += (_, _) =>
        {
            if (_sync || _activeClip == null) return;
            _activeClip.FramesPerSecond = (int)_fps.Value;
            _timer.Interval = Math.Max(8, 1000 / (int)_fps.Value);
        };
        add.Click += (_, _) => AddKeyframeRequested?.Invoke();
        remove.Click += (_, _) => DeleteKeyframeRequested?.Invoke();
        clip.Click += (_, _) => AddClipRequested?.Invoke();
        _play.Click += (_, _) => TogglePlayback();
        _timer.Tick += (_, _) =>
        {
            if (_activeClip == null || CurrentFrame >= _activeClip.DurationFrames) { StopPlayback(); return; }
            _frame.Value = Math.Min(_duration.Value, _frame.Value + 1);
        };
        root.Controls.Add(bar, 0, 0);
        root.Controls.Add(_track, 0, 1);
        Controls.Add(root);
    }

    public void SetScene(SceneData? scene)
    {
        StopPlayback();
        _scene = scene;
        if (_scene != null && _scene.Animations.Count == 0) _scene.Animations.Add(new AnimationClip());
        SetActiveClip(_scene?.Animations.FirstOrDefault());
    }

    public void SetActiveClip(AnimationClip? clip)
    {
        StopPlayback();
        _activeClip = clip;
        _sync = true;
        try
        {
            _duration.Value = Math.Clamp(clip?.DurationFrames ?? 150, 1, 100000);
            _fps.Value = Math.Clamp(clip?.FramesPerSecond ?? 30, 1, 120);
            _frame.Value = 0;
            _timer.Interval = Math.Max(8, 1000 / Math.Max(1, (int)_fps.Value));
        }
        finally { _sync = false; }
        _track.Invalidate();
    }

    public void RefreshTimeline() => _track.Invalidate();

    public void ApplyTheme(bool dark)
    {
        _darkTheme = dark;
        BackColor = dark ? Color.FromArgb(27, 33, 43) : Color.FromArgb(245, 248, 252);
        _track.BackColor = dark ? Color.FromArgb(17, 22, 30) : Color.FromArgb(235, 240, 247);
        foreach (Control child in Controls) ApplyChildTheme(child, dark);
        _track.BackColor = dark ? Color.FromArgb(17, 22, 30) : Color.FromArgb(235, 240, 247);
        _track.Invalidate();
    }

    private static void ApplyChildTheme(Control control, bool dark)
    {
        Color panel = dark ? Color.FromArgb(27, 33, 43) : Color.FromArgb(245, 248, 252);
        Color surface = dark ? Color.FromArgb(38, 47, 61) : Color.FromArgb(229, 235, 243);
        Color text = dark ? Color.FromArgb(235, 239, 246) : Color.FromArgb(32, 43, 58);
        if (control is Button button) { button.BackColor = surface; button.ForeColor = text; }
        else if (control is NumericUpDown numeric) { numeric.BackColor = surface; numeric.ForeColor = text; }
        else if (control is Label label) label.ForeColor = text;
        else control.BackColor = panel;
        foreach (Control child in control.Controls) ApplyChildTheme(child, dark);
    }

    private void TogglePlayback()
    {
        if (_activeClip == null) return;
        if (_playing) { StopPlayback(); return; }
        if (CurrentFrame >= _activeClip.DurationFrames) _frame.Value = 0;
        _playing = true;
        _play.Text = "Ⅱ Pause";
        _timer.Start();
    }

    private void StopPlayback()
    {
        _timer.Stop();
        _playing = false;
        _play.Text = "▶ Play";
    }

    private void DrawTrack(object? sender, PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int w = _track.ClientSize.Width, h = _track.ClientSize.Height;
        if (w < 40 || h < 20) return;
        using var line = new Pen(_darkTheme ? Color.FromArgb(75, 96, 116) : Color.FromArgb(185, 197, 211), 1f);
        using var major = new Pen(_darkTheme ? Color.FromArgb(90, 119, 145) : Color.FromArgb(130, 151, 174), 1f);
        using var text = new SolidBrush(_darkTheme ? Color.FromArgb(150, 168, 188) : Color.FromArgb(87, 105, 127));
        using var keyBrush = new SolidBrush(Color.FromArgb(65, 155, 232));
        using var currentPen = new Pen(Color.FromArgb(245, 163, 63), 2f);
        using var font = new Font("Segoe UI", 7.5f);
        int startX = 12, endX = w - 12, usable = Math.Max(1, endX - startX), baseY = h - 20;
        g.DrawLine(line, startX, baseY, endX, baseY);
        int duration = Math.Max(1, _activeClip?.DurationFrames ?? 150);
        int step = duration <= 90 ? 5 : duration <= 300 ? 15 : 30;
        for (int f = 0; f <= duration; f += step)
        {
            float x = startX + f / (float)duration * usable;
            bool labelTick = f % (step * 2) == 0 || f == 0;
            g.DrawLine(f % (step * 2) == 0 ? major : line, x, baseY - (labelTick ? 13 : 7), x, baseY + 2);
            if (labelTick) g.DrawString(f.ToString(), font, text, x + 2, 2);
        }
        var track = _activeClip?.Tracks.FirstOrDefault(t => t.ObjectIndex == _selectedObjectIndex);
        if (track != null)
        {
            foreach (var key in track.Keyframes)
            {
                float x = startX + Math.Clamp(key.Frame, 0, duration) / (float)duration * usable;
                PointF[] diamond = { new(x, baseY - 13), new(x + 5, baseY - 8), new(x, baseY - 3), new(x - 5, baseY - 8) };
                g.FillPolygon(keyBrush, diamond);
            }
        }

        // Bone keys are drawn separately so object-transform keys remain easy to distinguish.
        var boneTrack = _activeClip?.BoneTracks.FirstOrDefault(t => t.BoneIndex == _selectedBoneIndex);
        if (boneTrack != null)
        {
            using var boneKeyBrush = new SolidBrush(Color.FromArgb(245, 163, 63));
            foreach (var key in boneTrack.Keyframes)
            {
                float x = startX + Math.Clamp(key.Frame, 0, duration) / (float)duration * usable;
                PointF[] diamond = { new(x, baseY - 22), new(x + 5, baseY - 17), new(x, baseY - 12), new(x - 5, baseY - 17) };
                g.FillPolygon(boneKeyBrush, diamond);
            }
        }
        float currentX = startX + Math.Clamp(CurrentFrame, 0, duration) / (float)duration * usable;
        g.DrawLine(currentPen, currentX, 0, currentX, baseY + 3);
    }

    private static Label MakeLabel(string value) => new()
    {
        Text = value, AutoSize = true, ForeColor = Color.FromArgb(170, 184, 202),
        Font = new Font("Segoe UI Semibold", 8f), Margin = new Padding(4, 8, 2, 0)
    };

    private static void StyleNumeric(NumericUpDown n)
    {
        n.BackColor = Color.FromArgb(38, 47, 61); n.ForeColor = Color.FromArgb(235, 239, 246);
        n.BorderStyle = BorderStyle.FixedSingle; n.Margin = new Padding(3, 3, 5, 3);
        n.Font = new Font("Segoe UI", 8.5f);
    }

    private static Button MakeButton(string text, Color color)
    {
        var b = new Button { Text = text, AutoSize = true, Height = 28, Margin = new Padding(3, 2, 3, 2), Padding = new Padding(7, 0, 7, 0) };
        StyleButton(b, color); return b;
    }

    private static void StyleButton(Button b, Color color)
    {
        b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderColor = Color.FromArgb(75, 96, 120);
        b.FlatAppearance.MouseOverBackColor = Color.FromArgb(60, 82, 108);
        b.BackColor = color; b.ForeColor = Color.White; b.Font = new Font("Segoe UI", 8.5f);
        b.Cursor = Cursors.Hand;
    }
}
