using System.Collections.Generic;
using UnityEngine;

namespace GnomesDay.World
{
    // The hand-designed Gnomes Day world: five tiers stacked northward and upward, one continuous landscape.
    // Every tier is open (≈900 m across) and is left through 2-3 different ascents chosen by the player:
    //   T1 Forest valley (base 20 m)  --E1 cliff 75 m-->  T2 Mushroom highlands (base 95 m)
    //     A  east switchback trail (easy, long)   B  centre ledge wall (hard, short)   C  west waterfall steps (medium)
    //   T2 --mesa walls 75 m-->  T3 Misty mesas (tops 170 m, gorges 60 m deep between them, rope bridges network)
    //     A  mushroom shelf stairs on mesa a2    B  spiral ledge round mesa a5 (easy)   C  rope pitches on mesa a1 (hard)
    //   T3 row c mesas join the foot of T4 Mountain (175 m) terraced in 15 m cliff bands, summit 360 m
    //     A  east switchbacks (easy)   B  west ridge (medium)   C  south ledge face (hard)
    //   T5 Floating islands above the summit: west rope branch / east bridge branch, both end at the Great Oak.
    // Units: metres, x east, z north. Heights from H(x, z); all route geometry is described here so the terrain
    // baker (editor) and the prop/bot builder (runtime) agree exactly.
    public static class MapDesign
    {
        public const float SizeX = 1024, SizeZ = 2048, MinX = -512, MinZ = 0, MaxHeight = 700;
        public const float B1 = 20, B2 = 95, B3 = 170, B4 = 175, Summit = 360, GorgeFloor = 60;

        public struct Trail { public string name; public Vector3[] pts; public float width; }
        public struct Zone { public Rect rect; public float step, ledge; }

        // ------------------------------------------------------------------ tier 1 / E1
        public static readonly Vector2[] River =
        {
            new(-270, 548), new(-262, 520), new(-240, 470), new(-170, 405), new(-70, 345), new(30, 305), new(110, 230), new(190, 160), new(232, 112),
        };
        public static readonly Vector3 Lake = new(240, 0, 100);   // x, z = centre; y unused
        public const float LakeR = 46;

        public static readonly Trail E1East = new()
        {
            name = "E1 east switchbacks", width = 5,
            pts = new[] { new Vector3(300, B1, 470), new Vector3(300, B1, 505), new Vector3(360, B1 + 15, 512), new Vector3(290, B1 + 31, 524),
                new Vector3(360, B1 + 47, 536), new Vector3(290, B1 + 63, 548), new Vector3(330, B2, 566), new Vector3(330, B2, 600) },
        };
        public static readonly Zone E1Ledges = new() { rect = Rect.MinMaxRect(-45, 515, 45, 565), step = 4.5f, ledge = 2.6f };
        public static readonly Zone E1Steps = new() { rect = Rect.MinMaxRect(-296, 470, -250, 606), step = .5f, ledge = .9f };

        // ------------------------------------------------------------------ tier 2 / mesas (T3)
        public static readonly List<(string id, Vector2 c, float r)> Mesas = new()
        {
            ("a1", new(-300, 1100), 68), ("a2", new(-150, 1100), 68), ("a3", new(0, 1100), 68), ("a4", new(150, 1100), 68), ("a5", new(300, 1100), 68),
            ("b1", new(-225, 1250), 68), ("b2", new(-75, 1250), 68), ("b3", new(75, 1250), 68), ("b4", new(225, 1250), 68),
            ("c1", new(-300, 1390), 68), ("c2", new(-150, 1390), 68), ("c3", new(0, 1390), 68), ("c4", new(150, 1390), 68), ("c5", new(300, 1390), 68),
        };
        public static readonly (string a, string b)[] MesaBridges =
        {
            ("a1", "a2"), ("a2", "a3"), ("a4", "a5"), ("a1", "b1"), ("a2", "b2"), ("a3", "b2"), ("a4", "b3"), ("a5", "b4"),
            ("b1", "c1"), ("b1", "c2"), ("b2", "c3"), ("b3", "c3"), ("b3", "c4"), ("b4", "c5"), ("c2", "c3"), ("b2", "b3"),
        };
        public static float MesaTop(string id) => B3 + (id[0] - 'a') * 4 + (id[1] - '1') * .6f;

        public static readonly Zone A2Shelves = new() { rect = Rect.MinMaxRect(-172, 1026, -128, 1040), step = 1.5f, ledge = 0 };
        public static readonly Zone A1Pitches = new() { rect = Rect.MinMaxRect(-322, 1022, -278, 1046), step = 5f, ledge = 2.2f };

