using System.Collections.Generic;
using UnityEngine;

namespace GnomesDay.World
{
    // Runtime half of the hand-designed world (MapDesign): the terrain is baked into the scene by the editor; this
    // places everything else on it at load — rivers and the lake, groves of trees and giant mushrooms, the mesa
    // rope-bridge network, shelf-mushroom stairs, rope pitches, floating islands with the Great Oak, campfires,
    // signposts at the forks — and keeps the atmosphere, fall respawn and route-test waypoints.
    [DefaultExecutionOrder(-1000)]
    public sealed class WorldMap : MonoBehaviour
    {
        public Material ground, rock, wood, rope, leaves, mushroom, water, glow;
        public Transform player;
        public TrailFrontEnd frontEnd;
        public TrailAtmosphere atmosphere;
        public static WorldMap Instance { get; private set; }
        public const int GroundLayer = 8;

        // route test: for each route letter (A easy / B hard / C medium) the waypoint list
        public readonly Dictionary<char, List<(Vector3 p, int kind)>> botPaths = new();
        public Vector3 Spawn { get; private set; }
        public string Summary { get; private set; }

        private Transform root, props;
        private System.Random rng;
        private readonly Dictionary<string, Vector3> mesaTop = new();
        private readonly List<(Vector3 c, float r, string link)> islandsW = new(), islandsE = new();
        private Vector3 oak;
        private int bridges, ropes, trees, shrooms;

        private float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        private void Awake()
        {
            Instance = this;
            Build();
        }

        public void Build()
        {
            rng = new System.Random(2026);
            root = new GameObject("World map").transform;
            props = new GameObject("Props").transform; props.SetParent(root, false);
            Physics.SyncTransforms();
            Water();
            Groves();
            Mesas();
            Islands();
            Physics.SyncTransforms();
            Camps();
            Signs();
            BotPaths();
            Spawn = Ground(new Vector3(0, 0, 52));
            if (player) player.SetPositionAndRotation(Spawn + Vector3.up * .1f, Quaternion.identity);
            if (frontEnd) { frontEnd.menuEye = Spawn + new Vector3(6, 3.5f, -8); frontEnd.menuFocus = Spawn + new Vector3(0, 2, 30); }
            Views();
            if (Application.isPlaying)
            {
                gameObject.AddComponent<MapFallGuard>().map = this;
                if (atmosphere) gameObject.AddComponent<MapAtmosphere>().atm = atmosphere;
                StaticBatchingUtility.Combine(props.gameObject);
            }
            Summary = $"bridges {bridges}, ropes {ropes}, trees {trees}, mushrooms {shrooms}, routes A {botPaths['A'].Count} B {botPaths['B'].Count} C {botPaths['C'].Count} wp";
            Debug.Log("World map built: " + Summary);
            uint hash = 2166136261;
            foreach (char ch in Summary) hash = (hash ^ ch) * 16777619;
            int worldHash = (int)hash;
            GnomesDay.Net.NetSession.WorldHash = () => worldHash;
        }

        // ------------------------------------------------------------------ queries
        public static float Height(float x, float z, float from = 900)
        {
            if (Physics.Raycast(new Vector3(x, from, z), Vector3.down, out var hit, from + 50, 1 << GroundLayer, QueryTriggerInteraction.Ignore)) return hit.point.y;
            return MapDesign.H(x, z);
        }

        public static Vector3 Ground(Vector3 p) => new(p.x, Height(p.x, p.z), p.z);

