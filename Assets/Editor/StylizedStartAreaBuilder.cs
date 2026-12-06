using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GnomesDay.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GnomesDay.Editor
{
    // Storybook start area of biome 1 (Assets/Scenes/StylizedStartArea.unity), built from the cloud Blender export:
    //   ArtSource/Stylized/valley_start_map.py --export  ->  Assets/World/Stylized/Map (heightmap, masks, layout)
    //                                                      Assets/World/Stylized/Models (one FBX per kit asset + water)
    // Camp -> path -> gorge with the rope bridge and the waterfall -> ruins arch -> view of the Sleeping Oak.
    // Materials use the painted "Gnomes Day/Stylized Foliage" (cards, ramp light, wind) and "Gnomes Day/Stylized Surface"
    // (wood, stone with world-up moss) shaders. Old scenes and assets are not touched.
    // Menu: Gnomes Day/Build Stylized Start Area
    // batch: -executeMethod GnomesDay.Editor.TrailBuilder.BuildStylizedStartAreaBatch
    public static partial class TrailBuilder
    {
        public const string StylizedStartScene = "Assets/Scenes/StylizedStartArea.unity";
        private const string SbRoot = "Assets/World/Stylized";
        private const string SbMats = SbRoot + "/Materials";
        private const string SbPrefabs = SbRoot + "/Prefabs";

        [Serializable] private class SbInstance { public string asset; public float[] pos; public float rotZ; public float scale = 1; }
        [Serializable] private class SbLayout { public SbInstance[] instances; }
        [Serializable] private class SbTerrainMeta { public string heightmap; public string masks; public int resolution; public float size_m, height_min, height_max; }

        // Blender (x, y, z) -> Unity (-x, z, -y); rotY = -rotZ (FBX exported with -Z forward, Y up, baked space transform)
        private static Vector3 SbPos(float[] p) => new(-p[0], p[2], -p[1]);

        [MenuItem("Gnomes Day/Build Stylized Start Area")]
        public static void BuildStylizedStartArea()
        {
            var t0 = DateTime.Now;
            EnsureFolder(SbMats); EnsureFolder(SbPrefabs);
            AssetDatabase.Refresh();
            var meta = JsonUtility.FromJson<SbTerrainMeta>(File.ReadAllText(SbRoot + "/Map/start_area_terrain.json"));
            var layout = JsonUtility.FromJson<SbLayout>(File.ReadAllText(SbRoot + "/Map/start_area_layout.json"));
            var mats = SbMaterials();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Stylized Start Area").transform;
            var terrain = SbTerrain(meta, root, mats);
            Physics.SyncTransforms();

            // ---------------------------------------------------------------- kit prefabs + instances
            var prefabs = new Dictionary<string, GameObject>();
            int placed = 0, missing = 0;
            var groups = new Dictionary<string, Transform>();
            var fires = new List<Transform>(); var lanterns = new List<Transform>(); var huts = new List<Transform>();
            foreach (var inst in layout.instances)
            {
                if (!prefabs.TryGetValue(inst.asset, out var prefab)) prefabs[inst.asset] = prefab = SbPrefab(inst.asset, mats);
                if (!prefab) { missing++; continue; }
                string group = SbGroup(inst.asset);
                if (!groups.TryGetValue(group, out var g)) { g = new GameObject(group).transform; g.SetParent(root, false); groups[group] = g; }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, g);
                go.transform.SetPositionAndRotation(SbPos(inst.pos), Quaternion.Euler(0, -inst.rotZ * Mathf.Rad2Deg, 0));
                go.transform.localScale = Vector3.one * (inst.scale <= 0 ? 1 : inst.scale);
                SbCullLayer(go, inst.asset);
                if (inst.asset.StartsWith("SB_Campfire")) fires.Add(go.transform);
                else if (inst.asset.StartsWith("SB_LanternPost")) lanterns.Add(go.transform);
                else if (inst.asset.StartsWith("SB_Hut")) huts.Add(go.transform);
                placed++;
            }
            var water = SbPrefab("SB_StartArea_Water", mats);
            if (water) PrefabUtility.InstantiatePrefab(water, root);

            // ---------------------------------------------------------------- warm lights: fire, lanterns, hut windows
            var lights = new GameObject("Warm lights").transform; lights.SetParent(root, false);
            var lanternLights = new List<Light>();
            foreach (var f in fires) SbPoint(lights, "Campfire", SbTop(f, .35f), new Color(1f, .58f, .25f), 3.2f, 11f, true);
            foreach (var l in lanterns) lanternLights.Add(SbPoint(lights, "Lantern", SbTop(l, .92f), new Color(1f, .70f, .36f), 1.6f, 6f, false));
            foreach (var h in huts) SbPoint(lights, "Hut window", SbTop(h, .30f) + h.forward * .3f, new Color(1f, .62f, .30f), 1.4f, 6f, false);

            // ---------------------------------------------------------------- player, camera, light, atmosphere
            // camp eye in Blender (-3, -62) -> Unity (3, h, 62); look up the path toward the gorge (Unity -z)
            Vector3 spawn = new(3, 0, 62); spawn.y = terrain.SampleHeight(spawn) + terrain.transform.position.y + .1f;
            var player = Player();
            player.position = spawn;
            player.rotation = Quaternion.Euler(0, 180, 0);
            var view = new GameObject("Trail Camera");
            view.tag = "MainCamera";
            var camera = view.AddComponent<Camera>();
            camera.fieldOfView = 66; camera.nearClipPlane = .035f; camera.farClipPlane = 1500f;
            camera.cullingMask &= ~(1 << 2);
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.62f, .74f, .86f);
            view.transform.position = spawn + new Vector3(0, 1.6f, 4f);
            view.AddComponent<AudioListener>();
            var culling = view.AddComponent<MapCulling>();
            culling.mediumDistance = 220f; culling.smallDistance = 70f;
            view.AddComponent<TrailCamera>().target = player;
            var frontEnd = view.AddComponent<TrailFrontEnd>();
            frontEnd.rowan = player.GetComponent<RowanTraversal>();
            frontEnd.tableau = new GameObject("Menu / map view").transform;
            frontEnd.menuEye = spawn + new Vector3(-8, 6, 14);
            frontEnd.menuFocus = spawn + new Vector3(0, 8, -90);

            // sun from the Blender preview: light travels along (-.78, -.25, .58) -> toward Unity (.78, -.58, .25)
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.color = new Color(1f, .88f, .70f); sun.intensity = 1.15f;
            sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.LookRotation(new Vector3(.78f, -.58f, .25f));
            var bounce = new GameObject("Sky bounce").AddComponent<Light>();
            bounce.type = LightType.Directional; bounce.color = new Color(.62f, .74f, 1f);
            bounce.intensity = .30f; bounce.transform.rotation = Quaternion.LookRotation(new Vector3(-.6f, -.5f, -.6f));
            bounce.shadows = LightShadows.None;
            var atmosphere = view.AddComponent<TrailAtmosphere>();
            atmosphere.key = sun; atmosphere.bounce = bounce; atmosphere.view = camera;
            atmosphere.fogScale = .07f;
            atmosphere.trailLanterns = lanternLights.ToArray();
            atmosphere.glowMaterials = mats.Values.Where(m => m && m.IsKeywordEnabled("_EMISSION") || m && m.name.Contains("Glow") ||
                                                              m && m.name.Contains("Window") || m && m.name.Contains("Lantern")).Distinct().ToArray();
            atmosphere.usePresets = true;
            atmosphere.dayPreset.horizon = new Color(.66f, .80f, .92f);
            atmosphere.dayPreset.zenith = new Color(.20f, .45f, .86f);
            atmosphere.dayPreset.mistColor = new Color(.70f, .80f, .90f);
            atmosphere.dayPreset.mist = .0028f;   // same aerial haze as the Blender shots
            atmosphere.nightPreset.horizon = new Color(.18f, .14f, .34f);
            atmosphere.nightPreset.zenith = new Color(.04f, .04f, .14f);
            atmosphere.nightPreset.mistColor = new Color(.16f, .16f, .32f);
            atmosphere.nightPreset.mist = .004f;
            atmosphere.nightPreset.sun = new Color(.60f, .66f, 1f);
            atmosphere.nightPreset.glow = Mathf.Max(atmosphere.nightPreset.glow, 2.2f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.55f, .64f, .80f);
            RenderSettings.ambientEquatorColor = new Color(.42f, .48f, .44f);
            RenderSettings.ambientGroundColor = new Color(.24f, .22f, .18f);
            RenderSettings.fog = true; RenderSettings.fogColor = camera.backgroundColor;

            EditorSceneManager.SaveScene(scene, StylizedStartScene);
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != StylizedStartScene).ToList();
            scenes.Add(new EditorBuildSettingsScene(StylizedStartScene, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log($"Stylized start area built: {placed} instances ({missing} missing models), {prefabs.Count} kit assets, " +
                      $"{fires.Count} fires, {lanterns.Count} lanterns, {huts.Count} huts, spawn {spawn}, {(DateTime.Now - t0).TotalSeconds:F0} s");
        }

        public static void BuildStylizedStartAreaBatch()
        {
            try { BuildStylizedStartArea(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        // ------------------------------------------------------------------ materials (by FBX material name)
        private static Dictionary<string, Material> SbMaterials()
        {
            var d = new Dictionary<string, Material>();
            const string F = "Gnomes Day/Stylized Foliage", S = "Gnomes Day/Stylized Surface";
            void Card(string n, string tex, float transl, float wind, string emis = null, Color? glow = null)
                => d[n] = SbMat(n, F, m =>
                {
                    m.SetTexture("_MainTex", SbTex(tex)); m.SetFloat("_Cutoff", .5f); m.SetFloat("_Translucency", transl);
                    m.SetFloat("_Wind", wind);
                    if (emis != null) { m.SetTexture("_EmissionMap", SbTex(emis)); m.SetColor("_EmissionColor", glow ?? Color.white); }
                });
            void Surf(string n, string tex, bool tri = false, float triScale = .55f, float moss = 0, Color? tint = null, Color? glow = null)
                => d[n] = SbMat(n, S, m =>
                {
                    m.SetTexture("_MainTex", tex == null ? null : SbTex(tex)); m.SetColor("_Color", tint ?? Color.white);
                    m.SetFloat("_Triplanar", tri ? 1 : 0); m.SetFloat("_TriScale", triScale);
                    m.SetTexture("_MossTex", SbTex("T_SB_Moss_BaseColor")); m.SetFloat("_Moss", moss);
                    m.SetColor("_EmissionColor", glow ?? Color.black);
                });
            Card("M_SB_Leaf", "T_SB_LeafClump_BaseColor", .3f, .05f);
            Card("M_SB_LeafAutumn", "T_SB_LeafClump_BaseColor", .3f, .05f);
            Card("M_SB_Spruce", "T_SB_SpruceSpray_BaseColor", .2f, .03f);
            Card("M_SB_Grass", "T_SB_GrassBlades_BaseColor", .45f, .06f);
            Card("M_SB_Fern", "T_SB_Fern_BaseColor", .35f, .05f);
            Card("M_SB_Bell", "T_SB_Bellflowers_BaseColor", .3f, .05f);
            Card("M_SB_Daisy", "T_SB_Daisies_BaseColor", .3f, .05f);
            Card("M_SB_GlowFlower", "T_SB_GlowFlowers_BaseColor", .3f, .05f, "T_SB_GlowFlowers_Emission", new Color(.65f, .45f, 1f) * 1.5f);
            Card("M_SB_Banner", "T_SB_Banner_BaseColor", .25f, .12f);
            Surf("M_SB_Bark", "T_SB_Bark_BaseColor");
            Surf("M_SB_Planks", "T_SB_Planks_BaseColor");
            Surf("M_SB_PlanksBox", "T_SB_Planks_BaseColor", true, .5f);
            Surf("M_SB_Shingles", "T_SB_Shingles_BaseColor");
            Surf("M_SB_Stone", "T_SB_Stone_BaseColor", true, .55f, .6f, new Color(.82f, .79f, .78f));
            Surf("M_SB_RuinStone", "T_SB_Stone_BaseColor", true, .7f, .5f, new Color(.78f, .78f, .8f));
            Surf("M_SB_Amanita", "T_SB_AmanitaCap_BaseColor");
            Surf("M_SB_GlowCap", "T_SB_GlowCap_BaseColor", glow: new Color(.3f, .8f, 1f) * .8f);
            Surf("M_SB_MushStem", null, tint: new Color(.86f, .80f, .68f));
            Surf("M_SB_LeafCore", null, tint: new Color(.025f, .07f, .03f));
            Surf("M_SB_Rope", null, tint: new Color(.55f, .42f, .26f));
            Surf("M_SB_Parchment", null, tint: new Color(.86f, .78f, .60f));
            Surf("M_SB_Iron", null, tint: new Color(.08f, .07f, .07f));
            Surf("M_SB_DarkWood", null, tint: new Color(.16f, .09f, .06f));
            Surf("M_SB_Window", null, tint: new Color(1f, .62f, .25f), glow: new Color(1f, .62f, .25f) * 1.5f);
            Surf("M_SB_LanternGlass", null, tint: new Color(1f, .7f, .3f), glow: new Color(1f, .7f, .3f) * 3f);
            Surf("M_SB_Fire", null, tint: new Color(1f, .55f, .15f), glow: new Color(1f, .5f, .12f) * 4f);
            d["M_SB_Water"] = FxMaterial("SB_Water", "Gnomes Day/Water", null);
            d["M_SB_Waterfall"] = d["M_SB_Water"];
            return d;
        }

        private static Material SbMat(string name, string shader, Action<Material> setup)
        {
            string path = SbMats + "/" + name + ".mat";
            var sh = Shader.Find(shader);
            if (!sh) throw new Exception($"Shader '{shader}' not found — check Assets/World/Stylized/Shaders compile");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.shader = sh; m.enableInstancing = true;
            setup?.Invoke(m);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Texture2D SbTex(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{SbRoot}/Textures/{name}.png");

        // FBX -> prefab with our materials matched by FBX material name ("M_SB_Spruce", "M_SB_Spruce.001", ...)
        private static GameObject SbPrefab(string asset, Dictionary<string, Material> mats)
        {
            string fbx = $"{SbRoot}/Models/{asset}.fbx";
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            if (!model) { Debug.LogWarning("Stylized start area: missing model " + fbx); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.transform.localPosition = Vector3.zero;
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
            {
                r.sharedMaterials = r.sharedMaterials.Select(m =>
                {
                    if (!m) return m;
                    string key = m.name.Split('.')[0].Replace(" (Instance)", "");
                    if (mats.TryGetValue(key, out var mine)) return mine;
                    Debug.LogWarning($"Stylized start area: no material for '{m.name}' on {asset}");
                    return m;
                }).ToArray();
                bool card = r.sharedMaterials.Any(m => m && m.shader && m.shader.name.Contains("Foliage"));
                if (card) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            bool solid = !(asset.Contains("Fern") || asset.Contains("Bell") || asset.Contains("Glow_") || asset.Contains("Daisy") ||
                           asset.Contains("Grass") || asset.Contains("Water") || asset.Contains("Bush") || asset.Contains("Banner"));
            if (solid)
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                    if (!mf.GetComponent<Collider>()) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{SbPrefabs}/{asset}.prefab");
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        private static string SbGroup(string asset)
        {
            if (asset.Contains("Spruce") || asset.Contains("Oak")) return "Trees";
            if (asset.Contains("Rock") || asset.Contains("Boulder")) return "Rocks";
            if (asset.Contains("Fern") || asset.Contains("Bell") || asset.Contains("Glow") || asset.Contains("Daisy") ||
                asset.Contains("Amanita") || asset.Contains("Bush") || asset.Contains("Grass")) return "Plants";
            return "Set pieces";
        }

        private static void SbCullLayer(GameObject go, string asset)
        {
            string g = SbGroup(asset);
            int layer = g == "Plants" ? MapCulling.SmallLayer : g == "Rocks" && !asset.Contains("Rock_A") ? MapCulling.MediumLayer : 0;
            if (layer == 0) return;
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }

        private static Vector3 SbTop(Transform t, float heightFrac)
        {
            var rs = t.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return t.position + Vector3.up;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            return new Vector3(b.center.x, b.min.y + b.size.y * heightFrac, b.center.z);
        }

        private static Light SbPoint(Transform parent, string name, Vector3 pos, Color c, float intensity, float range, bool shadows)
        {
            var l = new GameObject(name).AddComponent<Light>();
            l.transform.SetParent(parent, false); l.transform.position = pos;
            l.type = LightType.Point; l.color = c; l.intensity = intensity; l.range = range;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            return l;
        }

        // ------------------------------------------------------------------ terrain: 300 x 300 m, 513^2 heights, painted layers
        private static Terrain SbTerrain(SbTerrainMeta meta, Transform root, Dictionary<string, Material> mats)
        {
            int n = meta.resolution; float size = meta.size_m, hRange = meta.height_max - meta.height_min;
            var bytes = File.ReadAllBytes(SbRoot + "/Map/" + meta.heightmap);
            var h = new float[n, n];
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                    h[j, i] = BitConverter.ToUInt16(bytes, (j * n + i) * 2) / 65535f;
            var data = new TerrainData { heightmapResolution = n };
            data.size = new Vector3(size, hRange, size);
            data.SetHeights(0, 0, h);

            TerrainLayer Layer(string name, string tex, string nrm, float tile)
            {
                string path = $"{SbMats}/TL_{name}.terrainlayer";
                var l = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
                if (!l) { l = new TerrainLayer(); AssetDatabase.CreateAsset(l, path); }
                l.diffuseTexture = SbTex(tex); l.normalMapTexture = SbTex(nrm); l.tileSize = new Vector2(tile, tile);
                EditorUtility.SetDirty(l); return l;
            }
            data.terrainLayers = new[]
            {
                Layer("Meadow", "T_SB_Meadow_BaseColor", "T_SB_Meadow_Normal", 6),
                Layer("PathDirt", "T_SB_PathDirt_BaseColor", "T_SB_PathDirt_Normal", 4),
                Layer("Stone", "T_SB_Stone_BaseColor", "T_SB_Stone_Normal", 5),
                Layer("Moss", "T_SB_Moss_BaseColor", "T_SB_Moss_Normal", 4),
            };
            int am = 512; data.alphamapResolution = am;
            var mask = new Texture2D(2, 2); mask.LoadImage(File.ReadAllBytes(SbRoot + "/Map/" + meta.masks));
            var px = mask.GetPixels(); int mw = mask.width, mh = mask.height;
            var a = new float[am, am, 4];
            for (int j = 0; j < am; j++)
                for (int i = 0; i < am; i++)
                {
                    // LoadImage puts row 0 at the bottom; the png row 0 is Unity z = -150 (written top-down), so flip
                    int sx = Mathf.Clamp(Mathf.RoundToInt(i * (mw - 1f) / (am - 1)), 0, mw - 1);
                    int sy = Mathf.Clamp(Mathf.RoundToInt(j * (mh - 1f) / (am - 1)), 0, mh - 1);
                    var c = px[(mh - 1 - sy) * mw + sx];
                    float path = c.r, stone = c.g * (1 - path), moss = c.b * (1 - path) * (1 - stone);
                    float meadow = Mathf.Max(0, 1 - path - stone - moss);
                    float s = meadow + path + stone + moss;
                    a[j, i, 0] = meadow / s; a[j, i, 1] = path / s; a[j, i, 2] = stone / s; a[j, i, 3] = moss / s;
                }
            data.SetAlphamaps(0, 0, a);

            // grass clumps as terrain details on the meadow (cheap, distance-faded)
            var grass = AssetDatabase.LoadAssetAtPath<GameObject>(SbPrefabs + "/SB_GrassClump_A.prefab")
                        ?? SbPrefab("SB_GrassClump_A", mats);
            data.SetDetailResolution(512, 16);
            if (grass)
            {
                data.detailPrototypes = new[]
                {
                    new DetailPrototype { prototype = grass, usePrototypeMesh = true, renderMode = DetailRenderMode.VertexLit,
                                          useInstancing = true, minWidth = .7f, maxWidth = 1.3f, minHeight = .7f, maxHeight = 1.4f,
                                          noiseSpread = .3f, healthyColor = Color.white, dryColor = new Color(.9f, .95f, .75f) }
                };
                var det = new int[512, 512];
                for (int j = 0; j < 512; j++)
                    for (int i = 0; i < 512; i++)
                        det[j, i] = Mathf.RoundToInt(a[j, i, 0] * a[j, i, 0] * 3 * (.6f + .4f * Mathf.PerlinNoise(i * .07f, j * .07f)));
                data.SetDetailLayer(0, 0, 0, det);
            }
            AssetDatabase.CreateAsset(data, SbRoot + "/Map/StartArea_TerrainData.asset");
            var go = Terrain.CreateTerrainGameObject(data);
            go.name = "Start area terrain";
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(-size / 2, meta.height_min, -size / 2);
            var t = go.GetComponent<Terrain>();
            t.detailObjectDistance = 70; t.detailObjectDensity = 1; t.basemapDistance = 250; t.heightmapPixelError = 4;
            t.drawInstanced = true;
            return t;
        }
    }
}
