using System.Numerics;

namespace BerriesStudio.Core;

public sealed class AnimationClip
{
    public string Name { get; set; } = "Animation 01";
    public int FramesPerSecond { get; set; } = 30;
    public int DurationFrames { get; set; } = 150;
    public List<AnimationTrack> Tracks { get; set; } = new();

    public AnimationTrack GetOrCreateTrack(int objectIndex, string objectName)
    {
        var track = Tracks.FirstOrDefault(t => t.ObjectIndex == objectIndex);
        if (track != null) return track;
        track = new AnimationTrack { ObjectIndex = objectIndex, ObjectName = objectName };
        Tracks.Add(track);
        return track;
    }

    public void AddOrReplaceKeyframe(int objectIndex, SceneObject sceneObject, int frame)
    {
        var track = GetOrCreateTrack(objectIndex, sceneObject.Name);
        var key = new TransformKeyframe
        {
            Frame = Math.Clamp(frame, 0, Math.Max(1, DurationFrames)),
            Position = sceneObject.Position,
            RotationDegrees = sceneObject.RotationDegrees,
            Scale = sceneObject.Scale
        };
        var existing = track.Keyframes.FindIndex(k => k.Frame == key.Frame);
        if (existing >= 0) track.Keyframes[existing] = key;
        else track.Keyframes.Add(key);
        track.Keyframes.Sort((a, b) => a.Frame.CompareTo(b.Frame));
    }

    public bool RemoveKeyframe(int objectIndex, int frame)
    {
        var track = Tracks.FirstOrDefault(t => t.ObjectIndex == objectIndex);
        if (track == null) return false;
        int removed = track.Keyframes.RemoveAll(k => k.Frame == frame);
        if (track.Keyframes.Count == 0) Tracks.Remove(track);
        return removed > 0;
    }

    public bool HasKeyframe(int objectIndex, int frame) =>
        Tracks.Any(t => t.ObjectIndex == objectIndex && t.Keyframes.Any(k => k.Frame == frame));

    public void Apply(SceneData scene, int frame)
    {
        int current = Math.Clamp(frame, 0, Math.Max(1, DurationFrames));
        foreach (var track in Tracks)
        {
            if (track.ObjectIndex < 0 || track.ObjectIndex >= scene.Objects.Count || track.Keyframes.Count == 0)
                continue;

            var obj = scene.Objects[track.ObjectIndex];
            var keys = track.Keyframes.OrderBy(k => k.Frame).ToArray();
            if (current <= keys[0].Frame)
            {
                CopyTransform(keys[0], obj);
                continue;
            }
            if (current >= keys[^1].Frame)
            {
                CopyTransform(keys[^1], obj);
                continue;
            }

            int right = Array.FindIndex(keys, k => k.Frame >= current);
            if (right <= 0) { CopyTransform(keys[0], obj); continue; }
            var a = keys[right - 1];
            var b = keys[right];
            float t = (current - a.Frame) / (float)Math.Max(1, b.Frame - a.Frame);
            obj.Position = Vector3.Lerp(a.Position, b.Position, t);
            obj.RotationDegrees = Vector3.Lerp(a.RotationDegrees, b.RotationDegrees, t);
            obj.Scale = Vector3.Lerp(a.Scale, b.Scale, t);
        }
    }

    private static void CopyTransform(TransformKeyframe key, SceneObject obj)
    {
        obj.Position = key.Position;
        obj.RotationDegrees = key.RotationDegrees;
        obj.Scale = key.Scale;
    }
}

public sealed class AnimationTrack
{
    public int ObjectIndex { get; set; }
    public string ObjectName { get; set; } = "Object";
    public List<TransformKeyframe> Keyframes { get; set; } = new();
}

public sealed class TransformKeyframe
{
    public int Frame { get; set; }
    public Vector3 Position { get; set; }
    public Vector3 RotationDegrees { get; set; }
    public Vector3 Scale { get; set; } = Vector3.One;
}
