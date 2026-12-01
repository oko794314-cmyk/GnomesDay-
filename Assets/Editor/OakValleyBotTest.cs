using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using GnomesDay.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using D = GnomesDay.World.OakValleyDesign;
using Object = UnityEngine.Object;

namespace GnomesDay.Editor
{
    // Route bot on «Долина Сплячого Дуба»: Rowan walks one route (GD_ROUTE = A easy / B medium / C hard) with the real
    // controller (move, sprint, jump, grab-climb), from the broken camp to the Bear Gate. Reports the time, stuck points
    // (a waypoint not reached in 25 s), and the rhythm: the time at which each event of that route was passed and every
    // gap between events (> 4 min is a red flag; the bot ignores obstacles, so a player needs longer).
    // -executeMethod GnomesDay.Editor.OakValleyBotTest.Run     (GD_TIMESCALE speeds the game clock, default 2)
    [InitializeOnLoad]
    public static class OakValleyBotTest
    {
        private const string Key = "GnomesDay.OakValleyBotTest";
        private static RouteBot bot;
        private static double started;
        private static char route;
        private static readonly Dictionary<int, float> passed = new();
        private static float botStart;
        private static int frames; private static double fpsFrom;

        static OakValleyBotTest()
        {
            if (SessionState.GetBool(Key, false)) EditorApplication.update += Tick;
        }

