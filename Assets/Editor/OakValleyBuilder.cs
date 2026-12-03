using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using GnomesDay.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using D = GnomesDay.World.OakValleyDesign;
using Object = UnityEngine.Object;

namespace GnomesDay.Editor
{
    // Greybox of the first biome «Долина Сплячого Дуба» (Assets/Scenes/SleepingOakValley.unity):
    //   6 x 6 Unity Terrain tiles (1536 m, 0.5 m height samples) baked from OakValleyField; river + waterfall water;
    //   roofed cave tunnels with three exits; route marker posts (blue easy / yellow medium / red hard);
    //   greybox obstacle markers with labels at every designed event; rest camps (checkpoints), ruins, the Bear Gate,
    //   the rope bridge over the ridge notch, the floating Great Oak island; the golden acorn at the start camp and the
    //   expedition goal at the pass; player rig, light, atmosphere, bench views; a top-down map for review.
    // Menu: Gnomes Day/Build Sleeping Oak Valley (greybox)
    // batch: -executeMethod GnomesDay.Editor.TrailBuilder.BuildOakValleyBatch
    public static partial class TrailBuilder
    {
        public const string OakValleyScene = "Assets/Scenes/SleepingOakValley.unity";
        private const string OakDir = "Assets/World/OakValley";
        private static OakValleyField oakField;
        private static int ovMeshCount;

        // every greybox mesh is stored in OakValleyGeometry.asset under a unique name
        private static Mesh OvMesh(WMesh.Builder b, string name) => Store(b.Build($"{name}_{ovMeshCount++}"));
        private static Material ovGrey, ovMark, ovWood, ovRope, ovLeaves, ovGlow, ovRock;

