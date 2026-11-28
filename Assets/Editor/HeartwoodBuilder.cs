using System.Collections.Generic;
using UnityEngine;
using UnityEditor;

namespace GnomesDay.Editor
{
    public static partial class TrailBuilder
    {
        private static float HeartwoodHeight(float x, float z)
        {
            float bogZ = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(3.5f, 4.95f, z)) *
                (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(7.35f, 8.6f, z)));
            float bogX = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(6.5f, 9.2f, Mathf.Abs(x + .3f)));
            float hummock = Mathf.PerlinNoise(x * .25f + 37, z * .21f + 42) * .19f;
            return Height(x, z) + hummock - .80f * bogX * bogZ;
        }

        private static void BuildHeartwoodWorld(Transform parent, Material stone, Material slate, Material moss, Material wood,
            Material fir, Material fern, Material riverLeaf, Material mushroom)
        {
            Material amber = Clay("Heartwood amber glazing", "F8AB50", .31f, 21);
            amber.SetColor("_Glow", new Color(.78f, .27f, .066f));
            EditorUtility.SetDirty(amber);
            Material oakBark = Clay("Ancient oak bark", "725035", .12f, 39);
            Material oakLeaf = Clay("Heartwood copper leaves", "C9903D", .08f, 19);
            Material water = Clay("Heartwood bog water", "314E54", .82f, 31);
            Material gold = Clay("Heartwood old gold", "CE9A3D", .51f, 35);
            BuildOakHorizon(parent, slate, moss);
            var village = Zone(parent, "01 • Поселення після бурі");
            for (int i = 0; i < 3; i++)
            {
                float x = i == 1 ? 3.7f : -3.2f - .6f * i;
                float z = -8.4f + i * 2.4f;
                var house = Zone(village, "Hillside burrow " + (i + 1));
                house.localPosition = new Vector3(x, HeartwoodHeight(x, z), z);
                house.localRotation = Quaternion.Euler(0, x > 0 ? 32 : -26, 0);
                Rock("Burrow / mud wall", new Vector3(0, .62f, .22f), new Vector3(3.0f, 1.45f, 1.83f), wood, 70 + i, house, true);
                Rock("Burrow / living roof", new Vector3(0, 1.27f, .24f), new Vector3(3.38f, .8f, 1.98f), moss, 77 + i, house);
                Rock("Burrow / oak door", new Vector3(0, .48f, -.73f), new Vector3(.76f, .97f, .16f), oakBark, 85 + i, house);
                Rock("Burrow / candle window", new Vector3(.72f, .70f, -.63f), new Vector3(.32f, .34f, .15f), amber, 90 + i, house);
                AddAmberLight(house, new Vector3(.4f, .88f, -.96f), 1.18f);
            }
            Rock("Council / empty acorn pedestal", new Vector3(.95f, .38f, -8.24f), new Vector3(.66f, .58f, .63f), slate, 113, village, true);
            Rock("Council / golden cradle", new Vector3(.95f, .68f, -8.24f), new Vector3(.42f, .085f, .41f), gold, 115, village);
            var grove = Zone(parent, "02 • Зачарований ліс");
            for (int i = 0; i < 9; i++)
            {
                float x = (i % 2 == 0 ? -1 : 1) * (2.1f + Mathf.Sin(i * 1.92f) * .6f);
                float z = -4.1f + i * .83f;
                Vector3 point = new Vector3(x, HeartwoodHeight(x, z), z);
                Rock("Grove / pliant stalk", point + Vector3.up * .30f, new Vector3(.18f, .60f, .21f), moss, 121 + i, grove);
                Rock("Grove / apricot cap", point + Vector3.up * .57f, new Vector3(.62f, .31f, .60f), mushroom, 131 + i, grove);
            }
            RootLoft("Grove / fallen roots", grove, oakBark, new[]
            {
                new Vector4(-3.2f,.14f,-2.1f,.17f), new Vector4(-2.1f,.44f,-1.72f,.30f),
                new Vector4(-.78f,.24f,-1.31f,.205f), new Vector4(.30f,.15f,-.87f,.09f)
            }, true);
            var bog = Zone(parent, "03 • Туманні болота");
            Rock("Bog / dark pool", new Vector3(0, -.43f, 6.20f), new Vector3(15.3f, .037f, 3.68f), water, 145, bog);
            for (int i = 0; i < 5; i++)
            {
                float z = 4.46f + i * .78f;
                float x = -.55f + Mathf.Sin(i * 1.23f) * .39f;
                Rock("Bog / stepping stone " + i, new Vector3(x, -.21f, z), new Vector3(.77f, .48f, .65f),
                    i % 2 == 0 ? stone : moss, 161 + i, bog, true);
                Rock("Bog / raised boardwalk " + i, new Vector3(-3.38f, .24f, z), new Vector3(1.11f, .16f, .91f), wood, 182 + i, bog, true);
            }
            Rock("Bog / pivoting raft", new Vector3(2.38f, .01f, 5.65f), new Vector3(1.30f, .22f, 1.19f), wood, 195, bog, true);
            var ruins = Zone(parent, "04 • Забуті руїни");
            for (int i = 0; i <= 10; i++)
            {
                float angle = i * Mathf.PI / 10f;
                var p = new Vector3(Mathf.Cos(angle) * 2.22f, 1.17f + Mathf.Sin(angle) * 2.22f, 10.15f);
                Rock("Ruins / dressed voussoir", p, new Vector3(.73f, .66f, .86f), i % 4 == 0 ? slate : stone, 201 + i, ruins, true)
                    .localRotation = Quaternion.Euler(0, 0, angle * Mathf.Rad2Deg - 90);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                Rock("Ruins / column", new Vector3(side * 2.22f, .57f, 10.15f), new Vector3(.85f, 1.31f, .91f),
                    slate, 224 + side, ruins, true).gameObject.AddComponent<ClimbSurface>();
                for (int i = 0; i < 3; i++)
                    Rock("Ruins / collapsed wall", new Vector3(side * (3.26f + i * .82f), .55f + i * .16f, 10.6f - i * .27f),
                        new Vector3(1.23f, 1.22f + i * .30f, 1.0f), stone, 235 + side + i, ruins, true);
            }
            AddAmberLight(ruins, new Vector3(-1.78f, .87f, 9.58f), 1.55f);
            var tree = Zone(parent, "05 • Великий Дуб");
            tree.localPosition = new Vector3(.21f, .12f, 16.15f);
            RootLoft("Great Oak / grooved ancient trunk", tree, oakBark, new[]
            {
                new Vector4(0,-.3f,0,2.23f), new Vector4(.12f,1.5f,-.01f,1.76f), new Vector4(.01f,4.9f,.11f,1.36f),
                new Vector4(-.28f,8.4f,.25f,1.11f), new Vector4(.18f,11.6f,.47f,.82f),
                new Vector4(.54f,14.7f,.74f,.49f), new Vector4(.38f,17.8f,.84f,.12f)
            }, true).gameObject.AddComponent<ClimbSurface>();
            for (int i = 0; i < 7; i++)
            {
                float a = (i + .16f) * Mathf.PI * 2 / 7;
                var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                RootLoft("Great Oak / buttress root", tree, oakBark, new[]
                {
                    new Vector4(d.x * .63f,2.72f,d.z * .63f,.77f), new Vector4(d.x * 1.98f,1.05f,d.z * 1.98f,.70f),
                    new Vector4(d.x * 3.12f,.46f,d.z * 3.12f,.38f), new Vector4(d.x * 4.99f,.06f,d.z * 4.99f,.055f)
                }, true).gameObject.AddComponent<ClimbSurface>();
                Vector3 b = new Vector3(d.x * 4.3f, 12f + i * .56f, d.z * 3.5f);
                RootLoft("Great Oak / crown bough", tree, oakBark, new[]
                {
                    new Vector4(0,8.65f + i * .56f,.18f,.69f),
                    new Vector4(b.x * .54f,b.y - 1.45f,b.z * .54f,.51f), new Vector4(b.x,b.y,b.z,.19f)
                }, false);
                LeafCanopy(tree, b + Vector3.up * .94f,
                    new Vector3(5.1f + (i % 2) * 1.2f, 2.65f, 4.65f), i % 3 == 0 ? oakLeaf : i % 2 == 0 ? riverLeaf : fern, 265 + i);
                LeafCanopy(tree, b + new Vector3(d.x * .57f, 1.67f, d.z * .53f),
                    new Vector3(2.8f, 1.52f, 3.14f), i % 2 == 0 ? fern : oakLeaf, 277 + i);
            }
            for (int i = 0; i < 6; i++)
            {
                float a = -Mathf.PI * .5f + i * .36f;
                float y = .75f + i * 1.13f;
                var position = new Vector3(Mathf.Cos(a) * 1.86f, y, Mathf.Sin(a) * 1.82f);
                Rock("Great Oak / climb shelf " + (i + 1), position, new Vector3(1.58f, .22f, 1.37f),
                    i % 2 == 0 ? wood : moss, 289 + i, tree, true).gameObject.AddComponent<ClimbSurface>();
            }
            Rock("Great Oak / heart stone", new Vector3(1.75f, 6.85f, .32f), new Vector3(.72f, .36f, .71f), gold, 306, tree, true);
            AddAmberLight(tree, new Vector3(1.76f, 7.04f, .1f), 2.4f);
        }

        private static void BuildOakHorizon(Transform parent, Material rock, Material moss)
        {
            Transform horizon = Zone(parent, "Heartwood / valley horizon");
            Material water = Clay("Heartwood falling water", "92C4CD", .58f, 18);
            water.SetColor("_Glow", new Color(.09f, .15f, .19f));
            EditorUtility.SetDirty(water);
            for (int i = 0; i < 7; i++)
            {
                int side = i % 2 == 0 ? -1 : 1;
                float x = side * (15f + i * 2.55f);
                float z = 25f + i * 3.4f;
                float y = 2.8f + Mathf.Sin(i * 1.7f) * 2.4f + i * .7f;
                var shelf = Zone(horizon, "Distant escarpment " + (i + 1));
                shelf.localPosition = new Vector3(x, y, z);
                Rock("Weathered cliff", new Vector3(0, -4.8f, 0), new Vector3(12f, 11f, 9f), rock, 713 + i, shelf);
                Rock("Moss terrace", Vector3.zero, new Vector3(12.6f, 1.55f, 9.6f), moss, 729 + i, shelf);
                if (i % 2 == 0)
                    RootLoft("Waterfall ribbon", shelf, water, new[]
                    {
                        new Vector4(-.8f,.5f,-3.1f,.40f),
                        new Vector4(-.8f,-.1f,-4.6f,.50f),
                        new Vector4(-.85f,-4f,-4.9f,.35f),
                        new Vector4(-.98f,-9f,-5.15f,.24f)
                    }, false);
            }
        }

        private static Transform Zone(Transform parent, string name)
        {
            var marker = new GameObject(name).transform;
            marker.SetParent(parent, false);
            return marker;
        }

        private static void BuildHeartwoodStory(Transform parent, RowanTraversal rowan, Material stone, Material bark)
        {
            var storyRoot = Zone(parent, "Heartwood / story stage");
            var story = storyRoot.gameObject.AddComponent<HeartwoodStory>();
            story.rowan = rowan;
            story.clues = new Transform[4];
            string[] names = { "Clue / empty cradle", "Clue / splinter with gold dust", "Clue / bear's offering", "Clue / restore the Heart" };
            Vector3[] positions = { new Vector3(.97f,.70f,-8.24f), new Vector3(-.82f,.35f,-1.36f),
                new Vector3(-.38f,.26f,10.87f), new Vector3(1.96f,7.20f,16.47f) };
            Material gold = Clay("Heart acorn polished gold", "D9A64D", .53f, 31);
            gold.SetColor("_Glow", new Color(.49f, .19f, .027f));
            EditorUtility.SetDirty(gold);
            Material track = Clay("Bear track wet loam", "473B2A", .23f, 33);
            for (int i = 0; i < names.Length; i++)
            {
                story.clues[i] = Zone(storyRoot, names[i]);
                story.clues[i].localPosition = positions[i];
            }
            story.acornAtHome = Acorn(story.clues[0], gold, bark).gameObject;
            story.restoredHeart = Acorn(story.clues[3], gold, bark).gameObject;
            Rock("Clue / freshly broken branch", new Vector3(.15f,.05f,0), new Vector3(.44f,.10f,.13f), bark, 407, story.clues[1]);
            Rock("Clue / burnt acorn fragment", new Vector3(0,.02f,0), new Vector3(.15f,.11f,.083f), gold, 411, story.clues[2]);
            var trackRoot = Zone(storyRoot, "Clue trail / footprints and golden dust");
            story.tracks = trackRoot.gameObject;
            for (int i = 0; i < 11; i++)
            {
                float z = -7.60f + i * 1.83f;
                if (z > 4.25f && z < 7.95f) continue;
                float x = PathCenter(z) + (i % 2 == 0 ? .43f : -.39f);
                var paw = Zone(trackRoot, "Bear track");
                paw.localPosition = new Vector3(x, HeartwoodHeight(x, z) + .028f, z);
                paw.localRotation = Quaternion.Euler(0, i % 2 == 0 ? -18 : 17, 0);
                Rock("Bear pad", Vector3.zero, new Vector3(.34f, .036f, .32f), track, 428 + i, paw);
                for (int toe = -2; toe <= 2; toe++)
                    Rock("Bear toe", new Vector3(toe * .071f, -.002f, .165f - Mathf.Abs(toe) * .028f),
                        new Vector3(.074f, .029f, .086f), track, 449 + toe, paw);
                if (i % 2 == 0)
                    Rock("Gold fleck", new Vector3(.31f,.14f,.09f), new Vector3(.065f,.08f,.07f), gold, 465 + i, paw);
            }
            var flash = new GameObject("Storm / diffuse lightning").AddComponent<Light>();
            flash.transform.SetParent(storyRoot, false);
            flash.transform.localRotation = Quaternion.Euler(24, 138, 0);
            flash.type = LightType.Directional; flash.color = new Color(.45f, .60f, 1f); flash.intensity = 0;
            story.lightning = flash;
            var storm = new GameObject("Storm / falling rain");
            storm.transform.SetParent(storyRoot, false); storm.transform.localPosition = new Vector3(0, 5.5f, -7.75f);
            var rain = storm.AddComponent<ParticleSystem>();
            rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = rain.main;
            main.playOnAwake = false; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = .85f; main.startSpeed = 0; main.startSize = .034f;
            main.startColor = new Color(.59f, .72f, .96f, .29f); main.maxParticles = 610;
            var emission = rain.emission; emission.rateOverTime = 460;
            var shape = rain.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(10, .24f, 10.8f);
            var velocity = rain.velocityOverLifetime; velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World; velocity.x = -2.1f; velocity.y = -9.5f; velocity.z = 1.1f;
            var renderer = rain.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 6f;
            renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Art + "/SoftDust.mat");
            story.rain = rain;
            story.tracks.SetActive(false);
            story.restoredHeart.SetActive(false);
        }

        private static Transform Acorn(Transform parent, Material gold, Material bark)
        {
            var acorn = Zone(parent, "Heart of the Forest");
            Revolve("Heart / acorn fruit", acorn, Vector3.zero, gold,
                new[] { new Vector2(0,0), new Vector2(.079f,.032f), new Vector2(.122f,.095f), new Vector2(.133f,.175f),
                    new Vector2(.111f,.227f), new Vector2(0,.249f) }, .032f, 5);
            Revolve("Heart / oak cupule", acorn, Vector3.zero, bark,
                new[] { new Vector2(.107f,.169f), new Vector2(.141f,.18f), new Vector2(.145f,.219f), new Vector2(.115f,.251f),
                    new Vector2(.049f,.275f), new Vector2(.029f,.315f), new Vector2(0,.326f) }, .063f, 13);
            return acorn;
        }

        private static Transform RootLoft(string name, Transform parent, Material material, Vector4[] rings, bool collide)
        {
            const int sides = 24;
            var vertices = new Vector3[rings.Length * sides];
            var faces = new List<int>();
            for (int i = 0; i < rings.Length; i++)
            {
                Vector3 center = rings[i];
                Vector3 tangent = ((Vector3)rings[Mathf.Min(i + 1, rings.Length - 1)] - (Vector3)rings[Mathf.Max(i - 1, 0)]).normalized;
                Vector3 axis = Vector3.Cross(tangent, Vector3.forward).normalized;
                if (axis.sqrMagnitude < .1f) axis = Vector3.Cross(tangent, Vector3.right).normalized;
                Vector3 second = Vector3.Cross(axis, tangent);
                for (int side = 0; side < sides; side++)
                {
                    float a = side * Mathf.PI * 2 / sides;
                    float r = rings[i].w * (1 + Mathf.Sin(a * 7 + i * .52f) * .092f + Mathf.Cos(a * 3 - i * .37f) * .065f);
                    int index = i * sides + side, next = i * sides + ((side + 1) % sides);
                    vertices[index] = center + (axis * Mathf.Cos(a) + second * Mathf.Sin(a)) * r;
                    if (i < rings.Length - 1) faces.AddRange(new[] { index, index + sides, next, next, index + sides, next + sides });
                }
            }
            var mesh = new Mesh { vertices = vertices, triangles = faces.ToArray() };
            var root = MeshObject(name, parent, Vector3.zero, mesh, material);
            if (collide) root.gameObject.AddComponent<MeshCollider>().sharedMesh = root.GetComponent<MeshFilter>().sharedMesh;
            return root;
        }
    }
}