        // ------------------------------------------------------------------ tier 4 mountain
        public static readonly Vector2 Peak = new(0, 1840);
        public const float MountainR = 360, Terrace = 15f;
        public static readonly Trail T4East = new()
        {
            name = "T4 east switchbacks", width = 5,
            pts = Switchback(new Vector3(150, B4 + 6, 1470), new Vector3(20, Summit - 2, 1820), 9, 85),
        };
        public static readonly Trail T4Ridge = new()
        {
            name = "T4 west ridge", width = 4,
            pts = new[] { new Vector3(-270, B4 + 4, 1470), new Vector3(-220, 205, 1560), new Vector3(-170, 240, 1640), new Vector3(-110, 280, 1710),
                new Vector3(-60, 320, 1770), new Vector3(-25, Summit - 2, 1818) },
        };
        public static readonly Zone T4Face = new() { rect = Rect.MinMaxRect(-30, 1500, 30, 1815), step = 4.5f, ledge = 2.6f };

        // ------------------------------------------------------------------ tier 5 islands
        // Each branch starts at the summit plateau (radius 20). Steps: heading (deg from north), link kind, radius,
        // rise, gap (bridges/hops: edge-to-edge). Rope steps place the upper island so its rim hangs over the lower
        // island and the rope drops from that rim (rise ≤ 5 m = one stamina bar).
        public const float SummitR = 20, OakR = 20;
        public static readonly (float yaw, string link, float r, float rise, float gap)[] WestBranch =
        {
            (-30, "rope", 9, 4.6f, 0), (-12, "rope", 8, 4.6f, 0), (6, "rope", 9, 4.6f, 0), (14, "rope", 8, 4.6f, 0),
        };
        public static readonly (float yaw, string link, float r, float rise, float gap)[] EastBranch =
        {
            (38, "bridge", 10, 2, 16), (18, "bridge", 9, 3, 14), (0, "hop", 9, .3f, 1.6f), (-18, "bridge", 8, 3, 15),
        };

        // ------------------------------------------------------------------ camps and signposts
        public static readonly (Vector2 p, string label)[] Camps =
        {
            (new(0, 60), "Табір"), (new(40, 330), "Брід"), (new(0, 585), "Над скелями"), (new(330, 610), "Над серпантином"), (new(-268, 590), "Над водоспадом"),
            (new(0, 820), "Грибне нагір'я"), (new(-150, 1100), "Меза грибних сходів"), (new(300, 1100), "Спіральна меза"), (new(-300, 1100), "Канатна меза"),
            (new(-75, 1250), "Середні мези"), (new(0, 1480), "Підніжжя гори"), (new(0, 1840), "Вершина"),
        };
        public static readonly (Vector2 p, float yaw, string[] lines)[] Signs =
        {
            (new(4, 70), 0, new[] { "← Водоспад: сходинки (середньо)", "↑ Скеля з полицями (важко)", "→ Серпантин (легко, довго)" }),
            (new(6, 830), 0, new[] { "← Канатна меза (важко)", "↖ Грибні сходи (середньо)", "→ Спіральна меза (легко)" }),
            (new(6, 1490), 0, new[] { "← Гребінь (середньо)", "↑ Стіна з полицями (важко)", "→ Серпантин (легко)" }),
        };

        // ------------------------------------------------------------------ height
        public static float H(float x, float z)
        {
            float h = Tier12(x, z);
            h = Mesas3(x, z, h);
            h = Mountain(x, z, h);
            h = Rim(x, z, h);
            h = ApplyTrail(E1East, x, z, h);
            h = ApplyTrail(T4East, x, z, h);
            h = ApplyRidge(x, z, h);
            return Mathf.Clamp(h, 1, MaxHeight - 1);
        }

        private static float S(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / (e1 - e0));
            return t * t * (3 - 2 * t);
        }

        private static float Noise(float x, float z, float scale, float seed) => Mathf.PerlinNoise(x / scale + seed, z / scale + seed * 1.7f) - .5f;

