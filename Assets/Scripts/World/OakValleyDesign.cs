using System.Collections.Generic;
using UnityEngine;

namespace GnomesDay.World
{
    // «Долина Сплячого Дуба» — the first biome (greybox stage). Hand-designed geography as data, shared by the
    // terrain baker (editor), the greybox props and the route bot, so they always agree.
    //   Bowl 1536 x 1536 m rising from the broken camp in the south-west (≈90 m) to the Bear Gate pass in the
    //   north-east (≈455 m). The Great Oak floats on an island above the pass and is the compass from everywhere.
    //   Eight zones, three routes that cross at two nodes (the Ruins plaza and the Ridge saddle).
    // Units: metres, x east, z north, y up.
    public static class OakValleyDesign
    {
        public const float Size = 1536f, MaxHeight = 700f;
        public const int Tiles = 6;                     // 6 x 6 terrain tiles of 256 m
        public const float TileSize = Size / Tiles;
        public const float Step = .5f;                  // height sample spacing (m)

        public enum Kind { Walk = 0, Sprint = 1, Climb = 2, Bridge = 3, Ford = 4, Cave = 5, Ledge = 6 }

        public struct Node
        {
            public Vector3 p; public Kind kind;
            public Node(float x, float z, float y, Kind k = Kind.Walk) { p = new Vector3(x, y, z); kind = k; }
        }

        public sealed class Route
        {
            public char id; public string name, label; public Color colour; public float width; public Node[] nodes;
        }

        // ------------------------------------------------------------------ zones
        public static readonly (int id, string name, Vector2 c, float r, string mood)[] Zones =
        {
            (1, "Розбитий табір", new(220, 200), 70, "Затишна галявина, повалені намети"),
            (2, "Смерекова гущавина", new(340, 420), 190, "Густий темний ліс, коріння, струмки"),
            (3, "Бірюзова річка Черемош", new(560, 420), 120, "Бурхлива річка, пороги, водоспад"),
            (4, "Грибна полонина", new(1030, 560), 300, "Відкрита полонина, гігантські гриби"),
            (5, "Кришталеві печери", new(560, 820), 130, "Підземні зали, три виходи"),
            (6, "Руїни Старих Гномів", new(900, 1040), 110, "Моховиті арки, сходи, вежа"),
            (7, "Вовчий хребет", new(650, 1180), 260, "Скелі, вузькі виступи, осипи"),
            (8, "Ведмежа Брама", new(1275, 1340), 90, "Кам'яні ворота, лігво ведмедя"),
        };

        public static int ZoneAt(float x, float z)
        {
            int best = 0; float bd = float.MaxValue;
            foreach (var zn in Zones)
            {
                float d = Vector2.Distance(zn.c, new Vector2(x, z)) / zn.r;
                if (d < bd) { bd = d; best = zn.id; }
            }
            return best;
        }

        public static string ZoneName(int id) { foreach (var z in Zones) if (z.id == id) return z.name; return "?"; }

        // ------------------------------------------------------------------ key places
        public static readonly Vector3 Camp = new(220, 92, 200);
        public static readonly Vector3 RuinsPlaza = new(900, 300, 1040);     // node A: easy + medium
        public static readonly Vector3 RidgeSaddle = new(950, 425, 1320);    // node B: medium + hard
        public static readonly Vector3 Gate = new(1272, 455, 1340);          // the pass, bear lair
        public static readonly Vector3 OakIsland = new(1345, 540, 1440);     // floating island top centre
        public const float GateR = 34f, RuinsR = 26f, OakIslandR = 26f;

        // base elevation control points: Vector3(x, z, height) — interpolated on a coarse grid, then sculpted
        public static readonly Vector3[] Control =
        {
            // south lowland, camp, forest
            new(220, 200, 92), new(60, 60, 104), new(420, 110, 96), new(110, 380, 124), new(330, 330, 116), new(280, 540, 152),
            new(470, 520, 156), new(200, 640, 162), new(600, 300, 110),
            // east meadow (Грибна полонина)
            new(780, 250, 140), new(950, 300, 172), new(1200, 250, 198), new(1420, 300, 220), new(900, 560, 200),
            new(1150, 600, 222), new(1000, 800, 240), new(1250, 850, 262), new(1400, 640, 248), new(1460, 950, 300),
            // massif above the escarpment (caves inside), ruins plateau
            new(300, 760, 232), new(480, 760, 246), new(640, 820, 258), new(420, 880, 284), new(560, 930, 284),
            new(850, 1000, 298), new(980, 1080, 308), new(780, 1110, 312), new(1100, 1000, 296), new(1180, 1100, 322),
            // ridge flanks, gate, north-east
            new(250, 1100, 318), new(520, 1180, 352), new(740, 1300, 388), new(1020, 1260, 392), new(1300, 1120, 344),
            new(1420, 1200, 380), new(1150, 1240, 410), new(1272, 1340, 455), new(1440, 1440, 470), new(1100, 1440, 470),
            new(860, 1420, 440), new(1450, 1080, 330),
        };

