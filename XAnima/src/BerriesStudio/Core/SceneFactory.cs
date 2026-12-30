using System.Numerics;

namespace BerriesStudio.Core;

public static class SceneFactory
{
    public static SceneData CreateStarterScene(string name = "Untitled Project")
    {
        var scene = new SceneData { DisplayName = string.IsNullOrWhiteSpace(name) ? "Untitled Project" : name };
        scene.Materials.Add(new MaterialData
        {
            Name = "Default",
            BaseColor = System.Drawing.Color.FromArgb(255, 110, 150, 195),
            Roughness = 0.58f
        });

        Vector3[] p =
        {
            new(-1,-1,-1), new(1,-1,-1), new(1,1,-1), new(-1,1,-1),
            new(-1,-1,1), new(1,-1,1), new(1,1,1), new(-1,1,1)
        };
        int[] indices =
        {
            0,2,1, 0,3,2, 4,5,6, 4,6,7,
            0,1,5, 0,5,4, 3,7,6, 3,6,2,
            0,4,7, 0,7,3, 1,2,6, 1,6,5
        };
        var vertices = new VertexData[p.Length];
        for (int i = 0; i < p.Length; i++)
            vertices[i] = new VertexData(p[i], Vector3.Normalize(p[i]), new Vector2((p[i].X + 1) * 0.5f, (p[i].Y + 1) * 0.5f));
        scene.Objects.Add(new SceneObject
        {
            Name = "Cube",
            Vertices = vertices,
            Indices = indices,
            MaterialIndex = 0
        });
        scene.RebuildNormals();
        scene.Animations.Add(new AnimationClip { Name = "Animation 01", FramesPerSecond = 30, DurationFrames = 150 });
        return scene;
    }


    public static SceneData CreateUnit01TestScene()
    {
        var scene = new SceneData { DisplayName = "UNIT_01 — Test Animation" };
        scene.Materials.Add(new MaterialData { Name = "Cobalt Suit", BaseColor = System.Drawing.Color.FromArgb(255, 35, 91, 145), Roughness = 0.52f });
        scene.Materials.Add(new MaterialData { Name = "Graphite Armor", BaseColor = System.Drawing.Color.FromArgb(255, 38, 45, 54), Roughness = 0.34f });
        scene.Materials.Add(new MaterialData { Name = "Cyan Visor", BaseColor = System.Drawing.Color.FromArgb(255, 75, 186, 218), Roughness = 0.22f });

        AddBox(scene, "UNIT_01 / Torso", Vector3.Zero, new Vector3(0, 1.48f, 0), new Vector3(0.82f, 1.12f, 0.42f), 0);
        AddBox(scene, "UNIT_01 / Chest Plate", Vector3.Zero, new Vector3(0, 1.62f, 0.225f), new Vector3(0.56f, 0.48f, 0.08f), 1);
        AddBox(scene, "UNIT_01 / Head", new Vector3(0, 2.37f, 0), Vector3.Zero, new Vector3(0.48f, 0.54f, 0.44f), 1);
        AddBox(scene, "UNIT_01 / Visor", new Vector3(0, 2.37f, 0), new Vector3(0, 0.03f, 0.228f), new Vector3(0.35f, 0.22f, 0.035f), 2);
        // Limbs are separate poseable proxy parts, with geometry offset from the joint pivot.
        AddBox(scene, "UNIT_01 / Left Arm", new Vector3(-0.49f, 1.98f, 0), new Vector3(0, -0.43f, 0), new Vector3(0.27f, 0.86f, 0.30f), 0);
        AddBox(scene, "UNIT_01 / Right Arm", new Vector3(0.49f, 1.98f, 0), new Vector3(0, -0.43f, 0), new Vector3(0.27f, 0.86f, 0.30f), 0);
        AddBox(scene, "UNIT_01 / Left Leg", new Vector3(-0.22f, 0.92f, 0), new Vector3(0, -0.48f, 0), new Vector3(0.32f, 0.96f, 0.34f), 1);
        AddBox(scene, "UNIT_01 / Right Leg", new Vector3(0.22f, 0.92f, 0), new Vector3(0, -0.48f, 0), new Vector3(0.32f, 0.96f, 0.34f), 1);
        AddBox(scene, "UNIT_01 / Left Boot", new Vector3(-0.22f, 0.08f, 0.08f), Vector3.Zero, new Vector3(0.36f, 0.18f, 0.50f), 1);
        AddBox(scene, "UNIT_01 / Right Boot", new Vector3(0.22f, 0.08f, 0.08f), Vector3.Zero, new Vector3(0.36f, 0.18f, 0.50f), 1);
        scene.RebuildNormals();

        var clip = new AnimationClip { Name = "UNIT_01 — Wave Test", FramesPerSecond = 30, DurationFrames = 90 };
        for (int i = 0; i < scene.Objects.Count; i++)
            clip.AddOrReplaceKeyframe(i, scene.Objects[i], 0);

        int rightArmIndex = scene.Objects.FindIndex(o => o.Name == "UNIT_01 / Right Arm");
        if (rightArmIndex >= 0)
        {
            var arm = scene.Objects[rightArmIndex];
            foreach (var (frame, angle) in new (int Frame, float Angle)[]
            {
                (0, 0f), (18, 82f), (30, 66f), (42, 84f), (54, 66f), (72, 0f), (90, 0f)
            })
            {
                arm.RotationDegrees = new Vector3(0, 0, angle);
                clip.AddOrReplaceKeyframe(rightArmIndex, arm, frame);
            }
            arm.RotationDegrees = Vector3.Zero;
        }

        int headIndex = scene.Objects.FindIndex(o => o.Name == "UNIT_01 / Head");
        int visorIndex = scene.Objects.FindIndex(o => o.Name == "UNIT_01 / Visor");
        foreach (int partIndex in new[] { headIndex, visorIndex }.Where(i => i >= 0))
        {
            var part = scene.Objects[partIndex];
            foreach (var (frame, angle) in new (int Frame, float Angle)[]
            {
                (0, 0f), (24, -8f), (48, 6f), (72, 0f), (90, 0f)
            })
            {
                part.RotationDegrees = new Vector3(0, angle, 0);
                clip.AddOrReplaceKeyframe(partIndex, part, frame);
            }
            part.RotationDegrees = Vector3.Zero;
        }
        scene.Animations.Add(clip);
        return scene;
    }

