using System;
using UnityEditor;
using UnityEngine;

namespace GnomesDay.Editor
{
    // Validates the authored Rowan motion data: every clip loads, has finite values and stays inside the
    // ranges the traversal code can physically follow. Run from the menu or with
    // -executeMethod GnomesDay.Editor.RowanMotionCheck.RunBatch
    public static class RowanMotionCheck
    {
        private static readonly string[] Clips = { "idle", "walk", "run", "air_rise", "air_fall", "land", "climb", "mantle" };

        [MenuItem("Gnomes Day/Validate Rowan Motion")]
        public static void Run()
        {
            var motion = RowanMotion.Shared;
            if (motion == null) throw new Exception("Resources/RowanMotion.json is missing");
            var pose = RowanPose.Create();
            foreach (string name in Clips)
            {
                var clip = motion.Get(name) ?? throw new Exception("Missing clip " + name);
                float maxFoot = 0, maxArm = 0, maxBody = 0;
                for (int i = 0; i <= 64; i++)
                {
                    motion.Sample(clip, i / 64f, ref pose);
                    for (int c = 0; c < RowanPose.Count; c++)
                    {
                        Vector3 p = pose.position[c];
                        Quaternion q = pose.rotation[c];
                        if (!float.IsFinite(p.x + p.y + p.z + q.x + q.y + q.z + q.w))
                            throw new Exception($"{name}: non-finite value on channel {(RowanChannel)c}");
                        if (Mathf.Abs(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w - 1) > .01f)
                            throw new Exception($"{name}: non-unit rotation on channel {(RowanChannel)c}");
                    }
                    maxFoot = Mathf.Max(maxFoot, pose.Pos(RowanChannel.FootL).magnitude, pose.Pos(RowanChannel.FootR).magnitude);
                    maxBody = Mathf.Max(maxBody, pose.Pos(RowanChannel.Body).magnitude);
                    maxArm = Mathf.Max(maxArm, Quaternion.Angle(Quaternion.identity, pose.Rot(RowanChannel.ArmL)));
                }
                if (maxFoot > .30f) throw new Exception($"{name}: foot offset {maxFoot:F3} exceeds the leg clamp");
                if (maxBody > .2f) throw new Exception($"{name}: body offset {maxBody:F3} is too large");
                Debug.Log($"Rowan motion OK: {name} ({clip.duration:F2}s, loop {clip.loop}) foot {maxFoot:F3} body {maxBody:F3} arm {maxArm:F0}°");
            }
            // Walk: the left foot must be planted (no lift) around its contact at t = .25..0.6.
            var walk = motion.Get("walk");
            motion.Sample(walk, .4f, ref pose);
            if (pose.Pos(RowanChannel.FootL).y > .012f) throw new Exception("walk: left stance foot is lifted");
            motion.Sample(walk, .9f, ref pose);
            if (pose.Pos(RowanChannel.FootL).y < .05f) throw new Exception("walk: left swing foot does not lift");
            Debug.Log("Rowan motion validation passed.");
        }

        public static void RunBatch()
        {
            try { Run(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
    }
}
