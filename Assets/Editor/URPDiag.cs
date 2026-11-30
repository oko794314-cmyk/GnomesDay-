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
            if (EditorApplication.timeSinceStartup - started < 4) return;
            int code = 0;
            try
            {
                var rowan = Object.FindFirstObjectByType<RowanTraversal>();
                var cam = Camera.main;
                foreach (var tc in Object.FindObjectsByType<TrailCamera>(FindObjectsSortMode.None)) tc.enabled = false;
                Vector3 focus = rowan.transform.position + Vector3.up * .9f;
                cam.transform.position = focus - rowan.transform.forward * 3.2f + rowan.transform.right * 1.6f + Vector3.up * .9f;
                cam.transform.LookAt(focus);
                cam.cullingMask = ~0;
                var sun = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.type == LightType.Directional).OrderByDescending(l => l.intensity).FirstOrDefault();
                Debug.Log($"URPDiag lighting: ambientMode {RenderSettings.ambientMode} sky {RenderSettings.ambientSkyColor} equator {RenderSettings.ambientEquatorColor} " +
                          $"ground {RenderSettings.ambientGroundColor} intensity {RenderSettings.ambientIntensity} fog {RenderSettings.fog} {RenderSettings.fogMode} " +
                          $"{RenderSettings.fogDensity} {RenderSettings.fogColor} sun {(sun ? sun.intensity + " " + sun.color : "none")} bg {cam.backgroundColor} clear {cam.clearFlags} " +
                          $"probes {(LightmapSettings.lightProbes ? LightmapSettings.lightProbes.count : 0)} skybox {(RenderSettings.skybox ? RenderSettings.skybox.shader.name : "none")}");
                var data = cam.GetUniversalAdditionalCameraData();
                var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Art/URP/GD_URP_Renderer.asset");
                var ssao = rendererData.rendererFeatures.OfType<ScreenSpaceAmbientOcclusion>().FirstOrDefault();
                Shot(cam, "full");
                data.renderPostProcessing = false; Shot(cam, "nopost");
                ssao.SetActive(false); Shot(cam, "nopost_nossao");
                data.renderPostProcessing = true; Shot(cam, "post_nossao");
                ssao.SetActive(true);
                // each override off in turn (both profiles)
                var cfg = Resources.Load<GDPostConfig>("GDPostConfig");
                foreach (var type in cfg.day.components.Select(c => c.GetType()).ToArray())
                {
                    foreach (var p in new[] { cfg.day, cfg.night }) if (p.TryGet(type, out VolumeComponent c)) c.active = false;
                    Shot(cam, "without_" + type.Name);
                    foreach (var p in new[] { cfg.day, cfg.night }) if (p.TryGet(type, out VolumeComponent c)) c.active = true;
                }
                var stack = Object.FindAnyObjectByType<GDPostStack>();
                Debug.Log($"URPDiag volumes: night blend {GDPostStack.NightBlend}, day weight {(stack && stack.day ? stack.day.weight : -1)}, night weight {(stack && stack.night ? stack.night.weight : -1)}");
            }
            catch (Exception e) { Debug.LogException(e); code = 1; }
            SessionState.EraseBool(Key);
            EditorApplication.update -= Tick;
            EditorApplication.Exit(code);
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
