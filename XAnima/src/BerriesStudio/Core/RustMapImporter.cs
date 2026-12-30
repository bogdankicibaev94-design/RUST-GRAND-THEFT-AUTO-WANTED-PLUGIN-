using System.Buffers.Binary;
using System.Drawing;
using System.Drawing.Imaging;
using System.Numerics;
using System.Runtime.InteropServices;
using K4os.Compression.LZ4.Legacy;

namespace BerriesStudio.Core;

public static class RustMapImporter
{
    private const int PreviewSide = 129;
    private const int TextureSide = 512;
    private static readonly Color[] Palette =
    {
        Color.FromArgb(130,108,75), Color.FromArgb(215,225,228), Color.FromArgb(200,178,105),
        Color.FromArgb(115,105,98), Color.FromArgb(95,135,65), Color.FromArgb(55,90,45),
        Color.FromArgb(150,140,130), Color.FromArgb(125,118,108)
    };

    public static SceneData Import(string path)
    {
        string fullPath = Path.GetFullPath(path);
        byte[] file = File.ReadAllBytes(fullPath);
        if (file.Length < 13) throw new InvalidDataException("Файл слишком короткий и не похож на карту Rust.");
        int version = BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(0, 4));
        if (version < 1 || version > 10)
            throw new NotSupportedException($"Версия сериализации карты Rust {version} не поддерживается (максимум 10).");

        byte[] worldBytes;
        using (var compressed = new MemoryStream(file, 12, file.Length - 12, false))
        using (var decoder = LZ4Legacy.Decode(compressed))
        using (var output = new MemoryStream())
        {
            decoder.CopyTo(output);
            worldBytes = output.ToArray();
        }

        WorldData world = ParseWorld(worldBytes);
        if (world.MapSize <= 0) throw new InvalidDataException("В файле карты не найден размер мира.");
        if (!world.Layers.TryGetValue("terrain", out byte[]? terrainBytes))
            throw new InvalidDataException("В файле карты отсутствует слой terrain.");

        ushort[] heights = DecodeUShortLayer(terrainBytes, "terrain", out int heightSide);
        ushort minHeight = heights.Min(), maxHeight = heights.Max();
        byte[]? splat = world.Layers.GetValueOrDefault("splat");
        int splatSide = splat == null ? 0 : GetPlaneSide(splat.Length, 8, "splat");
        int[]? topology = DecodeIntLayer(world.Layers.GetValueOrDefault("topology"), out int topologySide);
        ushort[]? water = null;
        int waterSide = 0;
        if (world.Layers.TryGetValue("water", out byte[]? waterBytes))
            water = DecodeUShortLayer(waterBytes, "water", out waterSide);

        var scene = new SceneData
        {
            SourcePath = fullPath,
            DisplayName = $"Rust Map — {Path.GetFileNameWithoutExtension(fullPath)} ({world.MapSize}m)"
        };
        scene.Materials.Add(new MaterialData
        {
            Name = "Rust Terrain", BaseColor = Color.White, Roughness = 0.92f,
            Texture = BuildTerrainTexture(heights, heightSide, minHeight, maxHeight, splat, splatSide, topology, topologySide, water, waterSide),
            TexturePath = fullPath + "#terrain", UseTexture = true
        });
        scene.Materials.Add(new MaterialData { Name = "Roads", BaseColor = Color.FromArgb(255,68,61,52), Roughness = 1f, UseTexture = false });
        scene.Materials.Add(new MaterialData { Name = "Railways", BaseColor = Color.FromArgb(255,92,83,77), Roughness = 1f, UseTexture = false });
        scene.Materials.Add(new MaterialData { Name = "Rivers", BaseColor = Color.FromArgb(255,43,112,160), Roughness = 0.35f, UseTexture = false });
        scene.Materials.Add(new MaterialData { Name = "Monument markers", BaseColor = Color.FromArgb(255,240,156,58), Roughness = 0.8f, UseTexture = false });

