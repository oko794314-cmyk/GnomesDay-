using System;
using System.Collections.Generic;
using UnityEngine;

namespace GnomesDay.World
{
    // One long PEAK-like climb, generated at load from a seed (the date by default, so every day is a new route):
    //   1 Forest  -> 2 Mushroom valley -> 3 Misty gorges -> 4 Cliffs -> 5 Floating islands with the Great Oak.
    // The ground is one continuous "ribbon" valley that follows the route; every biome is a shuffled chain of modules
    // (river crossing, hill, small cliff, mushroom stairs, cap hop, gorge + rope bridge, narrow ledge, cliff wall with a
    // rope ...). Each module only changes the ribbon's height/width profile and adds its own props, so modules always
    // connect: the exit of one is the entry of the next. Gaps and steps respect Rowan's jump (≈1 m up, ≈2.5 m across).
    [DefaultExecutionOrder(-1000)]
    public sealed class WorldGen : MonoBehaviour
    {
        public int seed = 0;
        [Range(1, 3)] public int Laps = 2;     // how many times each biome runs through its module pool (route length)
        public bool dailySeed = true;
        public Material ground, rock, wood, rope, leaves, mushroom, water, glow;
        public Transform player;
        public TrailFrontEnd frontEnd;
        public TrailAtmosphere atmosphere;

        public const int GroundLayer = 8;   // generated ground + islands (height queries ignore props)
        public static WorldGen Instance { get; private set; }
        public int Seed { get; private set; }
        public readonly List<Sample> route = new();
        public readonly List<float> biomeStartS = new();
        // Waypoints for the automated route test (RouteBot): kind 0 walk, 1 jump onto, 2 climb (rope), 3 bridge deck.
        public readonly List<(Vector3 p, int kind)> botPath = new();
        private readonly Dictionary<int, List<(Vector3 p, int kind)>> special = new();
        private readonly HashSet<int> skip = new();
        private readonly List<(Vector3 p, int kind)> skyPath = new();
        private void Special(int at, Vector3 p, int kind) { if (!special.TryGetValue(at, out var l)) special[at] = l = new(); l.Add((p, kind)); }
        private void Skip(int a, int b) { for (int i = a; i <= b; i++) skip.Add(i); }
        public Vector3 Spawn { get; private set; }
        public float SkyMinY { get; private set; } = float.MaxValue;
        public float SkyStartZ { get; private set; } = float.MaxValue;
        public string Summary { get; private set; }

        public static readonly string[] BiomeNames = { "Ліс", "Грибна долина", "Туманні ущелини", "Скелі", "Літаючі острови" };

        public struct Sample
        {
            public Vector3 c;            // centre of the walkable valley floor
            public Vector3 dir;          // route direction (horizontal)
            public float s;              // distance along the route
            public float halfW;          // walkable half width
            public float wallH;          // height of the valley walls
            public float cut;            // chasm depth across the whole ribbon (gorges, cap pits, rivers)
            public int drop;             // -1/+1: that side falls away (narrow ledge), 0: walls on both sides
            public int biome;
            public float rock;           // 0 grass .. 1 bare rock (vertex colour hint)
        }

        private System.Random rng;
        private Transform root, props;
        private readonly List<Action> after = new(), late = new();
        private Vector3 pos, dir;
        private float s, yaw;
        private int biome;
        private readonly List<(Vector3 p, string label)> checkpoints = new();
        private readonly List<(Vector3 eye, Vector3 look)> views = new();

        private void Awake()
        {
            Instance = this;
            Seed = dailySeed && seed == 0 ? DateTime.Now.Year * 1000 + DateTime.Now.DayOfYear : seed;
            Generate();
        }

        // Edit-mode / test entry point.
        public void GenerateForSeed(int value)
        {
            Instance = this;
            Seed = value;
            Generate();
        }

        private float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        private int RI(int a, int b) => rng.Next(a, b);