        // ------------------------------------------------------------------ water
        private void Water()
        {
            var riv = MapDesign.River;
            var b = new WMesh.Builder();
            Color wc = new(.24f, .52f, .58f);
            for (int i = 0; i < riv.Length; i++)
            {
                Vector2 a = riv[Mathf.Max(0, i - 1)], c = riv[Mathf.Min(riv.Length - 1, i + 1)];
                Vector2 dir = (c - a).normalized, side = new(-dir.y, dir.x);
                float y = MapDesign.H(riv[i].x, riv[i].y) + .9f;
                if (i == 0) y = Mathf.Max(y, MapDesign.B1 + 30);
                b.Add(new Vector3(riv[i].x + side.x * 4.5f, y, riv[i].y + side.y * 4.5f), wc);
                b.Add(new Vector3(riv[i].x - side.x * 4.5f, y, riv[i].y - side.y * 4.5f), wc);
            }
            for (int i = 0; i < riv.Length - 1; i++) b.Quad(i * 2, i * 2 + 2, i * 2 + 3, i * 2 + 1);
            WMesh.Object("River", b.Build("River"), water, root, false);
            // stream down the waterfall steps
            var sb = new WMesh.Builder();
            var z0 = MapDesign.E1Steps.rect.yMin; var z1 = MapDesign.E1Steps.rect.yMax;
            int n = 0;
            for (float z = z0; z <= z1; z += 1.5f, n++)
            {
                float y = MapDesign.H(-266, z) + .12f;
                sb.Add(new Vector3(-269, y, z), wc); sb.Add(new Vector3(-263, y, z), wc);
            }
            for (int i = 0; i < n - 1; i++) sb.Quad(i * 2, i * 2 + 2, i * 2 + 3, i * 2 + 1);
            WMesh.Object("Waterfall stream", sb.Build("Stream"), water, root, false);
            // lake
            var lb = new WMesh.Builder();
            Vector3 lc = new(MapDesign.Lake.x, MapDesign.B1 - 1.0f, MapDesign.Lake.z);
            int c0 = lb.Add(lc, wc);
            for (int k = 0; k < 32; k++)
            {
                float a = k * Mathf.PI * 2 / 32;
                lb.Add(lc + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (MapDesign.LakeR + 10), wc);
            }
            for (int k = 0; k < 32; k++) lb.Tri(c0, c0 + 1 + (k + 1) % 32, c0 + 1 + k);
            WMesh.Object("Lake", lb.Build("Lake"), water, root, false);
            // a footbridge over the river near the ford camp
            Bridge(Ground(new Vector3(36, 0, 296)) + Vector3.up * .3f, Ground(new Vector3(46, 0, 318)) + Vector3.up * .3f, .15f);
        }

        // ------------------------------------------------------------------ vegetation / rocks
        private void Groves()
        {
            var forest = new (Vector2 c, float r, int n)[] { (new(-200, 200), 95, 70), (new(150, 400), 75, 45), (new(-345, 330), 65, 35), (new(345, 290), 65, 35), (new(-110, 470), 50, 25), (new(210, 30), 45, 18), (new(-300, 80), 60, 30) };
            foreach (var (c, r, n) in forest)
                for (int i = 0; i < n; i++)
                {
                    Vector2 p = c + Random2(r);
                    if (MapDesign.DistPolyline(MapDesign.River, p.x, p.y) < 8) continue;
                    if (Steep(p, .6f)) continue;
                    Tree(Ground(new Vector3(p.x, 0, p.y)), R(6, 11));
                }
            var mush = new (Vector2 c, float r, int n)[] { (new(0, 830), 110, 40), (new(-260, 760), 80, 30), (new(250, 780), 90, 30), (new(-130, 960), 60, 20), (new(150, 950), 60, 20), (new(-380, 900), 50, 14), (new(380, 920), 50, 14) };
            foreach (var (c, r, n) in mush)
                for (int i = 0; i < n; i++)
                {
                    Vector2 p = c + Random2(r);
                    if (Steep(p, .7f)) continue;
                    Vector3 g = Ground(new Vector3(p.x, 0, p.y));
                    bool giant = rng.NextDouble() < .35;
                    Mushroom(g + Vector3.down * .3f, g.y + (giant ? R(7, 14) : R(1.5f, 4.5f)), giant ? R(3.5f, 6.5f) : R(1.1f, 2.4f), rng.NextDouble() < .45);
                }
            // boulders scattered over T1/T2, and on the mountain benches
            for (int i = 0; i < 160; i++)
            {
                Vector2 p = new(R(-420, 420), R(40, 1020));
                if (MapDesign.DistPolyline(MapDesign.River, p.x, p.y) < 8 || Steep(p, .75f)) continue;
                Boulder(Ground(new Vector3(p.x, 0, p.y)), R(.8f, 2.6f), new Color(.46f, .44f, .40f));
            }
            for (int i = 0; i < 140; i++)
            {
                float a = R(0, 6.28f), d = R(40, 330);
                Vector2 p = MapDesign.Peak + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
                if (p.y < 1480 || Steep(p, .8f)) continue;
                if (rng.NextDouble() < .5) Boulder(Ground(new Vector3(p.x, 0, p.y)), R(.8f, 2.2f), new Color(.52f, .48f, .44f));
                else Tree(Ground(new Vector3(p.x, 0, p.y)), R(5, 8));
            }
        }

