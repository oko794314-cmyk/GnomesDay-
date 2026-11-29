using System.Collections;
using System.IO;
using UnityEngine;

namespace GnomesDay.Net
{
    // Two-process co-op check in player builds:
    //   GnomesDay.exe -gdhost -gdnettest <dir> host      (stands 4 m in front of the spawn, waits)
    //   GnomesDay.exe -gdjoin 127.0.0.1 -gdnettest <dir> client  (connects, looks at the host gnome, screenshot)
    // Each writes nettest_<role>.txt with connection state, gnome count and world-hash agreement.
    public sealed class NetTest : MonoBehaviour
    {
        private string dir, role;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            var args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, "-gdnettest");
            if (i < 0 || i + 2 >= args.Length) return;
            var t = new GameObject("Net test").AddComponent<NetTest>();
            DontDestroyOnLoad(t.gameObject);
            t.dir = args[i + 1]; t.role = args[i + 2];
            Directory.CreateDirectory(t.dir);
        }

        private IEnumerator Start()
        {
            yield return new WaitForSeconds(1.5f);
            var fe = FindFirstObjectByType<TrailFrontEnd>();
            if (fe && !fe.Started) fe.Play(false);
            var rowan = FindFirstObjectByType<RowanTraversal>();
            var s = NetSession.Instance;
            if (role == "host" && rowan)
            {
                Vector3 p = rowan.transform.position + Vector3.forward * 4;
                p.y = World.WorldMap.Height(p.x, p.z) + .1f;
                rowan.RestoreCheckpoint(p, rowan.Health, rowan.Hunger);
            }
            float until = Time.realtimeSinceStartup + (role == "host" ? 40 : 25);
            while (Time.realtimeSinceStartup < until && !(role == "client" && NetworkGnome.Count >= 2 && Time.realtimeSinceStartup > until - 15)) yield return null;
            yield return new WaitForSeconds(2f);
            if (role == "client")
            {
                var cam = Camera.main;
                foreach (var mb in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
                    if (mb.GetType().Name == "TrailCamera") mb.enabled = false;
                foreach (var g in FindObjectsByType<NetworkGnome>(FindObjectsSortMode.None))
                    if (!g.IsOwner && cam)
                    {
                        Vector3 target = g.transform.position + Vector3.up * 1f;
                        cam.transform.position = target + new Vector3(1.8f, 1.2f, -3.2f);
                        cam.transform.LookAt(target);
                    }
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "nettest_client.png"));
                yield return new WaitForSeconds(1f);
            }
            File.WriteAllText(Path.Combine(dir, $"nettest_{role}.txt"),
                $"role {role}\nlistening {s.Manager.IsListening}\nconnected {s.Manager.IsConnectedClient || s.Manager.IsServer}\n" +
                $"gnomes {NetworkGnome.Count}\nseed {NetSession.Seed}\nstatus {s.Status}\n");
            Application.Quit();
        }
    }
}
