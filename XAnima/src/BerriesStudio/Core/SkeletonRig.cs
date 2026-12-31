using System.Numerics;

namespace BerriesStudio.Core;

/// <summary>
/// A simple humanoid rig for character posing inside X Anima.
/// Bone coordinates are stored in the scene's rest-pose coordinate space.
/// </summary>
public sealed class SkeletonRig
{
    public string Name { get; set; } = "Humanoid";
    public List<SkeletonBone> Bones { get; set; } = new();

    public Matrix4x4[] EvaluatePoseMatrices()
    {
        var matrices = new Matrix4x4[Bones.Count];
        for (int i = 0; i < Bones.Count; i++)
        {
            SkeletonBone bone = Bones[i];
            Matrix4x4 parent = bone.ParentIndex >= 0 && bone.ParentIndex < i
                ? matrices[bone.ParentIndex]
                : Matrix4x4.Identity;

            Vector3 headWorld = Vector3.Transform(bone.Head, parent);
            Quaternion rotation = Quaternion.CreateFromYawPitchRoll(
                bone.RotationDegrees.Y * MathF.PI / 180f,
                bone.RotationDegrees.X * MathF.PI / 180f,
                bone.RotationDegrees.Z * MathF.PI / 180f);

            // Row-vector order: inherit the parent pose, then rotate around this joint.
            Matrix4x4 aroundHead =
                Matrix4x4.CreateTranslation(-headWorld) *
                Matrix4x4.CreateFromQuaternion(rotation) *
                Matrix4x4.CreateTranslation(headWorld);
            matrices[i] = parent * aroundHead;
        }
        return matrices;
    }

    public static SkeletonRig CreateHumanoid(SceneData scene)
    {
        SceneObject[] characterObjects = GetCharacterObjects(scene);
        Vector3 min = new(float.MaxValue), max = new(float.MinValue);
        bool hasVertices = false;
        foreach (SceneObject obj in characterObjects)
        foreach (VertexData vertex in obj.Vertices)
        {
            Vector3 point = obj.TransformPoint(vertex.Position);
            min = Vector3.Min(min, point);
            max = Vector3.Max(max, point);
            hasVertices = true;
        }

        if (!hasVertices)
            throw new InvalidOperationException("Сначала загрузи персонажа с геометрией.");

        // X Anima is Y-up. X is left/right, Z is front/back.
        float height = Math.Max(max.Y - min.Y, 0.1f);
        float width = Math.Max(max.X - min.X, height * 0.28f);
        float depth = Math.Max(max.Z - min.Z, height * 0.12f);
        float cx = (min.X + max.X) * 0.5f;
        float cz = (min.Z + max.Z) * 0.5f;
        float y(float ratio) => min.Y + height * ratio;
        float x(float ratio) => width * ratio;

        var rig = new SkeletonRig { Name = "Scientist Humanoid Rig" };
        void Add(string name, int parent, Vector3 head, Vector3 tail, bool deform = true)
        {
            rig.Bones.Add(new SkeletonBone
            {
                Name = name,
                ParentIndex = parent,
                Head = head,
                Tail = tail,
                Deform = deform
            });
        }

        Vector3 center(float yy) => new(cx, yy, cz);
        Add("Root", -1, center(min.Y), center(y(0.12f)), false);
        Add("Pelvis", 0, center(y(0.44f)), center(y(0.56f)));
        Add("Spine_Low", 1, center(y(0.56f)), center(y(0.64f)));
        Add("Spine", 2, center(y(0.64f)), center(y(0.71f)));
        Add("Chest", 3, center(y(0.71f)), center(y(0.80f)));
        Add("Neck", 4, center(y(0.80f)), center(y(0.88f)));
        Add("Head", 5, center(y(0.88f)), center(y(0.99f)));

        for (int sideIndex = 0; sideIndex < 2; sideIndex++)
        {
            string side = sideIndex == 0 ? "L" : "R";
            float sign = sideIndex == 0 ? -1f : 1f;
            float shoulderX = cx + sign * x(0.20f);
            float elbowX = cx + sign * x(0.31f);
            float wristX = cx + sign * x(0.41f);
            float palmX = cx + sign * x(0.45f);
            float shoulderY = y(0.79f);
            float elbowY = y(0.67f);
            float wristY = y(0.56f);
            float palmY = y(0.53f);

            int clavicle = rig.Bones.Count;
            Add("Clavicle." + side, 4, center(shoulderY), new Vector3(shoulderX, shoulderY, cz), false);
            int upperArm = rig.Bones.Count;
            Add("UpperArm." + side, clavicle,
                new Vector3(shoulderX, shoulderY, cz),
                new Vector3(elbowX, elbowY, cz));
            int forearm = rig.Bones.Count;
            Add("Forearm." + side, upperArm,
                new Vector3(elbowX, elbowY, cz),
                new Vector3(wristX, wristY, cz));
            Add("Hand." + side, forearm,
                new Vector3(wristX, wristY, cz),
                new Vector3(palmX, palmY, cz + depth * 0.035f));

            float hipX = cx + sign * x(0.12f);
            float kneeX = cx + sign * x(0.13f);
            float ankleX = cx + sign * x(0.14f);
            int thigh = rig.Bones.Count;
            Add("Thigh." + side, 1,
                new Vector3(hipX, y(0.50f), cz),
                new Vector3(kneeX, y(0.29f), cz));
            int shin = rig.Bones.Count;
            Add("Shin." + side, thigh,
                new Vector3(kneeX, y(0.29f), cz),
                new Vector3(ankleX, y(0.085f), cz));
            Add("Foot." + side, shin,
                new Vector3(ankleX, y(0.085f), cz),
                new Vector3(ankleX, y(0.045f), cz + depth * 0.20f));
        }

        return rig;
    }

