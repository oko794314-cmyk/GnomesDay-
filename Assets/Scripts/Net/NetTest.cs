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

        private void LogState()
        {
            var s = NetSession.Instance;
            if (!s || !s.Manager) return;
            var line = $"NetTest {role}: t={Time.realtimeSinceStartup:F1} gnomes={NetworkGnome.Count} " +
                       $"clients={(s.Manager.IsServer ? s.Manager.ConnectedClientsIds.Count : -1)} " +
                       $"spawned={(s.Manager.SpawnManager != null ? s.Manager.SpawnManager.SpawnedObjectsList.Count : -1)} fps={1f / Mathf.Max(1e-4f, Time.smoothDeltaTime):F0}";
            foreach (var g in FindObjectsByType<NetworkGnome>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                line += $" [owner {g.OwnerClientId} mine {g.IsOwner} active {g.gameObject.activeInHierarchy} at {g.transform.position}]";
            Debug.Log(line);
        }

        // realtime everywhere: the title screen pauses the game with timeScale 0
        private IEnumerator LogLoop() { while (true) { yield return new WaitForSecondsRealtime(2f); LogState(); } }

        private IEnumerator Start()
        {
            StartCoroutine(LogLoop());
            // wait for the session (it may switch scene first with -gdscene)
            float boot = Time.realtimeSinceStartup + 30f;
            while (Time.realtimeSinceStartup < boot && !(NetSession.Instance && NetSession.Instance.Manager && NetSession.Instance.Manager.IsListening))
                yield return null;
            yield return new WaitForSecondsRealtime(1.5f);
            var fe = FindFirstObjectByType<TrailFrontEnd>();
            if (fe && !fe.Started) fe.Play(false);
            var rowan = FindFirstObjectByType<RowanTraversal>();
            var s = NetSession.Instance;
            if (role == "host" && rowan)
            {
                Vector3 p = rowan.transform.position + Vector3.forward * 4;
                // ground under the new spot (WorldMap.Height only knows the generated world, not the Blender maps)
                p.y = Physics.Raycast(p + Vector3.up * 30f, Vector3.down, out var hit, 80f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    ? hit.point.y + .1f : rowan.transform.position.y;
                rowan.RestoreCheckpoint(p, rowan.Health, rowan.Hunger);
            }
            float until = Time.realtimeSinceStartup + (role == "host" ? 40 : 25);
            // both roles wait for the second gnome; the client also gives it time to settle
            while (Time.realtimeSinceStartup < until && !(NetworkGnome.Count >= 2 && (role == "host" || Time.realtimeSinceStartup > until - 15))) yield return null;
            int gnomesSeen = NetworkGnome.Count;
            string cargoNote = "";
            // co-op cargo: the host stows one forage item and holds another; the client must see both on the host gnome
            if (role == "host" && rowan && rowan.GetComponent<TrailCargo>() is TrailCargo pack)
            {
                var items = new System.Collections.Generic.List<ForageItem>(FindObjectsByType<ForageItem>(FindObjectsSortMode.None));
                items.RemoveAll(i => i.Owner);
                items.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
                if (items.Count >= 2 && pack.TakeForTest(items[0])) { pack.Stow(0); pack.TakeForTest(items[1]); }
                cargoNote = $"held {(pack.Held ? pack.Held.name : "-")}\nslot0 {(pack.ItemAt(0) ? pack.ItemAt(0).name : "-")}\n";
            }
            if (role == "client")
            {
                float wait = Time.realtimeSinceStartup + 6f;
                NetworkGnome host = null;
                while (Time.realtimeSinceStartup < wait)
                {
                    foreach (var g in FindObjectsByType<NetworkGnome>(FindObjectsSortMode.None)) if (!g.IsOwner) host = g;
                    if (host && host.Cargo.held.Length > 0 && host.Cargo.s0.Length > 0) break;
                    yield return null;
                }
                yield return new WaitForSecondsRealtime(.5f);
                if (host) cargoNote = $"remote held {host.Cargo.held}\nremote slot0 {host.Cargo.s0}\nremote flags {host.Flags}\n";
            }
            // FPS over a 5 s window with both gnomes in the world (real play camera, before the test camera move)
            int f0 = Time.frameCount; float t0 = Time.realtimeSinceStartup;
            yield return new WaitForSecondsRealtime(5f);
            float fps = (Time.frameCount - f0) / (Time.realtimeSinceStartup - t0);
            var cam = Camera.main;
            foreach (var mb in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
                if (mb.GetType().Name == "TrailCamera") mb.enabled = false;
            // the shot is third person: show our own head again (first person hides it from its owner)
            if (rowan && rowan.GetComponent<RowanPhysics>()) rowan.GetComponent<RowanPhysics>().ShowForOwnerCamera();
            foreach (var g in FindObjectsByType<NetworkGnome>(FindObjectsSortMode.None))
                if (!g.IsOwner && cam)
                {
                    Vector3 target = g.transform.position + Vector3.up * .8f;
                    // from the side and a little behind: the held item in front and the backpack both in view
                    cam.transform.position = g.transform.TransformPoint(new Vector3(2.0f, 1.5f, -1.1f));
                    cam.transform.LookAt(target);
                }
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"nettest_{role}.png"));
            yield return new WaitForSecondsRealtime(1f);
            // the host stays up until the client has taken its shot and left (or the timeout)
            if (role == "host")
                while (Time.realtimeSinceStartup < until + 20 && NetworkGnome.Count >= 2) yield return null;
            File.WriteAllText(Path.Combine(dir, $"nettest_{role}.txt"),
                $"role {role}\nlistening {s.Manager.IsListening}\nconnected {s.Manager.IsConnectedClient || s.Manager.IsServer}\n" +
                $"gnomes {gnomesSeen}\nseed {NetSession.Seed}\nfps {fps:F1}\nresolution {Screen.width}x{Screen.height}\n" +
                $"runInBackground {Application.runInBackground}\nstatus {s.Status}\n" + cargoNote);
            Application.Quit();
        }
    }
}
