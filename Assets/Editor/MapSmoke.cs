using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GnomesDay.Editor
{
    // Play-mode check for the Blender map scenes: Rowan spawns on solid ground, walks, jumps and lands without
    // falling through, gets shoved hard enough to lose balance and gets back up. Saves a third-person shot.
    // -executeMethod GnomesDay.Editor.MapSmoke.Run   (environment GD_MAP selects the map, default ForestCamp)
    [InitializeOnLoad]
    public static class MapSmoke
    {
        private const string Key = "GnomesDay.MapSmoke";
        private static RowanTraversal rowan;
        private static double started;
        private static int stage;
        private static Vector3 start;
        private static bool tumbled, jumped;

        static MapSmoke()
        {
            if (SessionState.GetBool(Key, false)) EditorApplication.update += Tick;
        }

        public static void Run()
        {
            string map = Environment.GetEnvironmentVariable("GD_MAP");
            if (string.IsNullOrEmpty(map)) map = "ForestCamp";
            EditorSceneManager.OpenScene(TrailBuilder.MapScenePath(map));
            SessionState.SetBool(Key, true);
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            try
            {
                if (!rowan)
                {
                    rowan = Object.FindFirstObjectByType<RowanTraversal>();
                    if (!rowan) throw new Exception("Missing Rowan");
                    start = rowan.transform.position;
                    started = EditorApplication.timeSinceStartup;
                    rowan.PreviewInput = () =>
                    {
                        bool jump = stage == 1 && !jumped && EditorApplication.timeSinceStartup - started > .2;
                        if (jump) jumped = true;
                        return (stage <= 1 ? Vector2.up : Vector2.zero, false, false, jump);
                    };
                }
                double t = EditorApplication.timeSinceStartup - started;
                if (stage == 0 && t > 1.6)
                {
                    Require(rowan.transform.position.y > start.y - 3f, $"standing on the map (y {rowan.transform.position.y:F2}, spawn {start.y:F2})");
                    Require(Vector3.Distance(rowan.transform.position, start) > .6f || rowan.IsTumbling, "walks on map ground");
                    Capture(Shot("walk"));
                    Next();
                }
                else if (stage == 1 && t > 1.4)
                {
                    Require(rowan.transform.position.y > start.y - 3f, "lands after a jump");
                    rowan.Shove(rowan.transform.right * 5.5f + Vector3.up, 1.2f);
                    Next();
                }
                else if (stage == 2)
                {
                    tumbled |= rowan.IsTumbling;
                    if (t > .5 && tumbled) Capture(Shot("knocked"));
                    if (t > 4.2)
                    {
                        Require(tumbled, "a hard shove knocks Rowan off balance");
                        Require(!rowan.IsTumbling, "gets back up after a knock-down");
                        Capture(Shot("day"));
                        Camera.main.GetComponent<TrailAtmosphere>().Night = true;
                        Next();
                    }
                }
                else if (stage == 3 && t > 2.6)
                {
                    Require(RenderSettings.fogColor.grayscale < .4f || Camera.main.backgroundColor.grayscale < .4f, "night blend darkens the map");
                    Capture(Shot("night"));
                    Debug.Log("Map smoke passed: " + EditorSceneManager.GetActiveScene().name);
                    Finish(0);
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Finish(1);
            }
        }

        private static string Shot(string label)
        {
            string dir = Path.GetFullPath("../GnomesDay_Anim");
            Directory.CreateDirectory(dir);   // fresh clones have no shot folder next to the project
            return Path.Combine(dir, $"unity_{EditorSceneManager.GetActiveScene().name}_{label}.png");
        }

        private static void Next()
        {
            stage++;
            started = EditorApplication.timeSinceStartup;
            start = rowan.transform.position;
        }

        private static void Capture(string file)
        {
            if (File.Exists(file)) return;
            var camera = Camera.main;
            Vector3 p = camera.transform.position; Quaternion r = camera.transform.rotation; int mask = camera.cullingMask;
            camera.cullingMask = ~0;
            Vector3 focus = rowan.IsTumbling ? rowan.CameraFocus : rowan.transform.position + Vector3.up * .9f;
            camera.transform.position = focus - rowan.transform.forward * 3.2f + rowan.transform.right * 1.6f + Vector3.up * .9f;
            camera.transform.LookAt(focus);
            var target = RenderTexture.GetTemporary(1280, 720, 24, RenderTextureFormat.ARGB32);
            var pixels = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            try
            {
                camera.targetTexture = target; camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); pixels.Apply();
                File.WriteAllBytes(file, pixels.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = null; RenderTexture.active = previous; RenderTexture.ReleaseTemporary(target);
                Object.Destroy(pixels);
                camera.transform.SetPositionAndRotation(p, r); camera.cullingMask = mask;
            }
        }

        private static void Require(bool condition, string label)
        {
            if (!condition) throw new Exception("Map smoke failed: " + label);
            Debug.Log("Map smoke verified: " + label);
        }

        private static void Finish(int code)
        {
            SessionState.EraseBool(Key);
            EditorApplication.update -= Tick;
            EditorApplication.Exit(code);
        }
    }
}