    /// <summary>
    /// Creates four normalized influences per vertex using nearby bone segments.
    /// This is a starting bind; bone positions can be corrected and the mesh rebound.
    /// </summary>
    public static int AutoBind(SceneData scene)
    {
        SkeletonRig? rig = scene.Skeleton;
        if (rig == null || rig.Bones.Count == 0)
            throw new InvalidOperationException("Сначала создай скелет.");

        var deformBones = rig.Bones
            .Select((bone, index) => (bone, index))
            .Where(x => x.bone.Deform && (x.bone.Tail - x.bone.Head).LengthSquared() > 1e-10f)
            .ToArray();
        if (deformBones.Length == 0)
            throw new InvalidOperationException("В скелете нет деформирующих костей.");

        int boundVertices = 0;
        SceneObject[] characterObjects = GetCharacterObjects(scene);
        var characterSet = new HashSet<SceneObject>(characterObjects);
        float radius = Math.Max(EstimateCharacterHeight(characterObjects) * 0.10f, 0.04f);
        foreach (SceneObject obj in scene.Objects)
        {
            int count = obj.Vertices.Length;
            obj.BoneIndices = new int[count * 4];
            obj.BoneWeights = new float[count * 4];
            if (!characterSet.Contains(obj)) continue;

            var weights = new float[4];
            for (int vertexIndex = 0; vertexIndex < count; vertexIndex++)
            {
                Vector3 point = obj.TransformPoint(obj.Vertices[vertexIndex].Position);
                var nearest = deformBones
                    .Select(x => (x.index, distance: DistanceToSegment(point, x.bone.Head, x.bone.Tail)))
                    .OrderBy(x => x.distance)
                    .Take(4)
                    .ToArray();

                float total = 0f;
                Array.Clear(weights);
                for (int slot = 0; slot < nearest.Length; slot++)
                {
                    float d = nearest[slot].distance;
                    float normalized = d / radius;
                    float weight = 1f / (0.03f + normalized * normalized);
                    weights[slot] = weight;
                    total += weight;
                }

                if (total <= 1e-8f)
                {
                    obj.BoneIndices[vertexIndex * 4] = nearest[0].index;
                    obj.BoneWeights[vertexIndex * 4] = 1f;
                    continue;
                }

                for (int slot = 0; slot < nearest.Length; slot++)
                {
                    int offset = vertexIndex * 4 + slot;
                    obj.BoneIndices[offset] = nearest[slot].index;
                    obj.BoneWeights[offset] = weights[slot] / total;
                }
                boundVertices++;
            }
        }
        return boundVertices;
    }