        private static float Tier12(float x, float z)
        {
            // T1 basin: rolling, river channel, lake
            float t1 = B1 + 9 * Noise(x, z, 140, 3) + 3 * Noise(x, z, 37, 9) + 6 * S(150, 20, z) * (1 - S(60, 0, Mathf.Abs(x))) * 0;
            float rd = DistPolyline(River, x, z);
            t1 -= 1.8f * S(6f, 2.5f, rd);
            float ld = new Vector2(x - Lake.x, z - Lake.z).magnitude;
            t1 = Mathf.Lerp(t1, B1 - 3.2f, S(LakeR + 12, LakeR - 6, ld));
            // T2 highlands
            float t2 = B2 + 10 * Noise(x, z, 160, 11) + 3 * Noise(x, z, 41, 2);
            // E1 escarpment around z 540 (organic edge)
            float edge = 540 + 8 * Noise(x, 0, 60, 5);
            float k = S(edge - 22, edge + 22, z);
            float h = Mathf.Lerp(t1, t2, k);
            // centre ledge wall: quantised 4.5 m steps with rest ledges
            h = Quantise(E1Ledges, x, z, h, B1, 3);
            // waterfall steps: 0.8 m stairs in a ravine (carved 6 m into the cliff)
            if (InZone(E1Steps, x, z, 2))
            {
                float w = ZoneWeight(E1Steps, x, z, 6);
                float flat = Mathf.Lerp(B1, B2, S(E1Steps.rect.yMin, E1Steps.rect.yMax, z));
                float stepped = B1 + Mathf.Floor((flat - B1) / E1Steps.step) * E1Steps.step;
                h = Mathf.Lerp(h, Mathf.Min(h, stepped), w);
            }
            return h;
        }

        private static float Mesas3(float x, float z, float h)
        {
            // T2 ends at a cliff (z≈1035) down into the gorges; mesas rise from the gorge floor
            float gorge = S(1028, 1040, z) * (1 - S(1450, 1470, z));
            if (gorge <= 0) return h;
            float floor = GorgeFloor + 4 * Noise(x, z, 50, 21);
            float best = floor;
            foreach (var (id, c, r) in Mesas)
            {
                float d = new Vector2(x - c.x, z - c.y).magnitude;
                float rr = r * (1 + .06f * Noise(Mathf.Atan2(z - c.y, x - c.x) * 40, 0, 6, c.x * .01f));
                float top = MesaTop(id) + 1.5f * Noise(x, z, 30, c.y * .01f);
                float wall = S(rr + 2.5f, rr - 2.5f, d);
                float m = Mathf.Lerp(floor, top, wall);
                // a1 rope pitches: 5 m steps on the south face
                if (id == "a1") m = Quantise(A1Pitches, x, z, m, B2, 4);
                // a5 spiral ledge round the mesa: one 0.93 turn from the T2 ground to the top
                if (id == "a5") m = Spiral(x, z, c, r, m);
                best = Mathf.Max(best, m);
            }
            // row c joins the mountain foot
            float foot = S(1440, 1470, z);
            best = Mathf.Lerp(best, Mathf.Max(best, B4), foot);
            return Mathf.Lerp(h, best, gorge);
        }

        private static float Spiral(float x, float z, Vector2 c, float r, float h)
        {
            Vector2 v = new(x - c.x, z - c.y);
            float d = v.magnitude;
            if (d < r - 7 || d > r + 1) return h;
            // angle measured from due south (where the T2 ground meets the mesa), counter-clockwise
            float a = Mathf.Atan2(v.x, -v.y);          // 0 at south
            if (a < 0) a += Mathf.PI * 2;
            float t = a / (Mathf.PI * 2 * .93f);
            if (t > 1) return h;
            float ramp = Mathf.Lerp(B2 + 1, MesaTop("a5"), t);
            float band = S(r + 1, r - 1.5f, d) * S(r - 7, r - 5.5f, d);
            return Mathf.Lerp(h, ramp, band);
        }

        private static float Mountain(float x, float z, float h)
        {
            float d = new Vector2(x - Peak.x, z - Peak.y).magnitude;
            if (z < 1440) return h;
            float n = 14 * Noise(x, z, 90, 31) + 4 * Noise(x, z, 23, 7);
            float cone = B4 + (Summit - B4) * Mathf.Pow(Mathf.Clamp01(1 - d / MountainR), .85f) + n * S(20, 120, d);
            cone = Mathf.Max(cone, B4 + 3 * Noise(x, z, 60, 4));
            // summit plateau
            cone = Mathf.Lerp(cone, Summit, S(30, 18, d));
            // terrace cliffs: 15 m bands with walkable benches (organic band edges)
            float bandN = 3 * Noise(x, z, 45, 17);
            float terr = B4 + Mathf.Floor((cone - B4 + bandN) / Terrace) * Terrace;
            float smoothTerr = Mathf.Lerp(terr, cone, .12f);
            float m = d > 28 ? smoothTerr : cone;
            // south ledge face: 4.5 m steps
            if (InZone(T4Face, x, z, 4)) m = Mathf.Lerp(m, Quantise(T4Face, x, z, cone, B4, 4), ZoneWeight(T4Face, x, z, 4));
            float w = S(1440, 1480, z);
            return Mathf.Lerp(h, Mathf.Max(h * (1 - w), m), w);
        }

