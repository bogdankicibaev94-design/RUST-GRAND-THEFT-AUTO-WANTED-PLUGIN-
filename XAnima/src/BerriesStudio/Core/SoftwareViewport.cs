using System.Windows.Forms;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Numerics;
using System.Runtime.InteropServices;

namespace BerriesStudio.Core;

public sealed class SoftwareViewport : Control
{
    private SceneData? _scene;
    private Bitmap? _frame;
    private bool _dirty = true;
    private Point _lastMouse;
    private bool _dragOrbit;
    private bool _dragPan;
    private Vector3 _center = Vector3.Zero;
    private float _radius = 2f;
    private float _distance = 6f;
    private float _yaw = -0.65f;
    private float _pitch = 0.28f;
    private Vector3 _pan = Vector3.Zero;
    private readonly Dictionary<MaterialData, TexturePixels?> _textureCache = new();
    private int[] _pixelBuffer = Array.Empty<int>();
    private float[] _depthBuffer = Array.Empty<float>();
    private int _bufferWidth;
    private int _bufferHeight;
    private float _renderScale = 1f;

    public int SelectedObjectIndex { get; set; } = -1;
    public bool ShowSkeleton { get; set; }
    public int SelectedBoneIndex { get; set; } = -1;

    public float RenderScale
    {
        get => _renderScale;
        set
        {
            float next = Math.Clamp(value, 0.45f, 1.5f);
            if (Math.Abs(_renderScale - next) < 0.001f) return;
            _renderScale = next;
            InvalidateFrame();
        }
    }
    public bool Wireframe { get; set; }
    public bool ShowTextures { get; set; } = true;
    public event EventHandler? ViewChanged;
    public event EventHandler? SelectedBoneChanged;

    public SoftwareViewport()
    {
        DoubleBuffered = true;
        BackColor = Color.FromArgb(27, 29, 34);
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        TabStop = true;
    }

    public void SetScene(SceneData? scene)
    {
        _scene = scene;
        _textureCache.Clear();
        SelectedObjectIndex = scene?.Objects.Count > 0 ? 0 : -1;
        _pan = Vector3.Zero;
        FitScene();
        InvalidateFrame();
    }

    public void FitScene()
    {
        if (_scene == null) { _center = Vector3.Zero; _radius = 2; _distance = 6; }
        else
        {
            var bounds = _scene.GetBounds();
            _center = bounds.Center;
            _radius = bounds.Radius;
            _distance = Math.Max(_radius * 3.2f, 1.5f);
        }
        _pan = Vector3.Zero;
        InvalidateFrame();
    }

    public void InvalidateFrame()
    {
        _dirty = true;
        Invalidate();
    }

    // Selection only repaints the lightweight outline; it does not rerasterize the model.
    public void InvalidateOverlay() => Invalidate();

    public void SetPreviewQuality(string quality)
    {
        RenderScale = quality switch
        {
            "Performance" => 0.55f,
            "Balanced" => 0.78f,
            "Ultra" => 1.25f,
            _ => 1.0f
        };
    }