        [MenuItem("Gnomes Day/Build Sleeping Oak Valley (greybox)")]
        public static void BuildOakValley()
        {
            EnsureFolder("Assets/World");
            EnsureFolder(TerrainDir);
            EnsureFolder(OakDir);
            EnsureFolder(ValleyDir);
            EnsureFolder(Art);
            EnsureFolder(WorldArt);
            AssetDatabase.Refresh();
            var t0 = DateTime.Now;
            geometryPath = Art + "/OakValleyGeometry.asset";
            AssetDatabase.DeleteAsset(geometryPath);
            existingMeshes = new Dictionary<string, Mesh>();
            glowSpots.Clear(); pkMats = null;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            OakRenderQuality();
            var f = oakField = new OakValleyField();
            f.Build();
            foreach (var l in f.log) Debug.Log("OakValley: " + l);

            ovGrey = WorldMat("OV_Greybox", .08f, 30, Color.black);
            ovMark = WorldMat("OV_Marker", .2f, 10, new Color(.10f, .10f, .10f));
            ovWood = WorldMat("WG_Wood", .08f, 60, Color.black);
            ovRope = WorldMat("WG_Rope", .05f, 90, Color.black);
            ovLeaves = WorldMat("WG_Leaves", .12f, 26, Color.black);
            ovGlow = WorldMat("OV_Glow", .25f, 20, new Color(.30f, .22f, .06f));
            ovRock = WorldMat("OV_CaveRock", .05f, 24, Color.black);
            // storybook-realism textures instead of flat clay: stone (+ moss on top), wood
            SurfaceLibrary.Apply(ovGrey, "stone"); SurfaceLibrary.Apply(ovRock, "mossrock"); SurfaceLibrary.Apply(ovWood, "wood");

            var root = new GameObject("Sleeping Oak Valley").transform;
            var terrains = BakeOakTerrain(f, root);
            Physics.SyncTransforms();
            OakWater(f, root);
            int roofs = CaveRoofs(f, root);
            var grey = new GameObject("Greybox").transform; grey.SetParent(root, false);
            RoutePosts(f, grey);
            int events = EventMarkers(f, grey);
            Ruins(f, grey);
            RuinsDressing(f, grey);
            MagicGlades(f, grey);
            Viewpoints(f, grey);
            Settlements(f, grey);
            RouteLanterns(f, grey);
            BearGate(f, grey);
            NotchBridge(f, grey);
            var oak = OakIsland(grey);
            var acorn = OakAcornAndGoal(f, root, oak);
            OakBorder(root);
            DressOakValley(f, root);
            GlowSpotsComponent(root);

            // ---------------------------------------------------------------- player, camera, light, atmosphere
            Vector3 spawn = new(D.Camp.x - 3, f.At(D.Camp.x - 3, D.Camp.z - 4) + .1f, D.Camp.z - 4);
            var player = Player();
            player.position = spawn;
            player.rotation = Quaternion.Euler(0, 25, 0);
            player.gameObject.AddComponent<RopePlacer>().ropeMaterial = ovRope;
            var view = new GameObject("Trail Camera");
            view.tag = "MainCamera";
            var camera = view.AddComponent<Camera>();
            camera.fieldOfView = 66; camera.nearClipPlane = .035f; camera.farClipPlane = 2400f;
            camera.cullingMask &= ~(1 << 2);
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.63f, .71f, .69f);
            view.transform.position = spawn + new Vector3(0, 1.6f, -4f);
            view.AddComponent<AudioListener>();
            var culling = view.AddComponent<MapCulling>();
            culling.mediumDistance = 320f; culling.smallDistance = 90f;
            view.AddComponent<TrailCamera>().target = player;
            var frontEnd = view.AddComponent<TrailFrontEnd>();
            frontEnd.rowan = player.GetComponent<RowanTraversal>();
            frontEnd.tableau = new GameObject("Menu / map view").transform;
            frontEnd.menuEye = spawn + new Vector3(9, 7, -14);
            frontEnd.menuFocus = spawn + new Vector3(60, 40, 200);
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
            var forestMats = root.GetComponentInChildren<OakForest>().protos.SelectMany(p => p.materials).Where(m => m).Distinct();
            atmosphere.glowMaterials = new[] { ovGlow }.Concat(forestMats.Where(m => { var n = m.name.ToLowerInvariant(); return IsGlow(n) || n.Contains("crystal"); })).Distinct().ToArray();
            LoadTimeOfDay("MushroomValley", atmosphere);
            atmosphere.usePresets = true;
            atmosphere.dayPreset.horizon = new Color(.50f, .70f, .93f);
            atmosphere.dayPreset.zenith = new Color(.16f, .38f, .82f);
            atmosphere.dayPreset.mistColor = new Color(.55f, .68f, .86f);
            atmosphere.dayPreset.mist = .0026f;   // light aerial perspective: the far valley melts into a pale haze
            atmosphere.dayPreset.mistColor = new Color(.72f, .80f, .88f);
            // night: Dark Fantasy without horror — violet sky, cold moonlight, glowing caps and crystals carry the light
            atmosphere.nightPreset.horizon = new Color(.20f, .13f, .34f);
            atmosphere.nightPreset.zenith = new Color(.05f, .03f, .13f);
            atmosphere.nightPreset.mistColor = new Color(.20f, .15f, .34f);
            atmosphere.nightPreset.mist = .0045f;
            atmosphere.nightPreset.sun = new Color(.62f, .60f, 1f);
            atmosphere.nightPreset.glow = Mathf.Max(atmosphere.nightPreset.glow, 1.8f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.fog = true; RenderSettings.fogColor = camera.backgroundColor;
            var life = new GameObject("Ambient life").AddComponent<AmbientLife>();
            life.wingMaterial = FxMaterial("Map_FX_Wing", "Gnomes Day/Foliage", m => { m.SetFloat("_Wind", 0); m.SetFloat("_Translucency", .6f); });
            life.moteMaterial = FxMaterial("Map_FX_Mote", "Gnomes Day/Mote", null);
            life.leafMaterial = FxMaterial("Map_FX_Leaf", "Gnomes Day/Foliage", m => { m.SetFloat("_Wind", 0); m.SetFloat("_Translucency", .5f); });
            OakGrade(root);
            OakClouds(root);
            OakBenchViews(f, root);

            EditorSceneManager.SaveScene(scene, OakValleyScene);
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != OakValleyScene).ToList();
            scenes.Add(new EditorBuildSettingsScene(OakValleyScene, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log($"Oak valley built: {D.Size:F0} m, {terrains} terrain tiles, {roofs} cave roof slabs, {events} event markers, " +
                      $"acorn at {acorn}, spawn {spawn}, {(DateTime.Now - t0).TotalSeconds:F0} s");
            OakTopDown(f);
        }

        public static void BuildOakValleyBatch()
        {
            try { BuildOakValley(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        // ================================================================ terrain
        private static int BakeOakTerrain(OakValleyField f, Transform root)
        {
            const int res = 513, alpha = 512;
            var layers = new[]
            {
                ValleyLayer("OV_Meadow", "GD_Grass", 9, new Color(.50f, .56f, .30f)),
                ValleyLayer("OV_Forest", "GD_Moss", 7, new Color(.30f, .38f, .24f)),
                ValleyLayer("OV_Rock", "GD_Rock", 6, new Color(.52f, .51f, .52f)),
                ValleyLayer("OV_Path", "GD_Dirt", 5, new Color(.64f, .53f, .40f)),
            };
            // path mask: distance to the nearest route edge
            int N = OakValleyField.N;
            var path = new float[N * N]; Array.Fill(path, float.MaxValue);
            var tmp = new float[N * N]; var ty = new float[N * N];
            foreach (var r in D.Routes)
            {
                OakValleyField.Stamp(D.RoutePoints(r), r.width + 4, tmp, ty);
                for (int i = 0; i < path.Length; i++) if (tmp[i] < float.MaxValue) path[i] = Mathf.Min(path[i], tmp[i] - r.width * .5f);
            }
            var tiles = new Terrain[D.Tiles, D.Tiles];
            for (int ti = 0; ti < D.Tiles; ti++)
                for (int tj = 0; tj < D.Tiles; tj++)
                {
                    float ox = ti * D.TileSize, oz = tj * D.TileSize;
                    var data = new TerrainData { heightmapResolution = res, alphamapResolution = alpha, baseMapResolution = 512 };
                    data.size = new Vector3(D.TileSize, D.MaxHeight, D.TileSize);
                    string assetPath = $"{OakDir}/OakTile_{ti}_{tj}.asset";
                    AssetDatabase.DeleteAsset(assetPath);
                    AssetDatabase.CreateAsset(data, assetPath);
                    var hh = new float[res, res];
                    int gx0 = ti * (res - 1), gz0 = tj * (res - 1);
                    for (int z = 0; z < res; z++)
                        for (int x = 0; x < res; x++)
                            hh[z, x] = f.h[(gz0 + z) * N + gx0 + x] / D.MaxHeight;
                    data.SetHeights(0, 0, hh);
                    data.terrainLayers = layers;
                    var a = new float[alpha, alpha, layers.Length];
                    for (int z = 0; z < alpha; z++)
                        for (int x = 0; x < alpha; x++)
                        {
                            float wx = ox + (x + .5f) * D.TileSize / alpha, wz = oz + (z + .5f) * D.TileSize / alpha;
                            Vector3 n = f.Normal(wx, wz);
                            float hgt = f.At(wx, wz);
                            float breakup = Fbm(wx * .05f + 3, wz * .05f + 9, 3);
                            float rock = D.S(.84f, .66f, n.y + (breakup - .5f) * .1f);
                            rock = Mathf.Max(rock, D.S(390, 470, hgt + (breakup - .5f) * 40) * D.S(.97f, .88f, n.y));
                            int gi = OakValleyField.Idx(wx, wz);
                            float p = D.S(1.2f, -.4f, path[gi]);
                            float river = f.riverDist[gi] < float.MaxValue ? D.S(D.RiverHalfWidth + 4, D.RiverHalfWidth, f.riverDist[gi]) : 0;
                            p = Mathf.Max(p, river * .85f);
                            int zone = D.ZoneAt(wx, wz);
                            float forest = Mathf.Clamp01((Fbm(wx * .008f + 90, wz * .008f + 50, 3) - (zone is 2 or 5 or 7 ? .30f : .55f)) * 4f);
                            float[] w = { (1 - forest) * (1 - rock) * (1 - p), forest * (1 - rock) * (1 - p), rock * (1 - p * .8f), p };
                            float sum = w.Sum();
                            for (int k = 0; k < w.Length; k++) a[z, x, k] = w[k] / Mathf.Max(1e-4f, sum);
                        }
                    data.SetAlphamaps(0, 0, a);
                    EditorUtility.SetDirty(data);
                    var go = Terrain.CreateTerrainGameObject(data);
                    go.name = $"Oak valley terrain {ti},{tj}";
                    go.transform.SetParent(root, false);
                    go.transform.position = new Vector3(ox, 0, oz);
                    go.layer = WorldMap.GroundLayer;
                    var t = go.GetComponent<Terrain>();
                    t.heightmapPixelError = 5; t.basemapDistance = 300; t.drawInstanced = true; t.treeDistance = 0;
                    tiles[ti, tj] = t;
                }
            for (int i = 0; i < D.Tiles; i++)
                for (int j = 0; j < D.Tiles; j++)
                    tiles[i, j].SetNeighbors(i > 0 ? tiles[i - 1, j] : null, j < D.Tiles - 1 ? tiles[i, j + 1] : null,
                        i < D.Tiles - 1 ? tiles[i + 1, j] : null, j > 0 ? tiles[i, j - 1] : null);
            return D.Tiles * D.Tiles;
        }

        // ================================================================ water
        private static void OakWater(OakValleyField f, Transform root)
        {
            var verts = new List<Vector3>(); var tris = new List<int>(); var uv = new List<Vector2>();
            var pts = D.River;
            float along = 0;
            for (int s = 0; s < pts.Length - 1; s++)
            {
                Vector3 a = pts[s], b = pts[s + 1];
                int n = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z)) / 3f));
                for (int k = (s == 0 ? 0 : 1); k <= n; k++)
                {
                    Vector3 p = Vector3.Lerp(a, b, k / (float)n);
                    Vector3 dir = new Vector3(b.x - a.x, 0, b.z - a.z).normalized;
                    Vector3 side = Vector3.Cross(Vector3.up, dir) * (D.RiverHalfWidth + 1.8f);
                    if (verts.Count > 0) along += Vector3.Distance(p, (verts[^1] + verts[^2]) * .5f);
                    verts.Add(p - side + Vector3.up * .05f); verts.Add(p + side + Vector3.up * .05f);
                    uv.Add(new Vector2(0, along * .05f)); uv.Add(new Vector2(1, along * .05f));
                    if (verts.Count >= 4) { int i = verts.Count - 4; tris.AddRange(new[] { i, i + 2, i + 1, i + 1, i + 2, i + 3 }); }
                }
            }
            var m = new Mesh { name = "Oak_RiverWater", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(verts); m.SetTriangles(tris, 0); m.SetUVs(0, uv);
            m.RecalculateNormals(); m.RecalculateBounds();
            var go = new GameObject("River Черемош (water)");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = Store(m);
            go.AddComponent<MeshRenderer>().sharedMaterial = ValleyWater();
        }

        // ================================================================ caves: roof slabs over the trenches + crystal lights
        private static int CaveRoofs(OakValleyField f, Transform root)
        {
            var caveRoot = new GameObject("Crystal caves").transform; caveRoot.SetParent(root, false);
            var b = new WMesh.Builder();
            int slabs = 0;
            Color rockCol = new(.36f, .35f, .37f);
            void Slab(Vector3 floor, Vector3 dir, float width, float length)
            {
                float surf = Mathf.Max(f.SurfaceAt(floor.x, floor.z), f.SurfaceAt(floor.x + dir.z * 3, floor.z - dir.x * 3), f.SurfaceAt(floor.x - dir.z * 3, floor.z + dir.x * 3));
                float bottom = floor.y + D.CaveHeadroom;
                if (surf < bottom + .6f) return;
                float top = surf + .4f;
                var m = Matrix4x4.TRS(new Vector3(floor.x, (bottom + top) * .5f, floor.z), Quaternion.LookRotation(dir), Vector3.one);
                WMesh.Box(b, m, new Vector3(width, top - bottom, length), rockCol);
                slabs++;
            }
            var lights = new List<Vector3>();
            for (int c = 0; c < D.Caves.Length; c++)
            {
                var pts = D.CaveXYZ(c);
                float sinceLight = 15f;
                for (int s = 0; s < pts.Length - 1; s++)
                {
                    Vector3 a = pts[s], e = pts[s + 1];
                    Vector3 dir = new Vector3(e.x - a.x, 0, e.z - a.z).normalized;
                    float len = Vector2.Distance(new Vector2(a.x, a.z), new Vector2(e.x, e.z));
                    for (float d = 0; d <= len; d += 2f)
                    {
                        Vector3 p = Vector3.Lerp(a, e, d / len);
                        Slab(p, dir, D.CaveHalfWidth * 2 + 4.5f, 2.8f);
                        sinceLight += 2f;
                        if (sinceLight > 32f) { lights.Add(p + Vector3.up * 3.4f); sinceLight = 0; }
                    }
                }
            }
            // the junction hall
            Vector3 hall = new(D.CaveHall.x, D.CaveFloor[0][^1], D.CaveHall.y);
            for (float x = -D.CaveHallR - 2; x <= D.CaveHallR + 2; x += 2.5f)
                for (float z = -D.CaveHallR - 2; z <= D.CaveHallR + 2; z += 2.5f)
                    if (x * x + z * z < (D.CaveHallR + 2) * (D.CaveHallR + 2)) Slab(hall + new Vector3(x, 0, z), Vector3.forward, 3.2f, 3.2f);
            lights.Add(hall + Vector3.up * 3.8f);
            var roof = WMesh.Object("Cave roofs (greybox rock)", OvMesh(b, "Oak_CaveRoofs"), ovRock, caveRoot, true);
            roof.layer = WorldMap.GroundLayer;
            foreach (var p in lights)
            {
                var l = new GameObject("Crystal light").AddComponent<Light>();
                l.transform.SetParent(caveRoot, false); l.transform.position = p;
                l.type = LightType.Point; l.range = 14; l.intensity = 1.6f; l.color = new Color(.45f, .75f, 1f); l.shadows = LightShadows.None;
                var cb = new WMesh.Builder();
                WMesh.Blob(cb, Vector3.zero, new Vector3(.35f, .7f, .35f), new Color(.5f, .85f, 1f), new Color(.8f, .95f, 1f), .2f, lights.IndexOf(p), 2);
                var crystal = WMesh.Object("Crystal", OvMesh(cb, "Oak_Crystal"), ovGlow, l.transform, false);
                crystal.transform.localPosition = new Vector3(0, -2.8f, 1.6f);
            }
            Debug.Log($"Oak valley caves: {slabs} roof slabs, {lights.Count} crystal lights");
            return slabs;
        }

        // ================================================================ route posts (blue / yellow / red)
        private static void RoutePosts(OakValleyField f, Transform root)
        {
            foreach (var r in D.Routes)
            {
                var b = new WMesh.Builder();
                var pts = D.RoutePoints(r);
                float walked = 0, next = 5f; int posts = 0;
                for (int s = 0; s < pts.Length - 1; s++)
                {
                    Vector3 a = pts[s], e = pts[s + 1];
                    Vector3 dir = new Vector3(e.x - a.x, 0, e.z - a.z); float len = dir.magnitude; dir /= Mathf.Max(.01f, len);
                    Vector3 side = Vector3.Cross(Vector3.up, dir);
                    bool air = r.nodes[s + 1].kind is D.Kind.Bridge or D.Kind.Climb;
                    while (next < walked + len)
                    {
                        float d = next - walked; next += 25f;
                        if (air) continue;
                        Vector3 p = Vector3.Lerp(a, e, d / len) + side * (r.width * .5f + .5f);
                        float y = f.At(p.x, p.z);
                        WMesh.Tube(b, new[] { new Vector3(p.x, y - .3f, p.z), new Vector3(p.x, y + 1.4f, p.z) }, new[] { .07f, .06f }, new Color(.45f, .33f, .22f), 6);
                        WMesh.Box(b, Matrix4x4.TRS(new Vector3(p.x, y + 1.25f, p.z) + dir * .22f, Quaternion.LookRotation(dir), Vector3.one), new Vector3(.05f, .28f, .42f), r.colour);
                        posts++;
                    }
                    walked += len;
                }
                WMesh.Object($"Route {r.id} posts — {r.name}", OvMesh(b, "Oak_Posts_" + r.id), ovMark, root, false);
                Debug.Log($"Oak valley route {r.id} {r.name}: {posts} marker posts");
            }
        }

        // ================================================================ events: greybox markers + simple solid stand-ins
        private static Font labelFont;

        private static void Label(Transform parent, Vector3 at, string text, Color colour, float size = .11f)
        {
            labelFont ??= Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var t = new GameObject("Label").AddComponent<TextMesh>();
            t.transform.SetParent(parent, false);
            t.transform.position = at;
            t.text = text; t.font = labelFont; t.fontSize = 64; t.characterSize = size;
            t.anchor = TextAnchor.LowerCenter; t.alignment = TextAlignment.Center; t.color = colour;
            t.GetComponent<MeshRenderer>().sharedMaterial = labelFont.material;
            t.gameObject.AddComponent<Net.FaceCamera>();
        }

        private static (Vector3 dir, float width) RouteDirAt(float x, float z, string routes)
        {
            float best = float.MaxValue; Vector3 dir = Vector3.forward; float width = 3;
            foreach (var r in D.Routes)
            {
                if (routes != "*" && routes != "" && !routes.Contains(r.id)) continue;
                var pts = D.RoutePoints(r);
                var (d, _, seg, _) = D.Nearest(pts, x, z);
                if (d < best)
                {
                    best = d; width = r.width;
                    dir = new Vector3(pts[seg + 1].x - pts[seg].x, 0, pts[seg + 1].z - pts[seg].z).normalized;
                }
            }
            return (dir, width);
        }

        private static int EventMarkers(OakValleyField f, Transform root)
        {
            var parent = new GameObject("Events (greybox)").transform; parent.SetParent(root, false);
            var markerRoot = new GameObject("Design markers (F3)").transform; markerRoot.SetParent(parent, false);
            var solid = new WMesh.Builder();      // stand-ins you collide with (logs, stones, boulders, tower)
            var soft = new WMesh.Builder();       // visual only (zones, thorns, roots)
            var rnd = new System.Random(7);
            float R() => (float)rnd.NextDouble();
            Vector3 G(Vector3 p) => new(p.x, f.At(p.x, p.z), p.z);
            int count = 0;
            foreach (var (x, z, kind, routes) in D.Events)
            {
                var (dir, width) = RouteDirAt(x, z, routes);
                Vector3 side = Vector3.Cross(Vector3.up, dir);
                Vector3 c = G(new Vector3(x, 0, z));
                Vector3 totem = G(c + side * (width * .5f + 2.6f));
                Color col = D.IsThreat(kind) ? new Color(.85f, .25f, .2f) : D.IsReward(kind) ? new Color(.3f, .75f, .35f)
                    : kind == D.Obstacle.Choice ? new Color(.3f, .5f, .95f) : new Color(.95f, .6f, .2f);
                var go = new GameObject($"Event: {D.Ua(kind)} ({routes})").transform;
                go.SetParent(parent, false); go.position = c;
                // the totem: a grey stone with a coloured band, and the label
                WMesh.Box(soft, Matrix4x4.TRS(totem + Vector3.up * .45f, Quaternion.LookRotation(dir), Vector3.one), new Vector3(.6f, .9f, .6f), new Color(.55f, .55f, .56f));
                WMesh.Box(soft, Matrix4x4.TRS(totem + Vector3.up * .95f, Quaternion.LookRotation(dir), Vector3.one), new Vector3(.66f, .14f, .66f), col);
                Label(markerRoot, totem + Vector3.up * 1.4f, D.Ua(kind) + (routes is "" ? "\n(поза маршрутом)" : ""), col);
                switch (kind)
                {
                    case D.Obstacle.FallenTree:
                    {
                        Vector3 a = G(c - side * 5.5f) + Vector3.up * .3f, b = G(c + side * 5.5f) + Vector3.up * .3f;
                        WMesh.Tube(solid, new[] { a, (a + b) * .5f + Vector3.up * .05f, b }, new[] { .4f, .37f, .33f }, new Color(.42f, .32f, .24f), 10);
                        break;
                    }
                    case D.Obstacle.WildRiver:
                        FordStones(f, go, c, dir, side, width);
                        break;
                    case (D.Obstacle)(-1):
                        for (int i = -4; i <= 4; i++)
                        {
                            Vector3 p = c + dir * (i * 1.8f) + side * (width * .5f + 1.2f + (R() - .5f) * .6f);
                            float water = D.Nearest(D.River, p.x, p.z).y;
                            WMesh.Blob(solid, new Vector3(p.x, water - .1f, p.z), new Vector3(.6f, .35f, .55f), new Color(.5f, .5f, .52f), new Color(.6f, .6f, .6f), .3f, i + 20, 2);
                        }
                        break;
                    case D.Obstacle.WobblyStones:
                    case D.Obstacle.CaveCollapse:
                    case D.Obstacle.Rockfall:
                        for (int i = 0; i < 6; i++)
                        {
                            Vector3 p = G(c + side * (width * .5f + 1.5f + R() * 4f) * (kind == D.Obstacle.Rockfall ? -1 : 1) + dir * (R() - .5f) * 8f);
                            float s = .5f + R() * (kind == D.Obstacle.CaveCollapse ? 1.1f : .7f);
                            WMesh.Blob(solid, p + Vector3.up * s * .5f, new Vector3(s, s * .8f, s), new Color(.47f, .46f, .47f), new Color(.58f, .57f, .57f), .35f, i + count * 7, 2);
                        }
                        break;
                    case D.Obstacle.RollingLogs:
                    {
                        Vector3 n = f.Normal(c.x, c.z); Vector3 up = -new Vector3(n.x, 0, n.z).normalized;
                        for (int i = 0; i < 3; i++)
                        {
                            Vector3 m = c + up * (14f + i * 2.2f);
                            Vector3 a = G(m - dir * 4f) + Vector3.up * .4f, b = G(m + dir * 4f) + Vector3.up * .4f;
                            WMesh.Tube(solid, new[] { a, b }, new[] { .4f, .36f }, new Color(.42f, .32f, .24f), 10);
                        }
                        break;
                    }
                    case D.Obstacle.MushroomBounce:
                        for (int i = 0; i < 3; i++)
                        {
                            Vector3 p = G(c + side * (width * .5f + 2f + i * 3.2f) + dir * (i - 1) * 4f);
                            WMesh.Tube(solid, new[] { p, p + Vector3.up * 1.1f }, new[] { .35f, .3f }, new Color(.9f, .86f, .75f), 8);
                            WMesh.Cap(solid, p + Vector3.up * 1.1f, 1.6f, .45f, .25f, new Color(.85f, .35f, .55f), new Color(.75f, .3f, .5f), new Color(.95f, .85f, .8f), i, 18);
                        }
                        break;
                    case D.Obstacle.Thorns:
                    case D.Obstacle.LivingRoots:
                        for (int i = 0; i < 9; i++)
                        {
                            Vector3 p = G(c + side * ((R() < .5f ? -1 : 1) * (width * .5f + .5f + R() * 3f)) + dir * (R() - .5f) * 10f);
                            if (kind == D.Obstacle.Thorns)
                                WMesh.Blob(soft, p + Vector3.up * .4f, new Vector3(.7f, .5f, .7f), new Color(.22f, .32f, .18f), new Color(.35f, .2f, .3f), .6f, i, 2);
                            else
                                WMesh.Tube(soft, new[] { p, p + Vector3.up * .6f + side * .4f, p + side * .9f + Vector3.up * .1f }, new[] { .09f, .07f, .05f }, new Color(.42f, .30f, .2f), 6);
                        }
                        break;
                    case D.Obstacle.CoopLever:
                    {
                        Vector3 p = G(c + side * (width * .5f + 4f));
                        WMesh.Blob(solid, p + Vector3.up * 1.2f, new Vector3(1.5f, 1.2f, 1.5f), new Color(.5f, .49f, .5f), new Color(.6f, .6f, .6f), .25f, 3, 3);
                        WMesh.Tube(solid, new[] { p + dir * 2.4f, p + dir * 2.4f + Vector3.up * 1.4f + side * .4f }, new[] { .09f, .07f }, new Color(.45f, .32f, .2f), 6);
                        break;
                    }
                    case D.Obstacle.CoopBoost:
                    {
                        Vector3 p = G(c + side * (width * .5f + 1.2f));
                        WMesh.Box(solid, Matrix4x4.TRS(p + Vector3.up * 1.1f, Quaternion.LookRotation(dir), Vector3.one), new Vector3(2.4f, 2.2f, 2.4f), new Color(.5f, .5f, .52f));
                        break;
                    }
                    case D.Obstacle.Boar:
                    case D.Obstacle.Wolves:
                    case D.Obstacle.Spiders:
                    case D.Obstacle.Raven:
                    case D.Obstacle.Storm:
                    case D.Obstacle.Bear:
                    {
                        float rad = kind == D.Obstacle.Bear ? 30f : kind == D.Obstacle.Storm ? 40f : 12f;
                        for (int i = 0; i < 36; i++)
                        {
                            float a0 = i * Mathf.PI * 2 / 36, a1 = (i + .6f) * Mathf.PI * 2 / 36;
                            Vector3 p0 = G(c + new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * rad) + Vector3.up * .08f;
                            Vector3 p1 = G(c + new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * rad) + Vector3.up * .08f;
                            WMesh.Tube(soft, new[] { p0, p1 }, new[] { .07f, .07f }, col, 4);
                        }
                        if (kind != D.Obstacle.Storm)
                        {
                            // the creature stand-in: a grey lump of the right size beside the path
                            Vector3 size = kind switch
                            {
                                D.Obstacle.Bear => new Vector3(3.4f, 2.6f, 5.2f), D.Obstacle.Boar => new Vector3(.9f, .8f, 1.5f),
                                D.Obstacle.Wolves => new Vector3(.6f, .8f, 1.4f), D.Obstacle.Raven => new Vector3(.35f, .4f, .6f),
                                _ => new Vector3(.5f, .35f, .5f),
                            };
                            int n = kind == D.Obstacle.Wolves ? 3 : 1;
                            for (int i = 0; i < n; i++)
                            {
                                Vector3 p = G(c - side * (width * .5f + (kind == D.Obstacle.Bear ? 12f : 5f) + i * 2.5f) + dir * i * 2f);
                                WMesh.Blob(soft, p + Vector3.up * size.y * .5f, size * .5f, new Color(.40f, .36f, .33f), new Color(.5f, .45f, .4f), .15f, i + 50, 2);
                            }
                        }
                        break;
                    }
                    case D.Obstacle.Rest:
                        OakCamp(f, go, G(c + side * (width * .5f + 5.5f)), dir, count);
                        break;
                    case D.Obstacle.Viewpoint:
                    {
                        Vector3 p = G(c + side * (width * .5f + 3f));
                        for (int i = 0; i < 4; i++)
                            WMesh.Blob(solid, p + Vector3.up * (.4f + i * .6f), new Vector3(.8f - i * .15f, .35f, .8f - i * .15f), new Color(.55f, .54f, .5f), new Color(.65f, .64f, .6f), .2f, i + 90, 2);
                        break;
                    }
                    case D.Obstacle.Choice:
                        Signpost(go, G(c + side * (width * .5f + 1.5f)), dir, ChoiceLines(x, z));
                        break;
                }
                count++;
            }
            var solidGo = WMesh.Object("Event stand-ins (solid)", OvMesh(solid, "Oak_EventSolid"), ovGrey, parent, true);
            solidGo.layer = WorldMap.GroundLayer;
            var zones = WMesh.Object("Event zones (visual)", OvMesh(soft, "Oak_EventSoft"), ovMark, markerRoot, false);
            parent.gameObject.AddComponent<OakDesignMarkers>().markers = new[] { markerRoot.gameObject };
            return count;
        }

        private static string[] ChoiceLines(float x, float z)
        {
            if (Vector2.Distance(new Vector2(x, z), new Vector2(D.Camp.x, D.Camp.z)) < 40)
                return new[] { "↖ Річка й печери (середній)", "↑ Прямо вгору (важкий)", "→ Пастуша стежка (легкий)" };
            if (Vector2.Distance(new Vector2(x, z), D.CaveHall) < 30)
                return new[] { "↗ До руїн", "↖ До хребта", "→ Оглядовий виступ" };
            return new[] { "→ Обхід хребта (легкий, довгий)", "↑ Сідло хребта (середній)" };
        }

        private static void Signpost(Transform parent, Vector3 p, Vector3 dir, string[] lines)
        {
            var go = new GameObject("Signpost").transform;
            go.SetParent(parent, false);
            go.SetPositionAndRotation(p, Quaternion.LookRotation(-dir));
            var b = new WMesh.Builder();
            WMesh.Box(b, Matrix4x4.Translate(new Vector3(0, 1.1f, 0)), new Vector3(.14f, 2.2f, .14f), new Color(.45f, .31f, .2f));
            for (int i = 0; i < lines.Length; i++)
                WMesh.Box(b, Matrix4x4.Translate(new Vector3(0, 1.95f - i * .42f, -.09f)), new Vector3(2.8f, .34f, .05f), new Color(.62f, .46f, .30f));
            WMesh.Object("Sign", OvMesh(b, "Oak_Sign"), ovWood, go, true);
            labelFont ??= Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            for (int i = 0; i < lines.Length; i++)
            {
                var t = new GameObject("Text").AddComponent<TextMesh>();
                t.transform.SetParent(go, false);
                t.transform.localPosition = new Vector3(0, 1.95f - i * .42f, -.125f);
                t.transform.localRotation = Quaternion.Euler(0, 180, 0);
                t.text = lines[i]; t.font = labelFont; t.fontSize = 48; t.characterSize = .035f;
                t.anchor = TextAnchor.MiddleCenter; t.color = new Color(.18f, .10f, .05f);
                t.GetComponent<MeshRenderer>().sharedMaterial = labelFont.material;
            }
        }

        private static void RestCamp(Transform parent, Vector3 p)
        {
            var go = new GameObject("Rest camp").transform;
            go.SetParent(parent, false); go.position = p;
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
            WMesh.Object("Campfire", OvMesh(b, "Oak_Campfire"), ovWood, go, false);
            var fl = new GameObject("Fire light").AddComponent<Light>();
            fl.transform.SetParent(go, false); fl.transform.localPosition = Vector3.up * .6f;
            fl.type = LightType.Point; fl.range = 9; fl.intensity = 2.2f; fl.color = new Color(1, .6f, .25f); fl.shadows = LightShadows.None;
            var flame = new WMesh.Builder();
            WMesh.Blob(flame, new Vector3(0, .35f, 0), new Vector3(.18f, .35f, .18f), new Color(1, .55f, .15f), new Color(1, .9f, .5f), .4f, 3, 2);
            WMesh.Object("Flame", OvMesh(flame, "Oak_Flame"), ovGlow, go, false);
            var box = go.gameObject.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = new Vector3(12, 5, 12); box.center = Vector3.up * 2f;
            go.gameObject.AddComponent<WorldCheckpoint>().label = parent.name.Replace("Event: ", "");
        }

        // ================================================================ ruins, gate, bridge, island
        private static void Ruins(OakValleyField f, Transform root)
        {
            var b = new WMesh.Builder();
            Vector3 c = new(D.RuinsPlaza.x, f.At(D.RuinsPlaza.x, D.RuinsPlaza.z), D.RuinsPlaza.z);
            Color stone = new(.56f, .56f, .53f), moss = new(.42f, .50f, .36f);
            // a broken ring of columns and three arches around the plaza
            for (int i = 0; i < 12 && false; i++)   // the greybox column ring is replaced by the model-pack arches
            {
                float a = i * Mathf.PI * 2 / 12;
                Vector3 p = c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (D.RuinsR - 3);
                p.y = f.At(p.x, p.z);
                float hgt = i % 3 == 0 ? 6.5f : 2f + (i * 37 % 5) * .7f;
                if (i % 4 == 1) continue;     // gaps where the routes pass
                WMesh.Box(b, Matrix4x4.TRS(p + Vector3.up * hgt * .5f, Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0), Vector3.one), new Vector3(1.3f, hgt, 1.3f), i % 2 == 0 ? stone : moss);
                if (i % 3 == 0)
                {
                    float a2 = (i + 1) * Mathf.PI * 2 / 12;
                    Vector3 q = c + new Vector3(Mathf.Cos(a2), 0, Mathf.Sin(a2)) * (D.RuinsR - 3);
                    q.y = f.At(q.x, q.z);
                    WMesh.Box(b, Matrix4x4.TRS(q + Vector3.up * 3.25f, Quaternion.Euler(0, -a2 * Mathf.Rad2Deg, 0), Vector3.one), new Vector3(1.3f, 6.5f, 1.3f), stone);
                    Vector3 mid = (p + q) * .5f; mid.y = Mathf.Max(p.y, q.y) + 6.9f;
                    WMesh.Box(b, Matrix4x4.TRS(mid, Quaternion.LookRotation(q - p), Vector3.one), new Vector3(1.4f, .9f, Vector3.Distance(p, q) + 1.4f), stone);
                }
            }
            // the lookout tower: stacked blocks, climbable all round, 16 m
            Vector3 t = new(930, 0, 1066); t.y = f.At(t.x, t.z);
            for (int i = 0; i < 4; i++)
                WMesh.Box(b, Matrix4x4.TRS(t + Vector3.up * (2f + i * 4f), Quaternion.Euler(0, i * 9f, 0), Vector3.one), new Vector3(5.2f - i * .5f, 4f, 5.2f - i * .5f), i % 2 == 0 ? stone : moss);
            var go = WMesh.Object("Ruins of the Old Gnomes (greybox)", OvMesh(b, "Oak_Ruins"), ovGrey, root, true);
            go.layer = WorldMap.GroundLayer;
        }