        public static void Run()
        {
            EditorSceneManager.OpenScene(TrailBuilder.OakValleyScene);
            PlayerPrefs.SetInt("GnomesDay.startNew", 1);
            SessionState.SetBool(Key, true);
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        // outside: the terrain itself (not the gate lintel, cave roofs or greybox stand-ins); in caves: from under the roof
        private static Vector3 Ground(float x, float z, float from = 900f, bool cave = false)
        {
            int mask = 1 << WorldMap.GroundLayer;
            if (cave)
                return Physics.Raycast(new Vector3(x, from, z), Vector3.down, out var h, 20f, mask, QueryTriggerInteraction.Ignore) ? h.point : new Vector3(x, from - 3f, z);
            var t = Terrain.activeTerrains.FirstOrDefault(tt => x >= tt.transform.position.x && z >= tt.transform.position.z &&
                x <= tt.transform.position.x + tt.terrainData.size.x && z <= tt.transform.position.z + tt.terrainData.size.z);
            return t ? new Vector3(x, t.SampleHeight(new Vector3(x, 0, z)) + t.transform.position.y, z) : new Vector3(x, 0, z);
        }

        public static List<(Vector3 p, int kind)> Waypoints(D.Route r)
        {
            var w = new List<(Vector3, int)>();
            var n = r.nodes;
            w.Add((Ground(n[0].p.x, n[0].p.z, n[0].p.y + 9f), 0));
            for (int k = 1; k < n.Length; k++)
            {
                Vector3 a = n[k - 1].p, b = n[k].p;
                float run = Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
                switch (n[k].kind)
                {
                    case D.Kind.Climb:
                    {
                        // the stair of the wall: the middle of every rest tread, the bot grabs at each riser
                        var wall = D.Walls.OrderBy(wl => Vector2.Distance(wl.rect.center, new Vector2(b.x, b.z))).First();
                        float pitch = wall.ledge + .6f;
                        for (float u = pitch * .5f; wall.rect.yMin + u < wall.rect.yMax + 1; u += pitch)
                        {
                            float z = wall.rect.yMin + u, x = Mathf.Lerp(a.x, b.x, Mathf.InverseLerp(a.z, b.z, z));
                            var g = Ground(x, z, b.y + 9f);
                            w.Add((g, 0));
                            if (g.y >= b.y - .6f) break;
                        }
                        w.Add((Ground(b.x, b.z, b.y + 9f), 0));
                        break;
                    }
                    case D.Kind.Bridge:
                    {
                        int steps = Mathf.CeilToInt(run / 1.2f);
                        Vector3 ga = w[^1].Item1, gb = Ground(b.x, b.z, b.y + 9f);
                        for (int i = 1; i <= steps; i++) w.Add((Vector3.Lerp(ga, gb, i / (float)steps) + Vector3.up * .1f, 3));
                        break;
                    }
                    default:
                    {
                        bool cave = n[k].kind == D.Kind.Cave;
                        float step = n[k].kind == D.Kind.Ledge ? 2f : 3f;
                        int steps = Mathf.Max(1, Mathf.CeilToInt(run / step));
                        for (int i = 1; i <= steps; i++)
                        {
                            Vector3 p = Vector3.Lerp(a, b, i / (float)steps);
                            // in the caves cast from just under the roof
                            // in the caves cast from just under the roof; outside from a little above the path (not from the sky: gate lintel, roofs)
                            w.Add((Ground(p.x, p.z, p.y + 3.2f, cave), 0));
                        }
                        break;
                    }
                }
            }
            return w;
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            try
            {
                if (!bot)
                {
                    if (!SmokeWarmup.Ready()) return;
                    string env = Environment.GetEnvironmentVariable("GD_ROUTE");
                    route = string.IsNullOrEmpty(env) ? 'A' : env[0];
                    var r = D.Routes.First(x => x.id == route);
                    var fe = Object.FindFirstObjectByType<TrailFrontEnd>();
                    if (fe && !fe.Started) fe.Play(false);
                    float ts = 2f;
                    if (float.TryParse(Environment.GetEnvironmentVariable("GD_TIMESCALE"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v)) ts = v;
                    Time.timeScale = ts;
                    var rowan = Object.FindFirstObjectByType<RowanTraversal>();
                    var path = Waypoints(r);
                    rowan.ResetForProbe(path[0].p + Vector3.up * .2f);
                    var host = new GameObject("Oak valley route bot");
                    bot = host.AddComponent<RouteBot>();
                    bot.path = path;
                    bot.title = $"route {r.id} {r.name} ({r.label}), {path.Count} waypoints, design length {D.RouteLength(r):F0} m";
                    bot.describe = p => $"zone {D.ZoneAt(p.x, p.z)} {D.ZoneName(D.ZoneAt(p.x, p.z))} ({p.x:F0}, {p.y:F0}, {p.z:F0})";
                    passed.Clear();
                    botStart = Time.time;
                    started = EditorApplication.timeSinceStartup;
                    fpsFrom = started; frames = 0;
                    Debug.Log($"Oak valley bot: {bot.title}, time scale {ts}");
                    return;
                }
                frames++;
                var rw = Object.FindFirstObjectByType<RowanTraversal>();
                Vector3 pos = rw.transform.position;
                for (int i = 0; i < D.Events.Length; i++)
                {
                    var e = D.Events[i];
                    if (passed.ContainsKey(i) || !(e.routes == "*" || e.routes.Contains(route))) continue;
                    if (new Vector2(pos.x - e.x, pos.z - e.z).magnitude < 16f) passed[i] = Time.time - botStart;
                }
                bool timeout = EditorApplication.timeSinceStartup - started > 3000;
                if (bot.Done || timeout)
                {
                    var sb = new StringBuilder();
                    sb.Append(bot.Report);
                    float total = Time.time - botStart;
                    sb.AppendLine($"real time {EditorApplication.timeSinceStartup - started:F0} s, game time {total:F0} s ({total / 60:F1} min), avg editor FPS {frames / (EditorApplication.timeSinceStartup - fpsFrom):F0}{(timeout ? ", TIMEOUT" : "")}");
                    Vector3 gate = new(D.Gate.x, pos.y, D.Gate.z);
                    sb.AppendLine($"end position {pos:F0}, {Vector3.Distance(pos, gate):F0} m from the Bear Gate");
                    sb.AppendLine("events passed (game time):");
                    float prev = 0; int red = 0;
                    var expected = Enumerable.Range(0, D.Events.Length).Where(i => D.Events[i].routes == "*" || D.Events[i].routes.Contains(route)).ToList();
                    foreach (var (i, t) in passed.OrderBy(kv => kv.Value).Select(kv => (kv.Key, kv.Value)))
                    {
                        float gap = t - prev;
                        if (gap > 240) red++;
                        sb.AppendLine($"  {t / 60,5:F1} min  (+{gap,4:F0} s{(gap > 240 ? " RED" : "")})  {D.Ua(D.Events[i].kind)} at ({D.Events[i].x:F0}, {D.Events[i].z:F0})");
                        prev = t;
                    }
                    var missed = expected.Where(i => !passed.ContainsKey(i)).ToList();
                    sb.AppendLine($"events met {passed.Count}/{expected.Count}, gaps over 4 min: {red}, final stretch {(total - prev):F0} s");
                    foreach (var i in missed) sb.AppendLine($"  missed: {D.Ua(D.Events[i].kind)} at ({D.Events[i].x:F0}, {D.Events[i].z:F0})");
                    string dir = Path.GetFullPath("Screenshots/oakvalley");
                    Directory.CreateDirectory(dir);
                    File.WriteAllText(Path.Combine(dir, $"bot_route_{route}.txt"), sb.ToString());
                    Debug.Log("OAKBOT\n" + sb);
                    Finish(bot.Done && bot.Failures == 0 ? 0 : 2);
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Finish(1);
            }
        }

        private static void Finish(int code)
        {
            SessionState.SetBool(Key, false);
            EditorApplication.update -= Tick;
            EditorApplication.ExitPlaymode();
            EditorApplication.Exit(code);
        }
    }
}