        private bool Steep(Vector2 p, float minNormalY)
        {
            if (Physics.Raycast(new Vector3(p.x, 900, p.y), Vector3.down, out var hit, 950, 1 << GroundLayer)) return hit.normal.y < minNormalY;
            return true;
        }

        private Vector2 Random2(float r)
        {
            float a = R(0, 6.28f), d = Mathf.Sqrt(R(0, 1)) * r;
            return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
        }

        // ------------------------------------------------------------------ T3 mesas + routes up to them
        private void Mesas()
        {
            foreach (var (id, c, r) in MapDesign.Mesas)
            {
                Vector3 top = Ground(new Vector3(c.x, 0, c.y));
                mesaTop[id] = top;
                for (int k = 0; k < 6; k++)
                {
                    Vector2 p = c + Random2(r * .7f);
                    if (rng.NextDouble() < .5) Tree(Ground(new Vector3(p.x, 0, p.y)), R(5, 8));
                    else Mushroom(Ground(new Vector3(p.x, 0, p.y)), Ground(new Vector3(p.x, 0, p.y)).y + R(2, 5), R(1.4f, 2.6f), rng.NextDouble() < .6);
                }
            }
            foreach (var (a, b) in MapDesign.MesaBridges)
            {
                var (pa, pb) = MesaAnchors(a, b);
                Bridge(pa, pb, Mathf.Clamp(Vector3.Distance(pa, pb) * .035f, .5f, 1.4f));
            }
            // a2: shelf-mushroom stairs up the south face (0.9 m per shelf, zig-zag)
            var z = MapDesign.A2Shelves.rect;
            float x0 = (z.xMin + z.xMax) / 2;
            int i = 0;
            for (float y = MapDesign.B2 + .9f; y < MapDesign.MesaTop("a2") + .5f; y += .9f, i++)
            {
                float x = x0 + (i % 2 == 0 ? -1.6f : 1.6f);
                float face = FaceZ(x, y, 1000, 1070);
                Shelf(new Vector3(x, y, face - .9f), 1.45f);
            }
            // a1: rope on every 5 m pitch of the south face
            for (float y = MapDesign.B2; y < MapDesign.MesaTop("a1") - 1; y += MapDesign.A1Pitches.step)
            {
                float face = FaceZ(-300, y + MapDesign.A1Pitches.step - .1f, 1000, 1070);
                ClimbRope(new Vector3(-300, y + MapDesign.A1Pitches.step, face - .25f), MapDesign.A1Pitches.step + .4f);
            }
        }

        // first z (walking north) where the terrain is at least height y
        private static float FaceZ(float x, float y, float zFrom, float zTo)
        {
            for (float zz = zFrom; zz < zTo; zz += .2f)
                if (Height(x, zz) >= y) return zz;
            return zTo;
        }

        private (Vector3, Vector3) MesaAnchors(string a, string b)
        {
            var ca = MapDesign.Mesas.Find(m => m.id == a); var cb = MapDesign.Mesas.Find(m => m.id == b);
            Vector2 d = (cb.c - ca.c).normalized;
            Vector2 pa = ca.c + d * (ca.r - 3.5f), pb = cb.c - d * (cb.r - 3.5f);
            return (Ground(new Vector3(pa.x, 0, pa.y)) + Vector3.up * .05f, Ground(new Vector3(pb.x, 0, pb.y)) + Vector3.up * .05f);
        }

