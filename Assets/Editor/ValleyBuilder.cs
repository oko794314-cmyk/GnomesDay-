using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace GnomesDay.Editor
{
    // Stage 3: the big Mushroom Valley (Грибна долина) — 960 x 960 m of Unity Terrain, free movement, no fixed routes.
    //   * shape: a bowl walled by high, ridged rims; rolling meadows; terraced mesas with climbable cliff bands;
    //     a winding river in a broad flood valley; a flattened camp clearing in the south where the gnome starts.
    //   * all made from domain-warped fractal noise (seeded), so it is rebuilt identically every time.
    //   * dressing from the MushroomValley Blender kit: giant parasol / bell mushrooms, broad trees, pines, ferns,
    //     moss boulders, crystal clusters, glow caps, fallen trees (big ones solid and climbable), grass and flower
    //     clumps as terrain detail meshes; placement on a jittered grid with biome masks and slope limits.
    //   * GD_View_* markers for GDBenchmark.
    // Menu: Gnomes Day/Build Mushroom Valley    batch: -executeMethod GnomesDay.Editor.TrailBuilder.BuildValleyBatch
    public static partial class TrailBuilder
    {
        public const string ValleyScene = "Assets/Scenes/MushroomValleyTerrain.unity";
        private const string ValleyDir = "Assets/World/Valley";
        private const float VSize = 960f, VTile = 480f, VMaxHeight = 190f;
        private const int VHeightRes = 513, VAlphaRes = 512, VDetailRes = 512;
        private static readonly Vector2 Camp = new(470f, 150f);

        [MenuItem("Gnomes Day/Build Mushroom Valley")]
        public static void BuildValley()
        {
            EnsureFolder("Assets/World");
            EnsureFolder(TerrainDir);
            EnsureFolder(ValleyDir);
            EnsureFolder(Art);
            EnsureFolder(WorldArt);   // WG_Rope lives there
            AssetDatabase.Refresh();
            MeshCounts.Clear();
            geometryPath = Art + "/MushroomValleyTerrainGeometry.asset";
            existingMeshes = AssetDatabase.LoadAllAssetsAtPath(geometryPath).OfType<Mesh>().GroupBy(m => m.name).ToDictionary(g => g.Key, g => g.First());
            var t0 = DateTime.Now;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // ---------------------------------------------------------------- terrain
            var layers = new[]
            {
                // 4 layers = one terrain pass: warm sunny meadow, cool shaded grass, rock, scree / soil
                ValleyLayer("VL_Meadow", "GD_Grass", 9, new Color(.60f, .62f, .34f)),
                ValleyLayer("VL_Grass", "GD_Grass", 7, new Color(.36f, .50f, .34f)),
                ValleyLayer("VL_Rock", "GD_Rock", 5.5f, new Color(.47f, .46f, .48f)),
                ValleyLayer("VL_Scree", "GD_Dirt", 6, new Color(.66f, .58f, .50f)),
            };
            var kit = ValleyKit();
            int n = (int)(VSize / VTile);
            var terrains = new Terrain[n, n];
            var root = new GameObject("Mushroom Valley").transform;
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    float ox = i * VTile, oz = j * VTile;
                    var data = new TerrainData { heightmapResolution = VHeightRes, alphamapResolution = VAlphaRes, baseMapResolution = 512 };
                    data.size = new Vector3(VTile, VMaxHeight, VTile);
                    // create the asset first: splat maps set before CreateAsset were not saved (every tile came out 100% layer 0)
                    string path = $"{ValleyDir}/ValleyTile_{i}_{j}.asset";
                    AssetDatabase.DeleteAsset(path);
                    AssetDatabase.CreateAsset(data, path);
                    var h = new float[VHeightRes, VHeightRes];
                    for (int z = 0; z < VHeightRes; z++)
                        for (int x = 0; x < VHeightRes; x++)
                            h[z, x] = Mathf.Clamp01(VH(ox + x * VTile / (VHeightRes - 1), oz + z * VTile / (VHeightRes - 1)) / VMaxHeight);
                    data.SetHeights(0, 0, h);
                    data.terrainLayers = layers;
                    var a = new float[VAlphaRes, VAlphaRes, layers.Length];
                    for (int z = 0; z < VAlphaRes; z++)
                        for (int x = 0; x < VAlphaRes; x++)
                        {
                            float wx = ox + (x + .5f) * VTile / VAlphaRes, wz = oz + (z + .5f) * VTile / VAlphaRes;
                            Vector3 nrm = data.GetInterpolatedNormal((x + .5f) / VAlphaRes, (z + .5f) / VAlphaRes);
                            float hgt = data.GetInterpolatedHeight((x + .5f) / VAlphaRes, (z + .5f) / VAlphaRes);
                            float breakup = Fbm(wx * .045f + 3, wz * .045f + 9, 3);
                            // rock: steep faces (from ~32 deg), and the high ridges whatever their slope
                            float rock = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.86f, .70f, nrm.y + (breakup - .5f) * .12f));
                            // high rims are rock even where moderately steep; flat ledges up there stay grassy
                            float rimZone = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.66f, .82f, Mathf.Sqrt(Sq((wx - VSize * .5f) / (VSize * .5f)) + Sq((wz - VSize * .5f) / (VSize * .5f)))));
                            rock = Mathf.Max(rock, rimZone * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.97f, .90f, nrm.y)) *
                                Mathf.SmoothStep(0, 1, Mathf.InverseLerp(60f, 90f, hgt + (breakup - .5f) * 30f)));
                            // scree / soil: the band below the rock, river banks and the camp
                            float scree = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.95f, .86f, nrm.y)) * (1 - rock);
                            float river = Mathf.SmoothStep(1, 0, Mathf.InverseLerp(14f, 26f, RiverDistance(wx, wz)));
                            float camp = Mathf.SmoothStep(1, 0, Mathf.InverseLerp(10f, 22f, Vector2.Distance(new Vector2(wx, wz), Camp)));
                            float dirt = Mathf.Clamp01(Mathf.Max(scree, Mathf.Max(river * .8f, camp * .7f)));
                            // warm meadows in open sunny patches, cool grass in the groves and hollows
                            float warm = Mathf.Clamp01((Fbm(wx * .007f + 40, wz * .007f, 3) - .38f) * 3.2f) * (1 - GroveMask(wx, wz) * .8f);
                            float green = (1 - rock) * (1 - dirt);
                            float[] w = { green * warm, green * (1 - warm), rock, dirt * (1 - rock) };
                            float sum = w.Sum();
                            for (int k = 0; k < w.Length; k++) a[z, x, k] = w[k] / Mathf.Max(1e-4f, sum);
                        }
                    data.SetAlphamaps(0, 0, a);
                    // grass and flowers are drawn by ValleyGrass (instanced, with wind), not as terrain details
                    EditorUtility.SetDirty(data);
                    var go = Terrain.CreateTerrainGameObject(data);
                    go.name = $"Valley terrain {i},{j}";
                    go.transform.SetParent(root, false);
                    go.transform.position = new Vector3(ox, 0, oz);
                    go.layer = World.WorldMap.GroundLayer;
                    var terrain = go.GetComponent<Terrain>();
                    terrain.heightmapPixelError = 7; terrain.basemapDistance = 260; terrain.drawInstanced = true;
                    terrain.detailObjectDistance = 50; terrain.detailObjectDensity = 1f;
                    terrain.treeDistance = 0;
                    terrains[i, j] = terrain;
                }
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                    terrains[i, j].SetNeighbors(i > 0 ? terrains[i - 1, j] : null, j < n - 1 ? terrains[i, j + 1] : null,
                        i < n - 1 ? terrains[i + 1, j] : null, j > 0 ? terrains[i, j - 1] : null);
            Physics.SyncTransforms();

            // ---------------------------------------------------------------- river water, border, props
            var water = new GameObject("River water");
            water.transform.SetParent(root, false);
            water.AddComponent<MeshFilter>().sharedMesh = Store(RiverMesh());
            water.AddComponent<MeshRenderer>().sharedMaterial = ValleyWater();
            BorderWalls(root);
            var props = new GameObject("Valley props").transform;
            props.SetParent(root, false);
            int placed = PlaceProps(props, kit, out int solids);
            // gameplay: the Great Oak + golden acorn, abandoned camps with gear, ropes on the cliff bands
            var ropeMat = WorldMat("WG_Rope", .05f, 90, Color.black);
            var goal = BuildOakAndAcorn(root, kit, out var acorn);
            int gear = BuildAbandonedCamps(root, ClayAt("MV_Gear", Color.white, .1f, Color.black), ClayAt("MV_Chanterelle", Color.white, .25f, Color.black), kit);
            GearItem(root, "Rope coil / start camp", "Моток мотузки", ForageItem.Kind.Rope,
                new Vector3(Camp.x - 2.5f, VH(Camp.x - 2.5f, Camp.y + 2f) + .2f, Camp.y + 2f), ClayAt("MV_Gear", Color.white, .1f, Color.black));
            int ropes = HangCliffRopes(root, ropeMat);
            Debug.Log($"Valley content: Great Oak at {goal.transform.position}, golden acorn at {acorn.transform.position}, " +
                      $"{AbandonedCamps.Length} abandoned camps ({gear} gear items), {ropes} cliff ropes");
            var grassField = new GameObject("Valley grass (instanced)").AddComponent<World.ValleyGrass>();
            grassField.transform.SetParent(root, false);
            KitPiece[] G(params string[] names) => names.Where(kit.ContainsKey).Select(k => kit[k]).ToArray();
            var grassPieces = G("MV_SM_GrassClump_0", "MV_SM_GrassClump_1", "MV_SM_GrassClump_2", "MV_SM_GrassClump_3");
            var flowerPieces = G("MV_SM_Flowers_bell", "MV_SM_Flowers_butter", "MV_SM_Flowers_coral", "MV_SM_Flowers_daisy", "MV_SM_Flowers_star");
            grassField.grassMeshes = grassPieces.Select(k => k.mesh).ToArray();
            grassField.grassHeights = grassPieces.Select(k => k.height).ToArray();
            grassField.flowerMeshes = flowerPieces.Select(k => k.mesh).ToArray();
            grassField.flowerHeights = flowerPieces.Select(k => k.height).ToArray();
            grassField.grassMaterial = grassPieces.Length > 0 ? grassPieces[0].materials[0] : null;
            grassField.flowerMaterial = flowerPieces.Length > 0 ? flowerPieces[0].materials[0] : null;
            foreach (var m in new[] { grassField.grassMaterial, grassField.flowerMaterial }) if (m) { m.enableInstancing = true; EditorUtility.SetDirty(m); }
            grassField.radius = 38f; grassField.grassDensity = .6f;   // GTX 1650 budget (>= 55 FPS at 1080p)
            var glowMote = FxMaterial("Map_FX_Mote", "Gnomes Day/Mote", null);
            GlowSpots(props.gameObject, glowMote);

            // ---------------------------------------------------------------- player, camera, light, atmosphere
            Vector3 spawn = new(Camp.x, VH(Camp.x, Camp.y) + .1f, Camp.y);
            var player = Player();
            player.position = spawn;
            player.rotation = Quaternion.Euler(0, 10, 0);
            player.gameObject.AddComponent<World.RopePlacer>().ropeMaterial = ropeMat;
            var view = new GameObject("Trail Camera");
            view.tag = "MainCamera";
            var camera = view.AddComponent<Camera>();
            camera.fieldOfView = 66; camera.nearClipPlane = .035f; camera.farClipPlane = 1600f;
            camera.cullingMask &= ~(1 << 2);
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.63f, .71f, .69f);
            view.transform.position = spawn + new Vector3(0, 1.6f, -4f);
            view.AddComponent<AudioListener>();
            var culling = view.AddComponent<MapCulling>();
            culling.mediumDistance = 320f; culling.smallDistance = 90f;
            var probe = new GameObject("Reflection probe").AddComponent<ReflectionProbe>();
            probe.transform.position = spawn + Vector3.up * 12f;
            probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
            probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.OnAwake;
            probe.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.resolution = 128; probe.size = new Vector3(2000, 600, 2000); probe.boxProjection = false;
            probe.cullingMask = ~((1 << MapCulling.SmallLayer) | (1 << MapCulling.MediumLayer));
            var life = new GameObject("Ambient life").AddComponent<AmbientLife>();
            life.wingMaterial = FxMaterial("Map_FX_Wing", "Gnomes Day/Foliage", m => { m.SetFloat("_Wind", 0); m.SetFloat("_Translucency", .6f); });
            life.moteMaterial = glowMote;
            life.leafMaterial = FxMaterial("Map_FX_Leaf", "Gnomes Day/Foliage", m => { m.SetFloat("_Wind", 0); m.SetFloat("_Translucency", .5f); });
            view.AddComponent<TrailCamera>().target = player;
            var frontEnd = view.AddComponent<TrailFrontEnd>();
            frontEnd.rowan = player.GetComponent<RowanTraversal>();
            frontEnd.tableau = new GameObject("Menu / map view").transform;
            frontEnd.menuEye = spawn + new Vector3(9, 7, -14);
            frontEnd.menuFocus = spawn + new Vector3(0, 6, 40);

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.color = new Color(1, .87f, .7f); sun.intensity = 1.12f;
            sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(38, -32, 0);
            var bounce = new GameObject("Sky bounce").AddComponent<Light>();
            bounce.type = LightType.Directional; bounce.color = new Color(.76f, .85f, 1f);
            bounce.intensity = .33f; bounce.transform.rotation = Quaternion.Euler(32, 153, 0);
            bounce.shadows = LightShadows.None;
            var atmosphere = view.AddComponent<TrailAtmosphere>();
            atmosphere.key = sun; atmosphere.bounce = bounce; atmosphere.view = camera;
            atmosphere.fogScale = .07f;
            atmosphere.trailLanterns = Array.Empty<Light>();
            atmosphere.glowMaterials = props.GetComponentsInChildren<MeshRenderer>().SelectMany(r => r.sharedMaterials)
                .Where(m => m && IsGlow(m.name.ToLowerInvariant().Replace("map_", ""))).Distinct().ToArray();
            bool timeOfDay = LoadTimeOfDay("MushroomValley", atmosphere);
            atmosphere.usePresets = true;
            // the Blender preset's mist is tuned for a 200 m map: keep a light aerial perspective over 1 km
            atmosphere.dayPreset.mist = Mathf.Min(atmosphere.dayPreset.mist, .0009f);
            atmosphere.nightPreset.mist = Mathf.Min(atmosphere.nightPreset.mist, .0045f);
            // aerial perspective: a clear blue sky and blue-grey distance, so far rims step back in layers
            atmosphere.dayPreset.horizon = new Color(.50f, .70f, .93f);
            atmosphere.dayPreset.zenith = new Color(.16f, .38f, .82f);
            atmosphere.dayPreset.mistColor = new Color(.55f, .68f, .86f);
            atmosphere.dayPreset.mist = .0011f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.fog = true; RenderSettings.fogColor = camera.backgroundColor;

            BenchViews(root);
            ValleyVolume(root);
            EditorSceneManager.SaveScene(scene, ValleyScene);
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != ValleyScene).ToList();
            scenes.Add(new EditorBuildSettingsScene(ValleyScene, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log($"Valley built: {VSize:F0} x {VSize:F0} m, {n * n} terrain tiles, {placed} props ({solids} solid/climbable), " +
                      $"spawn {spawn}, time of day {(timeOfDay ? "MushroomValley preset" : "default")}, {(DateTime.Now - t0).TotalSeconds:F0} s");
        }

        public static void BuildValleyBatch()
        {
            try { BuildValley(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        // ================================================================ height field
        private static float Fbm(float x, float z, int octaves)
        {
            float s = 0, a = .5f, norm = 0;
            for (int o = 0; o < octaves; o++) { s += a * Mathf.PerlinNoise(x, z); norm += a; x = x * 2.03f + 17.1f; z = z * 2.03f + 9.7f; a *= .5f; }
            return s / norm;
        }

        private static float Ridged(float x, float z, int octaves)
        {
            float s = 0, a = .5f, norm = 0;
            for (int o = 0; o < octaves; o++) { float r = 1 - Mathf.Abs(Mathf.PerlinNoise(x, z) * 2 - 1); s += a * r * r; norm += a; x = x * 2.1f + 5.3f; z = z * 2.1f + 1.9f; a *= .5f; }
            return s / norm;
        }

        // river centre line x(z), flowing north -> south down the valley
        private static float RiverX(float z) => 470f + 150f * Mathf.Sin(z * .0068f + .6f) + 45f * Mathf.Sin(z * .019f + 1.3f);
        private static float RiverWater(float z) => 9.5f + z * .006f;

        private static float RiverDistance(float x, float z)
        {
            // distance to the curve: sample the centre line around z (good enough for these gentle bends)
            float best = float.MaxValue;
            for (float dz = -60; dz <= 60; dz += 6)
            {
                float zz = z + dz, xx = RiverX(zz);
                float d = (xx - x) * (xx - x) + dz * dz;
                if (d < best) best = d;
            }
            return Mathf.Sqrt(best);
        }

        private static float GroveMask(float x, float z) => Mathf.Clamp01((Fbm(x * .0085f + 70, z * .0085f + 13, 3) - .5f) * 4f);

        private static float VH(float x, float z) => FlattenSites(x, z, VHCore(x, z));

        private static float VHCore(float x, float z)
        {
            // domain warp gives the meadows, mesas and rims organic, non-grid shapes
            float wx = x + 70f * (Fbm(x * .0035f, z * .0035f, 3) - .5f) * 2f;
            float wz = z + 70f * (Fbm(x * .0035f + 5.2f, z * .0035f + 1.3f, 3) - .5f) * 2f;
            float cx = (wx - VSize * .5f) / (VSize * .5f), cz = (wz - VSize * .5f) / (VSize * .5f);
            float r = Mathf.Sqrt(cx * cx + cz * cz);

            float meadow = 18f + Fbm(wx * .006f, wz * .006f, 4) * 22f + Ridged(wx * .013f, wz * .013f, 3) * 7f;
            // mesas: terraced plateaus with cliff bands in the middle ring
            float mesaMask = Mathf.SmoothStep(0, 1, Mathf.Clamp01((Fbm(wx * .0042f + 31, wz * .0042f + 7, 3) - .52f) * 6f));
            float t = Fbm(wx * .0036f + 11, wz * .0036f + 3, 3) * 70f;
            float step = 9f;
            float terr = Mathf.Floor(t / step) * step + Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.72f, 1f, t / step - Mathf.Floor(t / step))) * step;
            meadow += mesaMask * terr * .9f;
            // rims: high ridged mountains closing the valley
            float rim = Mathf.Pow(Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.62f, 1.02f, r)), 1.4f) * (95f + Ridged(wx * .009f, wz * .009f, 4) * 70f);
            // crags: broken, stepped rock on the upper rims (reads as rock, not smooth green hills)
            float rimMask = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.72f, .95f, r));
            float crag = Ridged(wx * .026f + 4, wz * .026f + 8, 3);
            float steps = Mathf.Floor(crag * 6f) / 6f;
            rim += rimMask * (crag * 22f + steps * 10f);
            float h = meadow + rim;

            // the river's broad flood valley and its bed
            float d = RiverDistance(x, z);
            float water = RiverWater(z);
            float valley = Mathf.SmoothStep(1, 0, Mathf.InverseLerp(25f, 150f, d));
            h = Mathf.Lerp(h, Mathf.Min(h, water + 3.5f + Fbm(x * .02f, z * .02f, 2) * 3f), valley * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.7f, .95f, r))));
            float bed = Mathf.SmoothStep(1, 0, Mathf.InverseLerp(7f, 16f, d));
            h = Mathf.Lerp(h, water - 2.8f, bed);

            // the camp clearing: a flat, safe start
            float camp = Mathf.SmoothStep(1, 0, Mathf.InverseLerp(14f, 34f, Vector2.Distance(new Vector2(x, z), Camp)));
            h = Mathf.Lerp(h, CampHeight, camp);
            return Mathf.Max(h, 1f);
        }

        private static float campHeight = -1;
        private static float CampHeight
        {
            get
            {
                if (campHeight < 0)
                {
                    // the meadow level around the camp, without the camp itself
                    float s = 0; int c = 0;
                    for (int k = 0; k < 16; k++)
                    {
                        float ang = k * Mathf.PI / 8;
                        float x = Camp.x + Mathf.Cos(ang) * 40, z = Camp.y + Mathf.Sin(ang) * 40;
                        float wx = x, wz = z;
                        s += 18f + Fbm(wx * .006f, wz * .006f, 4) * 22f; c++;
                    }
                    campHeight = s / c;
                }
                return campHeight;
            }
        }

        private static Vector3 Normal(float x, float z)
        {
            const float e = 1.2f;
            float hx = VH(x + e, z) - VH(x - e, z), hz = VH(x, z + e) - VH(x, z - e);
            return new Vector3(-hx, 2 * e, -hz).normalized;
        }

        // ================================================================ kit
        private sealed class KitPiece
        {
            public string name;
            public Mesh mesh;
            public Material[] materials;
            public List<Material[]> variants;     // optional colour variants (tree canopies)
            public float minH, maxH;          // target height range in metres
            public bool solid;
            public float height;              // mesh bounds height
        }

        private static Dictionary<string, KitPiece> ValleyKit()
        {
            // the broad trees' canopies are separate meshes in the Blender kit (Mesh_017..019), authored on the trunk's
            // origin and scale: they are merged into one mesh per tree here
            var canopy = new Dictionary<string, string>
            {
                ["MV_SM_BroadTree_0_crv_001"] = "Mesh_017", ["MV_SM_BroadTree_1_crv_001"] = "Mesh_018", ["MV_SM_BroadTree_2_crv_001"] = "Mesh_019",
            };
            var spec = new (string file, float min, float max, bool solid)[]
            {
                ("MV_SM_Parasol_coral_001", 7, 15, true), ("MV_SM_Parasol_gold_001", 6, 13, true), ("MV_SM_Parasol_violet_001", 8, 17, true),
                ("MV_SM_Bell_teal_001", 4, 9, true), ("MV_SM_Bell_gold_001", 4, 8, true),
                ("MV_SM_ShroomCluster_coral_001", 1.4f, 3.5f, true), ("MV_SM_ShroomCluster_gold_001", 1.4f, 3.5f, true),
                ("MV_SM_ShroomCluster_teal_001", 1.4f, 3.5f, true), ("MV_SM_ShroomCluster_violet_001", 1.4f, 3.5f, true),
                ("MV_SM_ShelfShroom_gold_001", 1.5f, 3f, true), ("MV_SM_GlowShroom_001", .9f, 2.4f, false),
                ("MV_SM_BroadTree_0_crv_001", 18, 30, true), ("MV_SM_BroadTree_1_crv_001", 18, 30, true), ("MV_SM_BroadTree_2_crv_001", 16, 26, true),
                ("FC_SM_Pine_0_c_003_lod", 16, 28, true), ("FC_SM_Pine_1_c_003_lod", 14, 24, true), ("FC_SM_Pine_2_c_003_lod", 14, 24, true),
                ("MV_SM_GiantFern_0", 1.6f, 3.6f, false), ("MV_SM_GiantFern_1", 1.6f, 3.6f, false), ("MV_SM_GiantFern_2", 1.6f, 3.6f, false),
                ("MV_SM_MossBoulder_0_002", 1.5f, 6f, true), ("MV_SM_MossBoulder_1_002", 1.5f, 6f, true),
                ("MV_SM_MossBoulder_2_002", 1.5f, 6f, true), ("MV_SM_MossBoulder_3_002", 1.5f, 6f, true),
                ("FB_SM_Crystals_0", 1.2f, 3f, true), ("FB_SM_Crystals_1", 1.2f, 3f, true), ("FB_SM_Crystals_2", 1.2f, 3f, true),
                ("MV_SM_FallenTree", 1f, 1.6f, true),
                ("MV_SM_GrassClump_0", .4f, .7f, false), ("MV_SM_GrassClump_1", .4f, .7f, false), ("MV_SM_GrassClump_2", .4f, .7f, false),
                ("MV_SM_GrassClump_3", .4f, .7f, false),
                ("MV_SM_Flowers_bell", .3f, .5f, false), ("MV_SM_Flowers_butter", .3f, .5f, false), ("MV_SM_Flowers_coral", .3f, .5f, false),
                ("MV_SM_Flowers_daisy", .3f, .5f, false), ("MV_SM_Flowers_star", .3f, .5f, false),
            };
            var kit = new Dictionary<string, KitPiece>();
            foreach (var (file, min, max, solid) in spec)
            {
                string fbx = $"Assets/Maps/MushroomValley/Kit/{file}.fbx";
                var importer = (ModelImporter)AssetImporter.GetAtPath(fbx);
                if (importer == null) { Debug.LogWarning("Valley kit missing: " + fbx); continue; }
                if (importer.materialImportMode != ModelImporterMaterialImportMode.ImportStandard || importer.importAnimation ||
                    importer.indexFormat != ModelImporterIndexFormat.UInt32 || !importer.isReadable)
                {
                    importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                    importer.importAnimation = false; importer.importCameras = importer.importLights = false;
                    importer.indexFormat = ModelImporterIndexFormat.UInt32; importer.isReadable = true;
                    importer.SaveAndReimport();
                }
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
                var filter = go ? go.GetComponentInChildren<MeshFilter>() : null;
                if (!filter) continue;
                var mats = go.GetComponentInChildren<MeshRenderer>().sharedMaterials.Select(ToClay).Select(Textured).Select(Sway).Select(Special).ToArray();
                Mesh mesh = filter.sharedMesh;
                float height = Mathf.Max(.05f, mesh.bounds.size.y);
                if (canopy.TryGetValue(file, out string crown))
                {
                    var cgo = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Maps/MushroomValley/Kit/{crown}.fbx");
                    var cf = cgo ? cgo.GetComponentInChildren<MeshFilter>() : null;
                    if (cf)
                    {
                        var combined = new Mesh { name = "Valley_" + file, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                        combined.CombineMeshes(new[]
                        {
                            new CombineInstance { mesh = mesh, transform = Matrix4x4.identity },
                            new CombineInstance { mesh = cf.sharedMesh, transform = Matrix4x4.identity },
                        }, false, true);
                        mesh = Store(combined);
                        mats = mats.Concat(cgo.GetComponentInChildren<MeshRenderer>().sharedMaterials.Select(ToClay).Select(Textured).Select(Sway).Select(Special)).ToArray();
                    }
                }
                mats = CapVariant(file, mats, mesh);
                // canopy leaves carry pale vertex paint: give them a fresh spring green in the valley
                foreach (var m in mats)
                    if (m && m.name.ToLowerInvariant().Contains("leaves") && m.HasProperty("_Color")) m.SetColor("_Color", new Color(.40f, .56f, .30f));
                foreach (var m in mats) if (m) { m.enableInstancing = true; EditorUtility.SetDirty(m); }
                kit[file] = new KitPiece { name = file, mesh = mesh, materials = mats, minH = min, maxH = max, solid = solid, height = height,
                    variants = LeafVariants(mats) };
            }
            Debug.Log($"Valley kit: {kit.Count} pieces");
            return kit;
        }

        // Muted canopy greens (sage, warm olive, cool moss) so the forest is not one flat lime: one material set each.
        private static List<Material[]> LeafVariants(Material[] mats)
        {
            if (!mats.Any(m => m && m.name.ToLowerInvariant().Contains("leaves"))) return null;
            var tints = new[] { ("sage", new Color(.40f, .56f, .30f)), ("olive", new Color(.50f, .56f, .26f)), ("moss", new Color(.30f, .48f, .34f)) };
            var list = new List<Material[]>();
            foreach (var (tag, tint) in tints)
                list.Add(mats.Select(m =>
                {
                    if (!m || !m.name.ToLowerInvariant().Contains("leaves")) return m;
                    string path = $"{ValleyDir}/{m.name}_{tag}.mat";
                    var v = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (!v) { v = new Material(m); AssetDatabase.CreateAsset(v, path); }
                    v.CopyPropertiesFromMaterial(m);
                    v.shader = m.shader;
                    v.SetColor("_Color", tint);
                    v.enableInstancing = true;
                    EditorUtility.SetDirty(v);
                    return v;
                }).ToArray());
            return list;
        }

        // The kit's mushrooms share one pale material; the colour in their names becomes the cap colour (Surface shader
        // _CapTint above _CapStart in object space), stems stay pale. Clusters (many small caps) get a lighter tint.
        private static Material[] CapVariant(string file, Material[] mats, Mesh mesh)
        {
            var colours = new (string word, Color tint)[]
            {
                ("coral", new Color(1f, .45f, .36f)), ("gold", new Color(1f, .74f, .28f)),
                ("violet", new Color(.66f, .46f, 1f)), ("teal", new Color(.30f, .78f, .76f)),
            };
            string n = file.ToLowerInvariant();
            var hit = colours.FirstOrDefault(c => n.Contains(c.word));
            if (hit.word == null || !(n.Contains("parasol") || n.Contains("bell") || n.Contains("cluster") || n.Contains("shelf"))) return mats;
            bool cluster = n.Contains("cluster") || n.Contains("shelf");
            float start = cluster ? mesh.bounds.min.y + mesh.bounds.size.y * .25f
                : mesh.bounds.min.y + mesh.bounds.size.y * (n.Contains("bell") ? .42f : .6f);
            return mats.Select(m =>
            {
                if (!m || !m.HasProperty("_CapTint")) return m;
                string path = $"{ValleyDir}/{m.name}_{hit.word}_{(cluster ? "cluster" : n.Contains("bell") ? "bell" : "parasol")}.mat";
                var v = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!v) { v = new Material(m); AssetDatabase.CreateAsset(v, path); }
                v.CopyPropertiesFromMaterial(m);
                v.shader = m.shader;
                v.SetColor("_CapTint", cluster ? Color.Lerp(Color.white, hit.tint, .8f) : hit.tint);
                v.SetFloat("_CapStart", start);
                v.SetFloat("_CapBlend", mesh.bounds.size.y * (cluster ? .25f : .06f));
                EditorUtility.SetDirty(v);
                return v;
            }).ToArray();
        }

        // ================================================================ placement
        private static int PlaceProps(Transform root, Dictionary<string, KitPiece> kit, out int solids)
        {
            var rnd = new Random(2026);
            float R() => (float)rnd.NextDouble();
            string[] parasols = { "MV_SM_Parasol_coral_001", "MV_SM_Parasol_gold_001", "MV_SM_Parasol_violet_001" };
            string[] bells = { "MV_SM_Bell_teal_001", "MV_SM_Bell_gold_001" };
            string[] clusters = { "MV_SM_ShroomCluster_coral_001", "MV_SM_ShroomCluster_gold_001", "MV_SM_ShroomCluster_teal_001", "MV_SM_ShroomCluster_violet_001", "MV_SM_ShelfShroom_gold_001" };
            string[] trees = { "MV_SM_BroadTree_0_crv_001", "MV_SM_BroadTree_1_crv_001", "MV_SM_BroadTree_2_crv_001" };
            string[] pines = { "FC_SM_Pine_0_c_003_lod", "FC_SM_Pine_1_c_003_lod", "FC_SM_Pine_2_c_003_lod" };
            string[] ferns = { "MV_SM_GiantFern_0", "MV_SM_GiantFern_1", "MV_SM_GiantFern_2" };
            string[] boulders = { "MV_SM_MossBoulder_0_002", "MV_SM_MossBoulder_1_002", "MV_SM_MossBoulder_2_002", "MV_SM_MossBoulder_3_002" };
            string[] crystals = { "FB_SM_Crystals_0", "FB_SM_Crystals_1", "FB_SM_Crystals_2" };
            var groups = new Dictionary<string, Transform>();
            int placed = 0, solidCount = 0;
            // Poisson-disc rejection for big props: a coarse spatial hash of placed trunks / stems
            var big = new Dictionary<(int, int), List<Vector3>>();
            bool Free(float x, float z, float radius)
            {
                int ix = (int)(x / 20f), iz = (int)(z / 20f);
                for (int a = -2; a <= 2; a++)
                    for (int b = -2; b <= 2; b++)
                        if (big.TryGetValue((ix + a, iz + b), out var list))
                            foreach (var q in list)
                                if ((q.x - x) * (q.x - x) + (q.z - z) * (q.z - z) < (radius + q.y) * (radius + q.y)) return false;
                return true;
            }
            bool Put(string choice, float x, float z, float target, float tilt = 8f)
            {
                if (choice == null || !kit.TryGetValue(choice, out var piece)) return false;
                if (target <= 0) target = Mathf.Lerp(piece.minH, piece.maxH, Mathf.Pow(R(), 1.6f));
                float radius = target > 5f ? target * .32f : 0f;
                if (radius > 0 && !Free(x, z, radius)) return false;
                if (radius > 0)
                {
                    var key = ((int)(x / 20f), (int)(z / 20f));
                    if (!big.TryGetValue(key, out var list)) big[key] = list = new List<Vector3>();
                    list.Add(new Vector3(x, radius, z));
                }
                float scale = target / piece.height;
                float y = VH(x, z) - Mathf.Min(.6f, target * .04f);
                var rot = Quaternion.Euler((R() - .5f) * tilt, R() * 360f, (R() - .5f) * tilt);
                if (!groups.TryGetValue(choice, out var g)) { g = new GameObject(choice).transform; g.SetParent(root, false); groups[choice] = g; }
                var o = new GameObject(choice);
                o.transform.SetParent(g, false);
                o.transform.SetPositionAndRotation(new Vector3(x, y, z), rot);
                o.transform.localScale = Vector3.one * scale;
                o.AddComponent<MeshFilter>().sharedMesh = piece.mesh;
                var r = o.AddComponent<MeshRenderer>();
                r.sharedMaterials = piece.variants != null && piece.variants.Count > 0 ? piece.variants[rnd.Next(piece.variants.Count)] : piece.materials;
                // no BatchingStatic: static batching bakes vertices to world space, the GD shaders read object space (grain, caps)
                GameObjectUtility.SetStaticEditorFlags(o, StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
                if (target < 2.2f) o.layer = MapCulling.SmallLayer;
                else if (target < 9f) o.layer = MapCulling.MediumLayer;
                if (target < 1.2f) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (piece.solid && target >= 1.2f) { o.AddComponent<MeshCollider>().sharedMesh = piece.mesh; solidCount++; }
                placed++;
                return true;
            }

            // landmark groves: a towering parasol (24-32 m) ringed by smaller giants and clusters, seen from afar
            var centres = new List<Vector2>();
            for (float gz = 60; gz < VSize - 60; gz += 30)
                for (float gx = 60; gx < VSize - 60; gx += 30)
                {
                    if (GroveMask(gx, gz) < .55f || RiverDistance(gx, gz) < 40f || Vector2.Distance(new Vector2(gx, gz), Camp) < 70f || NearSite(gx, gz, 40f)) continue;
                    float cxx = (gx - VSize * .5f) / (VSize * .5f), czz = (gz - VSize * .5f) / (VSize * .5f);
                    if (cxx * cxx + czz * czz > .62f * .62f || Normal(gx, gz).y < .9f) continue;
                    if (centres.Any(c => Vector2.Distance(c, new Vector2(gx, gz)) < 150f)) continue;
                    centres.Add(new Vector2(gx, gz));
                }
            foreach (var c in centres)
            {
                Put(Pick(parasols, rnd), c.x, c.y, 24f + R() * 8f, 3f);
                int ring = 6 + rnd.Next(4);
                for (int k = 0; k < ring; k++)
                {
                    float ang = k * Mathf.PI * 2 / ring + R() * .5f, rad = 14f + R() * 16f;
                    float x = c.x + Mathf.Cos(ang) * rad, z = c.y + Mathf.Sin(ang) * rad;
                    if (R() < .6f) Put(Pick(parasols, rnd), x, z, 9f + R() * 9f, 6f); else Put(Pick(bells, rnd), x, z, 6f + R() * 5f, 6f);
                }
                for (int k = 0; k < 14; k++)
                {
                    float ang = R() * Mathf.PI * 2, rad = 6f + R() * 30f;
                    Put(R() < .7f ? Pick(clusters, rnd) : "MV_SM_GlowShroom_001", c.x + Mathf.Cos(ang) * rad, c.y + Mathf.Sin(ang) * rad, 0f);
                }
            }
            Debug.Log($"Valley: {centres.Count} landmark groves");
            const float cell = 8f;
            for (float gz = 4; gz < VSize - 4; gz += cell)
                for (float gx = 4; gx < VSize - 4; gx += cell)
                {
                    float x = gx + (R() - .5f) * cell * .9f, z = gz + (R() - .5f) * cell * .9f;
                    float campD = Vector2.Distance(new Vector2(x, z), Camp);
                    if (campD < 16f || NearSite(x, z, 4f)) continue;
                    if (RiverDistance(x, z) < 15f) continue;
                    Vector3 nrm = Normal(x, z);
                    float slope = Mathf.Acos(Mathf.Clamp(nrm.y, -1, 1)) * Mathf.Rad2Deg;
                    float cx = (x - VSize * .5f) / (VSize * .5f), cz = (z - VSize * .5f) / (VSize * .5f);
                    float rr = Mathf.Sqrt(cx * cx + cz * cz);
                    float grove = GroveMask(x, z);
                    float forest = Mathf.Clamp01((Fbm(x * .006f + 90, z * .006f + 50, 3) - .45f) * 3f);
                    float pick = R();
                    string choice = null;
                    if (slope > 38f)
                    {
                        // cliffs and steep rims: the odd boulder or crystal ledge, mostly bare climbing rock
                        if (pick < .05f) choice = Pick(boulders, rnd);
                        else if (pick < .07f) choice = Pick(crystals, rnd);
                    }
                    else if (rr > .9f)
                    {
                        if (pick < .10f) choice = Pick(pines, rnd);
                        else if (pick < .16f) choice = Pick(boulders, rnd);
                    }
                    else if (grove > .2f)
                    {
                        // giant mushroom groves: the heart of the valley
                        float k = grove;
                        if (pick < .12f * k) choice = Pick(parasols, rnd);
                        else if (pick < .20f * k) choice = Pick(bells, rnd);
                        else if (pick < .36f * k) choice = Pick(clusters, rnd);
                        else if (pick < .44f * k) choice = "MV_SM_GlowShroom_001";
                        else if (pick < .54f * k) choice = Pick(ferns, rnd);
                        else if (pick < .57f * k) choice = Pick(crystals, rnd);
                        else if (pick < .59f * k) choice = "MV_SM_FallenTree";
                    }
                    else if (forest > .25f)
                    {
                        float k = forest;
                        if (pick < .08f * k) choice = Pick(trees, rnd);
                        else if (pick < .12f * k) choice = Pick(pines, rnd);
                        else if (pick < .22f * k) choice = Pick(ferns, rnd);
                        else if (pick < .26f * k) choice = Pick(boulders, rnd);
                        else if (pick < .30f * k) choice = Pick(clusters, rnd);
                        else if (pick < .31f * k) choice = "MV_SM_FallenTree";
                    }
                    else
                    {
                        // open meadow: a lone parasol, scattered boulders and clusters, so every view has a landmark
                        if (pick < .010f) choice = Pick(parasols, rnd);
                        else if (pick < .022f) choice = Pick(trees, rnd);
                        else if (pick < .045f) choice = Pick(boulders, rnd);
                        else if (pick < .075f) choice = Pick(clusters, rnd);
                        else if (pick < .085f) choice = Pick(ferns, rnd);
                    }
                    Put(choice, x, z, 0f);
                }
            solids = solidCount;
            return placed;
        }

        // terrain layer with a colour remap (the CC0 grass is very bright lime under the Light Fantasy grade)
        private static TerrainLayer ValleyLayer(string name, string tex, float tile, Color tint)
        {
            var l = Layer(name, tex, tile, tint);
            l.diffuseRemapMin = Vector4.zero;
            l.diffuseRemapMax = new Vector4(tint.r, tint.g, tint.b, 1);
            if (name.Contains("Rock")) l.normalScale = 1.15f;
            EditorUtility.SetDirty(l);
            return l;
        }

        // Open sunlit valley: the global grade is tuned for shaded forest maps, so the valley pulls exposure down
        // a little with its own higher-priority global Volume (scene asset next to the terrain).
        private static void ValleyVolume(Transform root)
        {
            string path = ValleyDir + "/MV_ValleyGrade.asset";
            var profile = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>(path);
            if (!profile) { profile = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>(); AssetDatabase.CreateAsset(profile, path); }
            if (!profile.TryGet(out UnityEngine.Rendering.Universal.ColorAdjustments ca))
            {
                ca = profile.Add<UnityEngine.Rendering.Universal.ColorAdjustments>(true);
                ca.name = "ColorAdjustments";
                AssetDatabase.AddObjectToAsset(ca, profile);
            }
            ca.postExposure.Override(0f);      // replaces the day profile's +0.65 (volumes override, not add)
            ca.saturation.Override(-4f);
            ca.contrast.Override(14f);
            EditorUtility.SetDirty(profile);
            var v = new GameObject("Valley grade (volume)").AddComponent<UnityEngine.Rendering.Volume>();
            v.transform.SetParent(root, false);
            v.isGlobal = true; v.priority = 20; v.sharedProfile = profile;
        }

        private static float Sq(float v) => v * v;

        private static string Pick(string[] list, Random rnd) => list[rnd.Next(list.Length)];

        // grass and flower clumps as terrain detail meshes (instanced, no colliders), denser in meadows and groves
        private static void Details(TerrainData data, Dictionary<string, KitPiece> kit, float ox, float oz)
        {
            var names = new[] { "MV_SM_GrassClump_0", "MV_SM_GrassClump_1", "MV_SM_GrassClump_2", "MV_SM_GrassClump_3",
                "MV_SM_Flowers_bell", "MV_SM_Flowers_butter", "MV_SM_Flowers_coral", "MV_SM_Flowers_daisy", "MV_SM_Flowers_star" };
            var protos = new List<DetailPrototype>();
            var used = new List<string>();
            foreach (var nm in names)
            {
                string fbx = $"Assets/Maps/MushroomValley/Kit/{nm}.fbx";
                var prefab = DetailPrefab(nm, kit);
                if (!prefab || !kit.TryGetValue(nm, out var piece)) continue;
                // the detail system renders the prefab's own materials; point them at the converted (Foliage) ones
                var r = prefab.GetComponentInChildren<MeshRenderer>();
                float s = Mathf.Lerp(piece.minH, piece.maxH, .5f) / piece.height;
                protos.Add(new DetailPrototype
                {
                    prototype = prefab, usePrototypeMesh = true, renderMode = DetailRenderMode.VertexLit, useInstancing = false,  // URP built-in detail shader (instanced GD details did not draw in player builds)
                    minWidth = s * .8f, maxWidth = s * 1.25f, minHeight = s * .8f, maxHeight = s * 1.3f, noiseSpread = .4f,
                    healthyColor = Color.white, dryColor = new Color(.95f, .92f, .8f),
                });
                used.Add(nm);
            }
            data.SetDetailResolution(VDetailRes, 16);
            data.detailPrototypes = protos.ToArray();
            for (int p = 0; p < protos.Count; p++)
            {
                bool flower = used[p].Contains("Flowers");
                var layer = new int[VDetailRes, VDetailRes];
                for (int z = 0; z < VDetailRes; z++)
                    for (int x = 0; x < VDetailRes; x++)
                    {
                        float wx = ox + (x + .5f) * VTile / VDetailRes, wz = oz + (z + .5f) * VTile / VDetailRes;
                        if (RiverDistance(wx, wz) < 13f) continue;
                        float cx = (wx - VSize * .5f) / (VSize * .5f), cz = (wz - VSize * .5f) / (VSize * .5f);
                        if (cx * cx + cz * cz > .85f * .85f) continue;
                        float patch = Fbm(wx * .03f + p * 13, wz * .03f + p * 7, 2);
                        float want = flower ? (patch - .55f) * 5f : (patch - .22f) * 2.2f;
                        // integer hash of the detail cell (a float hash lost precision and drew stripes of grass)
                        uint hh = (uint)(x + (int)(ox / VTile) * VDetailRes) * 73856093u ^ (uint)(z + (int)(oz / VTile) * VDetailRes) * 19349663u ^ (uint)(p + 1) * 83492791u;
                        hh ^= hh >> 13; hh *= 0x5bd1e995u; hh ^= hh >> 15;
                        int hash = (int)(hh & 1023u);
                        layer[z, x] = want > hash / 1024f ? (flower ? 2 : 3) : 0;
                    }
                data.SetDetailLayer(0, 0, p, layer);
            }
        }

        private static GameObject DetailPrefab(string name, Dictionary<string, KitPiece> kit)
        {
            if (!kit.TryGetValue(name, out var piece)) return null;
            EnsureFolder(ValleyDir + "/Details");
            string path = $"{ValleyDir}/Details/{name}.prefab";
            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = piece.mesh;
            var mats = piece.materials.Select(m => { if (m) { m.enableInstancing = true; EditorUtility.SetDirty(m); } return m; }).ToArray();
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        // ================================================================ water, walls, views
        private static Mesh RiverMesh()
        {
            var verts = new List<Vector3>(); var tris = new List<int>(); var uv = new List<Vector2>();
            for (float z = -10, k = 0; z <= VSize + 10; z += 4, k++)
            {
                float x = RiverX(z), y = RiverWater(z);
                float dx = (RiverX(z + 1) - RiverX(z - 1)) * .5f;
                Vector3 side = new Vector3(1, 0, -dx).normalized * 17f;
                verts.Add(new Vector3(x, y, z) - side); verts.Add(new Vector3(x, y, z) + side);
                uv.Add(new Vector2(0, z * .05f)); uv.Add(new Vector2(1, z * .05f));
                if (k > 0)
                {
                    int i = verts.Count - 4;
                    tris.AddRange(new[] { i, i + 2, i + 1, i + 1, i + 2, i + 3 });
                }
            }
            var m = new Mesh { name = "Valley_RiverWater", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(verts); m.SetTriangles(tris, 0); m.SetUVs(0, uv);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        private static Mesh Store(Mesh mesh)
        {
            if (!AssetDatabase.LoadAssetAtPath<Object>(geometryPath))
                AssetDatabase.CreateAsset(new Mesh { name = "_placeholder" }, geometryPath);
            foreach (var old in AssetDatabase.LoadAllAssetsAtPath(geometryPath).OfType<Mesh>().Where(m => m.name == mesh.name).ToArray())
                Object.DestroyImmediate(old, true);
            AssetDatabase.AddObjectToAsset(mesh, geometryPath);
            return mesh;
        }

        private static Material ValleyWater()
        {
            string path = ValleyDir + "/MV_RiverWater.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find("Gnomes Day/Water")); AssetDatabase.CreateAsset(m, path); }
            m.shader = Shader.Find("Gnomes Day/Water");
            m.SetVector("_Flow", new Vector4(0, -.7f, 0, 0));   // the river runs north -> south
            EditorUtility.SetDirty(m);
            return m;
        }

        private static void BorderWalls(Transform root)
        {
            var walls = new GameObject("Valley border (invisible)").transform;
            walls.SetParent(root, false);
            void Wall(Vector3 c, Vector3 s) { var b = walls.gameObject.AddComponent<BoxCollider>(); b.center = c; b.size = s; }
            Wall(new Vector3(-2, 200, VSize / 2), new Vector3(4, 500, VSize + 8));
            Wall(new Vector3(VSize + 2, 200, VSize / 2), new Vector3(4, 500, VSize + 8));
            Wall(new Vector3(VSize / 2, 200, -2), new Vector3(VSize + 8, 500, 4));
            Wall(new Vector3(VSize / 2, 200, VSize + 2), new Vector3(VSize + 8, 500, 4));
            walls.gameObject.AddComponent<NoClimb>();
        }

        // GDBenchmark views: name GD_View_<n> + GD_ViewLook_<n>
        private static void BenchViews(Transform root)
        {
            var spots = new (Vector2 eye, Vector2 look, float up)[]
            {
                (Camp + new Vector2(0, -4), Camp + new Vector2(10, 60), 1.6f),           // camp, looking up the valley
                (new Vector2(RiverX(330) + 24, 330), new Vector2(RiverX(450), 450), 1.6f), // on the river bank
                (new Vector2(300, 520), new Vector2(380, 600), 1.6f),                     // inside the meadows / groves
                (Camp + new Vector2(0, -30), new Vector2(480, 700), 28f),                 // above the camp: the whole valley to the north rims
                (new Vector2(160, 250), new Vector2(520, 520), 40f),                      // up on the western slopes, valley overlook
                (new Vector2(650, 700), new Vector2(560, 560), 1.6f),                     // north-east groves
                (OakSite + new Vector2(-30, -55), OakSite, 6f),                            // the Great Oak and its beacon
                (AbandonedCamps[0].at + new Vector2(-7, -7), AbandonedCamps[0].at, 1.6f),  // an abandoned camp
            };
            var views = new GameObject("Bench views").transform;
            views.SetParent(root, false);
            // a close look at a giant mushroom (first parasol placed)
            var parasol = root.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name.StartsWith("MV_SM_Parasol") && t.GetComponent<MeshRenderer>());
            if (parasol)
            {
                Vector3 c = parasol.position;
                Vector2 eye = new Vector2(c.x + 9f, c.z - 9f);
                spots = spots.Append((eye, new Vector2(c.x, c.z), 2f)).ToArray();
            }
            for (int i = 0; i < spots.Length; i++)
            {
                var (eye, look, up) = spots[i];
                var e = new GameObject($"GD_View_{i + 1}").transform;
                e.SetParent(views, false);
                e.position = new Vector3(eye.x, VH(eye.x, eye.y) + up, eye.y);
                var l = new GameObject($"GD_ViewLook_{i + 1}").transform;
                l.SetParent(views, false);
                l.position = new Vector3(look.x, VH(look.x, look.y) + 2f, look.y);
            }
        }
    }
}