        private static float Rim(float x, float z, float h)
        {
            float ax = Mathf.Abs(x);
            float rim = 130 * S(440, 500, ax) + 90 * S(30, 0, z) + 60 * S(2000, 2040, z) * S(120, 200, ax);
            return h + rim * (1 + .3f * Noise(x, z, 40, 8));
        }

        // ------------------------------------------------------------------ helpers
        public static bool InZone(Zone zn, float x, float z, float pad) =>
            x > zn.rect.xMin - pad && x < zn.rect.xMax + pad && z > zn.rect.yMin - pad && z < zn.rect.yMax + pad;

        private static float ZoneWeight(Zone zn, float x, float z, float soft)
        {
            float dx = Mathf.Min(x - zn.rect.xMin, zn.rect.xMax - x), dz = Mathf.Min(z - zn.rect.yMin, zn.rect.yMax - z);
            return S(-soft, 0, Mathf.Min(dx, dz)) * 1f;
        }

        private static float Quantise(Zone zn, float x, float z, float h, float b, float soft)
        {
            if (!InZone(zn, x, z, soft)) return h;
            float q = b + Mathf.Floor((h - b) / zn.step + .0001f) * zn.step;
            return Mathf.Lerp(h, q, ZoneWeight(zn, x, z, soft));
        }

        public static float DistPolyline(IList<Vector2> pts, float x, float z)
        {
            float best = 1e9f;
            var p = new Vector2(x, z);
            for (int i = 0; i < pts.Count - 1; i++)
            {
                Vector2 a = pts[i], b = pts[i + 1], ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                best = Mathf.Min(best, (p - (a + ab * t)).magnitude);
            }
            return best;
        }

        // nearest point on a 3D trail polyline (xz distance) -> (distance, trail height there)
        public static (float d, float y) TrailAt(Trail tr, float x, float z)
        {
            float best = 1e9f, y = 0;
            var p = new Vector2(x, z);
            for (int i = 0; i < tr.pts.Length - 1; i++)
            {
                Vector2 a = new(tr.pts[i].x, tr.pts[i].z), b = new(tr.pts[i + 1].x, tr.pts[i + 1].z), ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                float d = (p - (a + ab * t)).magnitude;
                if (d < best) { best = d; y = Mathf.Lerp(tr.pts[i].y, tr.pts[i + 1].y, t); }
            }
            return (best, y);
        }

        private static float ApplyTrail(Trail tr, float x, float z, float h)
        {
            var (d, y) = TrailAt(tr, x, z);
            if (d > tr.width + 4) return h;
            float w = S(tr.width + 4, tr.width * .5f, d);
            // the trail is a shelf: cut into higher ground, fill lower ground only near its edge
            float target = h > y ? Mathf.Lerp(h, y, w) : Mathf.Lerp(h, y, S(tr.width + 1.5f, tr.width * .5f, d));
            return target;
        }

        private static float ApplyRidge(float x, float z, float h)
        {
            var (d, y) = TrailAt(T4Ridge, x, z);
            if (d > 14) return h;
            float crest = y - d * d * .12f;              // sharp ridge with falling sides
            return Mathf.Max(h, crest);
        }

        public static Vector3[] Switchback(Vector3 from, Vector3 to, int legs, float legLength)
        {
            var pts = new List<Vector3> { from };
            Vector3 dir = (to - from); dir.y = 0;
            Vector3 fwd = dir.normalized, side = Vector3.Cross(Vector3.up, fwd);
            float along = dir.magnitude / legs;
            for (int i = 1; i <= legs; i++)
            {
                float t = i / (float)legs;
                Vector3 p = from + fwd * along * i + side * ((i % 2 == 0 ? -1 : 1) * legLength * .5f) * (i == legs ? 0 : 1);
                p.y = Mathf.Lerp(from.y, to.y, t);
                pts.Add(p);
            }
            pts.Add(to);
            return pts.ToArray();
        }

        // Respawn below this height (gorges, island void); -inf where a fall just lands on lower ground.
        public static float KillY(float x, float z)
        {
            if (z > 1035 && z < 1450) return B3 - 30;          // mesa gorges
            if (z > 1975) return Summit - 25;                  // past the mountain: islands over the void
            return -1000;
        }

        public static int Tier(float x, float z, float y)
        {
            if (y > Summit + 3 && z > 1860) return 4;
            if (z > 1450) return 3;
            if (z > 1035) return 2;
            if (z > 548) return 1;
            return 0;
        }
    }
}