    public static AnimationClip CreateArmWaveClip(SceneData scene)
    {
        if (scene.Skeleton == null) throw new InvalidOperationException("Сначала создай скелет.");
        var rig = scene.Skeleton;
        int upper = rig.Bones.FindIndex(b => b.Name == "UpperArm.R");
        int forearm = rig.Bones.FindIndex(b => b.Name == "Forearm.R");
        int hand = rig.Bones.FindIndex(b => b.Name == "Hand.R");
        if (upper < 0 || forearm < 0 || hand < 0)
            throw new InvalidOperationException("В скелете не найдена правая рука.");

        var clip = new AnimationClip
        {
            Name = "Wave — поднять руку",
            FramesPerSecond = 24,
            DurationFrames = 72
        };

        foreach (var boneIndex in new[] { upper, forearm, hand })
        {
            rig.Bones[boneIndex].RotationDegrees = Vector3.Zero;
            clip.AddOrReplaceBoneKeyframe(boneIndex, rig.Bones[boneIndex], 0);
        }

        void Key(int frame, float upperZ, float forearmZ, float handX)
        {
            // In X Anima's Y-up coordinates, the arm is raised in the XY plane around Z.
            rig.Bones[upper].RotationDegrees = new Vector3(0, 0, upperZ);
            rig.Bones[forearm].RotationDegrees = new Vector3(0, 0, forearmZ);
            rig.Bones[hand].RotationDegrees = new Vector3(handX, 0, 0);
            clip.AddOrReplaceBoneKeyframe(upper, rig.Bones[upper], frame);
            clip.AddOrReplaceBoneKeyframe(forearm, rig.Bones[forearm], frame);
            clip.AddOrReplaceBoneKeyframe(hand, rig.Bones[hand], frame);
        }

        Key(12, 78, 16, 0);
        Key(18, 78, 16, 0);
        Key(24, 78, 16, 20);
        Key(30, 78, 16, -20);
        Key(36, 78, 16, 20);
        Key(42, 78, 16, -20);
        Key(48, 78, 16, 0);
        Key(60, 42, 8, 0);
        Key(72, 0, 0, 0);

        rig.Bones[upper].RotationDegrees = Vector3.Zero;
        rig.Bones[forearm].RotationDegrees = Vector3.Zero;
        rig.Bones[hand].RotationDegrees = Vector3.Zero;
        return clip;
    }

    public static Vector3 DeformPosition(SceneObject obj, int vertexIndex, Vector3 worldPosition, Matrix4x4[] poseMatrices)
    {
        int start = vertexIndex * 4;
        if (obj.BoneIndices.Length < start + 4 || obj.BoneWeights.Length < start + 4)
            return worldPosition;

        Vector3 result = Vector3.Zero;
        float total = 0f;
        for (int slot = 0; slot < 4; slot++)
        {
            int boneIndex = obj.BoneIndices[start + slot];
            float weight = obj.BoneWeights[start + slot];
            if (weight <= 0f || boneIndex < 0 || boneIndex >= poseMatrices.Length) continue;
            result += Vector3.Transform(worldPosition, poseMatrices[boneIndex]) * weight;
            total += weight;
        }
        return total > 1e-6f ? result / total : worldPosition;
    }