        // ------------------------------------------------------------------ T5 islands
        private void Islands()
        {
            Vector3 summit = Ground(new Vector3(MapDesign.Peak.x, 0, MapDesign.Peak.y));
            Vector3 c = summit; float r = MapDesign.SummitR;
            foreach (var st in MapDesign.WestBranch) { (c, r) = NextIsland(c, r, st, islandsW); }
            // the Oak island hangs over the end of the rope branch
            var oakStep = (yaw: 0f, link: "rope", r: MapDesign.OakR, rise: 4.6f, gap: 0f);
            Vector3 wEnd = c; float wR = r;
            (oak, _) = NextIsland(c, r, oakStep, islandsW);
            c = summit; r = MapDesign.SummitR;
            foreach (var st in MapDesign.EastBranch) { (c, r) = NextIsland(c, r, st, islandsE); }
            // last east island bridges across to the Oak island
            Vector3 d = oak - c; d.y = 0; d.Normalize();
            Vector3 a0 = Ground2(c + d * (r - 2), c.y), a1 = Ground2(oak - d * (MapDesign.OakR - 3), oak.y);
            Bridge(a0, a1, .9f);
            islandsE.Add((oak, MapDesign.OakR, "bridge"));
            GreatOak(oak);
        }

        private Vector3 Ground2(Vector3 p, float near)
        {
            if (Physics.Raycast(new Vector3(p.x, near + 6, p.z), Vector3.down, out var hit, 30, 1 << GroundLayer)) return hit.point + Vector3.up * .05f;
            return new Vector3(p.x, near, p.z);
        }

        private (Vector3, float) NextIsland(Vector3 c, float r, (float yaw, string link, float r, float rise, float gap) st, List<(Vector3, float, string)> list)
        {
            Vector3 dir = Quaternion.Euler(0, st.yaw, 0) * Vector3.forward;
            Vector3 nc;
            if (st.link == "rope") nc = c + dir * (r * .55f + st.r * .75f) + Vector3.up * st.rise;
            else nc = c + dir * (r + st.r + st.gap) + Vector3.up * st.rise;
            Island(nc, st.r, st.link == "rope" ? .32f : 1.2f);
            Physics.SyncTransforms();
            if (st.link == "rope")
            {
                Vector3 edge = nc - dir * (st.r * .78f);
                float bottom = Ground2(edge, c.y).y;
                ClimbRope(new Vector3(edge.x, nc.y + .2f, edge.z), nc.y + .2f - bottom + .3f);
            }
            else if (st.link == "bridge")
            {
                Bridge(Ground2(c + dir * (r - 2), c.y), Ground2(nc - dir * (st.r - 2), nc.y), .8f);
            }
            list.Add((nc, st.r, st.link));
            return (nc, st.r);
        }

        private void Island(Vector3 c, float r, float depth)
        {
            var b = new WMesh.Builder();
            int sd = rng.Next(999);
            WMesh.Cap(b, c, r, .7f, .4f, new Color(.36f, .6f, .24f), new Color(.42f, .58f, .26f), new Color(.45f, .40f, .36f), sd, 28);
            var pts = new List<Vector3>(); var rad = new List<float>();
            for (int i = 0; i <= 6; i++)
            {
                float t = i / 6f;
                pts.Add(c + Vector3.down * (.3f + t * Mathf.Max(2, r * depth)) + new Vector3(Mathf.Sin(t * 5 + sd) * .5f, 0, Mathf.Cos(t * 4) * .5f));
                rad.Add(Mathf.Lerp(r * .98f, .4f, Mathf.Pow(t, .8f)));
            }
            WMesh.Tube(b, pts, rad, new Color(.48f, .43f, .40f), 22, .3f, sd);
            var go = WMesh.Object("Island", b.Build("Island"), ground, props, true);
            go.layer = GroundLayer;
            if (r > 8.5f) Tree(c + new Vector3(r * .4f, .4f, r * .3f), R(4, 6));
        }