        // ------------------------------------------------------------------ escarpment (z_e(x)): 35-40 m cliff
        // between the forest (≤165 m) and the massif (≥200 m), from x 170 to 700. The river falls over it.
        public const float EscX0 = 170, EscX1 = 700, EscLow = 164, EscHigh = 201;
        public static float EscZ(float x) => 640f + 22f * Mathf.Sin(x * .012f) + 8f * Mathf.Sin(x * .041f + 1.3f);

        // ------------------------------------------------------------------ river Черемош (x, z, water level)
        public static readonly Vector3[] River =
        {
            new(870, 294, 1160), new(820, 280, 1060), new(790, 262, 960), new(755, 244, 870), new(705, 222, 765),
            new(672, 204, 690), new(664, 200, 671),   // waterfall lip
            new(662, 159, 666), new(656, 158, 650),   // plunge pool new(630, 156, 600), new(600, 148, 520), new(565, 128, 410), new(538, 108, 320),
            new(528, 100, 262), new(505, 95, 200), new(480, 91, 130), new(455, 86, 30), new(445, 84, -30),
        };
        public static readonly Vector2 Ford = new(530, 262);
        // the forest lake (Смерекове озеро) between the medium and the hard route
        public static readonly Vector2 Lake = new(418, 505);
        public const float LakeR = 34f;
        public const float RiverHalfWidth = 7f;

        // ------------------------------------------------------------------ Wolf ridge crest (x, z, height)
        public static readonly Vector3[] Ridge =   // (x, crest height, z)
        {
            new(300, 322, 950), new(450, 346, 1060), new(600, 374, 1170), new(780, 402, 1262),
            new(950, 425, 1320), new(1060, 436, 1342), new(1180, 446, 1348), new(1272, 455, 1340),
        };
        // a notch cut through the crest, crossed by a rope bridge (broken-bridge site)
        public static readonly Vector2 Notch = new(1120, 1346);
        public const float NotchHalf = 7f, NotchDepth = 22f;

        // ------------------------------------------------------------------ caves (tunnel floor polylines)
        public const float CaveHalfWidth = 2.4f, CaveHeadroom = 4.6f;
        public static readonly Vector3[][] Caves =
        {
            // entrance at the foot of the escarpment next to the waterfall -> the junction hall
            new[] { new Vector3(640, 0, 628), new Vector3(640, 0, 652), new Vector3(618, 0, 700), new Vector3(572, 0, 760), new Vector3(548, 0, 830) },
            // exit 1: up to the ruins plateau
            new[] { new Vector3(548, 0, 830), new Vector3(620, 0, 880), new Vector3(700, 0, 930), new Vector3(770, 0, 968) },
            // exit 2: to the foot of the Wolf ridge
            new[] { new Vector3(548, 0, 830), new Vector3(510, 0, 890), new Vector3(470, 0, 930), new Vector3(428, 0, 966) },
            // exit 3: a vista ledge high in the gorge wall over the river (rope down)
            new[] { new Vector3(548, 0, 830), new Vector3(600, 0, 805), new Vector3(660, 0, 795), new Vector3(702, 0, 790) },
        };
        // floor heights along each cave polyline (same indexing)
        public static readonly float[][] CaveFloor =
        {
            new[] { 163.5f, 164.5f, 182f, 200f, 219f },
            new[] { 219f, 238f, 258f, 280f },
            new[] { 219f, 245f, 270f, 294f },
            new[] { 219f, 226f, 233f, 238f },
        };
        public static readonly Vector2 CaveHall = new(548, 830);
        public const float CaveHallR = 9f;

        // ------------------------------------------------------------------ climbing walls (quantised steps)
        // rect on the face, step height, rest-ledge depth: stamina covers ≈5-6 m, so a rest every 4.5 m
        public struct Wall { public string name; public Rect rect; public float baseY, step, ledge; }
        public static readonly Wall[] Walls =
        {
            new() { name = "Стіна над водоспадом", rect = Rect.MinMaxRect(372, 600, 398, 672), baseY = EscLow, step = 4.5f, ledge = 2.4f },
            new() { name = "Друга стіна (до хребта)", rect = Rect.MinMaxRect(360, 870, 384, 930), baseY = 285, step = 4.5f, ledge = 2.4f },
        };

