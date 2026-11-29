using System;
using System.Linq;
using GnomesDay.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GnomesDay.Editor
{
    // Builds Assets/Scenes/GnomesWorld.unity: the player rig, camera, light and a WorldGen that generates the whole
    // five-biome climb at load (seed = date, so each day is a new route). Menu: Gnomes Day/Build Generated World.
    public static partial class TrailBuilder
    {
        public const string WorldScene = "Assets/Scenes/GnomesGenerated.unity";
        private const string WorldArt = "Assets/World/Materials";

        [MenuItem("Gnomes Day/Build Generated World")]
        public static void BuildGeneratedWorld()
        {
            EnsureFolder("Assets/World");
            EnsureFolder(WorldArt);
            EnsureFolder("Assets/Scenes");
            EnsureFolder(Art);
            MeshCounts.Clear();
            geometryPath = Art + "/GnomesWorldGeometry.asset";
            existingMeshes = AssetDatabase.LoadAllAssetsAtPath(geometryPath).OfType<Mesh>().GroupBy(m => m.name).ToDictionary(g => g.Key, g => g.First());
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var player = Player();
            player.position = Vector3.up;
            var view = new GameObject("Trail Camera");
            view.tag = "MainCamera";
            var camera = view.AddComponent<Camera>();
            camera.fieldOfView = 66; camera.nearClipPlane = .035f; camera.farClipPlane = 1400f;
            camera.cullingMask &= ~(1 << 2);
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.63f, .71f, .69f);
            view.transform.position = new Vector3(0, 2.6f, -4f);
            view.AddComponent<AudioListener>();
            view.AddComponent<MapCulling>();
            var life = new GameObject("Ambient life").AddComponent<AmbientLife>();
            life.wingMaterial = FxMaterial("Map_FX_Wing", "Gnomes Day/Foliage", m => { m.SetFloat("_Wind", 0); m.SetFloat("_Translucency", .6f); });
            life.moteMaterial = FxMaterial("Map_FX_Mote", "Gnomes Day/Mote", null);
            life.leafMaterial = FxMaterial("Map_FX_Leaf", "Gnomes Day/Foliage", m => { m.SetFloat("_Wind", 0); m.SetFloat("_Translucency", .5f); });
            view.AddComponent<TrailCamera>().target = player;
            var frontEnd = view.AddComponent<TrailFrontEnd>();
            frontEnd.rowan = player.GetComponent<RowanTraversal>();
            frontEnd.tableau = new GameObject("Menu / map view").transform;
            frontEnd.menuEye = new Vector3(5, 3.2f, -7); frontEnd.menuFocus = Vector3.up;

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.color = new Color(1, .9f, .76f); sun.intensity = 1.1f;
            sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(42, 35, 0);
            var bounce = new GameObject("Sky bounce").AddComponent<Light>();
            bounce.type = LightType.Directional; bounce.color = new Color(.76f, .85f, 1f);
            bounce.intensity = .3f; bounce.transform.rotation = Quaternion.Euler(32, 153, 0);
            var atmosphere = view.AddComponent<TrailAtmosphere>();
            atmosphere.key = sun; atmosphere.bounce = bounce; atmosphere.view = camera;
            atmosphere.fogScale = .16f; atmosphere.usePresets = true;
            atmosphere.trailLanterns = Array.Empty<Light>();
            var glowMat = WorldMat("WG_Glow", .25f, 20, new Color(.22f, .10f, .38f));
            atmosphere.glowMaterials = new[] { glowMat };
            QualitySettings.shadowDistance = Mathf.Max(QualitySettings.shadowDistance, 90f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.fog = true; RenderSettings.fogColor = camera.backgroundColor;

            var gen = new GameObject("World generator").AddComponent<WorldGen>();
            gen.player = player; gen.frontEnd = frontEnd; gen.atmosphere = atmosphere;
            gen.ground = WorldMat("WG_Ground", .06f, 34, Color.black);
            gen.rock = WorldMat("WG_Rock", .1f, 22, Color.black);
            gen.wood = WorldMat("WG_Wood", .08f, 60, Color.black);
            gen.rope = WorldMat("WG_Rope", .05f, 90, Color.black);
            gen.leaves = WorldMat("WG_Leaves", .12f, 26, Color.black);
            gen.mushroom = WorldMat("WG_Mushroom", .3f, 18, Color.black);
            gen.glow = glowMat;
            gen.water = WorldMat("WG_Water", .75f, 8, new Color(.02f, .05f, .06f));

            EditorSceneManager.SaveScene(scene, WorldScene);
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != WorldScene).ToList();
            scenes.Add(new EditorBuildSettingsScene(WorldScene, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log("Generated world scene saved: " + WorldScene);
        }

        public static void BuildGeneratedWorldBatch()
        {
            try { BuildGeneratedWorld(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        private static Material WorldMat(string name, float smooth, float grain, Color glow)
        {
            string path = $"{WorldArt}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find("Gnomes Day/Clay")); AssetDatabase.CreateAsset(m, path); }
            m.shader = Shader.Find("Gnomes Day/Clay");
            m.color = Color.white;
            m.SetFloat("_Glossiness", smooth);
            m.SetFloat("_Grain", grain);
            m.SetColor("_Glow", glow);
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