        private void GreatOak(Vector3 c)
        {
            var b = new WMesh.Builder();
            var trunk = new List<Vector3>(); var rr = new List<float>();
            for (int i = 0; i <= 8; i++) { float t = i / 8f; trunk.Add(c + new Vector3(Mathf.Sin(t * 3) * 1.2f, -1 + t * 24, Mathf.Cos(t * 2) * .8f)); rr.Add(Mathf.Lerp(3.4f, 1.6f, t)); }
            WMesh.Tube(b, trunk, rr, new Color(.42f, .29f, .18f), 18, .25f, 3);
            for (int k = 0; k < 7; k++)
            {
                float a = k * .9f;
                WMesh.Tube(b, new List<Vector3> { c + new Vector3(0, 14 + k, 0), c + new Vector3(Mathf.Cos(a) * 7, 18 + k * .6f, Mathf.Sin(a) * 7), c + new Vector3(Mathf.Cos(a) * 12, 21 + k * .4f, Mathf.Sin(a) * 12) },
                    new List<float> { 1.1f, .7f, .3f }, new Color(.40f, .28f, .18f), 8, .2f, k + 10);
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
            goal.transform.SetParent(root, false); goal.transform.position = c + Vector3.up * 2;
            var box = goal.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = new Vector3(14, 6, 14);
            goal.AddComponent<WorldGoal>();
        }

        // ------------------------------------------------------------------ props
        private void Tree(Vector3 p, float h)
        {
            trees++;
            var b = new WMesh.Builder();
            int sd = rng.Next(999);
            var pts = new List<Vector3>(); var rr = new List<float>();
            Vector3 lean = new(R(-.6f, .6f), 0, R(-.6f, .6f));
            for (int i = 0; i <= 5; i++) { float t = i / 5f; pts.Add(p + Vector3.down * .4f + Vector3.up * h * .75f * t + lean * t * t); rr.Add(Mathf.Lerp(.34f, .16f, t) * h / 7); }
            WMesh.Tube(b, pts, rr, new Color(.40f, .28f, .19f), 9, .2f, sd);
            var trunk = WMesh.Object("Tree", b.Build("Tree"), wood, props, false);
            var cap = trunk.AddComponent<CapsuleCollider>(); cap.center = p + Vector3.up * h * .35f; cap.radius = rr[0] * .9f; cap.height = h * .75f;
            var cb = new WMesh.Builder();
            Vector3 top = pts[^1];
            Color c1 = Color.Lerp(new Color(.20f, .40f, .14f), new Color(.30f, .48f, .20f), R(0, 1)), c2 = Color.Lerp(new Color(.48f, .64f, .22f), new Color(.62f, .70f, .26f), R(0, 1));
            int clumps = rng.Next(3, 6);
            for (int k = 0; k < clumps; k++)
                WMesh.Blob(cb, top + new Vector3(R(-1, 1) * h * .22f, R(-.1f, .25f) * h, R(-1, 1) * h * .22f), new Vector3(1, .75f, 1) * h * R(.22f, .3f), c1, c2, .45f, sd + k, 2);
            WMesh.Object("Canopy", cb.Build("Canopy"), leaves, props, false);
        }

        private void Boulder(Vector3 p, float size, Color col)
        {
            var b = new WMesh.Builder();
            WMesh.Blob(b, p + Vector3.up * size * .25f, new Vector3(1.2f, .8f, 1f) * size, col * .9f, col * 1.15f, .5f, rng.Next(999), 2);
            WMesh.Object("Boulder", b.Build("Boulder"), rock, props, true);
        }

        private void Mushroom(Vector3 basePos, float topY, float capR, bool glowing)
        {
            shrooms++;
            var b = new WMesh.Builder();
            int sd = rng.Next(999);
            float h = Mathf.Max(.4f, topY - basePos.y);
            Vector3 bend = new Vector3(R(-.3f, .3f), 0, R(-.3f, .3f)) * Mathf.Min(3, h * .15f);
            var pts = new List<Vector3> { basePos, basePos + Vector3.up * h * .5f + bend * .5f, new Vector3(basePos.x, topY - .15f, basePos.z) + bend };
            WMesh.Tube(b, pts, new List<float> { capR * .3f, capR * .2f, capR * .18f }, new Color(.92f, .86f, .78f), 12, .15f, sd);
            Color capC = glowing ? (rng.NextDouble() < .5 ? new Color(.45f, .20f, .85f) : new Color(.20f, .55f, .95f)) :
                (rng.NextDouble() < .5 ? new Color(.85f, .25f, .15f) : new Color(.90f, .62f, .25f));
            WMesh.Cap(b, new Vector3(basePos.x, topY, basePos.z) + bend, capR, capR * .3f, .2f, capC * 1.1f, capC * .8f, new Color(.95f, .88f, .82f), sd, 24);
            WMesh.Object("Mushroom", b.Build("Mushroom"), glowing ? glow : mushroom, props, true);
        }

        private void Shelf(Vector3 c, float r)
        {
            shrooms++;
            var b = new WMesh.Builder();
            WMesh.Cap(b, c, r, .25f, .25f, new Color(.92f, .62f, .26f), new Color(.80f, .45f, .18f), new Color(.95f, .85f, .7f), rng.Next(999), 18);
            WMesh.Object("Shelf mushroom", b.Build("Shelf"), mushroom, props, true);
        }

        private void Bridge(Vector3 a, Vector3 c, float sag)
        {
            bridges++;
            var go = new GameObject("Rope bridge");
            go.transform.SetParent(root, false);
            go.AddComponent<SwayBridge>().Build(a, c, sag, wood, rope);
            Vector3 d = c - a; d.y = 0; d.Normalize();
            Vector3 sd = Vector3.Cross(Vector3.up, d);
            foreach (var end in new[] { a - d * .5f, c + d * .5f })
                foreach (float k in new[] { -1f, 1f })
                {
                    var pb = new WMesh.Builder();
                    Vector3 bp = end + sd * k * .85f;
                    WMesh.Tube(pb, new List<Vector3> { bp + Vector3.down * .5f, bp + Vector3.up * 1.3f }, new List<float> { .11f, .1f }, new Color(.45f, .31f, .2f), 8);
                    WMesh.Object("Bridge post", pb.Build("Post"), wood, props, true).AddComponent<NoClimb>();
                }
        }

        private void ClimbRope(Vector3 top, float length)
        {
            ropes++;
            var go = new GameObject("Climbing rope");
            go.transform.SetParent(root, false);
            go.transform.position = top;
            go.AddComponent<ClimbRope>().Build(length, rope);
        }

        private void Camps()
        {
            foreach (var (p2, label) in MapDesign.Camps)
            {
                Vector3 p = Ground(new Vector3(p2.x, 0, p2.y));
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
                WMesh.Object("Campfire", b.Build("Campfire"), wood, go.transform, false);
                var fl = new GameObject("Fire light").AddComponent<Light>();
                fl.transform.SetParent(go.transform, false); fl.transform.localPosition = Vector3.up * .6f;
                fl.type = LightType.Point; fl.range = 9; fl.intensity = 2.2f; fl.color = new Color(1, .6f, .25f);
                var flame = new WMesh.Builder();
                WMesh.Blob(flame, new Vector3(0, .35f, 0), new Vector3(.18f, .35f, .18f), new Color(1, .55f, .15f), new Color(1, .9f, .5f), .4f, 3, 2);
                WMesh.Object("Flame", flame.Build("Flame"), glow, go.transform, false);
                var box = go.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = new Vector3(10, 5, 10); box.center = Vector3.up * 2f;
                go.AddComponent<WorldCheckpoint>().label = label;
            }
        }

        private void Signs()
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            foreach (var (p2, yaw, lines) in MapDesign.Signs)
            {
                Vector3 p = Ground(new Vector3(p2.x, 0, p2.y));
                var go = new GameObject("Signpost");
                go.transform.SetParent(root, false);
                go.transform.SetPositionAndRotation(p, Quaternion.Euler(0, yaw + 180, 0));
                var b = new WMesh.Builder();
                WMesh.Box(b, Matrix4x4.Translate(new Vector3(0, 1.1f, 0)), new Vector3(.14f, 2.2f, .14f), new Color(.45f, .31f, .2f));
                for (int i = 0; i < lines.Length; i++)
                    WMesh.Box(b, Matrix4x4.Translate(new Vector3(0, 1.95f - i * .42f, -.09f)), new Vector3(2.6f, .34f, .05f), new Color(.62f, .46f, .30f));
                WMesh.Object("Sign", b.Build("Sign"), wood, go.transform, true);
                for (int i = 0; i < lines.Length; i++)
                {
                    var t = new GameObject("Text").AddComponent<TextMesh>();
                    t.transform.SetParent(go.transform, false);
                    t.transform.localPosition = new Vector3(0, 1.95f - i * .42f, -.125f);
                    t.transform.localRotation = Quaternion.Euler(0, 180, 0);
                    t.text = lines[i]; t.font = font; t.fontSize = 48; t.characterSize = .035f;
                    t.anchor = TextAnchor.MiddleCenter; t.color = new Color(.18f, .10f, .05f);
                    t.GetComponent<MeshRenderer>().sharedMaterial = font.material;
                }
            }
        }