        public void Generate()
        {
            rng = new System.Random(Seed);
            root = new GameObject($"World (seed {Seed})").transform;
            props = new GameObject("Props").transform; props.SetParent(root, false);
            pos = Vector3.zero; dir = Vector3.forward; s = 0; yaw = 0;

            // ---------------- route plan
            biome = 0; biomeStartS.Add(s);
            Walk(34, .6f, 16, 14, camp: true);
            for (int lap = 0; lap < Laps; lap++)
            {
                if (lap > 0) Walk(24, .5f, 12, route[^1].wallH, camp: true, label: BiomeNames[biome] + " · привал");
                Shuffle(new List<Action>
                {
                    () => Walk(R(55, 75), R(3, 6), R(10, 16), 14),
                    () => River(R(6, 8)),
                    () => Walk(R(45, 60), R(9, 13), R(9, 13), 18),      // hill
                    () => { Cliff(R(4, 5.5f), 3.2f, rope: false); Walk(25, 1, 12, 16); },
                    () => Walk(R(55, 70), R(4, 8), R(8, 12), 16, boulders: true),
                    () => River(R(5, 7)),
                    () => Walk(R(40, 55), R(3, 5), 12, 14),
                });
            }
            Biome(1);
            Walk(28, 1, 14, 18, camp: true);
            for (int lap = 0; lap < Laps; lap++)
            {
                if (lap > 0) Walk(24, .5f, 12, route[^1].wallH, camp: true, label: BiomeNames[biome] + " · привал");
                Shuffle(new List<Action>
                {
                    () => { MushStairs(R(16, 20), R(12, 15)); Walk(R(25, 35), R(1, 3), 12, 20); },
                    () => { CapHop(R(12, 16)); Walk(R(20, 30), 1.5f, 12, 18); },
                    () => { MushStairs(R(20, 24), R(15, 18)); Walk(R(25, 35), R(1, 3), 11, 20); },
                    () => { CapHop(R(10, 14)); Walk(R(25, 30), 2, 12, 18); },
                    () => { MushStairs(R(14, 18), R(11, 13)); Walk(30, 2, 12, 20); },
                });
            }
            Biome(2);
            Walk(26, 1, 12, 22, camp: true);
            for (int lap = 0; lap < Laps; lap++)
            {
                if (lap > 0) Walk(24, .5f, 12, route[^1].wallH, camp: true, label: BiomeNames[biome] + " · привал");
                Shuffle(new List<Action>
                {
                    () => { Gorge(R(16, 24), R(30, 40)); Walk(R(30, 40), R(2, 4), 10, 24); },
                    () => { Ledge(R(50, 65), R(5, 8), rng.Next(2) == 0 ? -1 : 1); Walk(20, 1, 10, 22); },
                    () => { Gorge(R(12, 18), R(28, 36)); Walk(R(25, 35), R(3, 5), 9, 24); },
                    () => { Ledge(R(45, 55), R(6, 9), rng.Next(2) == 0 ? -1 : 1); Walk(20, 1, 10, 22); },
                    () => { Gorge(R(18, 26), R(34, 42)); Walk(R(30, 40), R(2, 4), 11, 24); },
                });
            }
            Biome(3);
            Walk(24, 1, 12, 40, camp: true);
            for (int lap = 0; lap < Laps; lap++)
            {
                if (lap > 0) Walk(24, .5f, 12, route[^1].wallH, camp: true, label: BiomeNames[biome] + " · привал");
                Shuffle(new List<Action>
                {
                    () => { Cliff(R(16, 20), 5.5f, rope: false); Walk(9, .4f, 7, 50); },
                    () => { Cliff(R(22, 28), 6.5f, rope: true); Walk(10, .4f, 7, 50); },
                    () => Walk(R(35, 45), R(18, 24), 8, 50),          // scree slope (~30°), walkable but long
                    () => { Cliff(R(18, 22), 5.5f, rope: false); Walk(9, .4f, 7, 50); },
                    () => { Cliff(R(26, 32), 7f, rope: true); Walk(12, .5f, 8, 50); },
                });
            }
            Walk(22, 1, 12, 30, camp: true, label: "Край скель");
            Biome(4);
            SkyIslands();

            // ---------------- build
            BuildRibbon();
            Physics.SyncTransforms();
            foreach (var a in after) a();
            Physics.SyncTransforms();
            foreach (var a in late) a();
            Physics.SyncTransforms();
            for (int i = 0; i < route.Count; i++)
            {
                if (special.TryGetValue(i, out var l)) botPath.AddRange(l);
                if (skip.Contains(i) || i % 2 != 0) continue;
                botPath.Add((route[i].c, 0));
            }
            botPath.AddRange(skyPath);
            PlaceCheckpoints();
            if (player)
            {
                // runs before RowanTraversal.Awake (execution order -1000), so moving the transform is enough
                player.SetPositionAndRotation(Spawn + Vector3.up * .1f, Quaternion.LookRotation(route.Count > 5 ? route[5].dir : Vector3.forward));
            }
            if (frontEnd)
            {
                frontEnd.menuEye = Spawn + new Vector3(5, 3.2f, -7);
                frontEnd.menuFocus = Spawn + Vector3.up * 1.2f;
            }
            for (int i = 0; i < views.Count; i++)
            {
                var v = new GameObject($"GD_View_{i + 1}").transform; v.SetParent(root, false); v.position = views[i].eye;
                var l = new GameObject($"GD_ViewLook_{i + 1}").transform; l.SetParent(root, false); l.position = views[i].look;
            }
            if (Application.isPlaying)
            {
                gameObject.AddComponent<FallGuard>().world = this;
                if (atmosphere) gameObject.AddComponent<BiomeAtmosphere>().world = this;
                StaticBatchingUtility.Combine(props.gameObject);
            }
            Summary = $"seed {Seed}: route {s:F0} m, climb {pos.y:F0} m, {route.Count} samples, {checkpoints.Count} camps";
            Debug.Log("World generated, " + Summary);
        }

        private void Shuffle(List<Action> mods)
        {
            for (int i = mods.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (mods[i], mods[j]) = (mods[j], mods[i]); }
            foreach (var m in mods) m();
        }

        private void Biome(int b)
        {
            biome = b;
            biomeStartS.Add(s);
        }

        // ------------------------------------------------------------------ route segments
        private void Step(float ds, float dy, float halfW, float wallH, float cut = 0, int drop = 0, float rockiness = 0, float turn = 0)
        {
            yaw += turn * ds;
            dir = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            pos += dir * ds + Vector3.up * dy;
            s += ds;
            route.Add(new Sample { c = pos, dir = dir, s = s, halfW = halfW, wallH = wallH, cut = cut, drop = drop, biome = biome, rock = rockiness });
        }

        private const float DS = 1.5f;

        private void Walk(float len, float rise, float halfW, float wallH, bool camp = false, bool boulders = false, string label = null)
        {
            int n = Mathf.Max(2, Mathf.RoundToInt(len / DS));
            float turn = R(-1.1f, 1.1f);
            float w0 = route.Count > 0 ? route[^1].halfW : halfW;
            for (int i = 0; i < n; i++)
            {
                float t = (i + 1f) / n;
                // ease width changes, gentle S-shaped rise
                Step(len / n, rise * (Mathf.SmoothStep(0, 1, t) - Mathf.SmoothStep(0, 1, (float)i / n)), Mathf.Lerp(w0, halfW, Mathf.SmoothStep(0, 1, Mathf.Min(1, t * 3))),
                    wallH, rockiness: biome >= 3 ? .45f : 0, turn: turn * Mathf.Sin(t * Mathf.PI));
            }
            if (camp)
            {
                int idx = route.Count - n / 2;
                checkpoints.Add((route[idx].c, label ?? BiomeNames[biome]));
                if (route.Count - n <= 1) Spawn = route[Mathf.Max(0, route.Count - n + 3)].c;
            }
            if (boulders)
            {
                int a = route.Count - n, b = route.Count;
                after.Add(() => { for (int i = a; i < b; i += 2) if (rng.NextDouble() < .55) Boulder(route[i], R(-.85f, .85f), R(.8f, 2.0f)); });
            }
        }

