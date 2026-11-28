using System;
using UnityEngine;

namespace GnomesDay
{
    // Authored motion for Rowan's articulated parts, baked from ArtSource/Animation/Rowan_Anim_v01.blend
    // (see ArtSource/Animation/scripts/motion.py). The procedural traversal code samples these clips as the
    // base pose and keeps its own physical layers (foot planting, wall holds, springs, ragdoll) on top.
    public enum RowanChannel { Body, FootL, FootR, ArmL, ArmR, Beard, Hood, Pack }

    public struct RowanPose
    {
        public const int Count = 8;
        public Vector3[] position;   // local offset from the rest pivot, root-local units
        public Quaternion[] rotation;
        public Vector3 bodyScale;

        public static RowanPose Create()
        {
            var p = new RowanPose { position = new Vector3[Count], rotation = new Quaternion[Count] };
            p.Clear();
            return p;
        }

        public void Clear()
        {
            for (int i = 0; i < Count; i++) { position[i] = Vector3.zero; rotation[i] = new Quaternion(0, 0, 0, 0); }
            bodyScale = Vector3.zero;
            weight = 0;
        }

        private float weight;

        // Weighted accumulation; call Normalize once every source has been added.
        public void Accumulate(in RowanPose other, float w)
        {
            if (w <= 0f) return;
            weight += w;
            bodyScale += other.bodyScale * w;
            for (int i = 0; i < Count; i++)
            {
                position[i] += other.position[i] * w;
                Quaternion q = other.rotation[i];
                Quaternion acc = rotation[i];
                float s = acc.x * q.x + acc.y * q.y + acc.z * q.z + acc.w * q.w < 0f ? -w : w;
                rotation[i] = new Quaternion(acc.x + q.x * s, acc.y + q.y * s, acc.z + q.z * s, acc.w + q.w * s);
            }
        }

        public void Normalize()
        {
            if (weight <= 1e-5f) { SetIdentity(); return; }
            float inv = 1f / weight;
            bodyScale *= inv;
            for (int i = 0; i < Count; i++)
            {
                position[i] *= inv;
                Quaternion q = rotation[i];
                float m = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
                rotation[i] = m > 1e-6f ? new Quaternion(q.x / m, q.y / m, q.z / m, q.w / m) : Quaternion.identity;
            }
            weight = 1f;
        }

        public void SetIdentity()
        {
            for (int i = 0; i < Count; i++) { position[i] = Vector3.zero; rotation[i] = Quaternion.identity; }
            bodyScale = Vector3.one;
            weight = 1f;
        }

        // Layers an additive clip (authored relative to the rest pose) on top of this pose.
        public void Add(in RowanPose additive, float w)
        {
            if (w <= 0f) return;
            for (int i = 0; i < Count; i++)
            {
                position[i] += additive.position[i] * w;
                rotation[i] = rotation[i] * Quaternion.SlerpUnclamped(Quaternion.identity, additive.rotation[i], w);
            }
            bodyScale = Vector3.Scale(bodyScale, Vector3.LerpUnclamped(Vector3.one, additive.bodyScale, w));
        }

        public Vector3 Pos(RowanChannel c) => position[(int)c];
        public Quaternion Rot(RowanChannel c) => rotation[(int)c];
    }

    public sealed class RowanMotion
    {
        [Serializable] private class ClipData { public string name; public int frames; public bool loop; public string drive; public float[] data; }
        [Serializable] private class FileData { public int fps; public ClipData[] clips; }

        public sealed class Clip
        {
            public string name;
            public bool loop;
            public float duration;
            internal int frames;
            internal float[] data;
        }

        // Per frame: body (offset 3, quaternion 4, scale 3) then 7 channels of (offset 3, quaternion 4).
        private const int Stride = 10 + 7 * (RowanPose.Count - 1);
        private static RowanMotion shared;
        private readonly System.Collections.Generic.Dictionary<string, Clip> clips = new();
        private RowanPose scratch = RowanPose.Create();

        public static RowanMotion Shared
        {
            get
            {
                if (shared != null) return shared;
                var asset = Resources.Load<TextAsset>("RowanMotion");
                if (!asset) return null;
                shared = new RowanMotion(asset.text);
                return shared;
            }
        }

        private RowanMotion(string json)
        {
            var file = JsonUtility.FromJson<FileData>(json);
            foreach (var c in file.clips)
            {
                if (c.data == null || c.data.Length != c.frames * Stride)
                {
                    Debug.LogError($"RowanMotion: clip {c.name} has {c.data?.Length} floats, expected {c.frames * Stride}.");
                    continue;
                }
                clips[c.name] = new Clip
                {
                    name = c.name, loop = c.loop, frames = c.frames, data = c.data,
                    duration = (c.loop ? c.frames : c.frames - 1) / (float)Mathf.Max(1, file.fps)
                };
            }
        }

        public Clip Get(string name) => clips.TryGetValue(name, out var c) ? c : null;

        // t is normalized (0..1). Looping clips wrap; one-shots clamp.
        public void Sample(Clip clip, float t, ref RowanPose pose)
        {
            float f;
            int a, b;
            if (clip.loop)
            {
                f = Mathf.Repeat(t, 1f) * clip.frames;
                a = Mathf.FloorToInt(f) % clip.frames;
                b = (a + 1) % clip.frames;
            }
            else
            {
                f = Mathf.Clamp01(t) * (clip.frames - 1);
                a = Mathf.Min(Mathf.FloorToInt(f), clip.frames - 1);
                b = Mathf.Min(a + 1, clip.frames - 1);
            }
            float k = f - Mathf.Floor(f);
            int ia = a * Stride, ib = b * Stride;
            float[] d = clip.data;
            int o = 0;
            for (int ch = 0; ch < RowanPose.Count; ch++)
            {
                pose.position[ch] = Vector3.Lerp(V3(d, ia + o), V3(d, ib + o), k);
                o += 3;
                pose.rotation[ch] = Quaternion.Slerp(Q(d, ia + o), Q(d, ib + o), k);
                o += 4;
                if (ch == 0)
                {
                    pose.bodyScale = Vector3.Lerp(V3(d, ia + o), V3(d, ib + o), k);
                    o += 3;
                }
            }
        }

        public void Blend(Clip clip, float t, float weight, ref RowanPose into)
        {
            if (clip == null || weight <= 0f) return;
            Sample(clip, t, ref scratch);
            into.Accumulate(scratch, weight);
        }

        public void Additive(Clip clip, float t, float weight, ref RowanPose into)
        {
            if (clip == null || weight <= 0f) return;
            Sample(clip, t, ref scratch);
            into.Add(scratch, weight);
        }

        private static Vector3 V3(float[] d, int i) => new Vector3(d[i], d[i + 1], d[i + 2]);
        private static Quaternion Q(float[] d, int i) => new Quaternion(d[i], d[i + 1], d[i + 2], d[i + 3]);
    }
}