        // ------------------------------------------------------------------ routes
        public static readonly Route Easy = new()
        {
            id = 'A', name = "Пастуша стежка", label = "легкий, довгий", colour = new Color(.25f, .55f, 1f), width = 4.5f,
            nodes = new[]
            {
                new Node(220, 200, 92), new Node(330, 214, 95), new Node(440, 236, 99), new Node(505, 252, 100.5f),
                new Node(530, 262, 99.4f, Kind.Ford), new Node(556, 270, 100.5f), new Node(650, 300, 114), new Node(780, 330, 138),
                new Node(900, 400, 166), new Node(980, 520, 192), new Node(1050, 650, 214), new Node(1120, 780, 236),
                new Node(1100, 900, 258), new Node(1020, 975, 280), new Node(950, 1015, 294), new Node(900, 1040, 300),
                new Node(1000, 1078, 308), new Node(1150, 1080, 322), new Node(1300, 1118, 344), new Node(1385, 1170, 362),
                new Node(1300, 1205, 380), new Node(1392, 1245, 400), new Node(1305, 1280, 420), new Node(1365, 1312, 438),
                new Node(1300, 1336, 452), new Node(1272, 1340, 455),
            },
        };

        public static readonly Route Medium = new()
        {
            id = 'B', name = "Річка й печери", label = "середній", colour = new Color(1f, .78f, .2f), width = 3.5f,
            nodes = new[]
            {
                new Node(220, 200, 92), new Node(300, 280, 104), new Node(420, 370, 124), new Node(505, 430, 138),
                new Node(560, 520, 150), new Node(605, 592, 160), new Node(632, 618, 163.5f),
                new Node(640, 652, 164.5f, Kind.Cave), new Node(618, 700, 182, Kind.Cave), new Node(572, 760, 200, Kind.Cave),
                new Node(548, 830, 219, Kind.Cave), new Node(620, 880, 238, Kind.Cave), new Node(700, 930, 258, Kind.Cave),
                new Node(770, 968, 280, Kind.Cave), new Node(830, 1010, 292), new Node(900, 1040, 300),
                new Node(925, 1110, 318), new Node(870, 1140, 328), new Node(945, 1170, 342), new Node(870, 1200, 356),
                new Node(945, 1228, 370), new Node(905, 1252, 382), new Node(962, 1272, 396), new Node(902, 1292, 410),
                new Node(940, 1312, 422), new Node(950, 1320, 425), new Node(1060, 1342, 436, Kind.Ledge),
                new Node(1110, 1346, 439, Kind.Ledge), new Node(1130, 1346, 440, Kind.Bridge), new Node(1180, 1348, 446, Kind.Ledge),
                new Node(1272, 1340, 455),
            },
        };

        public static readonly Route Hard = new()
        {
            id = 'C', name = "Прямо вгору", label = "важкий, короткий", colour = new Color(1f, .3f, .25f), width = 2.6f,
            nodes = new[]
            {
                new Node(220, 200, 92), new Node(262, 320, 112), new Node(330, 450, 136), new Node(380, 585, 160),
                new Node(385, 600, 164), new Node(385, 676, 201, Kind.Climb), new Node(392, 700, 206), new Node(400, 780, 238),
                new Node(374, 862, 284), new Node(372, 935, 318, Kind.Climb), new Node(380, 965, 326),
                new Node(450, 1060, 346, Kind.Ledge), new Node(600, 1170, 374, Kind.Ledge), new Node(780, 1262, 402, Kind.Ledge),
                new Node(950, 1320, 425), new Node(1060, 1342, 436, Kind.Ledge), new Node(1110, 1346, 439, Kind.Ledge),
                new Node(1130, 1346, 440, Kind.Bridge), new Node(1180, 1348, 446, Kind.Ledge), new Node(1272, 1340, 455),
            },
        };

        public static readonly Route[] Routes = { Easy, Medium, Hard };