        private void River(float width)
        {
            int a = route.Count;
            Walk(6, 0, route[^1].halfW, route[^1].wallH);
            int n = Mathf.RoundToInt(width / DS) + 2;
            for (int i = 0; i < n; i++) Step(DS, 0, route[^1].halfW, route[^1].wallH, cut: 1.4f);
            int mid = route.Count - n / 2 - 1;
            int c0 = route.Count - n, c1 = route.Count - 1;
            Walk(6, .3f, route[^1].halfW, route[^1].wallH);
            after.Add(() =>
            {
                var m = route[mid];
                Water(m, width + 2, 2.2f * m.halfW + 30, -1.05f);
                // stepping stones across the stream (or a fallen log)
                Skip(c0, c1);
                if (rng.NextDouble() < .5)
                    for (int i = c0; i <= c1; i++)
                    {
                        Vector3 sp = route[i].c + Side(route[i]) * R(-.6f, .6f) + Vector3.down * .8f;
                        float sz = R(.55f, .75f);
                        Stone(sp, sz);
                        Special(c0, sp + Vector3.up * sz * .55f, 1);
                    }
                else
                {
                    Log(route[c0 - 1].c + Vector3.down * .15f, route[c1 + 1].c + Vector3.down * .15f, .35f);
                    for (int i = c0; i <= c1; i++) Special(c0, Vector3.Lerp(route[c0 - 1].c, route[c1 + 1].c, (i - c0 + 1f) / (c1 - c0 + 2)) + Vector3.up * .2f, 0);
                }
            });
            views.Add((route[Mathf.Max(0, c0 - 6)].c + Vector3.up * 1.6f, route[c1 + 3].c));
        }

        // A cliff band climbed in pitches: each pitch is at most ~5 m (one full stamina bar on a 75° wall) and ends on
        // a 2.5 m rest ledge. `rope` hangs a guide rope down one pitch.
        private void Cliff(float rise, float slopeRun, bool rope)
        {
            int a = route.Count;
            float left = rise;
            int pitchNo = 0;
            int ropePitch = rope ? RI(0, Mathf.Max(1, Mathf.CeilToInt(rise / 5f))) : -1;
            while (left > .1f)
            {
                float pitch = Mathf.Min(left, R(3.8f, 5.0f));
                left -= pitch;
                int p0 = route.Count;
                int n = 4;
                float run = pitch / 3.6f;
                for (int i = 0; i < n; i++) Step(run / n, pitch / n, route[^1].halfW, route[^1].wallH + pitch, rockiness: 1);
                int p1 = route.Count - 1;
                if (pitchNo == ropePitch)
                {
                    float topY = route[p1].c.y;
                    after.Add(() => { var top = route[p1]; ClimbRope(top.c + top.dir * .3f + Side(top) * R(-1.5f, 1.5f), topY - route[p0].c.y + .6f); });
                }
                if (left > .1f) for (int i = 0; i < 2; i++) Step(1.3f, .05f, route[^1].halfW, route[^1].wallH, rockiness: .8f);
                pitchNo++;
            }
            int b = route.Count - 1;
            views.Add((route[Mathf.Max(0, a - 10)].c + Vector3.up * 1.6f, route[b].c));
        }

        private void MushStairs(float rise, float run)
        {
            int n = Mathf.RoundToInt(run / DS);
            int a = route.Count;
            for (int i = 0; i < n; i++) Step(run / n, rise / n, route[^1].halfW, route[^1].wallH + rise * .6f, rockiness: .3f);
            int b = route.Count;
            Skip(a, b - 1);
            after.Add(() =>
            {
                // caps climb the steep slope like a staircase: ≤0.8 m up and ≈2 m across per hop
                int steps = Mathf.CeilToInt(rise / .75f);
                float side = 1;
                for (int k = 0; k <= steps; k++)
                {
                    float t = k / (float)steps;
                    var smp = Lerp(a - 1, b - 1, t);
                    Vector3 p = smp.c + Side(smp) * side * R(1.4f, 2.0f);
                    float top = Mathf.Max(smp.c.y + .9f, Height(p) + .9f);
                    Mushroom(new Vector3(p.x, Height(p) - .2f, p.z), top, R(1.05f, 1.45f), glowing: rng.NextDouble() < .35);
                    Special(a, new Vector3(p.x, top + .3f, p.z), 1);
                    side = -side;
                }
                for (int k = 0; k < 8; k++)
                {
                    var smp = route[RI(a, b)];
                    Vector3 p = smp.c + Side(smp) * R(4, 10) * (rng.Next(2) == 0 ? -1 : 1);
                    Mushroom(new Vector3(p.x, Height(p) - .2f, p.z), Height(p) + R(2.5f, 6f), R(1.5f, 3.2f), glowing: rng.NextDouble() < .4);
                }
            });
            views.Add((route[Mathf.Max(0, a - 8)].c + Vector3.up * 1.7f, route[b - 1].c + Vector3.up * 2));
        }

