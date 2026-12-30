using System.Drawing;
using System.Windows.Forms;
using System.Drawing.Drawing2D;

namespace BerriesStudio.UI;

public sealed class TexturePaintControl : Control
{
    private Bitmap? _image;
    private bool _painting;
    private RectangleF _imageRect;
    public Color BrushColor { get; set; } = Color.FromArgb(220, 32, 38, 44);
    public int BrushSize { get; set; } = 18;
    public event EventHandler? TextureModified;

    public Bitmap? Image
    {
        get => _image;
        set { _image = value; Invalidate(); }
    }

    public TexturePaintControl()
    {
        DoubleBuffered = true;
        BackColor = Color.FromArgb(22, 24, 29);
        Cursor = Cursors.Cross;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.Clear(BackColor);
        using var gridA = new SolidBrush(Color.FromArgb(37, 40, 47));
        using var gridB = new SolidBrush(Color.FromArgb(48, 51, 59));
        const int cell = 14;
        for (int y = 0; y < Height; y += cell)
        for (int x = 0; x < Width; x += cell)
            e.Graphics.FillRectangle(((x / cell + y / cell) & 1) == 0 ? gridA : gridB, x, y, cell, cell);
        if (_image == null)
        {
            using var brush = new SolidBrush(Color.Gainsboro);
            using var font = new Font("Segoe UI", 10f);
            string message = "Открой текстуру материала, чтобы рисовать";
            var size = e.Graphics.MeasureString(message, font);
            e.Graphics.DrawString(message, font, brush, (Width - size.Width) / 2, (Height - size.Height) / 2);
            _imageRect = RectangleF.Empty;
            return;
        }
        float scale = Math.Min((Width - 24f) / _image.Width, (Height - 24f) / _image.Height);
        scale = Math.Max(0.01f, scale);
        float w = _image.Width * scale, h = _image.Height * scale;
        _imageRect = new RectangleF((Width - w) / 2f, (Height - h) / 2f, w, h);
        e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
        e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
        e.Graphics.DrawImage(_image, _imageRect);
        using var pen = new Pen(Color.FromArgb(150, 210, 215, 225), 1f);
        e.Graphics.DrawRectangle(pen, _imageRect.X, _imageRect.Y, _imageRect.Width, _imageRect.Height);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left || _image == null || !_imageRect.Contains(e.Location)) return;
        _painting = true;
        PaintAt(e.Location);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_painting) PaintAt(e.Location);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_painting) TextureModified?.Invoke(this, EventArgs.Empty);
        _painting = false;
    }

    private void PaintAt(Point point)
    {
        if (_image == null || _imageRect.Width <= 0 || _imageRect.Height <= 0) return;
        float u = (point.X - _imageRect.X) / _imageRect.Width;
        float v = (point.Y - _imageRect.Y) / _imageRect.Height;
        if (u < 0 || u > 1 || v < 0 || v > 1) return;
        float x = u * _image.Width, y = v * _image.Height;
        float scaleX = _image.Width / _imageRect.Width;
        float radius = Math.Max(1f, BrushSize * 0.5f);
        using var g = Graphics.FromImage(_image);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var brush = new SolidBrush(BrushColor);
        float r = radius;
        g.FillEllipse(brush, x - r, y - r, r * 2, r * 2);
        Invalidate();
    }
}