        private static void BearGate(OakValleyField f, Transform root)
        {
            var b = new WMesh.Builder();
            Vector3 g = new(D.Gate.x - 18, 0, D.Gate.z);
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 p = g + new Vector3(0, 0, s * 13); p.y = f.At(p.x, p.z) - 1;
                WMesh.Box(b, Matrix4x4.TRS(p + Vector3.up * 12, Quaternion.Euler(0, s * 6, 0), Vector3.one), new Vector3(7, 24, 7), new Color(.5f, .49f, .5f));
            }
            float top = f.At(g.x, g.z) + 22.5f;
            WMesh.Box(b, Matrix4x4.TRS(new Vector3(g.x, top, g.z), Quaternion.identity, Vector3.one), new Vector3(6, 4, 34), new Color(.46f, .45f, .47f));
            var go = WMesh.Object("Bear Gate (greybox)", OvMesh(b, "Oak_Gate"), ovGrey, root, true);
            go.layer = WorldMap.GroundLayer;
        }

        private static void NotchBridge(OakValleyField f, Transform root)
        {
            Vector3 a = new(D.Notch.x - D.NotchHalf - 3.5f, 0, D.Notch.y), c = new(D.Notch.x + D.NotchHalf + 3.5f, 0, D.Notch.y + .5f);
            a.y = f.At(a.x, a.z) + .3f; c.y = f.At(c.x, c.z) + .3f;
            var go = new GameObject("Rope bridge over the ridge notch (broken-bridge site)");
            go.transform.SetParent(root, false);
            go.AddComponent<SwayBridge>().Build(a, c, .4f, ovWood, ovRope);
            Debug.Log($"Oak valley bridge {a} -> {c}, notch floor {f.At(D.Notch.x, D.Notch.y):F1}");
        }