        private void CapHop(float width)
        {
            Walk(5, 0, route[^1].halfW, route[^1].wallH);
            int n = Mathf.RoundToInt(width / DS) + 2;
            int a = route.Count;
            for (int i = 0; i < n; i++) Step(DS, 0, route[^1].halfW, route[^1].wallH, cut: 5f);
            int b = route.Count - 1;
            Skip(a, b);
            Walk(5, .2f, route[^1].halfW, route[^1].wallH);
            after.Add(() =>
            {
                Vector3 p0 = route[a - 1].c, p1 = route[b + 1].c;
                int hops = Mathf.CeilToInt(Vector3.Distance(p0, p1) / 2.3f);
                for (int k = 1; k < hops; k++)
                {
                    Vector3 p = Vector3.Lerp(p0, p1, k / (float)hops) + Side(route[a]) * R(-.9f, .9f);
                    float topY = p.y + R(-.15f, .25f);
                    Mushroom(p + Vector3.down * 5.5f, topY, R(.95f, 1.3f), glowing: rng.NextDouble() < .5);
                    Special(a, new Vector3(p.x, topY + .3f, p.z), 1);
                }
                Water(route[(a + b) / 2], width + 4, 2.2f * route[a].halfW + 30, -4.3f);
            });
            views.Add((route[Mathf.Max(0, a - 6)].c + Vector3.up * 1.7f, route[b].c));
        }

        private void Gorge(float width, float depth)
        {
            Walk(6, 0, route[^1].halfW, route[^1].wallH);
            int n = Mathf.RoundToInt(width / DS) + 1;
            int a = route.Count;
            for (int i = 0; i < n; i++) Step(DS, 0, route[^1].halfW, route[^1].wallH, cut: depth);
            int b = route.Count - 1;
            Skip(a - 1, b + 1);
            Walk(6, 0, route[^1].halfW, route[^1].wallH);
            after.Add(() =>
            {
                Vector3 p0 = route[a - 2].c, p1 = route[b + 2].c;
                Vector3 off = Side(route[a]) * R(-2.5f, 2.5f);
                Bridge(p0 + off, p1 + off, R(.4f, .9f));
                int steps = Mathf.CeilToInt(Vector3.Distance(p0, p1) / 1.2f);
                for (int k = 0; k <= steps; k++) Special(a, Vector3.Lerp(p0, p1, k / (float)steps) + off, 3);
                Water(route[(a + b) / 2], width + 6, 2.2f * route[a].halfW + 30, -depth + 1.2f);
            });
            views.Add((route[Mathf.Max(0, a - 8)].c + Vector3.up * 1.6f, route[b + 2].c));
        }

        private void Ledge(float len, float rise, int side)
        {
            int n = Mathf.RoundToInt(len / DS);
            float w0 = route[^1].halfW;
            for (int i = 0; i < n; i++)
            {
                float t = (i + 1f) / n;
                Step(len / n, rise / n, i < 3 ? Mathf.Lerp(w0, 2.2f, i / 3f) : 2.2f, route[^1].wallH, drop: side, rockiness: .6f, turn: R(-.4f, .4f));
            }
            views.Add((route[route.Count - n - 2].c + Vector3.up * 1.6f, route[route.Count - n / 2].c));
        }

        // ------------------------------------------------------------------ floating islands
        private readonly List<(Vector3 c, float r)> islands = new();

        private void SkyIslands()
        {
            var last = route[^1];
            SkyStartZ = last.c.z;
            Vector3 c = last.c + last.dir * 12f + Vector3.down * .4f;
            float r = 10;
            AddIsland(c, r);
            Vector3 d = last.dir;
            var links = new List<string>();
            int count = 16;
            for (int i = 0; i < count; i++)
            {
                d = Quaternion.Euler(0, R(-38, 38), 0) * d;
                float nr = i == count - 1 ? 22 : R(6.5f, 12);
                string kind = i == count - 1 ? "bridge" : (rng.NextDouble() < .45 ? "rope" : (rng.NextDouble() < .8 ? "bridge" : "hop"));
                Vector3 nc;
                if (kind == "rope")
                {
                    nc = c + d * (r * .55f + nr * .75f) + Vector3.up * R(4.2f, 5.0f);
                    var lower = (c, r); var upper = (nc, nr);
                    var dd = d;
                    late.Add(() =>
                    {
                        Vector3 edge = upper.nc - dd * (upper.nr * .78f);
                        float top = upper.nc.y + .2f;
                        float bottom = Height(new Vector3(edge.x, lower.c.y + 3, edge.z));
                        ClimbRope(new Vector3(edge.x, top, edge.z), top - bottom + .3f);
                        skyPath.Add((Top(lower.c), 0));
                        skyPath.Add((new Vector3(edge.x, bottom, edge.z) - dd * .6f, 0));
                        skyPath.Add((new Vector3(edge.x, top + .2f, edge.z), 2));
                        skyPath.Add((Top(upper.nc), 0));
                    });
                }
                else if (kind == "bridge")
                {
                    nc = c + d * (r + nr + R(9, 18)) + Vector3.up * R(-1, 2.5f);
                    var a0 = c + d * (r * .85f); var a1 = nc - d * (nr * .85f);
                    var ca = c; var cb = nc;
                    late.Add(() =>
                    {
                        Vector3 b0 = new(a0.x, Height(a0 + Vector3.up * 3), a0.z), b1 = new(a1.x, Height(a1 + Vector3.up * 3), a1.z);
                        Bridge(b0, b1, R(.6f, 1.2f));
                        skyPath.Add((Top(ca), 0));
                        int steps = Mathf.CeilToInt(Vector3.Distance(b0, b1) / 1.2f);
                        for (int k = 0; k <= steps; k++) skyPath.Add((Vector3.Lerp(b0, b1, k / (float)steps), 3));
                        skyPath.Add((Top(cb), 0));
                    });
                }
                else
                {
                    nc = c + d * (r + nr + R(1.2f, 2.0f)) + Vector3.up * R(-.3f, .5f);
                    var ha = c; var hb = nc; float hr = r, hnr = nr; var hd = d;
                    late.Add(() =>
                    {
                        skyPath.Add((Top(ha), 0));
                        Vector3 e0 = ha + hd * (hr * .92f), e1 = hb - hd * (hnr * .92f);
                        skyPath.Add((new Vector3(e0.x, Height(e0 + Vector3.up * 3), e0.z), 0));
                        skyPath.Add((new Vector3(e1.x, Height(e1 + Vector3.up * 3), e1.z), 1));
                        skyPath.Add((Top(hb), 0));
                    });
                }
                links.Add(kind);
                AddIsland(nc, nr, kind == "rope" ? .32f : 1.3f);
                c = nc; r = nr;
            }
            var final = islands[^1];
            late.Add(() => { GreatOak(final.c); skyPath.Add((Top(final.c) + Vector3.right * 3, 0)); });
            checkpoints.Add((islands[0].c + Vector3.up * .5f, BiomeNames[4]));
            views.Add((islands[0].c + Vector3.up * 2f, islands[3].c));
            views.Add((islands[^3].c + Vector3.up * 2f, final.c + Vector3.up * 10));
            Debug.Log("Sky links: " + string.Join(", ", links));
        }

