using System.Drawing.Imaging;
using System.Globalization;
using System.IO.Compression;
using System.Text.Json;

namespace BerriesStudio.Core;

public static class SceneExporter
{
    public static void ExportObj(SceneData scene, string objPath, bool includeHidden = false, bool applyTransforms = true)
    {
        string full = Path.GetFullPath(objPath);
        string folder = Path.GetDirectoryName(full)!;
        Directory.CreateDirectory(folder);
        string baseName = Path.GetFileNameWithoutExtension(full);
        string mtlName = baseName + ".mtl";
        string mtlPath = Path.Combine(folder, mtlName);

        using (var sw = new StreamWriter(full, false, new System.Text.UTF8Encoding(false)))
        {
            sw.WriteLine("# X Anima OBJ export");
            sw.WriteLine("mtllib " + mtlName);
            int vertexOffset = 1;
            foreach (var obj in scene.Objects.Where(o => includeHidden || o.Visible))
            {
                string objectName = SafeName(obj.Name);
                sw.WriteLine("o " + objectName);
                int matIndex = Math.Clamp(obj.MaterialIndex, 0, Math.Max(0, scene.Materials.Count - 1));
                string matName = scene.Materials.Count > 0 ? scene.Materials[matIndex].Name : "Default";
                sw.WriteLine("usemtl " + SafeName(matName));
                foreach (var raw in obj.Vertices)
                {
                    var v = applyTransforms ? obj.TransformVertex(raw) : raw;
                    sw.WriteLine(FormattableString.Invariant($"v {v.Position.X} {v.Position.Y} {v.Position.Z}"));
                }
                foreach (var v in obj.Vertices) sw.WriteLine(FormattableString.Invariant($"vt {v.UV.X} {1f - v.UV.Y}"));
                foreach (var raw in obj.Vertices)
                {
                    var v = applyTransforms ? obj.TransformVertex(raw) : raw;
                    sw.WriteLine(FormattableString.Invariant($"vn {v.Normal.X} {v.Normal.Y} {v.Normal.Z}"));
                }
                for (int i = 0; i + 2 < obj.Indices.Length; i += 3)
                {
                    int a = vertexOffset + obj.Indices[i], b = vertexOffset + obj.Indices[i + 1], c = vertexOffset + obj.Indices[i + 2];
                    sw.WriteLine($"f {a}/{a}/{a} {b}/{b}/{b} {c}/{c}/{c}");
                }
                vertexOffset += obj.Vertices.Length;
            }
        }

        using (var sw = new StreamWriter(mtlPath, false, new System.Text.UTF8Encoding(false)))
        {
            foreach (var mat in scene.Materials)
            {
                sw.WriteLine("newmtl " + SafeName(mat.Name));
                sw.WriteLine(FormattableString.Invariant($"Kd {mat.BaseColor.R / 255f} {mat.BaseColor.G / 255f} {mat.BaseColor.B / 255f}"));
                sw.WriteLine(FormattableString.Invariant($"d {mat.BaseColor.A / 255f}"));
                sw.WriteLine(FormattableString.Invariant($"Ns {(1f - Math.Clamp(mat.Roughness, 0f, 1f)) * 1000f}"));
                if (mat.Texture != null && mat.UseTexture)
                {
                    string textureFile = "texture_" + SafeName(mat.Name) + ".png";
                    string texturePath = Path.Combine(folder, textureFile);
                    mat.Texture.Save(texturePath, ImageFormat.Png);
                    sw.WriteLine("map_Kd " + textureFile);
                }
                sw.WriteLine();
            }
        }
    }

    public static void SaveProject(SceneData scene, string projectPath)
    {
        string temp = Path.Combine(Path.GetTempPath(), "BerriesStudio_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            string obj = Path.Combine(temp, "scene.obj");
            ExportObj(scene, obj, includeHidden: true, applyTransforms: false);
            var metadata = new
            {
                app = "X Anima",
                version = "0.4.0",
                displayName = scene.DisplayName,
                savedAt = DateTimeOffset.Now,
                sourcePath = scene.SourcePath,
                objects = scene.Objects.Select(o => new { o.Name, o.Visible, o.Position, o.RotationDegrees, o.Scale }).ToArray(),
                skeleton = scene.Skeleton,
                skin = scene.Objects.Select(o => new { boneIndices = o.BoneIndices, boneWeights = o.BoneWeights }).ToArray(),
                animations = scene.Animations
            };
            File.WriteAllText(Path.Combine(temp, "project.json"), JsonSerializer.Serialize(metadata, new JsonSerializerOptions { WriteIndented = true, IncludeFields = true }));
            string full = Path.GetFullPath(projectPath);
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            string staging = full + ".tmp-" + Guid.NewGuid().ToString("N");
            try
            {
                ZipFile.CreateFromDirectory(temp, staging, CompressionLevel.Optimal, false);
                if (File.Exists(full)) File.Replace(staging, full, null);
                else File.Move(staging, full);
            }
            finally { try { if (File.Exists(staging)) File.Delete(staging); } catch { } }
        }
        finally { try { Directory.Delete(temp, true); } catch { } }
    }