    public void InvalidateTexture()
    {
        _textureCache.Clear();
        InvalidateFrame();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Width < 2 || Height < 2) return;
        int expectedWidth = Math.Max(1, (int)Math.Round(Width * _renderScale));
        int expectedHeight = Math.Max(1, (int)Math.Round(Height * _renderScale));
        if (_dirty || _frame == null || _frame.Width != expectedWidth || _frame.Height != expectedHeight)
            RenderFrame();
        if (_frame != null)
        {
            e.Graphics.InterpolationMode = _renderScale > 1.01f
                ? InterpolationMode.HighQualityBicubic
                : InterpolationMode.HighQualityBilinear;
            e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            e.Graphics.DrawImage(_frame, ClientRectangle);
        }
        DrawSelectionOutline(e.Graphics);
        if (ShowSkeleton) DrawSkeletonOverlay(e.Graphics);
        using var font = new Font("Segoe UI", 8.5f);
        using var brush = new SolidBrush(Color.FromArgb(190, 195, 205));
        e.Graphics.DrawString("ЛКМ — вращение   ПКМ/СКМ — панорама   Колесо — масштаб   Ctrl+F — вписать", font, brush, 12, Height - 25);
        if (_scene != null)
        {
            string stats = $"Объектов: {_scene.Objects.Count}   Треугольников: {_scene.TriangleCount:N0}";
            var size = e.Graphics.MeasureString(stats, font);
            e.Graphics.DrawString(stats, font, brush, Width - size.Width - 12, Height - 25);
        }
    }

    private void RenderFrame()
    {
        _dirty = false;
        int width = Math.Max(1, (int)Math.Round(Width * _renderScale));
        int height = Math.Max(1, (int)Math.Round(Height * _renderScale));
        if (_frame == null || _frame.Width != width || _frame.Height != height)
        {
            _frame?.Dispose();
            _frame = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        }
        if (_bufferWidth != width || _bufferHeight != height)
        {
            _bufferWidth = width;
            _bufferHeight = height;
            _pixelBuffer = new int[width * height];
            _depthBuffer = new float[width * height];
        }

        int[] pixels = _pixelBuffer;
        float[] depth = _depthBuffer;
        for (int i = 0; i < pixels.Length; i++)
        {
            int y = i / width;
            float t = y / (float)Math.Max(1, height - 1);
            int r = (int)(52 - 14 * t), g = (int)(62 - 16 * t), b = (int)(76 - 18 * t);
            pixels[i] = unchecked((int)0xFF000000) | (r << 16) | (g << 8) | b;
            depth[i] = float.PositiveInfinity;
        }

        ProjectedVertex[][]? projectedObjects = null;
        Matrix4x4[]? rigMatrices = _scene?.Skeleton is { Bones.Count: > 0 } rig
            ? rig.EvaluatePoseMatrices()
            : null;
        if (_scene != null && _scene.Objects.Count > 0)
        {
            Quaternion rotation = Quaternion.CreateFromYawPitchRoll(_yaw, _pitch, 0);
            Vector3 light = Vector3.Normalize(new Vector3(-0.45f, 0.8f, 0.65f));
            float focal = Math.Min(width, height) * 0.95f;
            Vector3 viewCenter = _center + _pan;
            DrawGrid(pixels, width, height, rotation, viewCenter, focal);
            if (Wireframe) projectedObjects = new ProjectedVertex[_scene.Objects.Count][];

            for (int objectIndex = 0; objectIndex < _scene.Objects.Count; objectIndex++)
            {
                var obj = _scene.Objects[objectIndex];
                if (!obj.Visible) continue;

                MaterialData material = _scene.Materials.Count > 0
                    ? _scene.Materials[Math.Clamp(obj.MaterialIndex, 0, _scene.Materials.Count - 1)]
                    : new MaterialData();
                TexturePixels? texture = ShowTextures && material.UseTexture && material.Texture != null
                    ? GetTexture(material)
                    : null;

                // Transform and project each unique vertex once per object instead of once per triangle corner.
                Matrix4x4 objectMatrix = obj.GetTransformMatrix();
                bool hasNormalMatrix = Matrix4x4.Invert(objectMatrix, out Matrix4x4 inverse);
                Matrix4x4 normalMatrix = hasNormalMatrix ? Matrix4x4.Transpose(inverse) : Matrix4x4.Identity;
                VertexData[] sourceVertices = obj.Vertices;
                var projected = new ProjectedVertex[sourceVertices.Length];

                for (int vertexIndex = 0; vertexIndex < sourceVertices.Length; vertexIndex++)
                {
                    VertexData vertex = sourceVertices[vertexIndex];
                    vertex.Position = Vector3.Transform(vertex.Position, objectMatrix);
                    if (hasNormalMatrix)
                    {
                        Vector3 normal = Vector3.TransformNormal(vertex.Normal, normalMatrix);
                        vertex.Normal = normal.LengthSquared() > 1e-12f ? Vector3.Normalize(normal) : Vector3.UnitY;
                    }
                    else vertex.Normal = Vector3.UnitY;
                    if (rigMatrices != null && obj.BoneIndices.Length >= (vertexIndex * 4 + 4))
                    {
                        vertex.Position = SkeletonRig.DeformPosition(obj, vertexIndex, vertex.Position, rigMatrices);
                        vertex.Normal = SkeletonRig.DeformNormal(obj, vertexIndex, vertex.Normal, rigMatrices);
                    }
                    projected[vertexIndex] = Project(vertex, rotation, viewCenter, _distance, focal, width, height);
                }

                if (projectedObjects != null) projectedObjects[objectIndex] = projected;
                int[] indices = obj.Indices;
                for (int tri = 0; tri + 2 < indices.Length; tri += 3)
                {
                    int ia = indices[tri], ib = indices[tri + 1], ic = indices[tri + 2];
                    if ((uint)ia >= (uint)projected.Length || (uint)ib >= (uint)projected.Length || (uint)ic >= (uint)projected.Length)
                        continue;
                    var a = projected[ia]; var b = projected[ib]; var c = projected[ic];
                    if (!a.Valid || !b.Valid || !c.Valid) continue;
                    RasterizeTriangle(pixels, depth, width, height, a, b, c, material, texture, rotation, light, false);
                }
            }
        }

        var rect = new Rectangle(0, 0, width, height);
        var data = _frame.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        try { Marshal.Copy(pixels, 0, data.Scan0, pixels.Length); }
        finally { _frame.UnlockBits(data); }

        if (Wireframe && _scene != null && projectedObjects != null)
        {
            using Graphics g = Graphics.FromImage(_frame);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var pen = new Pen(Color.FromArgb(135, 205, 210, 220), 0.8f);
            for (int objectIndex = 0; objectIndex < _scene.Objects.Count; objectIndex++)
            {
                var obj = _scene.Objects[objectIndex];
                if (!obj.Visible) continue;
                ProjectedVertex[]? projected = projectedObjects[objectIndex];
                if (projected == null) continue;
                for (int i = 0; i + 2 < obj.Indices.Length; i += 3)
                {
                    int ia = obj.Indices[i], ib = obj.Indices[i + 1], ic = obj.Indices[i + 2];
                    if ((uint)ia >= (uint)projected.Length || (uint)ib >= (uint)projected.Length || (uint)ic >= (uint)projected.Length)
                        continue;
                    var a = projected[ia]; var b = projected[ib]; var c = projected[ic];
                    if (a.Valid && b.Valid && c.Valid)
                    {
                        g.DrawLine(pen, a.X, a.Y, b.X, b.Y);
                        g.DrawLine(pen, b.X, b.Y, c.X, c.Y);
                        g.DrawLine(pen, c.X, c.Y, a.X, a.Y);
                    }
                }
            }
        }
    }

    private void DrawSkeletonOverlay(Graphics graphics)
    {
        if (_scene?.Skeleton is not { Bones.Count: > 0 } rig) return;

        Matrix4x4[] matrices = rig.EvaluatePoseMatrices();
        Quaternion viewRotation = Quaternion.CreateFromYawPitchRoll(_yaw, _pitch, 0);
        float focal = Math.Min(Width, Height) * 0.95f;
        Vector3 viewCenter = _center + _pan;

        using var normalPen = new Pen(Color.FromArgb(235, 70, 190, 225), 2.2f);
        using var selectedPen = new Pen(Color.FromArgb(255, 255, 176, 74), 4.0f);
        using var jointBrush = new SolidBrush(Color.FromArgb(235, 225, 238, 248));
        using var selectedBrush = new SolidBrush(Color.FromArgb(255, 255, 176, 74));
        using var labelBrush = new SolidBrush(Color.FromArgb(225, 238, 243, 250));
        using var font = new Font("Segoe UI", 7.5f, FontStyle.Bold);

        for (int i = 0; i < rig.Bones.Count; i++)
        {
            SkeletonBone bone = rig.Bones[i];
            Vector3 head = Vector3.Transform(bone.Head, matrices[i]);
            Vector3 tail = Vector3.Transform(bone.Tail, matrices[i]);
            var a = ProjectPoint(head, viewRotation, viewCenter, Width, Height, focal);
            var b = ProjectPoint(tail, viewRotation, viewCenter, Width, Height, focal);
            if (!a.Valid || !b.Valid) continue;

            bool selected = i == SelectedBoneIndex;
            graphics.DrawLine(selected ? selectedPen : normalPen, a.X, a.Y, b.X, b.Y);
            float jointSize = selected ? 7f : 4.5f;
            Brush brush = selected ? selectedBrush : jointBrush;
            graphics.FillEllipse(brush, a.X - jointSize / 2f, a.Y - jointSize / 2f, jointSize, jointSize);
            graphics.FillEllipse(brush, b.X - jointSize / 2f, b.Y - jointSize / 2f, jointSize, jointSize);
            if (selected)
                graphics.DrawString(bone.Name, font, labelBrush, b.X + 7, b.Y + 4);
        }
    }

    private int HitTestBone(Point location)
    {
        if (_scene?.Skeleton is not { Bones.Count: > 0 } rig) return -1;

        Matrix4x4[] matrices = rig.EvaluatePoseMatrices();
        Quaternion viewRotation = Quaternion.CreateFromYawPitchRoll(_yaw, _pitch, 0);
        float focal = Math.Min(Width, Height) * 0.95f;
        Vector3 viewCenter = _center + _pan;
        float bestDistance = 13f;
        int bestIndex = -1;

        for (int i = 0; i < rig.Bones.Count; i++)
        {
            SkeletonBone bone = rig.Bones[i];
            Vector3 head = Vector3.Transform(bone.Head, matrices[i]);
            Vector3 tail = Vector3.Transform(bone.Tail, matrices[i]);
            var a = ProjectPoint(head, viewRotation, viewCenter, Width, Height, focal);
            var b = ProjectPoint(tail, viewRotation, viewCenter, Width, Height, focal);
            if (!a.Valid || !b.Valid) continue;

            float dx = b.X - a.X, dy = b.Y - a.Y;
            float lengthSquared = dx * dx + dy * dy;
            float t = lengthSquared < 1e-5f ? 0f :
                Math.Clamp(((location.X - a.X) * dx + (location.Y - a.Y) * dy) / lengthSquared, 0f, 1f);
            float px = a.X + t * dx, py = a.Y + t * dy;
            float distance = MathF.Sqrt((location.X - px) * (location.X - px) + (location.Y - py) * (location.Y - py));
            if (distance < bestDistance)
            {
                bestDistance = distance;
                bestIndex = i;
            }
        }
        return bestIndex;
    }

    private void DrawSelectionOutline(Graphics graphics)
    {
        if (_scene == null || SelectedObjectIndex < 0 || SelectedObjectIndex >= _scene.Objects.Count) return;
        var obj = _scene.Objects[SelectedObjectIndex];
        if (!obj.Visible || obj.Vertices.Length == 0) return;

        Vector3 min = new(float.MaxValue), max = new(float.MinValue);
        foreach (var vertex in obj.Vertices)
        {
            min = Vector3.Min(min, vertex.Position);
            max = Vector3.Max(max, vertex.Position);
        }

        Vector3[] corners =
        {
            new(min.X, min.Y, min.Z), new(max.X, min.Y, min.Z),
            new(max.X, max.Y, min.Z), new(min.X, max.Y, min.Z),
            new(min.X, min.Y, max.Z), new(max.X, min.Y, max.Z),
            new(max.X, max.Y, max.Z), new(min.X, max.Y, max.Z)
        };
        Matrix4x4 model = obj.GetTransformMatrix();
        Quaternion viewRotation = Quaternion.CreateFromYawPitchRoll(_yaw, _pitch, 0);
        float focal = Math.Min(Width, Height) * 0.95f;
        Vector3 viewCenter = _center + _pan;
        PointF?[] points = new PointF?[8];
        for (int i = 0; i < corners.Length; i++)
        {
            Vector3 world = Vector3.Transform(corners[i], model);
            var point = ProjectPoint(world, viewRotation, viewCenter, Width, Height, focal);
            if (point.Valid) points[i] = new PointF(point.X, point.Y);
        }

        int[,] edges =
        {
            { 0, 1 }, { 1, 2 }, { 2, 3 }, { 3, 0 },
            { 4, 5 }, { 5, 6 }, { 6, 7 }, { 7, 4 },
            { 0, 4 }, { 1, 5 }, { 2, 6 }, { 3, 7 }
        };
        using var pen = new Pen(Color.FromArgb(235, 65, 160, 235), 1.5f) { DashStyle = DashStyle.Dash };
        for (int i = 0; i < edges.GetLength(0); i++)
        {
            var a = points[edges[i, 0]];
            var b = points[edges[i, 1]];
            if (a.HasValue && b.HasValue) graphics.DrawLine(pen, a.Value, b.Value);
        }
    }

    private void DrawGrid(int[] pixels, int width, int height, Quaternion rotation, Vector3 viewCenter, float focal)
    {
        float step = Math.Max(_radius / 4f, 0.08f);
        float floorY = _center.Y - _radius * 0.95f;
        int half = 7;
        for (int i = -half; i <= half; i++)
        {
            float x = _center.X + i * step;
            float z = _center.Z + i * step;
            Color xColor = i == 0 ? Color.FromArgb(125, 150, 73, 78) : Color.FromArgb(75, 110, 117, 130);
            Color zColor = i == 0 ? Color.FromArgb(125, 74, 120, 166) : Color.FromArgb(75, 110, 117, 130);
            var xa = ProjectPoint(new Vector3(x, floorY, _center.Z - half * step), rotation, viewCenter, width, height, focal);
            var xb = ProjectPoint(new Vector3(x, floorY, _center.Z + half * step), rotation, viewCenter, width, height, focal);
            var za = ProjectPoint(new Vector3(_center.X - half * step, floorY, z), rotation, viewCenter, width, height, focal);
            var zb = ProjectPoint(new Vector3(_center.X + half * step, floorY, z), rotation, viewCenter, width, height, focal);
            if (xa.Valid && xb.Valid) DrawLine(pixels, width, height, (int)xa.X, (int)xa.Y, (int)xb.X, (int)xb.Y, xColor);
            if (za.Valid && zb.Valid) DrawLine(pixels, width, height, (int)za.X, (int)za.Y, (int)zb.X, (int)zb.Y, zColor);
        }
    }

    private ProjectedVertex ProjectPoint(Vector3 position, Quaternion rotation, Vector3 center, int width, int height, float focal)
    {
        Vector3 p = Vector3.Transform(position - center, rotation);
        float z = _distance - p.Z;
        if (z <= 0.03f) return default;
        return new ProjectedVertex { X = width * 0.5f + p.X * focal / z, Y = height * 0.5f - p.Y * focal / z, Z = z, InvZ = 1f / z, Valid = true };
    }

    private static void DrawLine(int[] pixels, int width, int height, int x0, int y0, int x1, int y1, Color color)
    {
        if (!ClipLine(width, height, ref x0, ref y0, ref x1, ref y1)) return;
        int dx = Math.Abs(x1 - x0), sx = x0 < x1 ? 1 : -1;
        int dy = -Math.Abs(y1 - y0), sy = y0 < y1 ? 1 : -1;
        int err = dx + dy;
        float alpha = color.A / 255f;
        while (true)
        {
            int index = y0 * width + x0;
            uint old = unchecked((uint)pixels[index]);
            int r = (int)(color.R * alpha + ((old >> 16) & 255) * (1f - alpha));
            int g = (int)(color.G * alpha + ((old >> 8) & 255) * (1f - alpha));
            int b = (int)(color.B * alpha + (old & 255) * (1f - alpha));
            pixels[index] = unchecked((int)0xFF000000) | (r << 16) | (g << 8) | b;
            if (x0 == x1 && y0 == y1) break;
            int e2 = 2 * err;
            if (e2 >= dy) { err += dy; x0 += sx; }
            if (e2 <= dx) { err += dx; y0 += sy; }
        }
    }

    private static bool ClipLine(int width, int height, ref int x0, ref int y0, ref int x1, ref int y1)
    {
        int OutCode(int x, int y)
        {
            int code = 0;
            if (x < 0) code |= 1;
            else if (x >= width) code |= 2;
            if (y < 0) code |= 4;
            else if (y >= height) code |= 8;
            return code;
        }
        int c0 = OutCode(x0, y0), c1 = OutCode(x1, y1);
        while (true)
        {
            if ((c0 | c1) == 0) return true;
            if ((c0 & c1) != 0) return false;
            int code = c0 != 0 ? c0 : c1;
            double x, y;
            if ((code & 4) != 0)
            {
                if (y1 == y0) return false;
                x = x0 + (double)(x1 - x0) * (0 - y0) / (y1 - y0); y = 0;
            }
            else if ((code & 8) != 0)
            {
                if (y1 == y0) return false;
                x = x0 + (double)(x1 - x0) * (height - 1 - y0) / (y1 - y0); y = height - 1;
            }
            else if ((code & 2) != 0)
            {
                if (x1 == x0) return false;
                y = y0 + (double)(y1 - y0) * (width - 1 - x0) / (x1 - x0); x = width - 1;
            }
            else
            {
                if (x1 == x0) return false;
                y = y0 + (double)(y1 - y0) * (0 - x0) / (x1 - x0); x = 0;
            }
            int xi = (int)Math.Round(x), yi = (int)Math.Round(y);
            if (code == c0) { x0 = xi; y0 = yi; c0 = OutCode(x0, y0); }
            else { x1 = xi; y1 = yi; c1 = OutCode(x1, y1); }
        }
    }

    private static ProjectedVertex Project(VertexData vertex, Quaternion rotation, Vector3 center, float distance, float focal, int width, int height)
    {
        Vector3 p = Vector3.Transform(vertex.Position - center, rotation);
        float z = distance - p.Z;
        if (z <= 0.03f) return default;
        float inv = 1f / z;
        return new ProjectedVertex
        {
            X = width * 0.5f + p.X * focal * inv,
            Y = height * 0.5f - p.Y * focal * inv,
            Z = z,
            InvZ = inv,
            U = vertex.UV.X,
            V = vertex.UV.Y,
            Normal = Vector3.Transform(vertex.Normal, rotation),
            Valid = true
        };
    }

    private static void RasterizeTriangle(int[] pixels, float[] zBuffer, int width, int height,
        ProjectedVertex a, ProjectedVertex b, ProjectedVertex c, MaterialData material,
        TexturePixels? texture, Quaternion rotation, Vector3 light, bool selected)
    {
        float area = Edge(a.X, a.Y, b.X, b.Y, c.X, c.Y);
        if (Math.Abs(area) < 0.0001f) return;
        int minX = Math.Clamp((int)MathF.Floor(Math.Min(a.X, Math.Min(b.X, c.X))), 0, width - 1);
        int maxX = Math.Clamp((int)MathF.Ceiling(Math.Max(a.X, Math.Max(b.X, c.X))), 0, width - 1);
        int minY = Math.Clamp((int)MathF.Floor(Math.Min(a.Y, Math.Min(b.Y, c.Y))), 0, height - 1);
        int maxY = Math.Clamp((int)MathF.Ceiling(Math.Max(a.Y, Math.Max(b.Y, c.Y))), 0, height - 1);
        if (maxX < minX || maxY < minY) return;
        float invArea = 1f / area;
        float br = material.BaseColor.R / 255f, bg = material.BaseColor.G / 255f, bb = material.BaseColor.B / 255f;
        float alphaBase = material.BaseColor.A / 255f;
        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                float wa = Edge(b.X, b.Y, c.X, c.Y, px, py) * invArea;
                float wb = Edge(c.X, c.Y, a.X, a.Y, px, py) * invArea;
                float wc = 1f - wa - wb;
                if (wa < -0.0001f || wb < -0.0001f || wc < -0.0001f) continue;
                float invZ = wa * a.InvZ + wb * b.InvZ + wc * c.InvZ;
                if (invZ <= 0) continue;
                float z = 1f / invZ;
                int index = y * width + x;
                if (z >= zBuffer[index]) continue;

                float u = (wa * a.U * a.InvZ + wb * b.U * b.InvZ + wc * c.U * c.InvZ) / invZ;
                float v = (wa * a.V * a.InvZ + wb * b.V * b.InvZ + wc * c.V * c.InvZ) / invZ;
                float r = br, g = bg, bl = bb, alpha = alphaBase;
                if (texture != null && texture.Width > 0 && texture.Height > 0)
                {
                    uint texel = texture.Sample(u, v);
                    float ta = ((texel >> 24) & 255) / 255f;
                    r *= ((texel >> 16) & 255) / 255f;
                    g *= ((texel >> 8) & 255) / 255f;
                    bl *= (texel & 255) / 255f;
                    alpha *= ta;
                }
                if (alpha < 0.025f) continue;

                Vector3 n = a.Normal * wa + b.Normal * wb + c.Normal * wc;
                n = n.LengthSquared() > 0.0001f ? Vector3.Normalize(n) : Vector3.UnitY;
                float diffuse = Math.Abs(Vector3.Dot(n, light));
                float illumination = 0.52f + diffuse * 0.48f;
                float rough = Math.Clamp(material.Roughness, 0.02f, 1f);
                float highlight = (1f - rough) * 0.10f;
                r = Math.Clamp(r * illumination + highlight, 0, 1);
                g = Math.Clamp(g * illumination + highlight, 0, 1);
                bl = Math.Clamp(bl * illumination + highlight, 0, 1);
                if (selected) { r = Math.Min(1, r * 1.06f + 0.035f); g = Math.Min(1, g * 1.04f + 0.02f); }
                if (alpha < 0.999f)
                {
                    uint old = unchecked((uint)pixels[index]);
                    float oa = ((old >> 24) & 255) / 255f;
                    float or = ((old >> 16) & 255) / 255f, og = ((old >> 8) & 255) / 255f, ob = (old & 255) / 255f;
                    r = r * alpha + or * (1f - alpha);
                    g = g * alpha + og * (1f - alpha);
                    bl = bl * alpha + ob * (1f - alpha);
                }
                pixels[index] = unchecked((int)0xFF000000) | ((int)(r * 255) << 16) | ((int)(g * 255) << 8) | (int)(bl * 255);
                zBuffer[index] = z;
            }
        }
    }

    private static float Edge(float ax, float ay, float bx, float by, float px, float py) => (px - ax) * (by - ay) - (py - ay) * (bx - ax);

    private TexturePixels? GetTexture(MaterialData material)
    {
        if (_textureCache.TryGetValue(material, out var cached)) return cached;
        if (material.Texture == null) { _textureCache[material] = null; return null; }
        try
        {
            using var clone = new Bitmap(material.Texture);
            using var converted = new Bitmap(clone.Width, clone.Height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(converted)) g.DrawImage(clone, 0, 0, clone.Width, clone.Height);
            var rect = new Rectangle(0, 0, converted.Width, converted.Height);
            var data = converted.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            int[] values = new int[converted.Width * converted.Height];
            try
            {
                for (int y = 0; y < converted.Height; y++)
                    Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), values, y * converted.Width, converted.Width);
            }
            finally { converted.UnlockBits(data); }
            var result = new TexturePixels(converted.Width, converted.Height, values.Select(x => unchecked((uint)x)).ToArray());
            _textureCache[material] = result;
            return result;
        }
        catch { _textureCache[material] = null; return null; }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus(); _lastMouse = e.Location;

        if (e.Button == MouseButtons.Left && ShowSkeleton)
        {
            int hit = HitTestBone(e.Location);
            if (hit >= 0)
            {
                SelectedBoneIndex = hit;
                InvalidateOverlay();
                SelectedBoneChanged?.Invoke(this, EventArgs.Empty);
                _dragOrbit = false;
                _dragPan = false;
                return;
            }
        }

        _dragOrbit = e.Button == MouseButtons.Left;
        _dragPan = e.Button == MouseButtons.Right || e.Button == MouseButtons.Middle;
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        _dragOrbit = false; _dragPan = false;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int dx = e.X - _lastMouse.X, dy = e.Y - _lastMouse.Y;
        _lastMouse = e.Location;
        if (_dragOrbit)
        {
            _yaw += dx * 0.006f;
            _pitch = Math.Clamp(_pitch + dy * 0.006f, -1.50f, 1.50f);
            InvalidateFrame(); ViewChanged?.Invoke(this, EventArgs.Empty);
        }
        else if (_dragPan)
        {
            float scale = _distance / Math.Max(Width, Height) * 1.6f;
            Quaternion rotation = Quaternion.CreateFromYawPitchRoll(_yaw, _pitch, 0);
            Vector3 right = Vector3.Transform(Vector3.UnitX, Quaternion.Inverse(rotation));
            Vector3 up = Vector3.Transform(Vector3.UnitY, Quaternion.Inverse(rotation));
            _pan += right * (-dx * scale) + up * (dy * scale);
            InvalidateFrame(); ViewChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        _distance *= e.Delta > 0 ? 0.88f : 1.14f;
        _distance = Math.Clamp(_distance, Math.Max(_radius * 0.15f, 0.05f), _radius * 80f + 10f);
        InvalidateFrame(); ViewChanged?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnResize(EventArgs e) { base.OnResize(e); InvalidateFrame(); }

    private struct ProjectedVertex
    {
        public float X, Y, Z, InvZ, U, V;
        public Vector3 Normal;
        public bool Valid;
    }

    private sealed class TexturePixels
    {
        public int Width { get; }
        public int Height { get; }
        private readonly uint[] _pixels;
        public TexturePixels(int width, int height, uint[] pixels) { Width = width; Height = height; _pixels = pixels; }
        public uint Sample(float u, float v)
        {
            u = Math.Clamp(u, 0f, 1f); v = Math.Clamp(v, 0f, 1f);
            int x = Math.Clamp((int)(u * (Width - 1)), 0, Width - 1);
            int y = Math.Clamp((int)(v * (Height - 1)), 0, Height - 1);
            return _pixels[y * Width + x];
        }
    }
}