        private Vector3 Top(Vector3 c)
        {
            if (Physics.Raycast(c + Vector3.up * 3, Vector3.down, out var hit, 20, 1 << GroundLayer, QueryTriggerInteraction.Ignore)) return hit.point;
            return c;
        }

        private void AddIsland(Vector3 c, float r, float depth = 1.3f)
        {
            islands.Add((c, r));
            SkyMinY = Mathf.Min(SkyMinY, c.y - r * depth - 1);
            after.Add(() =>
            {
                int seedI = RI(0, 9999);
                var b = new WMesh.Builder();
                WMesh.Cap(b, c, r, .8f, .4f, new Color(.36f, .6f, .24f), new Color(.42f, .58f, .26f), new Color(.45f, .40f, .36f), seedI, 28);
                // rocky underside: lumpy inverted cone
                var pts = new List<Vector3>(); var rad = new List<float>();
                for (int i = 0; i <= 6; i++)
                {
                    float t = i / 6f;
                    pts.Add(c + Vector3.down * (.3f + t * r * depth) + new Vector3(Mathf.Sin(t * 5 + seedI) * .6f, 0, Mathf.Cos(t * 4) * .6f));
                    rad.Add(Mathf.Lerp(r * .98f, .4f, Mathf.Pow(t, .8f)));
                }
                WMesh.Tube(b, pts, rad, new Color(.48f, .43f, .40f), 22, .35f, seedI);
                var go = WMesh.Object("Island", b.Build("Island"), ground, props, true);
                go.layer = GroundLayer;
                // a few trees / mushrooms / stones on top
                for (int k = 0; k < Mathf.RoundToInt(r / 3.5f); k++)
                {
                    float a = R(0, 6.28f), dd = R(r * .45f, r * .8f);
                    Vector3 p = c + new Vector3(Mathf.Cos(a) * dd, 0, Mathf.Sin(a) * dd);
                    p.y = Height(p + Vector3.up * 4);
                    if (rng.NextDouble() < .5) Tree(p, R(4, 7)); else Mushroom(p, p.y + R(1.5f, 3.5f), R(1.2f, 2.2f), glowing: rng.NextDouble() < .6);
                }
            });
        }

        private void GreatOak(Vector3 c)
        {
            var b = new WMesh.Builder();
            for (int k = 0; k < 6; k++)
            {
                float a = k * 1.047f + .3f;
                var pts = new List<Vector3> { c + new Vector3(Mathf.Cos(a) * 2.2f, 2.5f, Mathf.Sin(a) * 2.2f), c + new Vector3(Mathf.Cos(a) * 5, .6f, Mathf.Sin(a) * 5), c + new Vector3(Mathf.Cos(a) * 8.5f, -.6f, Mathf.Sin(a) * 8.5f) };
                WMesh.Tube(b, pts, new List<float> { 1.3f, .8f, .3f }, new Color(.40f, .27f, .17f), 10, .2f, k);
            }
            var trunk = new List<Vector3>(); var rr = new List<float>();
            for (int i = 0; i <= 8; i++) { float t = i / 8f; trunk.Add(c + new Vector3(Mathf.Sin(t * 3) * 1.2f, -1 + t * 24, Mathf.Cos(t * 2) * .8f)); rr.Add(Mathf.Lerp(3.4f, 1.6f, t)); }
            WMesh.Tube(b, trunk, rr, new Color(.42f, .29f, .18f), 18, .25f, 3);
            for (int k = 0; k < 7; k++)
            {
                float a = k * .9f;
                var pts = new List<Vector3> { c + new Vector3(0, 14 + k, 0), c + new Vector3(Mathf.Cos(a) * 7, 18 + k * .6f, Mathf.Sin(a) * 7), c + new Vector3(Mathf.Cos(a) * 12, 21 + k * .4f, Mathf.Sin(a) * 12) };
                WMesh.Tube(b, pts, new List<float> { 1.1f, .7f, .3f }, new Color(.40f, .28f, .18f), 8, .2f, k + 10);
            }
            WMesh.Object("Great Oak trunk", b.Build("GreatOakTrunk"), wood, props, true);
            var cb = new WMesh.Builder();
            for (int k = 0; k < 14; k++)
            {
                float a = k * .9f, d = k < 7 ? 12 : 6;
                WMesh.Blob(cb, c + new Vector3(Mathf.Cos(a) * d, 22 + (k % 3) * 2.5f, Mathf.Sin(a) * d), new Vector3(7, 4.5f, 7), new Color(.30f, .52f, .16f), new Color(.62f, .74f, .22f), .5f, k, 2);
            }
            WMesh.Object("Great Oak canopy", cb.Build("GreatOakCanopy"), leaves, props, false);
            var goal = new GameObject("Great Oak goal");
            goal.transform.SetParent(root, false);
            goal.transform.position = c + Vector3.up * 2;
            var box = goal.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = new Vector3(14, 6, 14);
            goal.AddComponent<WorldGoal>();
            var l = new GameObject("Oak glow").AddComponent<Light>();
            l.transform.SetParent(root, false); l.transform.position = c + Vector3.up * 6; l.type = LightType.Point; l.range = 30; l.intensity = 2; l.color = new Color(1, .8f, .45f);
        }

