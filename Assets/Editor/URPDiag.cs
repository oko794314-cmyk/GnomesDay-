using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace GnomesDay.Editor
{
    // Look check for the URP migration: same third-person frame with and without post-processing and SSAO, plus the
    // lighting values, so a too-dark / too-bright result can be traced to its cause.
    // -executeMethod GnomesDay.Editor.URPDiag.Run   (environment GD_MAP, default ForestCamp; shots to Screenshots/stage3/diag)
    [InitializeOnLoad]
    public static class URPDiag
    {
        private const string Key = "GnomesDay.URPDiag";
        private static double started;

        static URPDiag()
        {
            if (SessionState.GetBool(Key, false)) EditorApplication.update += Tick;
        }

        public static void Run()
        {
            string map = Environment.GetEnvironmentVariable("GD_MAP");
            EditorSceneManager.OpenScene(TrailBuilder.MapScenePath(string.IsNullOrEmpty(map) ? "ForestCamp" : map));
            SessionState.SetBool(Key, true);
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            if (started == 0) { started = EditorApplication.timeSinceStartup; return; }
            double t = EditorApplication.timeSinceStartup - started;
            if (t < 4) return;
            int code = 0;
            try
            {
                var rowan = Object.FindFirstObjectByType<RowanTraversal>();
                var cam = Camera.main;
                var atmosphere = cam.GetComponent<TrailAtmosphere>();
                if (phase == 0)
                {
                    foreach (var tc in Object.FindObjectsByType<TrailCamera>(FindObjectsSortMode.None)) tc.enabled = false;
                    Vector3 focus = rowan.transform.position + Vector3.up * .9f;
                    cam.transform.position = focus - rowan.transform.forward * 3.2f + rowan.transform.right * 1.6f + Vector3.up * .9f;
                    cam.transform.LookAt(focus);
                    cam.cullingMask = ~0;
                    var sun = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.type == LightType.Directional).OrderByDescending(l => l.intensity).FirstOrDefault();
                    Debug.Log($"URPDiag lighting: ambientMode {RenderSettings.ambientMode} sky {RenderSettings.ambientSkyColor} equator {RenderSettings.ambientEquatorColor} " +
                              $"ground {RenderSettings.ambientGroundColor} intensity {RenderSettings.ambientIntensity} fog {RenderSettings.fogMode} {RenderSettings.fogDensity} " +
                              $"sun {(sun ? sun.intensity + " " + sun.color : "none")}");
                    Shots(cam, "day");
                    if (atmosphere) atmosphere.Night = true;
                    phase = 1;
                    return;
                }
                if (t < 9) return;   // the night blend takes ~2 s
                Shots(cam, "night");
            }
            catch (Exception e) { Debug.LogException(e); code = 1; }
            SessionState.EraseBool(Key);
            EditorApplication.update -= Tick;
            EditorApplication.Exit(code);
        }

        private static int phase;

        private static void Shots(Camera cam, string when)
        {
            string map = Environment.GetEnvironmentVariable("GD_MAP");
            string tag = (string.IsNullOrEmpty(map) ? "ForestCamp" : map) + "_" + when;
            var data = cam.GetUniversalAdditionalCameraData();
            Shot(cam, tag);
            data.renderPostProcessing = false; Shot(cam, tag + "_nopost");
            data.renderPostProcessing = true;
        }

        private static void Shot(Camera cam, string label)
        {
            string dir = Path.GetFullPath("Screenshots/stage3/diag");
            Directory.CreateDirectory(dir);
            var target = RenderTexture.GetTemporary(960, 540, 24, RenderTextureFormat.ARGB32);
            var pixels = new Texture2D(960, 540, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            cam.targetTexture = target; cam.Render(); cam.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, 960, 540), 0, 0); pixels.Apply();
            File.WriteAllBytes(Path.Combine(dir, label + ".png"), pixels.EncodeToPNG());
            cam.targetTexture = null; RenderTexture.active = previous; RenderTexture.ReleaseTemporary(target);
            Object.Destroy(pixels);
        }
    }
}