        // ------------------------------------------------------------------ route-test waypoints
        private void BotPaths()
        {
            foreach (char route in new[] { 'A', 'B', 'C' })
            {
                var w = new List<(Vector3, int)>();
                void Walk(float x, float z) => w.Add((Ground(new Vector3(x, 0, z)), 0));
                void Line(Vector3 a, Vector3 b, float step, int kind)
                {
                    int n = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(a, b) / step));
                    for (int i = 1; i <= n; i++) { Vector3 p = Vector3.Lerp(a, b, i / (float)n); w.Add((kind == 3 ? p : Ground(p), kind)); }
                }
                void Climb(float x, float z0, float z1)
                {
                    // follow the ground profile; the bot grabs when the next point is much higher
                    for (float z = z0; z <= z1; z += .8f) w.Add((Ground(new Vector3(x, 0, z)), 0));
                }
                Walk(0, 60);
                // ---- T1 -> T2
                if (route == 'A') { Walk(150, 250); Walk(290, 440); foreach (var p in MapDesign.E1East.pts) Line(w[^1].Item1, p, 4, 0); }
                else if (route == 'B') { Walk(0, 330); Walk(0, 500); Climb(0, 505, 575); }
                else { Walk(-150, 300); Walk(-273, 455); for (float z = 470; z < 610; z += 1.2f) w.Add((Ground(new Vector3(-273, 0, z)), 0)); }
                Walk(0, 700); Walk(0, 830);
                // ---- T2 -> T3
                string start;
                if (route == 'A')
                {
                    start = "a5"; var a5 = MapDesign.Mesas.Find(m => m.id == "a5");
                    Walk(300, 1000);
                    for (float t = 0; t <= .93f; t += .02f)
                    {
                        float ang = t * Mathf.PI * 2, rr = a5.r - 3.5f;
                        w.Add((Ground(new Vector3(a5.c.x + Mathf.Sin(ang) * rr, 0, a5.c.y - Mathf.Cos(ang) * rr)), 0));
                    }
                }
                else if (route == 'B')
                {
                    start = "a2"; Walk(-150, 1012);
                    int i = 0;
                    for (float y = MapDesign.B2 + .9f; y < MapDesign.MesaTop("a2") + .5f; y += .9f, i++)
                    {
                        float x = -150 + (i % 2 == 0 ? -1.6f : 1.6f);
                        w.Add((new Vector3(x, y + .3f, FaceZ(x, y, 1000, 1070) - .9f), 1));
                    }
                }
                else { start = "a1"; Walk(-300, 1012); Climb(-300, 1014, 1060); }
                w.Add((mesaTop[start], 0));
                // ---- T3: shortest bridge path to row c
                foreach (var hop in MesaPath(start))
                {
                    var (pa, pb) = MesaAnchors(hop.a, hop.b);
                    w.Add((pa, 0));
                    Line(pa, pb, 1.2f, 3);
                    w.Add((mesaTop[hop.b], 0));
                }
                Walk(0, 1470); Walk(0, 1490);
                // ---- T4
                if (route == 'A') foreach (var p in MapDesign.T4East.pts) Line(w[^1].Item1, p, 4, 0);
                else if (route == 'B') { Walk(-250, 1470); foreach (var p in MapDesign.T4Ridge.pts) Line(w[^1].Item1, p, 4, 0); }
                else Climb(0, 1495, 1825);
                Walk(0, 1840);
                // ---- T5
                var branch = route == 'B' ? islandsW : islandsE;
                Vector3 prev = w[^1].Item1;
                foreach (var (c, r, link) in branch)
                {
                    Vector3 top = Ground2(c, c.y);
                    Vector3 dir = c - prev; dir.y = 0; dir.Normalize();
                    if (link == "rope")
                    {
                        Vector3 edge = c - dir * (r * .78f);
                        Vector3 bottom = Ground2(edge - dir * .8f, prev.y);
                        w.Add((bottom, 0));
                        w.Add((new Vector3(edge.x, c.y + .4f, edge.z), 2));
                    }
                    else if (link == "bridge") { Line(prev, top, 1.2f, 3); }
                    else { w.Add((Ground2(top - dir * (r * .9f), c.y), 1)); }
                    w.Add((top, 0));
                    prev = top;
                }
                botPaths[route] = w;
            }
        }

        private List<(string a, string b)> MesaPath(string start)
        {
            var prev = new Dictionary<string, string> { [start] = null };
            var q = new Queue<string>(); q.Enqueue(start);
            string end = null;
            while (q.Count > 0)
            {
                string cur = q.Dequeue();
                if (cur[0] == 'c') { end = cur; break; }
                foreach (var (a, b) in MapDesign.MesaBridges)
                {
                    string nx = a == cur ? b : b == cur ? a : null;
                    if (nx == null || prev.ContainsKey(nx)) continue;
                    prev[nx] = cur; q.Enqueue(nx);
                }
            }
            var path = new List<(string, string)>();
            for (string at = end; at != null && prev[at] != null; at = prev[at]) path.Insert(0, (prev[at], at));
            return path;
        }

        private void Views()
        {
            void V(int i, Vector3 eye, Vector3 look)
            {
                var v = new GameObject($"GD_View_{i}").transform; v.SetParent(root, false); v.position = eye;
                var l = new GameObject($"GD_ViewLook_{i}").transform; l.SetParent(root, false); l.position = look;
            }
            V(1, Ground(new Vector3(0, 0, 45)) + Vector3.up * 1.7f, new Vector3(0, 60, 540));
            V(2, Ground(new Vector3(260, 0, 455)) + Vector3.up * 1.7f, new Vector3(320, 70, 540));
            V(3, Ground(new Vector3(0, 0, 480)) + Vector3.up * 1.7f, new Vector3(0, 80, 560));
            V(4, Ground(new Vector3(-273, 0, 440)) + Vector3.up * 1.7f, new Vector3(-273, 80, 600));
            V(5, Ground(new Vector3(0, 0, 640)) + Vector3.up * 1.7f, new Vector3(0, 110, 1000));
            V(6, Ground(new Vector3(-150, 0, 1005)) + Vector3.up * 1.7f, new Vector3(-150, 160, 1040));
            V(7, mesaTop["a3"] + Vector3.up * 1.7f, mesaTop["b3"]);
            V(8, mesaTop["b2"] + Vector3.up * 1.7f, new Vector3(0, 260, 1700));
            V(9, Ground(new Vector3(0, 0, 1490)) + Vector3.up * 1.7f, new Vector3(0, 300, 1800));
            V(10, Ground(new Vector3(MapDesign.Peak.x, 0, MapDesign.Peak.y)) + Vector3.up * 1.7f, oak + Vector3.up * 10);
            V(11, new Vector3(0, 650, -150), new Vector3(0, 100, 900));
        }
    }
}