        // ------------------------------------------------------------------ ribbon terrain
        private static readonly Color[] Grass = { new(.33f, .52f, .20f), new(.30f, .50f, .36f), new(.32f, .44f, .26f), new(.45f, .46f, .30f), new(.38f, .58f, .26f) };
        private static readonly Color[] StoneCol = { new(.46f, .43f, .38f), new(.42f, .40f, .44f), new(.40f, .42f, .45f), new(.55f, .51f, .46f), new(.48f, .44f, .41f) };
        private static readonly Color Dirt = new(.50f, .40f, .28f);

        private const int Lanes = 46;          // samples across the ribbon
        private float LaneT(int j) => (j / (float)(Lanes - 1)) * 2 - 1;

        private float SideOffset(Sample m, float t)
        {
            // lanes: walkable floor in |t|<.45, walls/drops beyond; map t to metres
            float a = Mathf.Abs(t);
            float floor = m.halfW, wall = 34f;
            return Mathf.Sign(t) * (a < .45f ? a / .45f * floor : floor + (a - .45f) / .55f * wall);
        }

        private float Profile(Sample m, float x, int k)
        {
            // x: metres from centre (signed). Walls rise, drops fall; noise keeps it organic.
            float ax = Mathf.Abs(x);
            float d = ax - m.halfW;
            float h = 0;
            float n = Mathf.PerlinNoise(m.s * .045f + 100, x * .06f + 50) - .5f;
            float n2 = Mathf.PerlinNoise(m.s * .17f + 300, x * .21f + 7) - .5f;
            if (d > 0)
            {
                bool dropSide = m.drop != 0 && Mathf.Sign(x) == m.drop;
                if (dropSide) h -= Mathf.SmoothStep(0, 1, d / 5f) * 45f;
                else h += m.wallH * Mathf.SmoothStep(0, 1, d / 22f) + d * .15f;
                h += n * 4f + n2 * 1.5f;
            }
            else h += n * .9f * Mathf.Clamp01(m.halfW / 6f) + n2 * .25f;
            // gentle trail groove
            h -= .12f * Mathf.Clamp01(1 - ax / 1.6f);
            return h;
        }

        private float CutAt(int i)
        {
            // smooth the chasm walls a little along the route
            float c = route[i].cut;
            float prev = i > 0 ? route[i - 1].cut : 0, next = i < route.Count - 1 ? route[i + 1].cut : 0;
            return c > 0 && (prev == 0 || next == 0) ? c * .7f : c;
        }

        private void BuildRibbon()
        {
            const int chunk = 40;
            for (int c0 = 0; c0 < route.Count - 1; c0 += chunk)
            {
                int c1 = Mathf.Min(route.Count - 1, c0 + chunk);
                var b = new WMesh.Builder();
                for (int i = c0; i <= c1; i++)
                {
                    var m = route[i];
                    Vector3 side = Side(m);
                    float cut = CutAt(i);
                    for (int j = 0; j < Lanes; j++)
                    {
                        float t = LaneT(j);
                        float x = SideOffset(m, t);
                        float h = Profile(m, x, i) - cut;
                        Vector3 p = m.c + side * x + Vector3.up * h;
                        float wallness = Mathf.Clamp01((Mathf.Abs(x) - m.halfW) / 6f);
                        float rockiness = Mathf.Clamp01(Mathf.Max(m.rock, wallness * .85f, cut > 2 ? .9f : 0));
                        Color g = Grass[m.biome], st = StoneCol[m.biome];
                        float trail = Mathf.Clamp01(1 - Mathf.Abs(x) / 1.4f) * (cut > 0 ? 0 : 1) * (1 - m.rock);
                        float var_ = .85f + .3f * Mathf.PerlinNoise(p.x * .13f, p.z * .13f);
                        Color col = Color.Lerp(Color.Lerp(g, st, rockiness), Dirt, trail * .7f) * var_;
                        col.a = 1;
                        b.Add(p, col);
                    }
                }
                int rows = c1 - c0 + 1;
                for (int i = 0; i < rows - 1; i++)
                    for (int j = 0; j < Lanes - 1; j++)
                    {
                        int a = i * Lanes + j;
                        b.Quad(a, a + Lanes, a + Lanes + 1, a + 1);
                    }
                var go = WMesh.Object($"Ground {c0}", b.Build($"Ground{c0}"), ground, root, true);
                go.layer = GroundLayer;
                go.AddComponent<ClimbSurface>();
            }
            // trees + bushes along the walls, glow mushrooms in the mushroom valley, rocks on cliffs
            for (int i = 2; i < route.Count - 2; i += 3)
            {
                var m = route[i];
                if (m.cut > 0) continue;
                int tries = m.biome == 0 ? 3 : m.biome == 1 ? 2 : m.biome == 4 ? 1 : 1;
                for (int k = 0; k < tries; k++)
                {
                    float sideSign = rng.Next(2) == 0 ? -1 : 1;
                    if (m.drop != 0 && sideSign == m.drop) continue;
                    float x = sideSign * (m.halfW * R(.55f, 1.0f) + R(0, 9));
                    if (Mathf.Abs(x) < 2.2f) continue;
                    var idx = i;
                    after.Add(() =>
                    {
                        Vector3 p = route[idx].c + Side(route[idx]) * x;
                        p.y = Height(p);
                        if (float.IsNaN(p.y)) return;
                        switch (route[idx].biome)
                        {
                            case 0: if (rng.NextDouble() < .7) Tree(p, R(5, 9)); else Bush(p, R(.8f, 1.6f)); break;
                            case 1: Mushroom(p, p.y + R(1.5f, 5f), R(1.2f, 2.6f), glowing: rng.NextDouble() < .45); break;
                            case 2: if (rng.NextDouble() < .5) Tree(p, R(4, 7)); else Boulder(route[idx], x / Mathf.Max(1, route[idx].halfW), R(1, 2.2f)); break;
                            case 3: Boulder(route[idx], x / Mathf.Max(1, route[idx].halfW), R(.8f, 1.8f)); break;
                        }
                    });
                }
            }
        }