        scene.Objects.Add(BuildTerrain(heights, heightSide, minHeight, maxHeight, world.MapSize));
        AddPathObjects(scene, world.Paths, heights, heightSide, minHeight, maxHeight, world.MapSize);
        AddPrefabMarkers(scene, world.Prefabs, heights, heightSide, minHeight, maxHeight, world.MapSize);
        scene.Animations.Add(new AnimationClip { Name = "Scene", FramesPerSecond = 30, DurationFrames = 150 });
        scene.RebuildNormals();
        return scene;
    }

    private static SceneObject BuildTerrain(ushort[] heights, int side, ushort min, ushort max, int mapSize)
    {
        int grid = Math.Min(PreviewSide, side);
        float range = Math.Max(1f, max - min);
        float half = mapSize * 0.5f, step = mapSize / (float)(grid - 1);
        var vertices = new VertexData[grid * grid];
        for (int z = 0; z < grid; z++)
        for (int x = 0; x < grid; x++)
        {
            int sx = (int)Math.Round(x * (side - 1d) / (grid - 1));
            int sz = (int)Math.Round(z * (side - 1d) / (grid - 1));
            float y = (heights[sz * side + sx] - min) / range * 95f;
            vertices[z * grid + x] = new VertexData(
                new Vector3(-half + x * step, y, half - z * step), Vector3.UnitY,
                new Vector2(x / (float)(grid - 1), z / (float)(grid - 1)));
        }

        var indices = new int[(grid - 1) * (grid - 1) * 6];
        int at = 0;
        for (int z = 0; z < grid - 1; z++)
        for (int x = 0; x < grid - 1; x++)
        {
            int a = z * grid + x, b = a + 1, c = a + grid, d = c + 1;
            indices[at++] = a; indices[at++] = b; indices[at++] = c;
            indices[at++] = b; indices[at++] = d; indices[at++] = c;
        }
        return new SceneObject { Name = "Rust Terrain", Vertices = vertices, Indices = indices, MaterialIndex = 0 };
    }

    private static Bitmap BuildTerrainTexture(
        ushort[] heights, int heightSide, ushort minHeight, ushort maxHeight,
        byte[]? splat, int splatSide, int[]? topology, int topologySide, ushort[]? water, int waterSide)
    {
        var bitmap = new Bitmap(TextureSide, TextureSide, PixelFormat.Format32bppArgb);
        var pixels = new int[TextureSide * TextureSide];
        float range = Math.Max(1f, maxHeight - minHeight);
        for (int y = 0; y < TextureSide; y++)
        for (int x = 0; x < TextureSide; x++)
        {
            int r = 95, g = 112, b = 76;
            if (splat != null && splatSide > 0)
            {
                int si = MapIndex(x, y, TextureSide, splatSide), plane = splatSide * splatSide;
                float total = 0, cr = 0, cg = 0, cb = 0;
                for (int layer = 0; layer < 8; layer++)
                {
                    float weight = splat[layer * plane + si];
                    total += weight; cr += Palette[layer].R * weight;
                    cg += Palette[layer].G * weight; cb += Palette[layer].B * weight;
                }
                if (total > 0.1f) { r = (int)(cr / total); g = (int)(cg / total); b = (int)(cb / total); }
            }
            else
            {
                int hi = MapIndex(x, y, TextureSide, heightSide);
                float h = (heights[hi] - minHeight) / range;
                r = (int)(70 + h * 80); g = (int)(88 + h * 88); b = (int)(58 + h * 58);
            }

            bool ocean = topology != null && topologySide > 0
                && (topology[MapIndex(x, y, TextureSide, topologySide)] & 128) != 0;
            bool freshWater = water != null && waterSide > 0
                && water[MapIndex(x, y, TextureSide, waterSide)] > 0 && !ocean;
            if (ocean) { r = 11; g = 58; b = 74; }
            else if (freshWater) { r = 25; g = 90; b = 140; }
            else
            {
                int hX = (int)Math.Round(x * (heightSide - 1d) / (TextureSide - 1));
                int hY = (int)Math.Round(y * (heightSide - 1d) / (TextureSide - 1));
                int left = heights[hY * heightSide + Math.Max(0, hX - 1)];
                int right = heights[hY * heightSide + Math.Min(heightSide - 1, hX + 1)];
                float shade = Math.Clamp(0.9f + (left - right) / range * 1.8f, 0.68f, 1.12f);
                r = (int)Math.Clamp(r * shade, 0, 255);
                g = (int)Math.Clamp(g * shade, 0, 255);
                b = (int)Math.Clamp(b * shade, 0, 255);
            }
            pixels[y * TextureSide + x] = unchecked((int)0xFF000000) | (r << 16) | (g << 8) | b;
        }

        var data = bitmap.LockBits(new Rectangle(0, 0, TextureSide, TextureSide), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        try { Marshal.Copy(pixels, 0, data.Scan0, pixels.Length); }
        finally { bitmap.UnlockBits(data); }
        return bitmap;
    }

    private static void AddPathObjects(SceneData scene, List<MapPath> paths, ushort[] heights, int heightSide, ushort min, ushort max, int mapSize)
    {
        AddGroup("Roads", 1, p => !Starts(p.Name, "river", "rail", "powerline"));
        AddGroup("Railways", 2, p => p.Name.StartsWith("rail", StringComparison.OrdinalIgnoreCase));
        AddGroup("Rivers", 3, p => p.Name.StartsWith("river", StringComparison.OrdinalIgnoreCase));

        void AddGroup(string name, int material, Func<MapPath, bool> filter)
        {
            var vertices = new List<VertexData>();
            var indices = new List<int>();
            foreach (var path in paths.Where(filter))
            {
                if (path.Nodes.Count < 2) continue;
                float width = Math.Clamp(path.Width, 1.5f, 45f);
                for (int i = 0; i + 1 < path.Nodes.Count; i++)
                {
                    Vector3 a = path.Nodes[i], b = path.Nodes[i + 1];
                    float dx = b.X - a.X, dz = b.Z - a.Z;
                    float length = MathF.Sqrt(dx * dx + dz * dz);
                    if (length < 0.1f) continue;
                    Vector3 side = new(-dz / length * width * 0.5f, 0, dx / length * width * 0.5f);
                    float offset = material == 3 ? 0.2f : 0.35f;
                    Vector3 al = a + side, ar = a - side, bl = b + side, br = b - side;
                    al.Y = ar.Y = SampleWorldHeight(heights, heightSide, min, max, mapSize, a.X, a.Z) + offset;
                    bl.Y = br.Y = SampleWorldHeight(heights, heightSide, min, max, mapSize, b.X, b.Z) + offset;
                    int start = vertices.Count;
                    vertices.Add(new VertexData(al, Vector3.UnitY, new Vector2(0, 0)));
                    vertices.Add(new VertexData(ar, Vector3.UnitY, new Vector2(1, 0)));
                    vertices.Add(new VertexData(bl, Vector3.UnitY, new Vector2(0, 1)));
                    vertices.Add(new VertexData(br, Vector3.UnitY, new Vector2(1, 1)));
                    indices.AddRange(new[] { start, start + 2, start + 1, start + 1, start + 2, start + 3 });
                }
            }
            if (indices.Count > 0)
                scene.Objects.Add(new SceneObject { Name = name, Vertices = vertices.ToArray(), Indices = indices.ToArray(), MaterialIndex = material });
        }
    }

    private static bool Starts(string value, params string[] prefixes) =>
        prefixes.Any(p => value.StartsWith(p, StringComparison.OrdinalIgnoreCase));

    private static void AddPrefabMarkers(SceneData scene, List<MapPrefab> prefabs, ushort[] heights, int side, ushort min, ushort max, int mapSize)
    {
        var selected = prefabs.Where(p =>
            p.Category.Contains("monument", StringComparison.OrdinalIgnoreCase)
            || p.Category.Contains("dungeon", StringComparison.OrdinalIgnoreCase)
            || p.Category.Contains("oilrig", StringComparison.OrdinalIgnoreCase)
            || p.Category.Contains("harbor", StringComparison.OrdinalIgnoreCase)
            || p.Category.Contains("launchsite", StringComparison.OrdinalIgnoreCase))
            .Take(800).ToArray();
        if (selected.Length == 0) return;

        var vertices = new List<VertexData>(selected.Length * 5);
        var indices = new List<int>(selected.Length * 18);
        foreach (var prefab in selected)
        {
            float x = prefab.Position.X, z = prefab.Position.Z;
            float y = SampleWorldHeight(heights, side, min, max, mapSize, x, z);
            float radius = 4.5f;
            Vector3[] points =
            {
                new(x-radius,y+0.35f,z-radius), new(x+radius,y+0.35f,z-radius),
                new(x+radius,y+0.35f,z+radius), new(x-radius,y+0.35f,z+radius),
                new(x,y+13f,z)
            };
            int start = vertices.Count;
            foreach (var point in points) vertices.Add(new VertexData(point, Vector3.UnitY, Vector2.Zero));
            for (int i = 0; i < 4; i++)
            {
                int next = (i + 1) % 4;
                indices.Add(start + i); indices.Add(start + 4); indices.Add(start + next);
            }
            indices.Add(start); indices.Add(start + 2); indices.Add(start + 1);
            indices.Add(start); indices.Add(start + 3); indices.Add(start + 2);
        }
        scene.Objects.Add(new SceneObject
        {
            Name = $"Rust prefab markers ({selected.Length})",
            Vertices = vertices.ToArray(), Indices = indices.ToArray(), MaterialIndex = 4
        });
    }

    private static float SampleWorldHeight(ushort[] heights, int side, ushort min, ushort max, int mapSize, float x, float z)
    {
        float half = mapSize * 0.5f;
        int sx = Math.Clamp((int)Math.Round((x + half) / mapSize * (side - 1)), 0, side - 1);
        int sz = Math.Clamp((int)Math.Round((half - z) / mapSize * (side - 1)), 0, side - 1);
        return (heights[sz * side + sx] - min) / (float)Math.Max(1, max - min) * 95f;
    }

    private static int MapIndex(int x, int y, int outputSide, int inputSide)
    {
        int sx = (int)Math.Round(x * (inputSide - 1d) / (outputSide - 1));
        int sy = (int)Math.Round(y * (inputSide - 1d) / (outputSide - 1));
        return sy * inputSide + sx;
    }

    private static ushort[] DecodeUShortLayer(byte[] data, string name, out int side)
    {
        if (data.Length < 8 || data.Length % 2 != 0) throw new InvalidDataException($"Слой {name} имеет неверный размер.");
        int count = data.Length / 2;
        side = (int)Math.Sqrt(count);
        if (side * side != count) throw new InvalidDataException($"Слой {name} не является квадратной картой.");
        var result = new ushort[count];
        for (int i = 0; i < count; i++) result[i] = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(i * 2, 2));
        return result;
    }

    private static int[]? DecodeIntLayer(byte[]? data, out int side)
    {
        side = 0;
        if (data == null || data.Length == 0 || data.Length % 4 != 0) return null;
        int count = data.Length / 4;
        side = (int)Math.Sqrt(count);
        if (side * side != count) { side = 0; return null; }
        var result = new int[count];
        for (int i = 0; i < count; i++) result[i] = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(i * 4, 4));
        return result;
    }

    private static int GetPlaneSide(int length, int planes, string name)
    {
        if (length % planes != 0) throw new InvalidDataException($"Слой {name} имеет неверный размер.");
        int count = length / planes, side = (int)Math.Sqrt(count);
        if (side * side != count) throw new InvalidDataException($"Слой {name} не имеет квадратной структуры.");
        return side;
    }

    private static WorldData ParseWorld(byte[] bytes)
    {
        var world = new WorldData();
        var reader = new ProtoReader(bytes);
        while (reader.TryReadTag(out int field, out int wire))
        {
            if (field == 1 && wire == 0) world.MapSize = checked((int)reader.ReadVarint());
            else if (field == 2 && wire == 2) ParseMapLayer(reader.ReadBytes(), world.Layers);
            else if (field == 3 && wire == 2) world.Prefabs.Add(ParsePrefab(reader.ReadBytes()));
            else if (field == 4 && wire == 2) world.Paths.Add(ParsePath(reader.ReadBytes()));
            else reader.Skip(wire);
        }
        return world;
    }

    private static void ParseMapLayer(byte[] bytes, Dictionary<string, byte[]> layers)
    {
        string name = "";
        byte[]? data = null;
        var reader = new ProtoReader(bytes);
        while (reader.TryReadTag(out int field, out int wire))
        {
            if (field == 1 && wire == 2) name = reader.ReadString();
            else if (field == 2 && wire == 2) data = reader.ReadBytes();
            else reader.Skip(wire);
        }
        if (!string.IsNullOrWhiteSpace(name) && data != null) layers[name] = data;
    }

    private static MapPath ParsePath(byte[] bytes)
    {
        var path = new MapPath();
        var reader = new ProtoReader(bytes);
        while (reader.TryReadTag(out int field, out int wire))
        {
            if (field == 1 && wire == 2) path.Name = reader.ReadString();
            else if (field == 5 && wire == 5) path.Width = Math.Clamp(reader.ReadSingle(), 1f, 100f);
            else if (field == 15 && wire == 2) path.Nodes.Add(ParseVector(reader.ReadBytes()));
            else reader.Skip(wire);
        }
        return path;
    }

    private static MapPrefab ParsePrefab(byte[] bytes)
    {
        var prefab = new MapPrefab();
        var reader = new ProtoReader(bytes);
        while (reader.TryReadTag(out int field, out int wire))
        {
            if (field == 1 && wire == 2) prefab.Category = reader.ReadString();
            else if (field == 2 && wire == 0) prefab.Id = reader.ReadVarint();
            else if (field == 3 && wire == 2) prefab.Position = ParseVector(reader.ReadBytes());
            else reader.Skip(wire);
        }
        return prefab;
    }

    private static Vector3 ParseVector(byte[] bytes)
    {
        float x = 0, y = 0, z = 0;
        var reader = new ProtoReader(bytes);
        while (reader.TryReadTag(out int field, out int wire))
        {
            if (wire == 5)
            {
                float value = reader.ReadSingle();
                if (field == 1) x = value; else if (field == 2) y = value; else if (field == 3) z = value;
            }
            else reader.Skip(wire);
        }
        return new Vector3(x, y, z);
    }

    private sealed class WorldData
    {
        public int MapSize { get; set; }
        public Dictionary<string, byte[]> Layers { get; } = new(StringComparer.OrdinalIgnoreCase);
        public List<MapPrefab> Prefabs { get; } = new();
        public List<MapPath> Paths { get; } = new();
    }
    private sealed class MapPrefab
    {
        public ulong Id { get; set; }
        public string Category { get; set; } = "";
        public Vector3 Position { get; set; }
    }
    private sealed class MapPath
    {
        public string Name { get; set; } = "";
        public float Width { get; set; } = 8f;
        public List<Vector3> Nodes { get; } = new();
    }

    private sealed class ProtoReader
    {
        private readonly byte[] _data;
        private int _position;
        public ProtoReader(byte[] data) => _data = data;

        public bool TryReadTag(out int field, out int wire)
        {
            if (_position >= _data.Length) { field = 0; wire = 0; return false; }
            ulong tag = ReadVarint();
            field = checked((int)(tag >> 3)); wire = (int)(tag & 7);
            if (field <= 0) throw new InvalidDataException("Некорректный protobuf tag.");
            return true;
        }

        public ulong ReadVarint()
        {
            ulong value = 0;
            for (int shift = 0; shift < 64; shift += 7)
            {
                if (_position >= _data.Length) throw new EndOfStreamException("Оборвано protobuf-значение.");
                byte b = _data[_position++];
                value |= (ulong)(b & 0x7F) << shift;
                if ((b & 0x80) == 0) return value;
            }
            throw new InvalidDataException("Слишком длинное protobuf varint.");
        }

        public byte[] ReadBytes()
        {
            ulong rawLength = ReadVarint();
            if (rawLength > int.MaxValue) throw new InvalidDataException("Слишком большое protobuf-поле.");
            int length = (int)rawLength; Ensure(length);
            byte[] result = _data.AsSpan(_position, length).ToArray();
            _position += length; return result;
        }

        public string ReadString() => System.Text.Encoding.UTF8.GetString(ReadBytes());

        public float ReadSingle()
        {
            Ensure(4);
            float value = BitConverter.ToSingle(_data, _position);
            _position += 4; return value;
        }

        public void Skip(int wire)
        {
            switch (wire)
            {
                case 0: _ = ReadVarint(); break;
                case 1: Ensure(8); _position += 8; break;
                case 2:
                    ulong rawLength = ReadVarint();
                    if (rawLength > int.MaxValue) throw new InvalidDataException("Слишком большое protobuf-поле.");
                    int length = (int)rawLength; Ensure(length); _position += length; break;
                case 5: Ensure(4); _position += 4; break;
                default: throw new InvalidDataException($"Неподдерживаемый protobuf wire type: {wire}.");
            }
        }

        private void Ensure(int count)
        {
            if (count < 0 || count > _data.Length - _position)
                throw new EndOfStreamException("Protobuf-поле выходит за границы данных.");
        }
    }
}
