using System;
using System.Linq;
using GnomesDay.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GnomesDay.Editor
{
    // Bakes the hand-designed world (MapDesign) into Unity Terrain tiles and builds Assets/Scenes/GnomesWorld.unity
    // with the player rig and a WorldMap that places props, camps and routes at load.
    // Menu: Gnomes Day/Build Designed World   batch: -executeMethod GnomesDay.Editor.TrailBuilder.BuildDesignedWorldBatch
    public static partial class TrailBuilder
    {
        public const string MapWorldScene = "Assets/Scenes/GnomesWorld.unity";
        private const string TerrainDir = "Assets/World/Terrain";
        private const int TileSize = 512, HeightRes = 513, AlphaRes = 512;

        [MenuItem("Gnomes Day/Build Designed World")]
        public static void BuildDesignedWorld()
        {
            EnsureFolder("Assets/World");
            EnsureFolder(TerrainDir);
            EnsureFolder(WorldArt);
            EnsureFolder("Assets/Scenes");
            EnsureFolder(Art);
            MeshCounts.Clear();
            geometryPath = Art + "/GnomesWorldGeometry.asset";
            existingMeshes = AssetDatabase.LoadAllAssetsAtPath(geometryPath).OfType<Mesh>().GroupBy(m => m.name).ToDictionary(g => g.Key, g => g.First());
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var layers = new[]
            {
                Layer("TL_Grass", "GD_Grass", 9, new Color(.85f, 1.05f, .75f)),
                Layer("TL_Dirt", "GD_Dirt", 7, new Color(1f, .9f, .75f)),
                Layer("TL_Rock", "GD_Rock", 14, new Color(.95f, .92f, .9f)),
                Layer("TL_Moss", "GD_Moss", 8, new Color(.75f, 1f, .85f)),
            };
            int nx = (int)(MapDesign.SizeX / TileSize), nz = (int)(MapDesign.SizeZ / TileSize);
            var terrains = new Terrain[nx, nz];
            var t0 = DateTime.Now;
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    float ox = MapDesign.MinX + i * TileSize, oz = MapDesign.MinZ + j * TileSize;
                    var data = new TerrainData { heightmapResolution = HeightRes, alphamapResolution = AlphaRes, baseMapResolution = 512 };
                    data.size = new Vector3(TileSize, MapDesign.MaxHeight, TileSize);
                    var h = new float[HeightRes, HeightRes];
                    for (int z = 0; z < HeightRes; z++)
                        for (int x = 0; x < HeightRes; x++)
                            h[z, x] = MapDesign.H(ox + x * TileSize / (float)(HeightRes - 1), oz + z * TileSize / (float)(HeightRes - 1)) / MapDesign.MaxHeight;
                    data.SetHeights(0, 0, h);
                    data.terrainLayers = layers;
                    var a = new float[AlphaRes, AlphaRes, layers.Length];
                    for (int z = 0; z < AlphaRes; z++)
                        for (int x = 0; x < AlphaRes; x++)
                        {
                            float wx = ox + (x + .5f) * TileSize / AlphaRes, wz = oz + (z + .5f) * TileSize / AlphaRes;
                            Vector3 n = data.GetInterpolatedNormal((x + .5f) / AlphaRes, (z + .5f) / AlphaRes);
                            float rock = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.82f, .62f, n.y));
                            float trail = Mathf.Max(Near(MapDesign.TrailAt(MapDesign.E1East, wx, wz).d, 3.2f), Near(MapDesign.TrailAt(MapDesign.T4East, wx, wz).d, 3.2f));
                            trail = Mathf.Max(trail, Near(MapDesign.DistPolyline(MapDesign.River, wx, wz), 7f) * .8f);
                            float moss = wz > 560 && wz < 1460 ? .55f + .45f * Mathf.PerlinNoise(wx * .02f, wz * .02f) : .15f * Mathf.PerlinNoise(wx * .03f, wz * .03f);
                            float grass = 1 - moss;
                            float[] w = { grass * (1 - rock) * (1 - trail), trail * (1 - rock), rock, moss * (1 - rock) * (1 - trail) };
                            float sum = w.Sum();
                            for (int k = 0; k < w.Length; k++) a[z, x, k] = w[k] / Mathf.Max(1e-4f, sum);
                        }
                    data.SetAlphamaps(0, 0, a);
                    string path = $"{TerrainDir}/Tile_{i}_{j}.asset";
                    AssetDatabase.DeleteAsset(path);
                    AssetDatabase.CreateAsset(data, path);
                    var go = Terrain.CreateTerrainGameObject(data);
                    go.name = $"Terrain {i},{j}";
                    go.transform.position = new Vector3(ox, 0, oz);
                    go.layer = WorldMap.GroundLayer;
                    var terrain = go.GetComponent<Terrain>();
                    terrain.heightmapPixelError = 4; terrain.basemapDistance = 220; terrain.drawInstanced = true;
                    terrains[i, j] = terrain;
                }
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                    terrains[i, j].SetNeighbors(i > 0 ? terrains[i - 1, j] : null, j < nz - 1 ? terrains[i, j + 1] : null, i < nx - 1 ? terrains[i + 1, j] : null, j > 0 ? terrains[i, j - 1] : null);
            Debug.Log($"Terrain baked: {nx * nz} tiles in {(DateTime.Now - t0).TotalSeconds:F1} s");

            var player = Player();
            player.position = new Vector3(0, 40, 50);
            var view = new GameObject("Trail Camera");
            view.tag = "MainCamera";
            var camera = view.AddComponent<Camera>();
            camera.fieldOfView = 66; camera.nearClipPlane = .035f; camera.farClipPlane = 2400f;
            camera.cullingMask &= ~(1 << 2);
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.63f, .71f, .69f);
            view.transform.position = new Vector3(0, 44, 44);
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

            var map = new GameObject("World map builder").AddComponent<WorldMap>();
            map.player = player; map.frontEnd = frontEnd; map.atmosphere = atmosphere;
            map.ground = WorldMat("WG_Ground", .06f, 34, Color.black);
            map.rock = WorldMat("WG_Rock", .1f, 22, Color.black);
            map.wood = WorldMat("WG_Wood", .08f, 60, Color.black);
            map.rope = WorldMat("WG_Rope", .05f, 90, Color.black);
            map.leaves = WorldMat("WG_Leaves", .12f, 26, Color.black);
            map.mushroom = WorldMat("WG_Mushroom", .3f, 18, Color.black);
            map.glow = glowMat;
            map.water = WorldMat("WG_Water", .75f, 8, new Color(.02f, .05f, .06f));

            EditorSceneManager.SaveScene(scene, MapWorldScene);
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != MapWorldScene).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(MapWorldScene, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log("Designed world scene saved: " + MapWorldScene);
            if (!Application.isBatchMode || SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null) TopDownShot();
        }

        public static void BuildDesignedWorldBatch()
        {
            try { BuildDesignedWorld(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        // Orthographic overview of the whole world (routes are visible as trails / ledges): WorldMap_topdown.png
        private static void TopDownShot()
        {
            var map = UnityEngine.Object.FindFirstObjectByType<WorldMap>();
            map.Build();
            var go = new GameObject("TopDown");
            var cam = go.AddComponent<Camera>();
            cam.orthographic = true; cam.orthographicSize = MapDesign.SizeZ / 2 + 60;
            cam.transform.SetPositionAndRotation(new Vector3(0, 1200, MapDesign.SizeZ / 2 + 40), Quaternion.Euler(90, 0, 0));
            cam.farClipPlane = 2000; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.55f, .65f, .75f);
            var rt = new RenderTexture(1200, 2400, 24);
            cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1200, 2400, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1200, 2400), 0, 0); tex.Apply();
            System.IO.File.WriteAllBytes("WorldMap_topdown.png", tex.EncodeToPNG());
            RenderTexture.active = null;
            UnityEngine.Object.DestroyImmediate(go);
            Debug.Log("Top-down map saved: WorldMap_topdown.png");
        }

        private static float Near(float d, float w) => Mathf.SmoothStep(1, 0, Mathf.InverseLerp(w * .6f, w, d));

        private static TerrainLayer Layer(string name, string tex, float tile, Color tint)
        {
            string path = $"{TerrainDir}/{name}.terrainlayer";
            var l = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
            if (!l) { l = new TerrainLayer(); AssetDatabase.CreateAsset(l, path); }
            l.diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TerrainDir}/Tex/TL_{tex.Replace("GD_", "")}.png");
            l.normalMapTexture = SurfaceLibrary.Tex(tex.Replace("GD_", ""), true);
            l.normalScale = .6f;
            l.tileSize = new Vector2(tile, tile);
            l.smoothness = .05f;
            EditorUtility.SetDirty(l);
            return l;
        }
    }
}