        // ------------------------------------------------------------------ props
        private Vector3 Side(Sample m) => Vector3.Cross(Vector3.up, m.dir).normalized;

        private Sample Lerp(int a, int b, float t)
        {
            float f = Mathf.Lerp(a, b, t);
            int i = Mathf.Clamp(Mathf.FloorToInt(f), 0, route.Count - 1);
            int j = Mathf.Clamp(i + 1, 0, route.Count - 1);
            var m = route[i];
            m.c = Vector3.Lerp(route[i].c, route[j].c, f - i);
            return m;
        }

        public float Height(Vector3 p)
        {
            if (Physics.Raycast(new Vector3(p.x, p.y + 80, p.z), Vector3.down, out var hit, 400, 1 << GroundLayer, QueryTriggerInteraction.Ignore)) return hit.point.y;
            return p.y;
        }

        private void Tree(Vector3 p, float h)
        {
            var b = new WMesh.Builder();
            int sd = RI(0, 999);
            var pts = new List<Vector3>(); var rr = new List<float>();
            Vector3 lean = new(R(-.6f, .6f), 0, R(-.6f, .6f));
            for (int i = 0; i <= 5; i++) { float t = i / 5f; pts.Add(p + Vector3.down * .4f + Vector3.up * h * .75f * t + lean * t * t); rr.Add(Mathf.Lerp(.34f, .16f, t) * h / 7); }
            WMesh.Tube(b, pts, rr, new Color(.40f, .28f, .19f), 9, .2f, sd);
            var trunk = WMesh.Object("Tree", b.Build("Tree"), wood, props, false);
            var cap = trunk.AddComponent<CapsuleCollider>(); cap.center = p - trunk.transform.position + Vector3.up * h * .35f; cap.radius = rr[0] * .9f; cap.height = h * .75f;
            var cb = new WMesh.Builder();
            Vector3 top = pts[^1];
            int clumps = RI(3, 6);
            Color c1 = Color.Lerp(new Color(.20f, .40f, .14f), new Color(.30f, .48f, .20f), R(0, 1)), c2 = Color.Lerp(new Color(.48f, .64f, .22f), new Color(.62f, .70f, .26f), R(0, 1));
            for (int k = 0; k < clumps; k++)
            {
                Vector3 o = new(R(-1, 1) * h * .22f, R(-.1f, .25f) * h, R(-1, 1) * h * .22f);
                WMesh.Blob(cb, top + o, new Vector3(1, .75f, 1) * h * R(.22f, .3f), c1, c2, .45f, sd + k, 2);
            }
            WMesh.Object("Canopy", cb.Build("Canopy"), leaves, props, false);
        }

        private void Bush(Vector3 p, float s)
        {
            var b = new WMesh.Builder();
            for (int k = 0; k < 3; k++)
                WMesh.Blob(b, p + new Vector3(R(-.4f, .4f), .3f, R(-.4f, .4f)) * s, new Vector3(1, .7f, 1) * s * R(.5f, .75f), new Color(.18f, .36f, .12f), new Color(.42f, .58f, .2f), .4f, RI(0, 999), 2);
            WMesh.Object("Bush", b.Build("Bush"), leaves, props, false);
        }

        private void Boulder(Sample m, float tSide, float size)
        {
            Vector3 p = m.c + Side(m) * tSide * m.halfW;
            p.y = Height(p);
            var b = new WMesh.Builder();
            WMesh.Blob(b, p + Vector3.up * size * .25f, new Vector3(1.2f, .8f, 1f) * size, StoneCol[m.biome] * .9f, StoneCol[m.biome] * 1.15f, .5f, RI(0, 999), 2);
            var go = WMesh.Object("Boulder", b.Build("Boulder"), rock, props, true);
        }

        private void Stone(Vector3 p, float size)
        {
            var b = new WMesh.Builder();
            WMesh.Blob(b, p, new Vector3(1.1f, .55f, 1) * size, new Color(.45f, .44f, .42f), new Color(.55f, .6f, .45f), .3f, RI(0, 999), 2);
            WMesh.Object("Stepping stone", b.Build("Stone"), rock, props, true);
        }

        private void Log(Vector3 a, Vector3 c, float r)
        {
            var b = new WMesh.Builder();
            WMesh.Tube(b, new List<Vector3> { a, Vector3.Lerp(a, c, .5f) + Vector3.down * .05f, c }, new List<float> { r, r * .95f, r * .9f }, new Color(.42f, .30f, .2f), 10, .1f, 7);
            WMesh.Object("Fallen log", b.Build("Log"), wood, props, true);
        }

        private void Mushroom(Vector3 basePos, float topY, float capR, bool glowing)
        {
            var b = new WMesh.Builder();
            int sd = RI(0, 999);
            float h = Mathf.Max(.4f, topY - basePos.y);
            Vector3 bend = new(R(-.3f, .3f), 0, R(-.3f, .3f));
            var pts = new List<Vector3> { basePos, basePos + Vector3.up * h * .5f + bend * .5f, new Vector3(basePos.x, topY - .15f, basePos.z) + bend };
            WMesh.Tube(b, pts, new List<float> { capR * .32f, capR * .22f, capR * .2f }, new Color(.92f, .86f, .78f), 10, .15f, sd);
            Color capC = glowing ? (rng.NextDouble() < .5 ? new Color(.45f, .20f, .85f) : new Color(.20f, .55f, .95f)) :
                (rng.NextDouble() < .5 ? new Color(.85f, .25f, .15f) : new Color(.90f, .62f, .25f));
            WMesh.Cap(b, new Vector3(basePos.x, topY, basePos.z) + bend, capR, capR * .35f, .18f, capC * 1.1f, capC * .8f, new Color(.95f, .88f, .82f), sd, 22);
            var go = WMesh.Object("Mushroom", b.Build("Mushroom"), glowing ? glow : mushroom, props, true);
            if (glowing && rng.NextDouble() < .35)
            {
                var l = new GameObject("Mushroom light").AddComponent<Light>();
                l.transform.SetParent(root, false); l.transform.position = new Vector3(basePos.x, topY - .4f, basePos.z);
                l.type = LightType.Point; l.range = capR * 4; l.intensity = 1.2f; l.color = capC; l.shadows = LightShadows.None;
            }
        }

