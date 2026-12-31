using System.Drawing;
using System.Numerics;

namespace BerriesStudio.Core;

public sealed class SceneData
{
    public List<SceneObject> Objects { get; } = new();
    public List<MaterialData> Materials { get; } = new();
    public List<AnimationClip> Animations { get; } = new();
    public SkeletonRig? Skeleton { get; set; }
    public string SourcePath { get; set; } = "";
    public string DisplayName { get; set; } = "Новая сцена";

    public int TriangleCount => Objects.Where(o => o.Visible).Sum(o => o.Indices.Length / 3);
    public int VertexCount => Objects.Where(o => o.Visible).Sum(o => o.Vertices.Length);

    public MaterialData GetOrCreateMaterial(string name)
    {
        var found = Materials.FirstOrDefault(m => string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase));
        if (found != null) return found;
        var created = new MaterialData { Name = name };
        Materials.Add(created);
        return created;
    }

    public void RebuildNormals()
    {
        foreach (var obj in Objects)
        {
            for (int i = 0; i + 2 < obj.Indices.Length; i += 3)
            {
                int ia = obj.Indices[i], ib = obj.Indices[i + 1], ic = obj.Indices[i + 2];
                var a = obj.Vertices[ia].Position;
                var b = obj.Vertices[ib].Position;
                var c = obj.Vertices[ic].Position;
                Vector3 n = Vector3.Cross(b - a, c - a);
                if (n.LengthSquared() < 1e-12f) n = Vector3.UnitY;
                else n = Vector3.Normalize(n);
                var va = obj.Vertices[ia]; va.Normal = n; obj.Vertices[ia] = va;
                var vb = obj.Vertices[ib]; vb.Normal = n; obj.Vertices[ib] = vb;
                var vc = obj.Vertices[ic]; vc.Normal = n; obj.Vertices[ic] = vc;
            }
        }
    }

    public (Vector3 Center, float Radius) GetBounds()
    {
        if (Objects.Count == 0) return (Vector3.Zero, 2f);
        Vector3 min = new(float.MaxValue), max = new(float.MinValue);
        bool any = false;
        foreach (var obj in Objects.Where(o => o.Visible))
        foreach (var v in obj.Vertices)
        {
            Vector3 world = obj.TransformPoint(v.Position);
            min = Vector3.Min(min, world);
            max = Vector3.Max(max, world);
            any = true;
        }
        if (!any) return (Vector3.Zero, 2f);
        var center = (min + max) * 0.5f;
        float radius = Math.Max((max - min).Length() * 0.5f, 0.1f);
        return (center, radius);
    }
}

public sealed class SceneObject
{
    public string Name { get; set; } = "Object";
    public VertexData[] Vertices { get; set; } = Array.Empty<VertexData>();
    public int[] Indices { get; set; } = Array.Empty<int>();
    public int MaterialIndex { get; set; }
    public bool Visible { get; set; } = true;
    public Vector3 Position { get; set; } = Vector3.Zero;
    public Vector3 RotationDegrees { get; set; } = Vector3.Zero;
    public Vector3 Scale { get; set; } = Vector3.One;
    // Four skinning influences per vertex; empty arrays mean the object is not rigged.
    public int[] BoneIndices { get; set; } = Array.Empty<int>();
    public float[] BoneWeights { get; set; } = Array.Empty<float>();

    public Matrix4x4 GetTransformMatrix()
    {
        const float radians = MathF.PI / 180f;
        Quaternion rotation = Quaternion.CreateFromYawPitchRoll(
            RotationDegrees.Y * radians,
            RotationDegrees.X * radians,
            RotationDegrees.Z * radians);
        return Matrix4x4.CreateScale(Scale)
             * Matrix4x4.CreateFromQuaternion(rotation)
             * Matrix4x4.CreateTranslation(Position);
    }

    public Vector3 TransformPoint(Vector3 point) => Vector3.Transform(point, GetTransformMatrix());

    public VertexData TransformVertex(VertexData vertex)
    {
        Matrix4x4 matrix = GetTransformMatrix();
        vertex.Position = Vector3.Transform(vertex.Position, matrix);
        if (Matrix4x4.Invert(matrix, out Matrix4x4 inverse))
        {
            Matrix4x4 normalMatrix = Matrix4x4.Transpose(inverse);
            Vector3 normal = Vector3.TransformNormal(vertex.Normal, normalMatrix);
            vertex.Normal = normal.LengthSquared() > 1e-12f ? Vector3.Normalize(normal) : Vector3.UnitY;
        }
        return vertex;
    }
}

public struct VertexData
{
    public Vector3 Position;
    public Vector3 Normal;
    public Vector2 UV;
    public VertexData(Vector3 position, Vector3 normal, Vector2 uv)
    {
        Position = position; Normal = normal; UV = uv;
    }
}

public sealed class MaterialData
{
    public string Name { get; set; } = "Material";
    public Color BaseColor { get; set; } = Color.FromArgb(255, 175, 180, 190);
    public float Roughness { get; set; } = 0.75f;
    public Bitmap? Texture { get; set; }
    public string TexturePath { get; set; } = "";
    public bool UseTexture { get; set; } = true;
}
