using System.Drawing;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;

namespace BerriesStudio.Core;

public static class SceneImporter
{
    public static SceneData Import(string path)
    {
        string ext = Path.GetExtension(path).ToLowerInvariant();
        return ext switch
        {
            ".glb" => ImportGltf(path, true),
            ".gltf" => ImportGltf(path, false),
            ".obj" => ImportObj(path),
            _ => throw new NotSupportedException($"Формат {ext} пока не поддерживается.")
        };
    }

    private static SceneData ImportGltf(string path, bool isGlb)
    {
        byte[] file = File.ReadAllBytes(path);
        byte[]? glbBin = null;
        byte[] jsonBytes;
        if (isGlb)
        {
            if (file.Length < 20 || BitConverter.ToUInt32(file, 0) != 0x46546C67)
                throw new InvalidDataException("Файл GLB имеет неверную сигнатуру.");
            int cursor = 12;
            jsonBytes = Array.Empty<byte>();
            while (cursor + 8 <= file.Length)
            {
                int length = checked((int)BitConverter.ToUInt32(file, cursor));
                uint type = BitConverter.ToUInt32(file, cursor + 4);
                cursor += 8;
                if (length < 0 || cursor + length > file.Length) throw new InvalidDataException("Повреждённый GLB chunk.");
                byte[] chunk = file.AsSpan(cursor, length).ToArray();
                if (type == 0x4E4F534A) jsonBytes = chunk;
                else if (type == 0x004E4942) glbBin = chunk;
                cursor += length;
            }
            if (jsonBytes.Length == 0) throw new InvalidDataException("В GLB отсутствует JSON chunk.");
        }
        else jsonBytes = file;

        using JsonDocument doc = JsonDocument.Parse(jsonBytes);
        JsonElement root = doc.RootElement;
        string folder = Path.GetDirectoryName(Path.GetFullPath(path))!;

        var buffers = new List<byte[]>();
        if (root.TryGetProperty("buffers", out var bufferArray))
        {
            foreach (var b in bufferArray.EnumerateArray())
            {
                string uri = GetString(b, "uri", "");
                if (string.IsNullOrEmpty(uri)) buffers.Add(glbBin ?? Array.Empty<byte>());
                else if (uri.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
                {
                    int comma = uri.IndexOf(',');
                    if (comma < 0) throw new InvalidDataException("Неверный data URI буфера.");
                    buffers.Add(Convert.FromBase64String(uri[(comma + 1)..]));
                }
                else buffers.Add(File.ReadAllBytes(Path.Combine(folder, Uri.UnescapeDataString(uri.Replace('/', Path.DirectorySeparatorChar)))));
            }
        }
        else buffers.Add(glbBin ?? Array.Empty<byte>());

        var bufferViews = root.TryGetProperty("bufferViews", out var bvs) ? bvs.EnumerateArray().ToArray() : Array.Empty<JsonElement>();
        var accessors = root.TryGetProperty("accessors", out var accs) ? accs.EnumerateArray().ToArray() : Array.Empty<JsonElement>();

        byte[] GetViewBytes(int viewIndex, out int stride, out int baseOffset)
        {
            var view = bufferViews[viewIndex];
            int bufferIndex = GetInt(view, "buffer", 0);
            int offset = GetInt(view, "byteOffset", 0);
            int length = GetInt(view, "byteLength", 0);
            stride = GetInt(view, "byteStride", 0);
            baseOffset = offset;
            if (bufferIndex < 0 || bufferIndex >= buffers.Count || offset < 0 || length < 0 || offset + length > buffers[bufferIndex].Length)
                throw new InvalidDataException("Неверная ссылка на bufferView.");
            return buffers[bufferIndex];
        }

        float[][] ReadAccessorFloat(int accessorIndex, int expectedComponents)
        {
            if (accessorIndex < 0 || accessorIndex >= accessors.Length) throw new InvalidDataException("Индекс accessor вне диапазона.");
            var a = accessors[accessorIndex];
            int count = GetInt(a, "count", 0);
            int componentType = GetInt(a, "componentType", 5126);
            string type = GetString(a, "type", "SCALAR");
            int components = type switch { "SCALAR" => 1, "VEC2" => 2, "VEC3" => 3, "VEC4" => 4, "MAT4" => 16, _ => 1 };
            if (components != expectedComponents) throw new InvalidDataException($"Неподдерживаемый тип accessor {type}.");
            if (!a.TryGetProperty("bufferView", out var viewProp)) throw new InvalidDataException("Sparse accessor без bufferView пока не поддерживается.");
            int viewIndex = viewProp.GetInt32();
            byte[] data = GetViewBytes(viewIndex, out int stride, out int viewOffset);
            int accessorOffset = GetInt(a, "byteOffset", 0);
            int componentSize = componentType switch { 5120 or 5121 => 1, 5122 or 5123 => 2, 5125 or 5126 => 4, _ => throw new InvalidDataException("Неизвестный componentType.") };
            int elementSize = components * componentSize;
            if (stride == 0) stride = elementSize;
            bool normalized = GetBool(a, "normalized", false);
            var result = new float[count][];
            for (int i = 0; i < count; i++)
            {
                result[i] = new float[components];
                int p = viewOffset + accessorOffset + i * stride;
                for (int c = 0; c < components; c++)
                {
                    int at = p + c * componentSize;
                    if (at + componentSize > data.Length) throw new InvalidDataException("Accessor выходит за границы буфера.");
                    result[i][c] = ReadComponent(data, at, componentType, normalized);
                }
            }
            return result;
        }

        int[] ReadAccessorIndices(int accessorIndex)
        {
            var a = accessors[accessorIndex];
            int count = GetInt(a, "count", 0);
            int componentType = GetInt(a, "componentType", 5123);
            byte[] data = GetViewBytes(GetInt(a, "bufferView", -1), out int stride, out int viewOffset);
            int offset = viewOffset + GetInt(a, "byteOffset", 0);
            int size = componentType switch { 5121 => 1, 5123 => 2, 5125 => 4, _ => throw new InvalidDataException("Неподдерживаемый тип индексов.") };
            if (stride == 0) stride = size;
            var indices = new int[count];
            for (int i = 0; i < count; i++)
            {
                int p = offset + i * stride;
                indices[i] = componentType switch
                {
                    5121 => data[p],
                    5123 => BitConverter.ToUInt16(data, p),
                    5125 => checked((int)BitConverter.ToUInt32(data, p)),
                    _ => 0
                };
            }
            return indices;
        }

        var images = new List<Bitmap?>();
        if (root.TryGetProperty("images", out var imageArray))
        {
            foreach (var image in imageArray.EnumerateArray())
            {
                try
                {
                    byte[] imageBytes;
                    string uri = GetString(image, "uri", "");
                    if (!string.IsNullOrWhiteSpace(uri))
                    {
                        if (uri.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
                        {
                            int comma = uri.IndexOf(',');
                            imageBytes = Convert.FromBase64String(uri[(comma + 1)..]);
                        }
                        else imageBytes = File.ReadAllBytes(Path.Combine(folder, Uri.UnescapeDataString(uri.Replace('/', Path.DirectorySeparatorChar))));
                    }
                    else if (image.TryGetProperty("bufferView", out var iv))
                    {
                        int viewIndex = iv.GetInt32();
                        byte[] source = GetViewBytes(viewIndex, out _, out int viewOffset);
                        int length = GetInt(bufferViews[viewIndex], "byteLength", 0);
                        imageBytes = source.AsSpan(viewOffset, length).ToArray();
                    }
                    else { images.Add(null); continue; }
                    images.Add(LoadBitmap(imageBytes));
                }
                catch { images.Add(null); }
            }
        }

        var textureImages = new List<Bitmap?>();
        if (root.TryGetProperty("textures", out var textureArray))
        {
            foreach (var texture in textureArray.EnumerateArray())
            {
                int source = GetInt(texture, "source", -1);
                textureImages.Add(source >= 0 && source < images.Count ? images[source] : null);
            }
        }

        var scene = new SceneData { SourcePath = Path.GetFullPath(path), DisplayName = Path.GetFileNameWithoutExtension(path) };
        var materialJson = root.TryGetProperty("materials", out var mats) ? mats.EnumerateArray().ToArray() : Array.Empty<JsonElement>();
        foreach (var m in materialJson)
        {
            var mat = new MaterialData { Name = GetString(m, "name", $"Material_{scene.Materials.Count}") };
            if (m.TryGetProperty("pbrMetallicRoughness", out var pbr))
            {
                if (pbr.TryGetProperty("baseColorFactor", out var factor) && factor.ValueKind == JsonValueKind.Array)
                {
                    var f = factor.EnumerateArray().Select(x => x.GetSingle()).ToArray();
                    if (f.Length >= 4) mat.BaseColor = Color.FromArgb(ToByte(f[3]), ToByte(f[0]), ToByte(f[1]), ToByte(f[2]));
                }
                int textureIndex = -1;
                if (pbr.TryGetProperty("baseColorTexture", out var bt)) textureIndex = GetInt(bt, "index", -1);
                if (textureIndex >= 0 && textureIndex < textureImages.Count)
                {
                    mat.Texture = CloneBitmap(textureImages[textureIndex]);
                    mat.UseTexture = mat.Texture != null;
                }
                mat.Roughness = GetFloat(pbr, "roughnessFactor", 0.75f);
            }
            scene.Materials.Add(mat);
        }
        if (scene.Materials.Count == 0) scene.Materials.Add(new MaterialData { Name = "Default" });

        var meshes = root.TryGetProperty("meshes", out var meshArray) ? meshArray.EnumerateArray().ToArray() : Array.Empty<JsonElement>();
        var nodes = root.TryGetProperty("nodes", out var nodeArray) ? nodeArray.EnumerateArray().ToArray() : Array.Empty<JsonElement>();
        var traversed = new HashSet<int>();

        void VisitNode(int nodeIndex, Matrix4x4 parent, string parentName)
        {
            if (nodeIndex < 0 || nodeIndex >= nodes.Length || !traversed.Add(nodeIndex)) return;
            var node = nodes[nodeIndex];
            Matrix4x4 local = ReadNodeTransform(node);
            Matrix4x4 world = local * parent;
            string nodeName = GetString(node, "name", $"Node_{nodeIndex}");
            if (node.TryGetProperty("mesh", out var meshProp))
            {
                int meshIndex = meshProp.GetInt32();
                if (meshIndex >= 0 && meshIndex < meshes.Length)
                {
                    var mesh = meshes[meshIndex];
                    string meshName = GetString(mesh, "name", nodeName);
                    if (mesh.TryGetProperty("primitives", out var primitives))
                    {
                        int primNo = 0;
                        foreach (var primitive in primitives.EnumerateArray())
                        {
                            int mode = GetInt(primitive, "mode", 4);
                            if (mode is not (4 or 5 or 6)) { primNo++; continue; }
                            if (!primitive.TryGetProperty("attributes", out var attrs) || !attrs.TryGetProperty("POSITION", out var posProp)) { primNo++; continue; }
                            var positions = ReadAccessorFloat(posProp.GetInt32(), 3);
                            float[][]? normals = attrs.TryGetProperty("NORMAL", out var nProp) ? ReadAccessorFloat(nProp.GetInt32(), 3) : null;
                            float[][]? uvs = attrs.TryGetProperty("TEXCOORD_0", out var uvProp) ? ReadAccessorFloat(uvProp.GetInt32(), 2) : null;
                            int[] srcIndices = primitive.TryGetProperty("indices", out var indProp)
                                ? ReadAccessorIndices(indProp.GetInt32())
                                : Enumerable.Range(0, positions.Length).ToArray();
                            var triIndices = ToTriangles(srcIndices, mode);
                            int materialIndex = GetInt(primitive, "material", 0);
                            if (materialIndex < 0 || materialIndex >= scene.Materials.Count) materialIndex = 0;
                            var verts = new List<VertexData>(triIndices.Count);
                            for (int t = 0; t + 2 < triIndices.Count; t += 3)
                            {
                                int ia = triIndices[t], ib = triIndices[t + 1], ic = triIndices[t + 2];
                                if (ia >= positions.Length || ib >= positions.Length || ic >= positions.Length) continue;
                                Vector3 pa = Vector3.Transform(new Vector3(positions[ia][0], positions[ia][1], positions[ia][2]), world);
                                Vector3 pb = Vector3.Transform(new Vector3(positions[ib][0], positions[ib][1], positions[ib][2]), world);
                                Vector3 pc = Vector3.Transform(new Vector3(positions[ic][0], positions[ic][1], positions[ic][2]), world);
                                Vector3 faceNormal = Vector3.Cross(pb - pa, pc - pa);
                                faceNormal = faceNormal.LengthSquared() > 1e-12f ? Vector3.Normalize(faceNormal) : Vector3.UnitY;
                                Vector3 na = ReadNormal(normals, ia, world, faceNormal);
                                Vector3 nb = ReadNormal(normals, ib, world, faceNormal);
                                Vector3 nc = ReadNormal(normals, ic, world, faceNormal);
                                verts.Add(new VertexData(pa, na, ReadUv(uvs, ia)));
                                verts.Add(new VertexData(pb, nb, ReadUv(uvs, ib)));
                                verts.Add(new VertexData(pc, nc, ReadUv(uvs, ic)));
                            }
                            if (verts.Count > 0)
                            {
                                scene.Objects.Add(new SceneObject
                                {
                                    Name = $"{parentName}{nodeName} / {meshName} [{primNo + 1}]",
                                    Vertices = verts.ToArray(),
                                    Indices = Enumerable.Range(0, verts.Count).ToArray(),
                                    MaterialIndex = materialIndex
                                });
                            }
                            primNo++;
                        }
                    }
                }
            }
            if (node.TryGetProperty("children", out var children))
                foreach (var child in children.EnumerateArray()) VisitNode(child.GetInt32(), world, parentName);
        }

        if (root.TryGetProperty("scenes", out var scenes) && scenes.GetArrayLength() > 0)
        {
            int active = GetInt(root, "scene", 0);
            if (active < 0 || active >= scenes.GetArrayLength()) active = 0;
            var activeScene = scenes[active];
            if (activeScene.TryGetProperty("nodes", out var roots))
                foreach (var index in roots.EnumerateArray()) VisitNode(index.GetInt32(), Matrix4x4.Identity, "");
        }
        if (scene.Objects.Count == 0)
        {
            traversed.Clear();
            for (int i = 0; i < nodes.Length; i++) if (nodes[i].TryGetProperty("mesh", out _)) VisitNode(i, Matrix4x4.Identity, "");
        }
        if (scene.Objects.Count == 0) throw new InvalidDataException("В модели не найдены треугольные меши.");
        return scene;
    }

    private static Vector3 ReadNormal(float[][]? normals, int index, Matrix4x4 world, Vector3 fallback)
    {
        if (normals == null || index >= normals.Length) return fallback;
        Matrix4x4 normalMatrix;
        if (!Matrix4x4.Invert(world, out var inv)) normalMatrix = Matrix4x4.Identity;
        else normalMatrix = Matrix4x4.Transpose(inv);
        var n = Vector3.TransformNormal(new Vector3(normals[index][0], normals[index][1], normals[index][2]), normalMatrix);
        return n.LengthSquared() > 1e-12f ? Vector3.Normalize(n) : fallback;
    }

    private static List<int> ToTriangles(int[] indices, int mode)
    {
        var result = new List<int>();
        if (mode == 4)
        {
            for (int i = 0; i + 2 < indices.Length; i += 3) { result.Add(indices[i]); result.Add(indices[i + 1]); result.Add(indices[i + 2]); }
        }
        else if (mode == 5)
        {
            for (int i = 0; i + 2 < indices.Length; i++)
            {
                if ((i & 1) == 0) { result.Add(indices[i]); result.Add(indices[i + 1]); result.Add(indices[i + 2]); }
                else { result.Add(indices[i + 1]); result.Add(indices[i]); result.Add(indices[i + 2]); }
            }
        }
        else
        {
            for (int i = 1; i + 1 < indices.Length; i++) { result.Add(indices[0]); result.Add(indices[i]); result.Add(indices[i + 1]); }
        }
        return result;
    }

    private static Matrix4x4 ReadNodeTransform(JsonElement node)
    {
        if (node.TryGetProperty("matrix", out var matrix) && matrix.ValueKind == JsonValueKind.Array)
        {
            var m = matrix.EnumerateArray().Select(x => x.GetSingle()).ToArray();
            if (m.Length == 16)
                // glTF matrices are column-major; System.Numerics uses row vectors,
                // so the transposed storage is the original 16-value sequence.
                return new Matrix4x4(m[0], m[1], m[2], m[3], m[4], m[5], m[6], m[7], m[8], m[9], m[10], m[11], m[12], m[13], m[14], m[15]);
        }
        Vector3 t = Vector3.Zero, s = Vector3.One;
        Quaternion r = Quaternion.Identity;
        if (node.TryGetProperty("translation", out var tr)) { var a = tr.EnumerateArray().Select(x => x.GetSingle()).ToArray(); if (a.Length == 3) t = new(a[0], a[1], a[2]); }
        if (node.TryGetProperty("scale", out var sc)) { var a = sc.EnumerateArray().Select(x => x.GetSingle()).ToArray(); if (a.Length == 3) s = new(a[0], a[1], a[2]); }
        if (node.TryGetProperty("rotation", out var ro)) { var a = ro.EnumerateArray().Select(x => x.GetSingle()).ToArray(); if (a.Length == 4) r = new(a[0], a[1], a[2], a[3]); }
        return Matrix4x4.CreateScale(s) * Matrix4x4.CreateFromQuaternion(r) * Matrix4x4.CreateTranslation(t);
    }

    private static float ReadComponent(byte[] data, int offset, int type, bool normalized) => type switch
    {
        5126 => BitConverter.ToSingle(data, offset),
        5125 => normalized ? BitConverter.ToUInt32(data, offset) / (float)uint.MaxValue : BitConverter.ToUInt32(data, offset),
        5123 => normalized ? BitConverter.ToUInt16(data, offset) / 65535f : BitConverter.ToUInt16(data, offset),
        5121 => normalized ? data[offset] / 255f : data[offset],
        5122 => normalized ? Math.Max(BitConverter.ToInt16(data, offset) / 32767f, -1f) : BitConverter.ToInt16(data, offset),
        5120 => normalized ? Math.Max(unchecked((sbyte)data[offset]) / 127f, -1f) : unchecked((sbyte)data[offset]),
        _ => 0
    };

    // glTF texture coordinates use an upper-left origin, matching the bitmap pixel layout.
    private static Vector2 ReadUv(float[][]? uvs, int i) => uvs == null || i >= uvs.Length ? Vector2.Zero : new Vector2(uvs[i][0], uvs[i][1]);
    private static int ToByte(float x) => (int)Math.Clamp(Math.Round(x * 255f), 0, 255);
    private static int GetInt(JsonElement e, string p, int fallback) => e.TryGetProperty(p, out var v) && v.TryGetInt32(out int x) ? x : fallback;
    private static float GetFloat(JsonElement e, string p, float fallback) => e.TryGetProperty(p, out var v) && v.TryGetSingle(out float x) ? x : fallback;
    private static bool GetBool(JsonElement e, string p, bool fallback)
    {
        if (e.TryGetProperty(p, out var v) && (v.ValueKind == JsonValueKind.True || v.ValueKind == JsonValueKind.False))
            return v.GetBoolean();
        return fallback;
    }
    private static string GetString(JsonElement e, string p, string fallback) => e.TryGetProperty(p, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? fallback : fallback;

    private static Bitmap LoadBitmap(byte[] bytes)
    {
        using var ms = new MemoryStream(bytes);
        using var source = new Bitmap(ms);
        var result = new Bitmap(source.Width, source.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(result)) g.DrawImage(source, 0, 0, source.Width, source.Height);
        return result;
    }
    private static Bitmap? CloneBitmap(Bitmap? image)
    {
        if (image == null) return null;
        var result = new Bitmap(image.Width, image.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(result)) g.DrawImage(image, 0, 0, image.Width, image.Height);
        return result;
    }

    private sealed class ObjBuild
    {
        public string Name = "Object";
        public string Material = "Default";
        public readonly List<VertexData> Vertices = new();
    }

    private static SceneData ImportObj(string path)
    {
        var scene = new SceneData { SourcePath = Path.GetFullPath(path), DisplayName = Path.GetFileNameWithoutExtension(path) };
        var positions = new List<Vector3>();
        var uvs = new List<Vector2>();
        var normals = new List<Vector3>();
        var materialNames = new List<string>();
        var materialFiles = new List<string>();
        ObjBuild current = new();
        int objectCounter = 1;

        void Flush()
        {
            if (current.Vertices.Count == 0) return;
            int materialIndex = materialNames.FindIndex(n => string.Equals(n, current.Material, StringComparison.OrdinalIgnoreCase));
            if (materialIndex < 0)
            {
                materialNames.Add(current.Material);
                scene.Materials.Add(new MaterialData { Name = current.Material });
                materialIndex = scene.Materials.Count - 1;
            }
            scene.Objects.Add(new SceneObject
            {
                Name = current.Name,
                Vertices = current.Vertices.ToArray(),
                Indices = Enumerable.Range(0, current.Vertices.Count).ToArray(),
                MaterialIndex = materialIndex
            });
            current = new ObjBuild { Name = $"Object_{++objectCounter}", Material = "Default" };
        }

        foreach (string raw in File.ReadLines(path))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            string[] p = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            switch (p[0])
            {
                case "v" when p.Length >= 4: positions.Add(new(Parse(p[1]), Parse(p[2]), Parse(p[3]))); break;
                case "vt" when p.Length >= 3: uvs.Add(new(Parse(p[1]), Parse(p[2]))); break;
                case "vn" when p.Length >= 4: normals.Add(Vector3.Normalize(new(Parse(p[1]), Parse(p[2]), Parse(p[3])))); break;
                case "o":
                case "g":
                    Flush(); current.Name = p.Length > 1 ? string.Join("_", p.Skip(1)) : $"Object_{++objectCounter}"; break;
                case "usemtl":
                    string matName = p.Length > 1 ? string.Join(" ", p.Skip(1)) : "Default";
                    if (current.Vertices.Count > 0) Flush();
                    current.Material = matName;
                    break;
                case "mtllib" when p.Length >= 2:
                    materialFiles.AddRange(p.Skip(1).Select(x => Path.Combine(Path.GetDirectoryName(path)!, x)));
                    break;
                case "f" when p.Length >= 4:
                    var face = p.Skip(1).Select(token => ParseObjIndex(token, positions.Count, uvs.Count, normals.Count)).ToArray();
                    for (int i = 1; i + 1 < face.Length; i++)
                    {
                        var tri = new[] { face[0], face[i], face[i + 1] };
                        Vector3 a = positions[tri[0].V], b = positions[tri[1].V], c = positions[tri[2].V];
                        Vector3 fn = Vector3.Cross(b - a, c - a);
                        fn = fn.LengthSquared() > 1e-12f ? Vector3.Normalize(fn) : Vector3.UnitY;
                        foreach (var item in tri)
                        {
                            Vector2 uv = item.T >= 0 && item.T < uvs.Count ? new Vector2(uvs[item.T].X, 1f - uvs[item.T].Y) : Vector2.Zero;
                            Vector3 n = item.N >= 0 && item.N < normals.Count ? normals[item.N] : fn;
                            current.Vertices.Add(new VertexData(positions[item.V], n, uv));
                        }
                    }
                    break;
            }
        }
        Flush();
        foreach (string mtl in materialFiles.Distinct(StringComparer.OrdinalIgnoreCase))
            if (File.Exists(mtl)) LoadMtl(scene, materialNames, mtl);
        if (scene.Materials.Count == 0) scene.Materials.Add(new MaterialData { Name = "Default" });
        if (scene.Objects.Count == 0) throw new InvalidDataException("В OBJ не найдены полигоны.");
        return scene;
    }

    private static (int V, int T, int N) ParseObjIndex(string token, int vc, int tc, int nc)
    {
        var s = token.Split('/');
        int Fix(string raw, int count) { if (string.IsNullOrEmpty(raw)) return -1; int x = int.Parse(raw, CultureInfo.InvariantCulture); return x < 0 ? count + x : x - 1; }
        int v = Fix(s[0], vc), t = s.Length > 1 ? Fix(s[1], tc) : -1, n = s.Length > 2 ? Fix(s[2], nc) : -1;
        if (v < 0 || v >= vc) throw new InvalidDataException("OBJ содержит неверный индекс вершины.");
        return (v, t, n);
    }

    private static float Parse(string value) => float.Parse(value, CultureInfo.InvariantCulture);

    private static void LoadMtl(SceneData scene, List<string> materialNames, string mtlPath)
    {
        MaterialData? current = null;
        foreach (string raw in File.ReadLines(mtlPath))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            string[] p = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (p[0] == "newmtl" && p.Length > 1)
            {
                string name = string.Join(" ", p.Skip(1));
                int i = materialNames.FindIndex(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase));
                current = i >= 0 && i < scene.Materials.Count ? scene.Materials[i] : scene.GetOrCreateMaterial(name);
            }
            else if (current != null && p[0] == "Kd" && p.Length >= 4)
                current.BaseColor = Color.FromArgb(255, ToByte(Parse(p[1])), ToByte(Parse(p[2])), ToByte(Parse(p[3])));
            else if (current != null && p[0] == "d" && p.Length >= 2)
                current.BaseColor = Color.FromArgb(ToByte(Parse(p[1])), current.BaseColor.R, current.BaseColor.G, current.BaseColor.B);
            else if (current != null && p[0] == "Tr" && p.Length >= 2)
                current.BaseColor = Color.FromArgb(ToByte(1f - Parse(p[1])), current.BaseColor.R, current.BaseColor.G, current.BaseColor.B);
            else if (current != null && p[0] == "Ns" && p.Length >= 2)
                current.Roughness = Math.Clamp(1f - Parse(p[1]) / 1000f, 0.02f, 1f);
            else if (current != null && p[0] == "map_Kd" && p.Length >= 2)
            {
                string tex = Path.Combine(Path.GetDirectoryName(mtlPath)!, string.Join(" ", p.Skip(1)));
                if (File.Exists(tex))
                {
                    using var b = new Bitmap(tex);
                    current.Texture = new Bitmap(b.Width, b.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                    using (var g = Graphics.FromImage(current.Texture)) g.DrawImage(b, 0, 0, b.Width, b.Height);
                    current.TexturePath = tex;
                    current.UseTexture = true;
                }
            }
        }
    }

}
