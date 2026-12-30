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
}