        private static Transform OakIsland(Transform root)
        {
            var b = new WMesh.Builder();
            Vector3 c = D.OakIsland;
            WMesh.Blob(b, c - Vector3.up * 9, new Vector3(D.OakIslandR, 11, D.OakIslandR), new Color(.50f, .47f, .44f), new Color(.40f, .52f, .34f), .25f, 11, 4);
            WMesh.Blob(b, c - Vector3.up * 26, new Vector3(D.OakIslandR * .55f, 16, D.OakIslandR * .55f), new Color(.45f, .43f, .41f), new Color(.5f, .48f, .45f), .35f, 12, 3);
            var trunk = new List<Vector3> { c, c + new Vector3(1, 12, .5f), c + new Vector3(-1, 24, 1), c + new Vector3(0, 34, 0) };
            WMesh.Tube(b, trunk, new[] { 4.5f, 3.4f, 2.8f, 2.2f }, new Color(.42f, .31f, .22f), 12, .3f, 4);
            for (int i = 0; i < 7; i++)
            {
                float a = i * 0.9f;
                Vector3 p = c + new Vector3(Mathf.Cos(a) * (i == 0 ? 0 : 13), 40 + (i % 3) * 4, Mathf.Sin(a) * (i == 0 ? 0 : 13));
                WMesh.Blob(b, p, new Vector3(16, 11, 16) * (i == 0 ? 1.3f : 1f), new Color(.44f, .58f, .28f), new Color(.70f, .66f, .30f), .35f, 30 + i, 3);
            }
            var go = WMesh.Object("Great Oak on the floating island (greybox)", OvMesh(b, "Oak_Island"), ovLeaves, root, false);
            return go.transform;
        }

