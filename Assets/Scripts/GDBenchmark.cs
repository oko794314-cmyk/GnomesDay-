using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GnomesDay
{
    // Quality / performance check in a real player build:
    //   GnomesDay.exe -screen-width 1920 -screen-height 1080 -gdbench <Scene> [-gdout <folder>]
    // Loads the map, hides the UI, then for every GD_View_* marker (or five views around the spawn) waits for the
    // frame to settle, records 4 s of frame times (FrameTimingManager CPU/GPU + unscaled delta) and saves a
    // first-person screenshot. Writes bench.txt with average FPS, 1% low and CPU/GPU milliseconds, then quits.
    public sealed class GDBenchmark : MonoBehaviour
    {
        private string scene, outDir;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            var args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, "-gdbench");
            if (i < 0 || i + 1 >= args.Length) return;
            var go = new GameObject("GD Benchmark");
            DontDestroyOnLoad(go);
            var b = go.AddComponent<GDBenchmark>();
            b.scene = args[i + 1];
            int o = System.Array.IndexOf(args, "-gdout");
            b.outDir = o >= 0 && o + 1 < args.Length ? args[o + 1] : Path.Combine(Application.dataPath, "..", "Bench");
            Directory.CreateDirectory(b.outDir);
        }

        private IEnumerator Start()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            if (SceneManager.GetActiveScene().name != scene)
            {
                var load = SceneManager.LoadSceneAsync(scene);
                while (!load.isDone) yield return null;
            }
            yield return new WaitForSecondsRealtime(2f);
            // the bench drives the camera: stop gameplay camera/menu scripts and hide every UI document
            foreach (var mb in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                string n = mb.GetType().Name;
                if (n == "TrailCamera" || n == "TrailFrontEnd" || n == "ThirdPersonCamera" || n == "RowanLook" || n == "UIDocument" || n == "GameUI" || n == "TrailUI" || n == "NetMenu")
                    mb.enabled = false;
            }
            foreach (var doc in FindObjectsByType<UnityEngine.UIElements.UIDocument>(FindObjectsSortMode.None)) doc.gameObject.SetActive(false);
            foreach (var atm in FindObjectsByType<TrailAtmosphere>(FindObjectsSortMode.None)) atm.SetTitleLighting(false);
            Time.timeScale = 1f;   // the title menu pauses the game (timeScale 0)
            // -gdnight: the same views at night (TrailAtmosphere blends to the night preset in ~2 s)
            bool night = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-gdnight") >= 0;
            if (night)
            {
                foreach (var atm in FindObjectsByType<TrailAtmosphere>(FindObjectsSortMode.None)) atm.Night = true;
                yield return new WaitForSecondsRealtime(3.5f);
                scene += "_night";
            }
            yield return new WaitForSecondsRealtime(.5f);
            var cam = Camera.main;
            var rowan = FindFirstObjectByType<RowanTraversal>();
            var views = Views(rowan ? rowan.transform.position : Vector3.zero);
            var report = new StringBuilder();
            report.AppendLine($"scene {scene}  resolution {Screen.width}x{Screen.height}  gpu {SystemInfo.graphicsDeviceName}  quality {QualitySettings.names[QualitySettings.GetQualityLevel()]}");
            var all = new List<float>();
            for (int v = 0; v < views.Count; v++)
            {
                cam.transform.SetPositionAndRotation(views[v].position, views[v].rotation);
                if (rowan) rowan.transform.position = views[v].position - Vector3.up * 1.4f + views[v].rotation * Vector3.back * 2.5f;
                yield return new WaitForSecondsRealtime(1.0f);
                var dts = new List<float>();
                double cpu = 0, gpu = 0; int timed = 0;
                var timings = new FrameTiming[1];
                float t0 = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - t0 < 4f)
                {
                    yield return null;
                    cam.transform.SetPositionAndRotation(views[v].position, views[v].rotation);
                    dts.Add(Time.unscaledDeltaTime);
                    FrameTimingManager.CaptureFrameTimings();
                    if (FrameTimingManager.GetLatestTimings(1, timings) > 0 && timings[0].cpuFrameTime > 0)
                    {
                        cpu += timings[0].cpuFrameTime; gpu += timings[0].gpuFrameTime; timed++;
                    }
                }
                all.AddRange(dts);
                ScreenCapture.CaptureScreenshot(Path.Combine(outDir, $"{scene}_view{v + 1}.png"));
                yield return new WaitForSecondsRealtime(.5f);
                report.AppendLine(Line($"view {v + 1} {views[v].name}", dts) +
                    (timed > 0 ? string.Format(CultureInfo.InvariantCulture, "  cpu {0:F2} ms  gpu {1:F2} ms", cpu / timed, gpu / timed) : "  (no FrameTiming data)"));
            }
            report.AppendLine(Line("ALL", all));
            File.WriteAllText(Path.Combine(outDir, $"{scene}_bench.txt"), report.ToString());
            Debug.Log(report.ToString());
            yield return new WaitForSecondsRealtime(.5f);
            Application.Quit();
        }

        private static string Line(string label, List<float> dts)
        {
            if (dts.Count == 0) return label + ": no frames";
            var sorted = dts.OrderByDescending(d => d).ToList();
            float avg = dts.Average();
            float low = sorted.Take(Mathf.Max(1, sorted.Count / 100)).Average();
            return string.Format(CultureInfo.InvariantCulture, "{0}: avg {1:F1} fps ({2:F2} ms), 1% low {3:F1} fps, frames {4}",
                label, 1f / avg, avg * 1000f, 1f / low, dts.Count);
        }

        private struct View { public string name; public Vector3 position; public Quaternion rotation; }

        private static List<View> Views(Vector3 spawn)
        {
            var marks = FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name.StartsWith("GD_View_")).OrderBy(t => t.name).ToList();
            var list = new List<View>();
            foreach (var m in marks)
            {
                // Blender empties export with the camera convention: looking down their local -Z (Unity: forward after axis bake)
                // the look-at point is a sibling empty GD_ViewLook_<n> (Blender: second empty next to the view)
                string id = m.name.Replace("GD_View_", "").Split('.')[0];
                var look = FindObjectsByType<Transform>(FindObjectsSortMode.None).FirstOrDefault(t => t.name.Split('.')[0] == "GD_ViewLook_" + id);
                var target = look ? look.position : m.position + m.forward * 10f;
                list.Add(new View { name = m.name, position = m.position, rotation = Quaternion.LookRotation(target - m.position) });
            }
            if (list.Count == 0)
            {
                for (int k = 0; k < 5; k++)
                {
                    var p = spawn + Vector3.up * 1.6f;
                    var dir = Quaternion.Euler(0, k * 72f, 0) * Vector3.forward;
                    list.Add(new View { name = "spawn_" + k * 72, position = p, rotation = Quaternion.LookRotation(dir + Vector3.down * .08f) });
                }
            }
            return list;
        }
    }
}
