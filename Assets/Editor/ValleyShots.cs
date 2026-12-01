using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GnomesDay.Editor
{
    // Play-mode look check of the Mushroom Valley: a shot from every GD_View_* marker (1280x720, day) and a top-down
    // overview of the whole valley. -executeMethod GnomesDay.Editor.ValleyShots.Run   (shots to Screenshots/stage3/valley)
    [InitializeOnLoad]
    public static class ValleyShots
    {
        private const string Key = "GnomesDay.ValleyShots";
        private static double started;

        static ValleyShots()
        {
            if (SessionState.GetBool(Key, false)) EditorApplication.update += Tick;
        }

        public static void Run()
        {
            EditorSceneManager.OpenScene(TrailBuilder.ValleyScene);
            SessionState.SetBool(Key, true);
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            if (started == 0) { started = EditorApplication.timeSinceStartup; return; }
            if (EditorApplication.timeSinceStartup - started < 5) return;
            int code = 0;
            try
            {
                string dir = Path.GetFullPath("Screenshots/stage3/valley");
                Directory.CreateDirectory(dir);
                var cam = Camera.main;
                foreach (var tc in Object.FindObjectsByType<TrailCamera>(FindObjectsSortMode.None)) tc.enabled = false;
                var views = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name.StartsWith("GD_View_")).OrderBy(t => t.name).ToList();
                foreach (var v in views)
                {
                    string id = v.name.Substring("GD_View_".Length);
                    var look = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).FirstOrDefault(t => t.name == "GD_ViewLook_" + id);
                    cam.transform.position = v.position;
                    cam.transform.LookAt(look ? look.position : v.position + Vector3.forward);
                    Shot(cam, Path.Combine(dir, $"valley_view{id}.png"), 1280, 720);
                }
                // artefact hunt on view 5: without terrain details, then also without particle systems
                var v5 = views.FirstOrDefault(v => v.name == "GD_View_5");
                if (v5)
                {
                    var look5 = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).FirstOrDefault(t => t.name == "GD_ViewLook_5");
                    cam.transform.position = v5.position; cam.transform.LookAt(look5.position);
                    var terrains = Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None);
                    foreach (var tr in terrains) tr.detailObjectDensity = 0;
                    Shot(cam, Path.Combine(dir, "diag_view5_nodetails.png"), 960, 540);
                    foreach (var ps in Object.FindObjectsByType<ParticleSystemRenderer>(FindObjectsSortMode.None)) ps.enabled = false;
                    Shot(cam, Path.Combine(dir, "diag_view5_nodetails_noparticles.png"), 960, 540);
                    foreach (var tr in terrains) tr.detailObjectDensity = 1;
                }
                // top-down overview
                var go = new GameObject("TopDown");
                var top = go.AddComponent<Camera>();
                top.orthographic = true; top.orthographicSize = 490;
                top.transform.SetPositionAndRotation(new Vector3(480, 800, 480), Quaternion.Euler(90, 0, 0));
                top.farClipPlane = 1500; top.clearFlags = CameraClearFlags.SolidColor; top.backgroundColor = new Color(.55f, .65f, .75f);
                bool fog = RenderSettings.fog; RenderSettings.fog = false;
                Shot(top, Path.Combine(dir, "valley_topdown.png"), 1400, 1400);
                RenderSettings.fog = fog;
                Object.Destroy(go);
                Debug.Log($"Valley shots: {views.Count} views + top-down -> {dir}");
            }
            catch (Exception e) { Debug.LogException(e); code = 1; }
            SessionState.EraseBool(Key);
            EditorApplication.update -= Tick;
            EditorApplication.Exit(code);
        }

        private static void Shot(Camera cam, string file, int w, int h)
        {
            var target = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            var pixels = new Texture2D(w, h, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            cam.targetTexture = target; cam.Render(); cam.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, w, h), 0, 0); pixels.Apply();
            File.WriteAllBytes(file, pixels.EncodeToPNG());
            cam.targetTexture = null; RenderTexture.active = previous; RenderTexture.ReleaseTemporary(target);
            Object.Destroy(pixels);
        }
    }
}