        // ------------------------------------------------------------------ flattened sites (rest camps, plazas)
        public static readonly (Vector2 c, float inner, float outer, string name)[] Sites =
        {
            (new(220, 200), 16, 34, "Розбитий табір"),
            (new(565, 300), 7, 16, "Табір біля броду"),
            (new(990, 520), 8, 18, "Табір пастухів"),
            (new(900, 1040), RuinsR, RuinsR + 16, "Руїни: площа"),
            (new(400, 780), 7, 16, "Табір на кручі"),
            (new(1150, 1080), 7, 16, "Табір на обході"),
            (new(950, 1320), 7, 12, "Сідло хребта"),
            (new(1272, 1340), GateR, GateR + 14, "Ведмежа Брама"),
        };

        // ------------------------------------------------------------------ obstacles / events (greybox markers)
        public enum Obstacle
        {
            FallenTree, RollingLogs, WobblyStones, Rockfall, BrokenBridge, WildRiver, Thorns, LivingRoots, MushroomBounce,
            CaveCollapse, NarrowLedge, ClimbWall, RopePoint, CoopLever, CoopBoost, Storm, Boar, Wolves, Spiders, Raven,
            Bear, Rest, Viewpoint, Secret, Forage, Choice,
        }

        public static string Ua(Obstacle o) => o switch
        {
            Obstacle.FallenTree => "Повалене дерево",
            Obstacle.RollingLogs => "Колоди, що котяться",
            Obstacle.WobblyStones => "Нестійкі камені",
            Obstacle.Rockfall => "Каменепад",
            Obstacle.BrokenBridge => "Зруйнований міст",
            Obstacle.WildRiver => "Бурхлива річка: брід",
            Obstacle.Thorns => "Колючий терен",
            Obstacle.LivingRoots => "Живі корені",
            Obstacle.MushroomBounce => "Грибні батути",
            Obstacle.CaveCollapse => "Обвал у печері",
            Obstacle.NarrowLedge => "Вузький виступ",
            Obstacle.ClimbWall => "Стіна для лазіння",
            Obstacle.RopePoint => "Місце для мотузки",
            Obstacle.CoopLever => "Брила на двох (кооп)",
            Obstacle.CoopBoost => "Підсадка (кооп)",
            Obstacle.Storm => "Гроза на полонині",
            Obstacle.Boar => "Територія кабана",
            Obstacle.Wolves => "Вовча зграя",
            Obstacle.Spiders => "Павуки-кристалики",
            Obstacle.Raven => "Ворон-злодій",
            Obstacle.Bear => "Лігво Ведмедя-Хранителя",
            Obstacle.Rest => "Відпочинок / табір",
            Obstacle.Viewpoint => "Оглядова точка",
            Obstacle.Secret => "Секрет",
            Obstacle.Forage => "Ягоди й трави",
            Obstacle.Choice => "Розвилка",
            _ => o.ToString(),
        };

        public static bool IsThreat(Obstacle o) => o is Obstacle.Boar or Obstacle.Wolves or Obstacle.Spiders or Obstacle.Raven or Obstacle.Bear or Obstacle.Storm or Obstacle.Rockfall;
        public static bool IsReward(Obstacle o) => o is Obstacle.Rest or Obstacle.Viewpoint or Obstacle.Secret or Obstacle.Forage;

