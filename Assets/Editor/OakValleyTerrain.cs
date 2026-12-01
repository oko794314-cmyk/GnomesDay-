using System;
using System.Collections.Generic;
using UnityEngine;
using D = GnomesDay.World.OakValleyDesign;

namespace GnomesDay.Editor
{
    // Height field of «Долина Сплячого Дуба» on one global 0.5 m grid (3073 x 3073), sculpted in passes:
    //   base (control points on a coarse grid + noise) -> rim mountains -> escarpment cliff -> Wolf ridge crest + notch
    //   -> river bed / banks / ford -> flattened sites -> route shelves -> climbing stairs -> cave trenches.
    // Polylines (river, routes, caves) are stamped into distance fields so each pass is O(cells near the line).
    public sealed class OakValleyField
    {
        public const int N = (int)(D.Size / D.Step) + 1;     // 3073
        public readonly float[] h = new float[N * N];
        public readonly float[] surfaceBeforeCaves = new float[N * N];
        public float[] riverDist, riverY;
        public readonly List<string> log = new();

        public float At(float x, float z)
        {
            float fx = Mathf.Clamp(x / D.Step, 0, N - 1.001f), fz = Mathf.Clamp(z / D.Step, 0, N - 1.001f);
            int ix = (int)fx, iz = (int)fz; float tx = fx - ix, tz = fz - iz;
            float a = h[iz * N + ix], b = h[iz * N + ix + 1], c = h[(iz + 1) * N + ix], d = h[(iz + 1) * N + ix + 1];
            return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), tz);
        }

        public float SurfaceAt(float x, float z)
        {
            float fx = Mathf.Clamp(x / D.Step, 0, N - 1.001f), fz = Mathf.Clamp(z / D.Step, 0, N - 1.001f);
            int ix = (int)fx, iz = (int)fz; float tx = fx - ix, tz = fz - iz;
            var s = surfaceBeforeCaves;
            return Mathf.Lerp(Mathf.Lerp(s[iz * N + ix], s[iz * N + ix + 1], tx), Mathf.Lerp(s[(iz + 1) * N + ix], s[(iz + 1) * N + ix + 1], tx), tz);
        }

        public Vector3 Normal(float x, float z)
        {
            const float e = 1f;
            float hx = At(x + e, z) - At(x - e, z), hz = At(x, z + e) - At(x, z - e);
            return new Vector3(-hx, 2 * e, -hz).normalized;
        }

        private static float Ridged(float x, float z, int octaves)
        {
            float s = 0, a = .5f, norm = 0;
            for (int o = 0; o < octaves; o++) { float r = 1 - Mathf.Abs(Mathf.PerlinNoise(x, z) * 2 - 1); s += a * r * r; norm += a; x = x * 2.1f + 5.3f; z = z * 2.1f + 1.9f; a *= .5f; }
            return s / norm;
        }

        private static float Fbm(float x, float z, int octaves)
        {
            float s = 0, a = .5f, norm = 0;
            for (int o = 0; o < octaves; o++) { s += a * Mathf.PerlinNoise(x, z); norm += a; x = x * 2.03f + 17.1f; z = z * 2.03f + 9.7f; a *= .5f; }
            return s / norm;
        }

        public void Build()
        {
            var t0 = DateTime.Now;
            Base();
            Rim();
            Escarpment();
            RidgeCrest();
            River();
            Sites();
            Lake();
            Array.Copy(h, surfaceBeforeCaves, h.Length);   // for the route/ground mismatch report
            Routes();
            Walls();
            Array.Copy(h, surfaceBeforeCaves, h.Length);   // cave roofs are built up to this surface
            Caves();
            for (int i = 0; i < h.Length; i++) h[i] = Mathf.Clamp(h[i], 1f, D.MaxHeight - 2f);
            log.Add($"height field {N}x{N} built in {(DateTime.Now - t0).TotalSeconds:F1} s");
        }

        // ------------------------------------------------------------------ base
        public float[] routeDist;

        private void Base()
        {
            routeDist = new float[N * N]; Array.Fill(routeDist, 999f);
            var rd = new float[N * N]; var ry = new float[N * N];
            foreach (var r in D.Routes)
            {
                Stamp(D.RoutePoints(r), 95f, rd, ry);
                for (int i = 0; i < rd.Length; i++) if (rd[i] < routeDist[i]) routeDist[i] = rd[i];
            }
            foreach (var (c, _, outer, _) in D.Sites)
                ForCircle(c, outer + 60, (i, wx, wz, d) => routeDist[i] = Mathf.Min(routeDist[i], Mathf.Max(0, d - outer)));
            // control points: designed heights + every route node that walks on open ground
            var ctrl = new List<Vector3>();
            foreach (var c in D.Control) ctrl.Add(c);  // already (x, z, h)
            foreach (var r in D.Routes)
                foreach (var nd in r.nodes)
                    if (nd.kind is D.Kind.Walk or D.Kind.Ledge or D.Kind.Ford) ctrl.Add(new Vector3(nd.p.x, nd.p.z, nd.p.y));
            const float cell = 8f;
            int cn = (int)(D.Size / cell) + 1;
            var coarse = new float[cn * cn];
            for (int j = 0; j < cn; j++)
                for (int i = 0; i < cn; i++)
                {
                    float x = i * cell, z = j * cell, sw = 0, sh = 0;
                    foreach (var c in ctrl)
                    {
                        float d2 = (c.x - x) * (c.x - x) + (c.y - z) * (c.y - z);
                        float w = 1f / Mathf.Pow(d2 + 40f * 40f, 1.5f);
                        sw += w; sh += w * c.z;
                    }
                    coarse[j * cn + i] = sh / sw;
                }
            for (int z = 0; z < N; z++)
                for (int x = 0; x < N; x++)
                {
                    float wx = x * D.Step, wz = z * D.Step;
                    float fx = wx / cell, fz = wz / cell;
                    int ix = Mathf.Min((int)fx, cn - 2), iz = Mathf.Min((int)fz, cn - 2);
                    float tx = fx - ix, tz = fz - iz;
                    // smoothstep the bilinear weights: no creases along the coarse cells
                    tx = tx * tx * (3 - 2 * tx); tz = tz * tz * (3 - 2 * tz);
                    float b = Mathf.Lerp(Mathf.Lerp(coarse[iz * cn + ix], coarse[iz * cn + ix + 1], tx),
                        Mathf.Lerp(coarse[(iz + 1) * cn + ix], coarse[(iz + 1) * cn + ix + 1], tx), tz);
                    // rolling ground: broad swells + small hummocks, rougher up high
                    float rough = Mathf.Lerp(.6f, 1.4f, Mathf.InverseLerp(100, 400, b));
                    // the routes run along benches and valley floors; knolls, spurs and gullies rise away from them
                    float away = D.S(14f, 90f, routeDist[z * N + x]);
                    int zone = D.ZoneAt(wx, wz);
                    float amp = zone switch { 2 => 22f, 4 => 16f, 5 => 26f, 6 => 14f, 7 => 30f, 8 => 20f, _ => 12f };
                    float ridged = 1 - Mathf.Abs(Fbm(wx * .0085f + 21, wz * .0085f + 4, 4) * 2 - 1);
                    b += (ridged * ridged - .35f) * amp * away;
                    b += (Fbm(wx * .0045f, wz * .0045f, 3) - .5f) * 14f * rough;
                    b += (Fbm(wx * .03f + 7, wz * .03f + 3, 3) - .5f) * 2.4f * rough;
                    h[z * N + x] = b;
                }
        }

        // ------------------------------------------------------------------ rim mountains (closed bowl, notch at the pass)
        private void Rim()
        {
            Vector2 a = new(1272, 1340), b = new(1536, 1520);
            for (int z = 0; z < N; z++)
                for (int x = 0; x < N; x++)
                {
                    float wx = x * D.Step, wz = z * D.Step;
                    float d = Mathf.Min(Mathf.Min(wx, wz), Mathf.Min(D.Size - wx, D.Size - wz));
                    // irregular foot line of the mountains (not a square)
                    d += (Fbm(wx * .005f + 40, wz * .005f + 12, 3) - .5f) * 150f;
                    if (d > 200) continue;
                    float k = D.S(200, 10, d);
                    // the river leaves in the south through a low gap
                    if (wz < 200) k *= Mathf.Lerp(1, .15f, D.S(140, 60, Mathf.Abs(wx - 455)));
                    // the pass notch toward the next biome
                    float notch = SegDist(new Vector2(wx, wz), a, b);
                    k *= D.S(28, 70, notch);
                    // broad ridged massifs with sharper crests on top (no needle spikes)
                    float big = Ridged(wx * .0032f + 3, wz * .0032f + 11, 4), detail = Ridged(wx * .011f + 7, wz * .011f + 2, 3);
                    float peaks = 110f + big * big * 300f + detail * 45f * big;
                    h[z * N + x] += k * k * peaks;
                    // beyond the notch: flat-ish saddle toward the next biome
                    if (notch < 30 && wx > 1290) h[z * N + x] = Mathf.Lerp(h[z * N + x], 462f + (wx - 1290) * .03f, D.S(30, 10, notch));
                }
        }

        // ------------------------------------------------------------------ escarpment
        private void Escarpment()
        {
            for (int z = 0; z < N; z++)
            {
                float wz = z * D.Step;
                if (wz < 520 || wz > 760) continue;
                for (int x = 0; x < N; x++)
                {
                    float wx = x * D.Step;
                    float wxk = D.S(D.EscX0 - 30, D.EscX0, wx) * D.S(D.EscX1 + 30, D.EscX1, wx);
                    if (wxk <= 0) continue;
                    float dz = wz - D.EscZ(wx) + (Fbm(wx * .05f, wz * .05f, 2) - .5f) * 4f;
                    int i = z * N + x;
                    float v = h[i], target;
                    if (dz <= -3) target = Mathf.Lerp(v, Mathf.Min(v, D.EscLow), D.S(-70, -3, dz));
                    else if (dz >= 3) target = Mathf.Lerp(v, Mathf.Max(v, D.EscHigh), D.S(70, 3, dz));
                    else target = Mathf.Lerp(D.EscLow, D.EscHigh, D.S(-3, 3, dz)) + (Fbm(wx * .2f, wz * .2f, 2) - .5f) * 1.5f;
                    h[i] = Mathf.Lerp(v, target, wxk);
                }
            }
        }

        // ------------------------------------------------------------------ Wolf ridge: knife crest with a 3 m top, notch
        private void RidgeCrest()
        {
            var dist = new float[N * N]; var y = new float[N * N];
            Stamp(D.Ridge, 70f, dist, y);
            for (int i = 0; i < h.Length; i++)
            {
                if (dist[i] > 69f) continue;
                float d = Mathf.Max(0, dist[i] - 1.5f);
                float crest = y[i] - .05f * d * d - .25f * d;
                h[i] = Mathf.Max(h[i], crest);
            }
            // notch through the crest (rope bridge site)
            ForCircle(D.Notch, D.NotchHalf + 3, (i, wx, wz, d) =>
            {
                float cy = D.Nearest(D.Ridge, wx, wz).y;
                h[i] = Mathf.Lerp(h[i], Mathf.Min(h[i], cy - D.NotchDepth), D.S(D.NotchHalf + 2, D.NotchHalf - 1, d));
            });
        }

        // ------------------------------------------------------------------ river
        private void River()
        {
            riverDist = new float[N * N]; riverY = new float[N * N];
            Stamp(D.River, 60f, riverDist, riverY);
            for (int i = 0; i < h.Length; i++)
            {
                float d = riverDist[i];
                if (d > 59f) continue;
                float w = riverY[i];
                int x = i % N, z = i / N;
                float wx = x * D.Step, wz = z * D.Step;
                float ford = D.S(26, 12, Vector2.Distance(new Vector2(wx, wz), D.Ford));
                // banks: at most ~40 deg up from the water within 60 m (a V-valley / gorge where the ground is high)
                h[i] = Mathf.Min(h[i], w + .7f + Mathf.Max(0, d - D.RiverHalfWidth) * Mathf.Lerp(.85f, .3f, ford));
                // bed: deep in the river, shallow at the ford
                float bed = Mathf.Lerp(w - 1.7f, w - .45f, ford) + (Fbm(wx * .15f, wz * .15f, 2) - .5f) * .5f;
                h[i] = Mathf.Lerp(h[i], Mathf.Min(h[i], bed), D.S(D.RiverHalfWidth + 1.5f, D.RiverHalfWidth - 2f, d));
            }
        }

        // ------------------------------------------------------------------ forest lake: a round basin with soft shores
        public float lakeLevel;

        private void Lake()
        {
            lakeLevel = At(D.Lake.x, D.Lake.y) - .6f;
            float floor = lakeLevel - 3.2f;
            ForCircle(D.Lake, D.LakeR + 30, (i, wx, wz, d) =>
            {
                float wobble = (Fbm(wx * .04f + 5, wz * .04f + 2, 2) - .5f) * 10f;
                float e = d + wobble - D.LakeR;                       // < 0 inside the shore line
                float bed = lakeLevel + Mathf.Max(-3.2f, e * .22f);   // gentle shelf down to the floor
                float bank = lakeLevel + .25f + Mathf.Max(0, e) * .35f;
                h[i] = e < 0 ? Mathf.Min(h[i], bed) : Mathf.Min(h[i], bank);
                if (e < 0) h[i] = Mathf.Max(h[i], floor);
            });
            log.Add($"forest lake at {D.Lake}, water {lakeLevel:F1} m");
        }

        // ------------------------------------------------------------------ flattened sites
        private void Sites()
        {
            foreach (var (c, inner, outer, _) in D.Sites)
            {
                float target = At(c.x, c.y);
                ForCircle(c, outer, (i, wx, wz, d) => h[i] = Mathf.Lerp(h[i], target, D.S(outer, inner, d)));
                log.Add($"site {c} at {target:F1} m");
            }
        }

        // ------------------------------------------------------------------ routes: shelves cut into slopes, small fills
        private void Routes()
        {
            var dist = new float[N * N]; var y = new float[N * N];
            // walk / ledge nodes follow the sculpted ground (sites are already flat); the fixed ones keep their design
            // height: start, ford, cave, climb tops, bridge ends and the node right before a climb / bridge / cave
            foreach (var r in D.Routes)
            {
                for (int k = 1; k < r.nodes.Length; k++)
                {
                    var nd = r.nodes[k];
                    bool nextFixed = k + 1 < r.nodes.Length && r.nodes[k + 1].kind is D.Kind.Climb or D.Kind.Bridge or D.Kind.Cave;
                    if (nd.kind is D.Kind.Walk or D.Kind.Ledge && !nextFixed) r.nodes[k].p.y = At(nd.p.x, nd.p.z);
                }
                for (int k = 1; k < r.nodes.Length; k++)
                {
                    Vector3 a = r.nodes[k - 1].p, b = r.nodes[k].p;
                    float run = Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z)), grade = Mathf.Abs(b.y - a.y) / Mathf.Max(1, run);
                    if (grade > .35f && r.nodes[k].kind is not (D.Kind.Climb or D.Kind.Bridge))
                        log.Add($"  route {r.id} steep: ({a.x:F0},{a.z:F0}) {a.y:F0} m -> ({b.x:F0},{b.z:F0}) {b.y:F0} m, {grade * 100:F0}% over {run:F0} m");
                }
            }
            foreach (var r in D.Routes)
            {
                // each run of plain (walk / ledge / ford) segments is a separate polyline
                var run = new List<Vector3>();
                void Flush()
                {
                    if (run.Count >= 2) Shelf(run.ToArray(), r.width, dist, y);
                    run.Clear();
                }
                for (int k = 0; k < r.nodes.Length; k++)
                {
                    var nd = r.nodes[k];
                    bool plainEnd = nd.kind is D.Kind.Walk or D.Kind.Ledge or D.Kind.Ford;
                    if (!plainEnd) { Flush(); continue; }
                    // the segment arriving at a plain node is plain only if the previous node is plain too
                    if (k > 0 && !(r.nodes[k - 1].kind is D.Kind.Walk or D.Kind.Ledge or D.Kind.Ford)) Flush();
                    run.Add(nd.p);
                }
                Flush();
                // report how far the designed path is from the ground it crosses
                float worst = 0; Vector3 at = default;
                foreach (var nd in r.nodes)
                {
                    if (nd.kind is D.Kind.Cave or D.Kind.Climb or D.Kind.Bridge) continue;
                    float g = surfaceBeforeCaves[Idx(nd.p.x, nd.p.z)], dy = Mathf.Abs(g - nd.p.y);
                    if (dy > worst) { worst = dy; at = nd.p; }
                    if (dy > 5f) log.Add($"  route {r.id} node ({nd.p.x:F0}, {nd.p.z:F0}) designed {nd.p.y:F0} m, ground {g:F1} m");
                }
                log.Add($"route {r.id} {r.name}: {D.RouteLength(r):F0} m along nodes, worst node/ground mismatch {worst:F1} m at {at}");
            }
        }

        private void Shelf(Vector3[] pts, float width, float[] dist, float[] y)
        {
            Stamp(pts, width + 8f, dist, y);
            float half = width * .5f;
            for (int i = 0; i < h.Length; i++)
            {
                float d = dist[i];
                if (d > width + 7.9f) continue;
                float v = h[i], ty = y[i];
                if (v > ty) h[i] = Mathf.Lerp(v, ty, D.S(half + 6f, half, d));          // cut: a shelf with a soft bank
                else h[i] = Mathf.Lerp(v, ty, D.S(half + 2.5f, half, d));               // fill: a low embankment
            }
        }

        // ------------------------------------------------------------------ climbing stairs: 4.5 m risers, rest treads
        private void Walls()
        {
            foreach (var w in D.Walls)
            {
                float pitch = w.ledge + .6f;
                for (int z = (int)((w.rect.yMin - 3) / D.Step); z <= (int)((w.rect.yMax + 3) / D.Step); z++)
                    for (int x = (int)((w.rect.xMin - 3) / D.Step); x <= (int)((w.rect.xMax + 3) / D.Step); x++)
                    {
                        float wx = x * D.Step, wz = z * D.Step;
                        float ex = Mathf.Min(wx - w.rect.xMin, w.rect.xMax - wx), ez = Mathf.Min(wz - w.rect.yMin, w.rect.yMax - wz);
                        float k = D.S(-3, 0, Mathf.Min(ex, ez));
                        if (k <= 0) continue;
                        float u = wz - w.rect.yMin;
                        float steps = Mathf.Floor(u / pitch);
                        float riser = D.S(pitch - .6f, pitch, u - steps * pitch);    // the vertical part of the step
                        float wallH = w.baseY + (steps + riser) * w.step;
                        int i = z * N + x;
                        h[i] = Mathf.Lerp(h[i], Mathf.Min(h[i], wallH), k);
                    }
                log.Add($"wall '{w.name}': top of stair {w.baseY + Mathf.Floor(w.rect.height / pitch) * w.step:F0} m, ground at the top edge {At(w.rect.center.x, w.rect.yMax):F0} m");
            }
        }

        // ------------------------------------------------------------------ caves: trenches (roofed by the builder)
        private void Caves()
        {
            var dist = new float[N * N]; var y = new float[N * N];
            for (int c = 0; c < D.Caves.Length; c++)
            {
                Stamp(D.CaveXYZ(c), D.CaveHalfWidth + 1.5f, dist, y);
                for (int i = 0; i < h.Length; i++)
                {
                    if (dist[i] > D.CaveHalfWidth + 1.4f) continue;
                    h[i] = Mathf.Lerp(h[i], Mathf.Min(h[i], y[i]), D.S(D.CaveHalfWidth + 1f, D.CaveHalfWidth - .3f, dist[i]));
                }
            }
            float hallY = D.CaveFloor[0][^1];
            ForCircle(D.CaveHall, D.CaveHallR + 1, (i, wx, wz, d) => h[i] = Mathf.Lerp(h[i], Mathf.Min(h[i], hallY), D.S(D.CaveHallR + .8f, D.CaveHallR - .5f, d)));
        }

        // ------------------------------------------------------------------ helpers
        public static int Idx(float x, float z) =>
            Mathf.Clamp(Mathf.RoundToInt(z / D.Step), 0, N - 1) * N + Mathf.Clamp(Mathf.RoundToInt(x / D.Step), 0, N - 1);

        private static float SegDist(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - (a + ab * t)).magnitude;
        }

        private void ForCircle(Vector2 c, float r, Action<int, float, float, float> f)
        {
            int x0 = Mathf.Max(0, (int)((c.x - r) / D.Step)), x1 = Mathf.Min(N - 1, (int)((c.x + r) / D.Step) + 1);
            int z0 = Mathf.Max(0, (int)((c.y - r) / D.Step)), z1 = Mathf.Min(N - 1, (int)((c.y + r) / D.Step) + 1);
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    float wx = x * D.Step, wz = z * D.Step, d = Vector2.Distance(c, new Vector2(wx, wz));
                    if (d <= r) f(z * N + x, wx, wz, d);
                }
        }

        // distance (xz) to a 3D polyline within `reach`, and the polyline height at the nearest point
        public static void Stamp(IList<Vector3> pts, float reach, float[] dist, float[] y)
        {
            Array.Fill(dist, float.MaxValue);
            for (int s = 0; s < pts.Count - 1; s++)
            {
                Vector3 a = pts[s], b = pts[s + 1];
                Vector2 a2 = new(a.x, a.z), b2 = new(b.x, b.z), ab = b2 - a2;
                float len2 = Mathf.Max(1e-4f, ab.sqrMagnitude);
                int x0 = Mathf.Max(0, (int)((Mathf.Min(a.x, b.x) - reach) / D.Step)), x1 = Mathf.Min(N - 1, (int)((Mathf.Max(a.x, b.x) + reach) / D.Step) + 1);
                int z0 = Mathf.Max(0, (int)((Mathf.Min(a.z, b.z) - reach) / D.Step)), z1 = Mathf.Min(N - 1, (int)((Mathf.Max(a.z, b.z) + reach) / D.Step) + 1);
                for (int z = z0; z <= z1; z++)
                    for (int x = x0; x <= x1; x++)
                    {
                        Vector2 p = new(x * D.Step, z * D.Step);
                        float t = Mathf.Clamp01(Vector2.Dot(p - a2, ab) / len2);
                        float d = (p - (a2 + ab * t)).magnitude;
                        int i = z * N + x;
                        if (d < dist[i]) { dist[i] = d; y[i] = Mathf.Lerp(a.y, b.y, t); }
                    }
            }
        }
    }
}