    public static SceneData OpenProject(string projectPath)
    {
        string temp = Path.Combine(Path.GetTempPath(), "XAnima_Project_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            ZipFile.ExtractToDirectory(projectPath, temp);
            string obj = Path.Combine(temp, "scene.obj");
            if (!File.Exists(obj)) throw new InvalidDataException("В проекте X Anima не найден scene.obj.");
            var scene = SceneImporter.Import(obj);
            scene.SourcePath = Path.GetFullPath(projectPath);
            string metadataPath = Path.Combine(temp, "project.json");
            if (File.Exists(metadataPath))
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(metadataPath));
                if (doc.RootElement.TryGetProperty("displayName", out var name))
                    scene.DisplayName = name.GetString() ?? scene.DisplayName;

                if (doc.RootElement.TryGetProperty("objects", out var objects) && objects.ValueKind == JsonValueKind.Array)
                {
                    int count = Math.Min(scene.Objects.Count, objects.GetArrayLength());
                    for (int i = 0; i < count; i++)
                    {
                        if (objects[i].TryGetProperty("Visible", out var visible))
                            scene.Objects[i].Visible = visible.GetBoolean();
                        else if (objects[i].TryGetProperty("visible", out visible))
                            scene.Objects[i].Visible = visible.GetBoolean();

                        if (objects[i].TryGetProperty("Position", out var pos))
                            scene.Objects[i].Position = JsonSerializer.Deserialize<System.Numerics.Vector3>(pos.GetRawText(), new JsonSerializerOptions { IncludeFields = true });
                        if (objects[i].TryGetProperty("RotationDegrees", out var rot))
                            scene.Objects[i].RotationDegrees = JsonSerializer.Deserialize<System.Numerics.Vector3>(rot.GetRawText(), new JsonSerializerOptions { IncludeFields = true });
                        if (objects[i].TryGetProperty("Scale", out var scale))
                            scene.Objects[i].Scale = JsonSerializer.Deserialize<System.Numerics.Vector3>(scale.GetRawText(), new JsonSerializerOptions { IncludeFields = true });
                    }
                }

                if (doc.RootElement.TryGetProperty("skeleton", out var skeleton) && skeleton.ValueKind == JsonValueKind.Object)
                {
                    scene.Skeleton = JsonSerializer.Deserialize<SkeletonRig>(skeleton.GetRawText(), new JsonSerializerOptions { IncludeFields = true });
                }

                if (doc.RootElement.TryGetProperty("skin", out var skin) && skin.ValueKind == JsonValueKind.Array)
                {
                    int skinCount = Math.Min(scene.Objects.Count, skin.GetArrayLength());
                    for (int i = 0; i < skinCount; i++)
                    {
                        if (skin[i].TryGetProperty("boneIndices", out var boneIndices) && boneIndices.ValueKind == JsonValueKind.Array)
                            scene.Objects[i].BoneIndices = boneIndices.Deserialize<int[]>() ?? Array.Empty<int>();
                        if (skin[i].TryGetProperty("boneWeights", out var boneWeights) && boneWeights.ValueKind == JsonValueKind.Array)
                            scene.Objects[i].BoneWeights = boneWeights.Deserialize<float[]>() ?? Array.Empty<float>();
                    }
                }

                if (doc.RootElement.TryGetProperty("animations", out var animations))
                {
                    var restored = JsonSerializer.Deserialize<List<AnimationClip>>(animations.GetRawText(), new JsonSerializerOptions { IncludeFields = true });
                    if (restored != null) scene.Animations.AddRange(restored);
                }
            }
            // MTL textures are copied into in-memory bitmaps by the importer,
            // so the extracted package can be removed immediately.
            Directory.Delete(temp, true);
            return scene;
        }
        catch
        {
            try { Directory.Delete(temp, true); } catch { }
            throw;
        }
    }

    private static string SafeName(string value)
    {
        var chars = value.Select(c => char.IsLetterOrDigit(c) || c == '_' || c == '-' ? c : '_').ToArray();
        string result = new(chars);
        return string.IsNullOrWhiteSpace(result) ? "Material" : result;
    }
}
