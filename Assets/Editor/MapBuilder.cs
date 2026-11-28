using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GnomesDay.Editor
{
    // Builds playable scenes from the Blender map exports in Assets/Maps/<Name>/<Name>.fbx
    // (exported by ArtSource/Maps/export_map.py). Mesh names carry the collision class:
    //   CLIMB_* solid + climbable, COL_* solid, DEC_* decoration without collision.
    // Empties GD_Spawn, GD_MenuEye and GD_MenuFocus place the player and the title camera.
    public static partial class TrailBuilder
    {
        public static readonly (string name, string title)[] BlenderMaps =
        {
            ("ForestCamp", "Лісовий табір"),
            ("MistMarsh", "Туманне болото"),
            ("SkyIsle", "Небесний острів"),
        };

        public static string MapScenePath(string name) => $"Assets/Scenes/{name}.unity";

        [MenuItem("Gnomes Day/Build Blender Maps")]
        public static void BuildBlenderMaps()
        {
            foreach (var (name, _) in BlenderMaps) BuildBlenderMap(name);
        }

        public static void BuildBlenderMapsBatch()
        {
            try { BuildBlenderMaps(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        public static void BuildBlenderMap(string name)
        {
            string fbx = $"Assets/Maps/{name}/{name}.fbx";
            var importer = (ModelImporter)AssetImporter.GetAtPath(fbx);
            if (importer == null) { Debug.LogWarning($"Map {name}: {fbx} not found, skipped."); return; }
            bool changed = false;
            if (importer.materialImportMode != ModelImporterMaterialImportMode.ImportStandard) { importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; changed = true; }
            if (importer.indexFormat != ModelImporterIndexFormat.UInt32) { importer.indexFormat = ModelImporterIndexFormat.UInt32; changed = true; }
            if (importer.importAnimation) { importer.importAnimation = false; changed = true; }
            if (importer.importCameras || importer.importLights) { importer.importCameras = importer.importLights = false; changed = true; }
            if (changed) importer.SaveAndReimport();

            EnsureFolder("Assets/Scenes");
            EnsureFolder(Art);
            AssetDatabase.Refresh();
            // Player() builds a few procedural meshes (pack mouth); they live in a per-map geometry asset.
            MeshCounts.Clear();
            geometryPath = Art + $"/{name}Geometry.asset";
            existingMeshes = AssetDatabase.LoadAllAssetsAtPath(geometryPath)
                .OfType<Mesh>().GroupBy(m => m.name).ToDictionary(group => group.Key, group => group.First());
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            var map = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            PrefabUtility.UnpackPrefabInstance(map, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            map.name = name + " / map";
            int solids = 0, climbs = 0;
            foreach (var filter in map.GetComponentsInChildren<MeshFilter>())
            {
                var go = filter.gameObject;
                var renderer = go.GetComponent<MeshRenderer>();
                renderer.sharedMaterials = renderer.sharedMaterials.Select(ToClay).ToArray();
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic |
                    StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);
                if (go.name.StartsWith("DEC_"))
                {
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    continue;
                }
                var collider = go.AddComponent<MeshCollider>();
                collider.sharedMesh = filter.sharedMesh;
                solids++;
                if (go.name.StartsWith("CLIMB_")) { go.AddComponent<ClimbSurface>(); climbs++; }
                // Solid but not grabbable (posts, ropes, thin props): NOCLIMB_* objects or *noclimb* names.
                if (go.name.StartsWith("NOCLIMB_") || go.name.ToLowerInvariant().Contains("noclimb")) go.AddComponent<NoClimb>();
            }
            // Exits: GD_Exit goes to the next world in BlenderMaps order, GD_Exit_<Scene> to a named one.
            int exits = 0;
            foreach (var marker in map.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith("GD_Exit")).ToArray())
            {
                string target = marker.name.Length > "GD_Exit_".Length && marker.name.StartsWith("GD_Exit_")
                    ? marker.name.Substring("GD_Exit_".Length).Split('.')[0]
                    : NextMap(name);
                if (string.IsNullOrEmpty(target)) continue;
                var box = marker.gameObject.AddComponent<BoxCollider>();
                box.isTrigger = true;
                Vector3 s = marker.lossyScale;
                box.size = new Vector3(3f / Mathf.Max(.01f, s.x), 3f / Mathf.Max(.01f, s.y), 3f / Mathf.Max(.01f, s.z));
                marker.gameObject.AddComponent<MapExit>().nextScene = target;
                exits++;
            }
            if (exits > 0) Debug.Log($"Map {name}: {exits} exit trigger(s)");
            if (solids == 0) throw new InvalidOperationException($"Map {name} has no solid meshes.");
            Physics.SyncTransforms();

            Transform Marker(string id) => map.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == id);
            Bounds bounds = map.GetComponentsInChildren<Renderer>().Aggregate(new Bounds(map.transform.position, Vector3.zero),
                (b, r) => { b.Encapsulate(r.bounds); return b; });
            Vector3 spawn = Marker("GD_Spawn") ? Marker("GD_Spawn").position : bounds.center + Vector3.up * bounds.extents.y;
            spawn = GroundAt(spawn, bounds);

            var player = Player();
            player.position = spawn + Vector3.up * .06f;
            var view = new GameObject("Trail Camera");
            view.tag = "MainCamera";
            var camera = view.AddComponent<Camera>();
            camera.fieldOfView = 66; camera.nearClipPlane = .035f; camera.farClipPlane = 1400f;
            camera.cullingMask &= ~(1 << 2);
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.63f, .71f, .69f);
            view.transform.position = spawn + new Vector3(0, 1.6f, -4f);
            view.AddComponent<AudioListener>();
            view.AddComponent<TrailCamera>().target = player;
            var frontEnd = view.AddComponent<TrailFrontEnd>();
            frontEnd.rowan = player.GetComponent<RowanTraversal>();
            frontEnd.tableau = new GameObject("Menu / map view").transform;
            Vector3 eye = Marker("GD_MenuEye") ? Marker("GD_MenuEye").position : spawn + new Vector3(4, 3, -6);
            Vector3 focus = Marker("GD_MenuFocus") ? Marker("GD_MenuFocus").position : spawn + Vector3.up;
            frontEnd.menuEye = eye; frontEnd.menuFocus = focus;

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.color = new Color(1, .87f, .7f); sun.intensity = 1.12f;
            sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(51, -38, 0);
            var bounce = new GameObject("Sky bounce").AddComponent<Light>();
            bounce.type = LightType.Directional; bounce.color = new Color(.76f, .85f, 1f);
            bounce.intensity = .33f; bounce.transform.rotation = Quaternion.Euler(32, 153, 0);
            var atmosphere = view.AddComponent<TrailAtmosphere>();
            atmosphere.key = sun; atmosphere.bounce = bounce; atmosphere.view = camera;
            atmosphere.fogScale = .16f;
            atmosphere.trailLanterns = Array.Empty<Light>();
            atmosphere.glowMaterials = map.GetComponentsInChildren<MeshRenderer>().SelectMany(r => r.sharedMaterials)
                .Where(m => m && IsGlow(m.name.ToLowerInvariant().Replace("map_", ""))).Distinct().ToArray();
            bool timeOfDay = LoadTimeOfDay(name, atmosphere);
            QualitySettings.shadowDistance = Mathf.Max(QualitySettings.shadowDistance, 90f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.fog = true; RenderSettings.fogColor = camera.backgroundColor;

            string path = MapScenePath(name);
            EditorSceneManager.SaveScene(scene, path);
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != path).ToList();
            scenes.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log($"Map scene saved: {path} ({solids} solid meshes, {climbs} climbable, spawn {spawn}, " +
                $"glow materials {atmosphere.glowMaterials.Length}, time of day {(timeOfDay ? "from Blender" : "default")})");
        }

        private static string NextMap(string name)
        {
            int i = Array.FindIndex(BlenderMaps, m => m.name == name);
            return i >= 0 && i + 1 < BlenderMaps.Length ? BlenderMaps[i + 1].name : null;
        }

        private static bool IsGlow(string lowerName) =>
            lowerName.Contains("flame") || lowerName.Contains("glow") || lowerName.Contains("ember") ||
            lowerName.Contains("firefl") || lowerName.Contains("lantern_glass") || lowerName.Contains("window");

        // Reads <Map>_time_of_day.json (written by the map's Blender tod.py) into the two presets.
        private static bool LoadTimeOfDay(string name, TrailAtmosphere atmosphere)
        {
            string file = $"Assets/Maps/{name}/{name}_time_of_day.json";
            if (!System.IO.File.Exists(file)) return false;
            string json = System.IO.File.ReadAllText(file);
            int day = json.IndexOf("\"day\"", StringComparison.Ordinal), night = json.IndexOf("\"night\"", StringComparison.Ordinal);
            if (day < 0 || night < 0) return false;
            atmosphere.dayPreset = ParsePreset(day < night ? json.Substring(day, night - day) : json.Substring(day));
            atmosphere.nightPreset = ParsePreset(night < day ? json.Substring(night, day - night) : json.Substring(night));
            atmosphere.usePresets = true;
            return true;
        }

        private static TrailAtmosphere.TimePreset ParsePreset(string block)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            float Num(string key, float fallback)
            {
                var m = System.Text.RegularExpressions.Regex.Match(block, "\"" + key + "\"\\s*:\\s*(-?[\\d.eE+-]+)");
                return m.Success ? float.Parse(m.Groups[1].Value, inv) : fallback;
            }
            Color Col(string key, Color fallback)
            {
                var m = System.Text.RegularExpressions.Regex.Match(block,
                    "\"" + key + "\"\\s*:\\s*\\[\\s*([\\d.eE+-]+)\\s*,\\s*([\\d.eE+-]+)\\s*,\\s*([\\d.eE+-]+)");
                return m.Success ? new Color(float.Parse(m.Groups[1].Value, inv), float.Parse(m.Groups[2].Value, inv),
                    float.Parse(m.Groups[3].Value, inv)) : fallback;
            }
            var stops = System.Text.RegularExpressions.Regex.Matches(block,
                "\\[\\s*[\\d.]+\\s*,\\s*\\[\\s*([\\d.eE+-]+)\\s*,\\s*([\\d.eE+-]+)\\s*,\\s*([\\d.eE+-]+)\\s*\\]\\s*\\]");
            Color Stop(int i) => new Color(float.Parse(stops[i].Groups[1].Value, inv), float.Parse(stops[i].Groups[2].Value, inv),
                float.Parse(stops[i].Groups[3].Value, inv));
            var p = new TrailAtmosphere.TimePreset
            {
                sunElevation = Num("sun_elev", 40), sunAzimuth = Num("sun_azim", -35), sunEnergy = Num("sun_energy", 4),
                fillEnergy = Num("fill_energy", .6f), mist = Num("mist", .006f), glow = Num("glow", 1),
                sun = Col("sun_col", Color.white), fill = Col("fill_col", Color.white), mistColor = Col("mist_col", Color.gray),
            };
            if (stops.Count > 0) { p.horizon = Stop(0); p.zenith = Stop(stops.Count - 1); }
            return p;
        }

        private static void EnsureFolder(string path) => System.IO.Directory.CreateDirectory(path);

        private static Vector3 GroundAt(Vector3 point, Bounds bounds)
        {
            Vector3 from = new Vector3(point.x, bounds.max.y + 5f, point.z);
            if (Physics.Raycast(from, Vector3.down, out RaycastHit hit, bounds.size.y + 20f)) return hit.point;
            // spiral outwards until something solid is found
            for (int i = 1; i < 120; i++)
            {
                float a = i * 2.39996f, r = .8f * Mathf.Sqrt(i);
                Vector3 p = from + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                if (Physics.Raycast(p, Vector3.down, out hit, bounds.size.y + 20f)) return hit.point;
            }
            throw new InvalidOperationException("No ground under the map spawn point.");
        }

        private static Material ToClay(Material source)
        {
            if (!source) return Clay("Fallback", "C5A578", .06f, 55);
            string safe = "Map_" + new string(source.name.Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray());
            string n = source.name.ToLowerInvariant();
            float smooth = n.Contains("water") || n.Contains("brass") || n.Contains("glass") ? .55f : .08f;
            var clay = Clay(safe, source.color, smooth, 46);
            if (IsGlow(n) && clay.HasProperty("_Glow"))
                clay.SetColor("_Glow", source.color * 2f);
            return clay;
        }
    }
}