        private void Water(Sample m, float along, float across, float yOffset)
        {
            var b = new WMesh.Builder();
            Vector3 side = Side(m), f = m.dir;
            Vector3 c = m.c + Vector3.up * yOffset;
            int a0 = b.Add(c - side * across / 2 - f * along / 2, new Color(.25f, .55f, .62f));
            int a1 = b.Add(c + side * across / 2 - f * along / 2, new Color(.25f, .55f, .62f));
            int a2 = b.Add(c + side * across / 2 + f * along / 2, new Color(.25f, .55f, .62f));
            int a3 = b.Add(c - side * across / 2 + f * along / 2, new Color(.25f, .55f, .62f));
            b.Quad(a0, a3, a2, a1);
            WMesh.Object("Water", b.Build("Water"), water, root, false);
        }

        private void Bridge(Vector3 a, Vector3 c, float sag)
        {
            var go = new GameObject("Rope bridge");
            go.transform.SetParent(root, false);
            var br = go.AddComponent<SwayBridge>();
            br.Build(a + Vector3.up * .05f, c + Vector3.up * .05f, sag, wood, rope);
            // anchor posts
            Vector3 d = (c - a); d.y = 0; d.Normalize();
            Vector3 sd = Vector3.Cross(Vector3.up, d);
            foreach (var end in new[] { a - d * .5f, c + d * .5f })
                foreach (float k in new[] { -1f, 1f })
                {
                    var pb = new WMesh.Builder();
                    Vector3 basePt = end + sd * k * .85f;
                    basePt.y = Height(basePt);
                    WMesh.Tube(pb, new List<Vector3> { basePt + Vector3.down * .4f, basePt + Vector3.up * 1.3f }, new List<float> { .11f, .1f }, new Color(.45f, .31f, .2f), 8);
                    var post = WMesh.Object("Bridge post", pb.Build("Post"), wood, props, true);
                    post.AddComponent<NoClimb>();
                }
        }

        private void ClimbRope(Vector3 top, float length)
        {
            var go = new GameObject("Climbing rope");
            go.transform.SetParent(root, false);
            go.transform.position = top;
            go.AddComponent<ClimbRope>().Build(length, rope);
        }

        private void PlaceCheckpoints()
        {
            foreach (var (p0, label) in checkpoints)
            {
                Vector3 p = p0; p.y = Height(p);
                var go = new GameObject("Camp: " + label);
                go.transform.SetParent(root, false);
                go.transform.position = p;
                var b = new WMesh.Builder();
                for (int k = 0; k < 8; k++)
                {
                    float a = k * .785f;
                    WMesh.Blob(b, new Vector3(Mathf.Cos(a) * .55f, .08f, Mathf.Sin(a) * .55f), new Vector3(.16f, .12f, .16f), new Color(.45f, .44f, .42f), new Color(.6f, .58f, .55f), .3f, k, 1);
                }
                for (int k = 0; k < 3; k++)
                {
                    float a = k * 2.09f;
                    WMesh.Tube(b, new List<Vector3> { new(Mathf.Cos(a) * .4f, .05f, Mathf.Sin(a) * .4f), new(0, .45f, 0) }, new List<float> { .06f, .05f }, new Color(.38f, .26f, .17f), 6);
                }
                var fire = WMesh.Object("Campfire", b.Build("Campfire"), wood, go.transform, false);
                var fl = new GameObject("Fire light").AddComponent<Light>();
                fl.transform.SetParent(go.transform, false); fl.transform.localPosition = Vector3.up * .6f;
                fl.type = LightType.Point; fl.range = 9; fl.intensity = 2.2f; fl.color = new Color(1, .6f, .25f);
                var flame = new WMesh.Builder();
                WMesh.Blob(flame, new Vector3(0, .35f, 0), new Vector3(.18f, .35f, .18f), new Color(1, .55f, .15f), new Color(1, .9f, .5f), .4f, 3, 2);
                WMesh.Object("Flame", flame.Build("Flame"), glow, go.transform, false);
                var box = go.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = new Vector3(8, 4, 8); box.center = Vector3.up * 1.5f;
                go.AddComponent<WorldCheckpoint>().label = label;
            }
        }

        // Past the end of the ground ribbon = out on the floating islands.
        public bool IsSky(Vector3 p, int nearest)
        {
            if (nearest < route.Count - 4) return false;
            Vector3 e = route[^1].c;
            return Vector3.Dot(new Vector3(p.x - e.x, 0, p.z - e.z), route[^1].dir) > 4f;
        }

        // Nearest route sample to a world position (coarse search, used by atmosphere + fall guard).
        public int NearestSample(Vector3 p, int hint)
        {
            int best = Mathf.Clamp(hint, 0, route.Count - 1);
            float bd = (route[best].c - p).sqrMagnitude;
            for (int i = Mathf.Max(0, hint - 60); i < Mathf.Min(route.Count, hint + 60); i++)
            {
                float d = (route[i].c - p).sqrMagnitude;
                if (d < bd) { bd = d; best = i; }
            }
            if (bd > 3600)
                for (int i = 0; i < route.Count; i += 4)
                {
                    float d = (route[i].c - p).sqrMagnitude;
                    if (d < bd) { bd = d; best = i; }
                }
            return best;
        }
    }
}