        private static Vector3 OakAcornAndGoal(OakValleyField f, Transform root, Transform oak)
        {
            var mb = new WMesh.Builder();
            WMesh.Blob(mb, new Vector3(0, .16f, 0), new Vector3(.13f, .17f, .13f), new Color(1f, .74f, .26f), new Color(.98f, .58f, .16f), .03f, 7, 3);
            WMesh.Cap(mb, new Vector3(0, .27f, 0), .155f, .06f, .05f, new Color(.56f, .37f, .18f), new Color(.46f, .30f, .15f), new Color(.36f, .24f, .12f), 4, 20);
            WMesh.Tube(mb, new[] { new Vector3(0, .32f, 0), new Vector3(.01f, .38f, .01f), new Vector3(.03f, .41f, 0) }, new[] { .018f, .014f, .01f }, new Color(.4f, .27f, .13f), 6);
            var mesh = OvMesh(mb, "Oak_GoldenAcorn");
            Vector3 at = new(D.Camp.x + 2.4f, 0, D.Camp.z + 3.2f); at.y = f.At(at.x, at.z) + .35f;
            var go = new GameObject("Golden acorn");
            go.transform.SetParent(root, false);
            go.transform.position = at;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = ClayAt("MV_GoldenAcorn", Color.white, .5f, new Color(.42f, .26f, .05f));
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 1.2f; rb.interpolation = RigidbodyInterpolation.Interpolate; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var col = go.AddComponent<CapsuleCollider>(); col.center = Vector3.up * .2f; col.radius = .14f; col.height = .42f;
            var item = go.AddComponent<ForageItem>(); item.label = "Золотий жолудь"; item.kind = ForageItem.Kind.Acorn; item.gripHeight = .14f;
            var acorn = go.AddComponent<GoldenAcorn>();
            acorn.oak = oak;
            acorn.beamMaterial = BeamMaterial("MV_Beam_Acorn", new Color(1.6f, 1.05f, .35f, .55f), 1.3f);
            // the biome goal: bring the acorn through the Bear Gate (the Oak floats above it)
            var goalGo = new GameObject("Biome goal: Bear Gate");
            goalGo.transform.SetParent(root, false);
            goalGo.transform.position = new Vector3(D.Gate.x, f.At(D.Gate.x, D.Gate.z), D.Gate.z);
            var goal = goalGo.AddComponent<GreatOakGoal>();
            goal.radius = 26f; goal.top = 30f; goal.acorn = acorn;
            goal.beamMaterial = BeamMaterial("MV_Beam_Sky", new Color(1.0f, 1.05f, 1.2f, .32f), .9f);
            // gear at the start camp
            GearItem(root, "Rope coil / start camp", "Моток мотузки", ForageItem.Kind.Rope,
                new Vector3(D.Camp.x - 2.5f, f.At(D.Camp.x - 2.5f, D.Camp.z + 2f) + .2f, D.Camp.z + 2f), ClayAt("MV_Gear", Color.white, .1f, Color.black));
            return at;
        }