        // (x, z, kind, routes that meet it: A easy, B medium, C hard; '*' any)
        public static readonly (float x, float z, Obstacle kind, string routes)[] Events =
        {
            // zone 1-2: camp, forest
            (226, 214, Obstacle.Rest, "*"), (230, 210, Obstacle.Choice, "*"),
            (380, 225, Obstacle.FallenTree, "A"), (450, 238, Obstacle.Forage, "A"),
            (300, 282, Obstacle.FallenTree, "B"), (420, 370, Obstacle.Thorns, "B"), (505, 430, Obstacle.Boar, "B"),
            (262, 322, Obstacle.Thorns, "C"), (300, 390, Obstacle.Forage, "C"), (330, 452, Obstacle.FallenTree, "C"),
            // zone 3: river
            (530, 262, Obstacle.WildRiver, "A"), (565, 300, Obstacle.Rest, "A"), (650, 300, Obstacle.Thorns, "A"),
            (560, 520, Obstacle.WobblyStones, "B"), (606, 594, Obstacle.Viewpoint, "B"), (628, 616, Obstacle.WildRiver, "B"),
            (380, 588, Obstacle.ClimbWall, "C"), (390, 690, Obstacle.Viewpoint, "C"),
            // zone 4: meadow
            (780, 330, Obstacle.Boar, "A"), (900, 400, Obstacle.MushroomBounce, "A"), (990, 520, Obstacle.Rest, "A"),
            (1050, 650, Obstacle.Storm, "A"), (1120, 780, Obstacle.RollingLogs, "A"), (1100, 900, Obstacle.Raven, "A"),
            (1020, 975, Obstacle.LivingRoots, "A"), (1250, 850, Obstacle.Viewpoint, ""), (1180, 560, Obstacle.Secret, ""),
            // zone 5: caves
            (640, 660, Obstacle.CaveCollapse, "B"), (590, 735, Obstacle.Spiders, "B"), (548, 830, Obstacle.Choice, "B"),
            (548, 822, Obstacle.Rest, "B"), (620, 880, Obstacle.CaveCollapse, "B"), (700, 930, Obstacle.CoopBoost, "B"),
            (702, 790, Obstacle.Viewpoint, ""), (470, 930, Obstacle.Spiders, ""),
            // massif / hard route
            (400, 780, Obstacle.Rest, "C"), (374, 866, Obstacle.ClimbWall, "C"), (380, 965, Obstacle.NarrowLedge, "C"),
            // zone 6: ruins
            (900, 1040, Obstacle.Rest, "AB"), (918, 1030, Obstacle.CoopLever, "AB"), (930, 1062, Obstacle.Viewpoint, "AB"),
            (900, 1052, Obstacle.Choice, "AB"),
            (1000, 1078, Obstacle.WobblyStones, "A"), (1150, 1080, Obstacle.Rest, "A"), (1300, 1118, Obstacle.Rockfall, "A"),
            (1385, 1170, Obstacle.WobblyStones, "A"), (1305, 1280, Obstacle.NarrowLedge, "A"),
            (925, 1110, Obstacle.LivingRoots, "B"), (945, 1170, Obstacle.Thorns, "B"), (905, 1252, Obstacle.WobblyStones, "B"), (962, 1272, Obstacle.Viewpoint, "B"),
            // zone 7: ridge
            (450, 1060, Obstacle.Rockfall, "C"), (520, 1115, Obstacle.Forage, "C"), (600, 1170, Obstacle.WobblyStones, "C"),
            (690, 1218, Obstacle.Viewpoint, "C"), (780, 1262, Obstacle.Wolves, "C"), (870, 1295, Obstacle.NarrowLedge, "C"),
            (950, 1320, Obstacle.Rest, "BC"), (1000, 1332, Obstacle.Wolves, "BC"), (1080, 1344, Obstacle.Rockfall, "BC"),
            (1120, 1346, Obstacle.BrokenBridge, "BC"), (1200, 1347, Obstacle.NarrowLedge, "BC"),
            // zone 8: gate
            (1272, 1340, Obstacle.Bear, "*"),
        };

        // ------------------------------------------------------------------ helpers
        public static float S(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / (e1 - e0));
            return t * t * (3 - 2 * t);
        }

        // nearest point on a 3D polyline (xz distance) -> (distance, interpolated y, segment index, t)
        public static (float d, float y, int seg, float t) Nearest(IList<Vector3> pts, float x, float z)
        {
            float best = float.MaxValue, y = 0, bt = 0; int bs = 0;
            for (int i = 0; i < pts.Count - 1; i++)
            {
                Vector2 a = new(pts[i].x, pts[i].z), b = new(pts[i + 1].x, pts[i + 1].z), ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(new Vector2(x, z) - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
                float d = (new Vector2(x, z) - (a + ab * t)).sqrMagnitude;
                if (d < best) { best = d; y = Mathf.Lerp(pts[i].y, pts[i + 1].y, t); bs = i; bt = t; }
            }
            return (Mathf.Sqrt(best), y, bs, bt);
        }

        public static float RouteLength(Route r)
        {
            float l = 0;
            for (int i = 1; i < r.nodes.Length; i++) l += Vector3.Distance(r.nodes[i - 1].p, r.nodes[i].p);
            return l;
        }

        public static Vector3[] RiverXYZ()
        {
            var a = new Vector3[River.Length];
            for (int i = 0; i < River.Length; i++) a[i] = new Vector3(River[i].x, River[i].y, River[i].z);
            return a;
        }

        public static Vector3[] CaveXYZ(int c)
        {
            var a = new Vector3[Caves[c].Length];
            for (int i = 0; i < a.Length; i++) a[i] = new Vector3(Caves[c][i].x, CaveFloor[c][i], Caves[c][i].z);
            return a;
        }

        public static Vector3[] RoutePoints(Route r)
        {
            var a = new Vector3[r.nodes.Length];
            for (int i = 0; i < a.Length; i++) a[i] = r.nodes[i].p;
            return a;
        }
    }
}