    private static void AddBox(SceneData scene, string name, Vector3 position, Vector3 localCenter, Vector3 size, int materialIndex)
    {
        float x = size.X * 0.5f, y = size.Y * 0.5f, z = size.Z * 0.5f;
        Vector3 c = localCenter;
        var vertices = new List<VertexData>(24);
        var indices = new List<int>(36);
        void Face(Vector3 a, Vector3 b, Vector3 d, Vector3 e)
        {
            int start = vertices.Count;
            vertices.Add(new VertexData(a, Vector3.UnitY, new Vector2(0, 1)));
            vertices.Add(new VertexData(b, Vector3.UnitY, new Vector2(1, 1)));
            vertices.Add(new VertexData(d, Vector3.UnitY, new Vector2(1, 0)));
            vertices.Add(new VertexData(e, Vector3.UnitY, new Vector2(0, 0)));
            indices.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
        }
        Face(c + new Vector3(-x, -y, z), c + new Vector3(x, -y, z), c + new Vector3(x, y, z), c + new Vector3(-x, y, z));
        Face(c + new Vector3(x, -y, -z), c + new Vector3(-x, -y, -z), c + new Vector3(-x, y, -z), c + new Vector3(x, y, -z));
        Face(c + new Vector3(x, -y, z), c + new Vector3(x, -y, -z), c + new Vector3(x, y, -z), c + new Vector3(x, y, z));
        Face(c + new Vector3(-x, -y, -z), c + new Vector3(-x, -y, z), c + new Vector3(-x, y, z), c + new Vector3(-x, y, -z));
        Face(c + new Vector3(-x, y, z), c + new Vector3(x, y, z), c + new Vector3(x, y, -z), c + new Vector3(-x, y, -z));
        Face(c + new Vector3(-x, -y, -z), c + new Vector3(x, -y, -z), c + new Vector3(x, -y, z), c + new Vector3(-x, -y, z));
        scene.Objects.Add(new SceneObject { Name = name, Vertices = vertices.ToArray(), Indices = indices.ToArray(), MaterialIndex = materialIndex, Position = position });
    }

}