    public static Vector3 DeformNormal(SceneObject obj, int vertexIndex, Vector3 worldNormal, Matrix4x4[] poseMatrices)
    {
        int start = vertexIndex * 4;
        if (obj.BoneIndices.Length < start + 4 || obj.BoneWeights.Length < start + 4)
            return worldNormal;

        Vector3 result = Vector3.Zero;
        float total = 0f;
        for (int slot = 0; slot < 4; slot++)
        {
            int boneIndex = obj.BoneIndices[start + slot];
            float weight = obj.BoneWeights[start + slot];
            if (weight <= 0f || boneIndex < 0 || boneIndex >= poseMatrices.Length) continue;
            Matrix4x4 matrix = poseMatrices[boneIndex];
            if (!Matrix4x4.Invert(matrix, out Matrix4x4 inverse)) continue;
            Vector3 normal = Vector3.TransformNormal(worldNormal, Matrix4x4.Transpose(inverse));
            result += normal * weight;
            total += weight;
        }
        if (total <= 1e-6f) return worldNormal;
        result /= total;
        return result.LengthSquared() > 1e-10f ? Vector3.Normalize(result) : worldNormal;
    }

    public static string[] HideGroundSurfaces(SceneData scene)
    {
        var characterObjects = new HashSet<SceneObject>(GetCharacterObjects(scene));
        var hidden = new List<string>();
        foreach (SceneObject obj in scene.Objects)
        {
            if (!obj.Visible || obj.Vertices.Length == 0 || characterObjects.Contains(obj))
                continue;
            obj.Visible = false;
            hidden.Add(obj.Name);
        }
        return hidden.ToArray();
    }

    private static SceneObject[] GetCharacterObjects(SceneData scene)
    {
        var candidates = scene.Objects.Where(o => o.Visible && o.Vertices.Length > 0).ToArray();
        if (candidates.Length <= 1) return candidates;

        var bounds = candidates.Select(obj =>
        {
            Vector3 min = new(float.MaxValue), max = new(float.MinValue);
            foreach (VertexData vertex in obj.Vertices)
            {
                Vector3 point = obj.TransformPoint(vertex.Position);
                min = Vector3.Min(min, point);
                max = Vector3.Max(max, point);
            }
            Vector3 size = max - min;
            return (obj, size);
        }).ToArray();

        // Rust/Blender imports sometimes contain a large zero-thickness ground plane.
        // Do not let it define the character height or receive skin weights.
        return bounds
            .Where(x =>
            {
                float planar = Math.Max(x.size.X, x.size.Z);
                bool flatLargeSurface = x.size.Y <= Math.Max(0.004f, planar * 0.002f)
                    && planar > 0.75f * bounds.Where(b => b.size.Y > 0.02f).Select(b => b.size.Y).DefaultIfEmpty(1f).Max();
                return !flatLargeSurface;
            })
            .Select(x => x.obj)
            .ToArray();
    }

    private static float EstimateCharacterHeight(IEnumerable<SceneObject> objects)
    {
        float minY = float.MaxValue, maxY = float.MinValue;
        foreach (SceneObject obj in objects)
        foreach (VertexData vertex in obj.Vertices)
        {
            float y = obj.TransformPoint(vertex.Position).Y;
            minY = Math.Min(minY, y);
            maxY = Math.Max(maxY, y);
        }
        return maxY > minY ? maxY - minY : 1f;
    }

    public static float DistanceToSegment(Vector3 point, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float lengthSquared = ab.LengthSquared();
        if (lengthSquared < 1e-10f) return Vector3.Distance(point, a);
        float t = Math.Clamp(Vector3.Dot(point - a, ab) / lengthSquared, 0f, 1f);
        return Vector3.Distance(point, a + ab * t);
    }
}

public sealed class SkeletonBone
{
    public string Name { get; set; } = "Bone";
    public int ParentIndex { get; set; } = -1;
    public Vector3 Head { get; set; }
    public Vector3 Tail { get; set; }
    public Vector3 RotationDegrees { get; set; }
    public bool Deform { get; set; } = true;
}