        private static void OakBorder(Transform root)
        {
            var walls = new GameObject("Valley border (invisible)").transform;
            walls.SetParent(root, false);
            void Wall(Vector3 c, Vector3 s) { var b = walls.gameObject.AddComponent<BoxCollider>(); b.center = c; b.size = s; }
            float S = D.Size;
            Wall(new Vector3(-2, 400, S / 2), new Vector3(4, 900, S + 8));
            Wall(new Vector3(S + 2, 400, S / 2), new Vector3(4, 900, S + 8));
            Wall(new Vector3(S / 2, 400, -2), new Vector3(S + 8, 900, 4));
            Wall(new Vector3(S / 2, 400, S + 2), new Vector3(S + 8, 900, 4));
            walls.gameObject.AddComponent<NoClimb>();
        }

        // ================================================================ views (GDBenchmark + review shots)
        public static readonly (string name, Vector2 eye, float up, Vector2 look, float lookUp)[] OakViews =
        {
            ("01_camp_start", new(214, 190), 1.6f, new(400, 420), 40),
            ("02_forest_route_hard", new(300, 390), 1.6f, new(380, 600), 30),
            ("03_ford_easy", new(505, 250), 1.6f, new(600, 290), 2),
            ("04_waterfall_and_wall", new(560, 540), 1.6f, new(650, 660), 30),
            ("05_cave_entrance", new(628, 612), 1.6f, new(640, 660), 2),
            ("06_meadow", new(900, 395), 1.6f, new(1100, 800), 40),
            ("07_escarpment_top", new(392, 700), 1.6f, new(900, 1100), 90),
            ("08_ruins_plaza", new(880, 1020), 1.6f, new(930, 1066), 6),
            ("09_ridge_crest", new(600, 1170), 1.6f, new(950, 1320), 50),
            ("10_saddle_to_gate", new(950, 1320), 1.6f, new(1272, 1340), 30),
            ("11_gate_and_oak", new(1180, 1300), 1.6f, new(1345, 1440), 110),
            ("12_overview_from_camp_air", new(150, 120), 120f, new(900, 1000), 200),
            ("13_shepherds_windmill", new(955, 470), 1.6f, new(1005, 545), 4),
            ("14_lake_glade", new(470, 545), 1.6f, new(418, 505), 1),
            ("15_start_houses", new(235, 185), 1.6f, new(205, 235), 3),
        };

        private static void OakBenchViews(OakValleyField f, Transform root)
        {
            var views = new GameObject("Bench views").transform;
            views.SetParent(root, false);
            for (int i = 0; i < OakViews.Length; i++)
            {
                var (name, eye, up, look, lookUp) = OakViews[i];
                var e = new GameObject($"GD_View_{i + 1}").transform;
                e.SetParent(views, false);
                e.position = new Vector3(eye.x, f.At(eye.x, eye.y) + up, eye.y);
                var l = new GameObject($"GD_ViewLook_{i + 1}").transform;
                l.SetParent(views, false);
                l.position = new Vector3(look.x, f.At(look.x, look.y) + lookUp, look.y);
            }
        }

        // ================================================================ top-down map (+ overlay data for the legend)
        private static void OakTopDown(OakValleyField f)
        {
            if (Application.isBatchMode && SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            string dir = Path.GetFullPath("Screenshots/oakvalley");
            Directory.CreateDirectory(dir);
            const int px = 2048;
            var go = new GameObject("TopDown");
            var cam = go.AddComponent<Camera>();
            cam.orthographic = true; cam.orthographicSize = D.Size / 2;
            cam.transform.SetPositionAndRotation(new Vector3(D.Size / 2, 1500, D.Size / 2), Quaternion.Euler(90, 0, 0));
            cam.farClipPlane = 3000; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.55f, .65f, .75f);
            var rt = new RenderTexture(px, px, 24);
            bool fog = RenderSettings.fog; RenderSettings.fog = false;
            cam.targetTexture = rt; cam.Render(); cam.Render();
            RenderSettings.fog = fog;
            RenderTexture.active = rt;
            var tex = new Texture2D(px, px, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, px, px), 0, 0); tex.Apply();
            File.WriteAllBytes(Path.Combine(dir, "map_topdown_raw.png"), tex.EncodeToPNG());
            // heights for the review map (hillshade, contours): 1024 x 1024 float32, row 0 = south
            const int hp = 1024;
            var bytes = new byte[hp * hp * 4];
            for (int y = 0; y < hp; y++)
                for (int x = 0; x < hp; x++)
                    Buffer.BlockCopy(BitConverter.GetBytes(f.At((x + .5f) * D.Size / hp, (y + .5f) * D.Size / hp)), 0, bytes, (y * hp + x) * 4, 4);
            File.WriteAllBytes(Path.Combine(dir, "heights_1024.f32"), bytes);
            RenderTexture.active = null;
            Object.DestroyImmediate(go);
            // overlay data: map metres -> pixels is x * px / Size, (Size - z) * px / Size (image rows go down)
            var sb = new StringBuilder();
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            string P(float x, float z) => string.Format(inv, "{0:F1},{1:F1}", x * px / D.Size, (D.Size - z) * px / D.Size);
            foreach (var r in D.Routes)
                sb.AppendLine($"route|{r.id}|{r.name}|{(int)(r.colour.r * 255)},{(int)(r.colour.g * 255)},{(int)(r.colour.b * 255)}|" +
                              string.Join(";", r.nodes.Select(n => P(n.p.x, n.p.z) + "," + (int)n.kind)));
            foreach (var z in D.Zones) sb.AppendLine($"zone|{z.id}|{z.name}|{P(z.c.x, z.c.y)}|{f.At(z.c.x, z.c.y):F0}");
            foreach (var e in D.Events) sb.AppendLine($"event|{e.kind}|{D.Ua(e.kind)}|{P(e.x, e.z)}|{e.routes}|{(D.IsThreat(e.kind) ? "threat" : D.IsReward(e.kind) ? "reward" : e.kind == D.Obstacle.Choice ? "choice" : "obstacle")}");
            for (int c = 0; c < D.Caves.Length; c++) sb.AppendLine($"cave|{c}|" + string.Join(";", D.Caves[c].Select(p => P(p.x, p.z))));
            sb.AppendLine($"point|Великий Дуб (острів)|{P(D.OakIsland.x, D.OakIsland.z)}");
            sb.AppendLine($"point|Водоспад|{P(664, 671)}");
            File.WriteAllText(Path.Combine(dir, "map_overlay.txt"), sb.ToString());
            Debug.Log("Oak valley top-down map: " + dir);
        }
    }
}
