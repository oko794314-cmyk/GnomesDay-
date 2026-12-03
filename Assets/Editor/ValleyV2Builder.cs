using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GnomesDay.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace GnomesDay.Editor
{
    // «Долина Сплячого Дуба» v2 — the vista valley (team map, docs/design/WORLD_7_BIOMES_UA.md, biome 1):
    // a deep glacial valley 2 x 3.3 km with sheer limestone walls, a lake, the gnome village on the floor and snowy peaks,
    // sculpted in Blender (ArtSource/Biomes/valley_map.py) and exported as a 16-bit heightmap + masks.
    // Here: Unity Terrain from that heightmap (28 tiles of 500 m), painted terrain layers (limestone, meadow, moss, path),
    // the lake, spruce forest / boulders / cliff pieces from the biome kit (instanced, OakForest), the village from
    // pack 2 + model pack, way-lanterns along the path, clouds, grade, player and bench views.
    // Menu: Gnomes Day/Build Valley v2 (vista)   batch: -executeMethod GnomesDay.Editor.TrailBuilder.BuildValleyV2Batch
    public static partial class TrailBuilder
    {
        public const string ValleyV2Scene = "Assets/Scenes/OakValleyV2.unity";
        private const string V2Dir = "Assets/World/Biomes/ValleyMap";
        private const string BmDir = "Assets/World/Biomes/Models";
        private const string BmTex = "Assets/World/Biomes/Textures";

        private sealed class V2Map
        {
            public const int N = 1025;
            public float ox, oz, sx, sz, lo, hi, water;
            public ushort[] h;
            public Color32[] masks;
            public Vector2 lake, village;
            public List<Vector2> path = new();

            public float H(float x, float z)
            {
                float u = Mathf.Clamp01((x - ox) / sx) * (N - 1), v = (1 - Mathf.Clamp01((z - oz) / sz)) * (N - 1);   // row 0 = north
                int c = Mathf.Min((int)u, N - 2), r = Mathf.Min((int)v, N - 2);
                float tu = u - c, tv = v - r;
                float a = h[r * N + c], b = h[r * N + c + 1], d = h[(r + 1) * N + c], e = h[(r + 1) * N + c + 1];
                float raw = Mathf.Lerp(Mathf.Lerp(a, b, tu), Mathf.Lerp(d, e, tu), tv);
                return lo + raw / 65535f * (hi - lo);
            }

            public Color Mask(float x, float z)
            {
                int c = Mathf.Clamp((int)((x - ox) / sx * (N - 1)), 0, N - 1), r = Mathf.Clamp((int)((1 - (z - oz) / sz) * (N - 1)), 0, N - 1);
                return masks[r * N + c];
            }

            public Vector3 Normal(float x, float z)
            {
                const float e = 2f;
                float hx = H(x + e, z) - H(x - e, z), hz = H(x, z + e) - H(x, z - e);
                return new Vector3(-hx, 2 * e, -hz).normalized;
            }

            public float PathDist(float x, float z)
            {
                float best = float.MaxValue;
                for (int i = 0; i < path.Count - 1; i++)
                {
                    Vector2 a = path[i], b = path[i + 1], ab = b - a, p = new(x, z);
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                    best = Mathf.Min(best, (p - (a + ab * t)).magnitude);
                }
                return best;
            }
        }

        private static V2Map LoadV2()
        {
            var m = new V2Map();
            var json = File.ReadAllText($"{V2Dir}/valley_layout.json");
            float[] Arr(string key)
            {
                var mt = System.Text.RegularExpressions.Regex.Match(json, "\"" + key + "\"\\s*:\\s*\\[([^\\]]*)\\]");
                return mt.Groups[1].Value.Split(',').Select(s => float.Parse(s.Trim(), System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            }
            float Num(string key) => float.Parse(System.Text.RegularExpressions.Regex.Match(json, "\"" + key + "\"\\s*:\\s*(-?[\\d.eE+-]+)").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
            var size = Arr("size_m"); var origin = Arr("origin_m");
            m.sx = size[0]; m.sz = size[1]; m.ox = origin[0]; m.oz = origin[1];
            m.lo = Num("height_min_m"); m.hi = Num("height_max_m"); m.water = Num("water_z");
            var lake = Arr("lake_centre"); m.lake = new Vector2(lake[0], lake[1]);
            var vil = Arr("village"); m.village = new Vector2(vil[0], vil[1]);
            var pm = System.Text.RegularExpressions.Regex.Matches(json, "\\[\\s*(-?[\\d.]+)\\s*,\\s*(-?[\\d.]+)\\s*\\]");
            int pathAt = json.IndexOf("\"path\"", StringComparison.Ordinal);
            foreach (System.Text.RegularExpressions.Match p in pm)
                if (p.Index > pathAt && p.Index < json.IndexOf("\"masks\"", StringComparison.Ordinal))
                    m.path.Add(new Vector2(float.Parse(p.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture), float.Parse(p.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture)));
            var bytes = File.ReadAllBytes($"{V2Dir}/Valley_Height_1025.raw");
            m.h = new ushort[V2Map.N * V2Map.N];
            Buffer.BlockCopy(bytes, 0, m.h, 0, Math.Min(bytes.Length, m.h.Length * 2));
            var maskTex = new Texture2D(2, 2);
            maskTex.LoadImage(File.ReadAllBytes($"{V2Dir}/Valley_Masks_1025.png"));
            // LoadImage puts row 0 at the bottom: flip to the raw's north-first rows
            var px = maskTex.GetPixels32();
            m.masks = new Color32[px.Length];
            int w = maskTex.width;
            for (int r = 0; r < maskTex.height; r++) Array.Copy(px, (maskTex.height - 1 - r) * w, m.masks, r * w, w);
            Object.DestroyImmediate(maskTex);
            return m;
        }

        // the biome kit's textures on its materials (URP/Lit; foliage cards alpha-clipped)
        private static Dictionary<string, Material> bmMats;

        private static Material BmMat(string slot)
        {
            bmMats ??= new Dictionary<string, Material>();
            slot = slot.Replace(" (Instance)", "");
            if (bmMats.TryGetValue(slot, out var cached)) return cached;
            (string tex, bool clip, Color tint, float smooth) spec = slot switch
            {
                "BM_Limestone" => ("T_Rock_Limestone", false, new Color(.60f, .59f, .57f), .08f),
                "BM_Bark" => ("T_Bark_Spruce", false, Color.white, .05f),
                "BM_Needles" => ("T_SpruceBranch_Card", true, new Color(.9f, .95f, .9f), .1f),
                "BM_Fern" => ("T_Fern_Card", true, Color.white, .1f),
                "BM_MushStem" => ("T_GiantMushroom_Stem", false, Color.white, .2f),
                "BM_MushCap" => ("T_GiantMushroom_Cap", false, Color.white, .35f),
                "BM_MushGill" => ("T_GiantMushroom_Gills", false, Color.white, .2f),
                "BM_RuinStone" => ("T_RuinStone", false, Color.white, .08f),
                "BM_Salt" => ("T_SaltCrystal", false, Color.white, .6f),
                _ => (null, false, Color.white, .1f),
            };
            string path = $"Assets/World/Biomes/{slot}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.shader = Shader.Find("Universal Render Pipeline/Lit");
            if (spec.tex != null)
            {
                var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>($"{BmTex}/{spec.tex}_BaseColor.png");
                var normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{BmTex}/{spec.tex}_Normal.png");
                if (normal && AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(normal)) is TextureImporter ni && ni.textureType != TextureImporterType.NormalMap)
                { ni.textureType = TextureImporterType.NormalMap; ni.SaveAndReimport(); }
                if (spec.clip && albedo && AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(albedo)) is TextureImporter ai && !ai.alphaIsTransparency)
                { ai.alphaIsTransparency = true; ai.mipMapsPreserveCoverage = true; ai.alphaTestReferenceValue = .5f; ai.SaveAndReimport(); }
                m.SetTexture("_BaseMap", albedo);
                if (normal) { m.SetTexture("_BumpMap", normal); m.EnableKeyword("_NORMALMAP"); }
                var emit = AssetDatabase.LoadAssetAtPath<Texture2D>($"{BmTex}/{spec.tex}_Emission.png");
                if (emit) { m.SetTexture("_EmissionMap", emit); m.SetColor("_EmissionColor", new Color(1.2f, 1f, 1.4f)); m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; }
            }
            m.SetColor("_BaseColor", spec.tint);
            m.SetFloat("_Smoothness", spec.smooth);
            if (spec.clip)
            {
                m.SetFloat("_AlphaClip", 1); m.SetFloat("_Cutoff", .45f); m.EnableKeyword("_ALPHATEST_ON");
                m.SetFloat("_Cull", 0); m.doubleSidedGI = true;
            }
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return bmMats[slot] = m;
        }

        private static OakForest.Proto BmProto(string name, int lods, float[] lodEnd, bool shadows = true)
        {
            var meshes = new List<Mesh>(); Material[] mats = null;
            for (int l = 0; l < lods; l++)
            {
                string file = lods == 1 && !File.Exists($"{BmDir}/{name}_LOD0.fbx") ? name : $"{name}_LOD{l}";
                string fbx = $"{BmDir}/{file}.fbx";
                if (AssetImporter.GetAtPath(fbx) is ModelImporter mi && (!mi.isReadable || mi.importAnimation))
                { mi.isReadable = true; mi.importAnimation = false; mi.importCameras = mi.importLights = false; mi.SaveAndReimport(); }
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
                var mf = go ? go.GetComponentInChildren<MeshFilter>() : null;
                if (!mf) { Debug.LogWarning("Biome kit missing: " + fbx); return null; }
                meshes.Add(mf.sharedMesh);
                mats ??= mf.GetComponent<MeshRenderer>().sharedMaterials.Select(mm => BmMat(mm ? mm.name : "")).ToArray();
            }
            return new OakForest.Proto { name = name, lods = meshes.ToArray(), lodEnd = lodEnd, materials = mats, shadows = shadows, shadowLodMax = 0 };
        }

        [MenuItem("Gnomes Day/Build Valley v2 (vista)")]
        public static void BuildValleyV2()
        {
            var t0 = DateTime.Now;
            EnsureFolder(OakDir); EnsureFolder(Art); EnsureFolder(WorldArt);
            AssetDatabase.Refresh();
            geometryPath = Art + "/ValleyV2Geometry.asset";
            AssetDatabase.DeleteAsset(geometryPath);
            existingMeshes = new Dictionary<string, Mesh>();
            glowSpots.Clear(); pkMats = null; bmMats = null; kit2Mats = null; buildingClear.Clear();
            OakRenderQuality();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var m = LoadV2();
            Debug.Log($"Valley v2 map: {m.sx}x{m.sz} m from ({m.ox},{m.oz}), heights {m.lo:F0}..{m.hi:F0}, water {m.water}, path {m.path.Count} pts, village {m.village}, lake {m.lake}");
            ovGrey = WorldMat("OV_Greybox", .08f, 30, Color.black); SurfaceLibrary.Apply(ovGrey, "stone");
            ovWood = WorldMat("WG_Wood", .08f, 60, Color.black); SurfaceLibrary.Apply(ovWood, "wood");
            ovRope = WorldMat("WG_Rope", .05f, 90, Color.black);
            ovGlow = WorldMat("OV_Glow", .25f, 20, new Color(.30f, .22f, .06f));
            var root = new GameObject("Valley v2").transform;

            // ---------------------------------------------------------------- terrain: 4 x 7 tiles of 500 m
            const float tile = 500f; const int res = 257, alpha = 256;
            int nx = Mathf.CeilToInt(m.sx / tile), nz = Mathf.CeilToInt(m.sz / tile);
            float baseY = m.lo - 2f, height = m.hi - baseY + 20f;
            TerrainLayer Lay(string name, string tex, float tiling, Color tint, float nscale)
            {
                string p = $"{V2Dir}/{name}.terrainlayer";
                var l = AssetDatabase.LoadAssetAtPath<TerrainLayer>(p);
                if (!l) { l = new TerrainLayer(); AssetDatabase.CreateAsset(l, p); }
                l.diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{BmTex}/{tex}_BaseColor.png");
                var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{BmTex}/{tex}_Normal.png");
                if (nrm && AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(nrm)) is TextureImporter ti && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; ti.SaveAndReimport(); }
                l.normalMapTexture = nrm; l.normalScale = nscale;
                l.tileSize = new Vector2(tiling, tiling);
                l.diffuseRemapMin = Vector4.zero; l.diffuseRemapMax = new Vector4(tint.r, tint.g, tint.b, 1);
                l.smoothness = .05f;
                EditorUtility.SetDirty(l);
                return l;
            }
            var layers = new[]
            {
                Lay("V2_Meadow", "T_Ground_Meadow", 7, new Color(.78f, .82f, .70f), .8f),
                Lay("V2_Moss", "T_Moss", 5, new Color(.66f, .72f, .62f), .8f),
                Lay("V2_Limestone", "T_Rock_Limestone", 11, new Color(.56f, .55f, .53f), 1.2f),
                Lay("V2_Snow", "T_Rock_Limestone", 18, new Color(1f, 1f, 1f), .25f),
                Lay("V2_Path", "T_Logs", 4, new Color(.75f, .6f, .45f), .5f),
            };
            // the path layer: the kit's dirt reads better than logs
            layers[4].diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TerrainDir}/Tex/TL_Dirt.png") ?? layers[4].diffuseTexture;
            layers[4].normalMapTexture = SurfaceLibrary.Tex("Dirt", true); layers[4].tileSize = new Vector2(5, 5);
            layers[4].diffuseRemapMax = new Vector4(.72f, .58f, .44f, 1);
            var tiles = new Terrain[nx, nz];
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    float ox = m.ox + i * tile, oz = m.oz + j * tile;
                    var data = new TerrainData { heightmapResolution = res, alphamapResolution = alpha, baseMapResolution = 512 };
                    data.size = new Vector3(tile, height, tile);
                    string ap = $"{V2Dir}/V2Tile_{i}_{j}.asset";
                    AssetDatabase.DeleteAsset(ap); AssetDatabase.CreateAsset(data, ap);
                    var hh = new float[res, res];
                    for (int z = 0; z < res; z++)
                        for (int x = 0; x < res; x++)
                        {
                            float wx = ox + x * tile / (res - 1), wz = oz + z * tile / (res - 1);
                            // fine rock / ground breakup on top of the 2-3 m source samples
                            float hgt = m.H(wx, wz) + (Fbm(wx * .09f, wz * .09f, 3) - .5f) * .9f;
                            hh[z, x] = Mathf.Clamp01((hgt - baseY) / height);
                        }
                    data.SetHeights(0, 0, hh);
                    data.terrainLayers = layers;
                    var a = new float[alpha, alpha, layers.Length];
                    for (int z = 0; z < alpha; z++)
                        for (int x = 0; x < alpha; x++)
                        {
                            float wx = ox + (x + .5f) * tile / alpha, wz = oz + (z + .5f) * tile / alpha;
                            Vector3 n = m.Normal(wx, wz);
                            Color mk = m.Mask(wx, wz);
                            float hgt = m.H(wx, wz);
                            float br = Fbm(wx * .04f + 3, wz * .04f + 9, 3);
                            float rock = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.80f, .62f, n.y + (br - .5f) * .12f));
                            float path = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.25f, .7f, mk.r));
                            float moss = Mathf.Clamp01(mk.b * 1.4f + Mathf.Clamp01((Fbm(wx * .012f + 60, wz * .012f, 3) - .45f) * 3f) * .8f) * (1 - rock);
                            // snow on the high, gentler ground (the peaks around the valley)
                            float snow = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(640f, 760f, hgt + (br - .5f) * 80f)) * Mathf.SmoothStep(1, 0, Mathf.InverseLerp(.55f, .35f, n.y));
                            float meadow = (1 - rock) * (1 - moss);
                            float[] w = { meadow * (1 - path) * (1 - snow), moss * (1 - path) * (1 - snow), rock * (1 - path * .7f) * (1 - snow * .85f), snow, path };   // same order as the layers
                            float sum = w.Sum();
                            for (int k = 0; k < w.Length; k++) a[z, x, k] = w[k] / Mathf.Max(1e-4f, sum);
                        }
                    data.SetAlphamaps(0, 0, a);
                    EditorUtility.SetDirty(data);
                    var go = Terrain.CreateTerrainGameObject(data);
                    go.name = $"Valley v2 terrain {i},{j}";
                    go.transform.SetParent(root, false);
                    go.transform.position = new Vector3(ox, baseY, oz);
                    go.layer = WorldMap.GroundLayer;
                    var t = go.GetComponent<Terrain>();
                    t.heightmapPixelError = 4; t.basemapDistance = 450; t.drawInstanced = true; t.treeDistance = 0;
                    tiles[i, j] = t;
                }
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                    tiles[i, j].SetNeighbors(i > 0 ? tiles[i - 1, j] : null, j < nz - 1 ? tiles[i, j + 1] : null, i < nx - 1 ? tiles[i + 1, j] : null, j > 0 ? tiles[i, j - 1] : null);
            Physics.SyncTransforms();

            // ---------------------------------------------------------------- water (lake and the valley-floor pools)
            // flood-fill from the lake centre on an 8 m grid: water only where the lake actually is
            var wb = new WMesh.Builder();
            const float wc = 8f;
            int gw = Mathf.CeilToInt(m.sx / wc), gh = Mathf.CeilToInt(m.sz / wc);
            var wet = new bool[gw, gh];
            var queue = new Queue<(int, int)>();
            int lx = (int)((m.lake.x - m.ox) / wc), lz = (int)((m.lake.y - m.oz) / wc);
            queue.Enqueue((lx, lz)); wet[lx, lz] = true;
            while (queue.Count > 0)
            {
                var (cx, cz) = queue.Dequeue();
                foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int ax = cx + dx, az = cz + dz;
                    if (ax < 0 || az < 0 || ax >= gw || az >= gh || wet[ax, az]) continue;
                    float hx = m.ox + (ax + .5f) * wc, hz = m.oz + (az + .5f) * wc;
                    if (m.H(hx, hz) > m.water + 1.5f) continue;
                    wet[ax, az] = true; queue.Enqueue((ax, az));
                }
            }
            int wetCells = 0;
            for (int ax = 0; ax < gw; ax++)
                for (int az = 0; az < gh; az++)
                {
                    if (!wet[ax, az]) continue;
                    float x0 = m.ox + ax * wc - 1, z0 = m.oz + az * wc - 1, x1 = x0 + wc + 2, z1 = z0 + wc + 2;
                    int wi = wb.Add(new Vector3(x0, m.water, z0), Color.white); wb.Add(new Vector3(x1, m.water, z0), Color.white);
                    wb.Add(new Vector3(x1, m.water, z1), Color.white); wb.Add(new Vector3(x0, m.water, z1), Color.white);
                    wb.Quad(wi, wi + 3, wi + 2, wi + 1); wetCells++;
                }
            Debug.Log($"Valley v2 lake: {wetCells} water cells ({wetCells * wc * wc / 10000f:F1} ha)");
            var water = WMesh.Object("Lake water", OvMesh(wb, "V2_Water"), OvMat("OV_LakeWater", "Gnomes Day/Water", Color.white), root, false);
            water.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // ---------------------------------------------------------------- village on the valley floor
            var vroot = new GameObject("Gnome village").transform; vroot.SetParent(root, false);
            var vrnd = new Random(11);
            Vector3 VG(Vector2 p) => new(p.x, m.H(p.x, p.y) - .15f, p.y);
            string[] houses = { "OV_StumpHouse_0", "OV_StumpHouse_1", "OV_MushroomHouse", "OV_StumpHouse_0", "OV_StumpHouse_1", "OV_MushroomHouse", "OV_StumpHouse_0" };
            for (int k = 0; k < houses.Length; k++)
            {
                float a = k / (float)houses.Length * Mathf.PI * 2 + .4f, r = 34f + (float)vrnd.NextDouble() * 22f;
                Vector2 p = m.village + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                if (m.PathDist(p.x, p.y) < 9) p += new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 12;
                var h = Building(houses[k], vroot, VG(p), -a * Mathf.Rad2Deg - 90);
                if (h) { buildingClear.Add(new Vector3(p.x, 9, p.y)); glowSpots.Add((VG(p) + Vector3.up * 2.4f, new Color(1, .72f, .38f), 1.1f)); }
            }
            Vector2 millAt = m.village + new Vector2(-70, 40);
            var mill = Building("OV_Windmill", vroot, VG(millAt), 30);
            if (mill) { Spinner(mill, "OV_Windmill_Blades", new Vector3(0, 4.6f, -1.85f), Vector3.forward, 22f); buildingClear.Add(new Vector3(millAt.x, 8, millAt.y)); }
            Building("OV_Well", vroot, VG(m.village + new Vector2(6, -8)), 0);
            Building("OV_Watchtower", vroot, VG(m.village + new Vector2(60, -55)), 15);
            buildingClear.Add(new Vector3(m.village.x, 26, m.village.y));
            // a rest camp at the village square
            var camp = new GameObject("Event: Відпочинок / село").transform; camp.SetParent(vroot, false);
            OakCampV2(m, camp, VG(m.village + new Vector2(-10, 12)), Vector3.forward, 3);

            // ---------------------------------------------------------------- way-lanterns along the path, a camp at the start
            var lroot = new GameObject("Path lanterns").transform; lroot.SetParent(root, false);
            float walked = 0, next = 30f; int lanterns = 0;
            for (int s = 0; s < m.path.Count - 1; s++)
            {
                Vector2 a = m.path[s], b = m.path[s + 1]; float len = Vector2.Distance(a, b);
                Vector2 d = (b - a) / len, side = new(-d.y, d.x);
                while (next < walked + len)
                {
                    Vector2 p = a + d * (next - walked) - side * 3.2f; next += 75f;
                    var post = PK("PK_LanternPost", lroot, VG(p), Quaternion.LookRotation(new Vector3(side.x, 0, side.y)).eulerAngles.y);
                    if (!post) continue;
                    var l = PointLight(post.transform, post.transform.position + Vector3.up * 2.3f + post.transform.right * .5f, new Color(1, .72f, .38f), 9, 1.3f);
                    var fk = post.AddComponent<OakFlicker>(); fk.lightSource = l; fk.baseIntensity = 1.3f; fk.flicker = .12f; fk.speed = 3;
                    glowSpots.Add((l.transform.position, new Color(1, .72f, .38f), .8f)); lanterns++;
                }
                walked += len;
            }
            var startCamp = new GameObject("Event: Відпочинок / табір").transform; startCamp.SetParent(root, false);
            Vector2 sc = m.path[0] + new Vector2(9, 6);
            OakCampV2(m, startCamp, VG(sc), Vector3.forward, 1);

            // ---------------------------------------------------------------- waterfalls off the cliff lips
            int falls = V2Waterfalls(m, root);

            // ---------------------------------------------------------------- forest, boulders, cliff pieces (instanced)
            int instances = DressV2(m, root);

            // ---------------------------------------------------------------- player, camera, light, atmosphere
            Vector2 s0 = m.path[0];
            Vector3 spawn = new(s0.x, m.H(s0.x, s0.y) + .2f, s0.y);
            var player = Player();
            player.position = spawn;
            Vector2 look = m.path[Mathf.Min(2, m.path.Count - 1)] - s0;
            player.rotation = Quaternion.LookRotation(new Vector3(look.x, 0, look.y));
            player.gameObject.AddComponent<RopePlacer>().ropeMaterial = ovRope;
            var view = new GameObject("Trail Camera"); view.tag = "MainCamera";
            var camera = view.AddComponent<Camera>();
            camera.fieldOfView = 68; camera.nearClipPlane = .035f; camera.farClipPlane = 4500f;
            camera.cullingMask &= ~(1 << 2);
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.66f, .76f, .86f);
            view.transform.position = spawn + new Vector3(0, 1.6f, -4f);
            view.AddComponent<AudioListener>();
            var culling = view.AddComponent<MapCulling>(); culling.mediumDistance = 420f; culling.smallDistance = 110f;
            view.AddComponent<TrailCamera>().target = player;
            var fe = view.AddComponent<TrailFrontEnd>();
            fe.rowan = player.GetComponent<RowanTraversal>(); fe.tableau = new GameObject("Menu / map view").transform;
            fe.menuEye = spawn + new Vector3(8, 6, -12); fe.menuFocus = spawn + new Vector3(0, 120, 900);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.color = new Color(1, .9f, .76f); sun.intensity = 1.25f;
            sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(42, -55, 0);
            var bounce = new GameObject("Sky bounce").AddComponent<Light>();
            bounce.type = LightType.Directional; bounce.color = new Color(.74f, .84f, 1f); bounce.intensity = .32f;
            bounce.transform.rotation = Quaternion.Euler(30, 140, 0); bounce.shadows = LightShadows.None;
            var atm = view.AddComponent<TrailAtmosphere>();
            atm.key = sun; atm.bounce = bounce; atm.view = camera; atm.fogScale = .05f;
            atm.trailLanterns = Array.Empty<Light>(); atm.glowMaterials = new[] { ovGlow };
            LoadTimeOfDay("MushroomValley", atm); atm.usePresets = true;
            atm.dayPreset.horizon = new Color(.62f, .76f, .92f); atm.dayPreset.zenith = new Color(.20f, .44f, .86f);
            atm.dayPreset.mistColor = new Color(.74f, .82f, .90f); atm.dayPreset.mist = .0012f;
            atm.nightPreset.horizon = new Color(.20f, .13f, .34f); atm.nightPreset.zenith = new Color(.05f, .03f, .13f);
            atm.nightPreset.mistColor = new Color(.20f, .15f, .34f); atm.nightPreset.mist = .0035f;
            atm.nightPreset.sun = new Color(.62f, .60f, 1f); atm.nightPreset.glow = Mathf.Max(atm.nightPreset.glow, 1.8f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.fog = true; RenderSettings.fogColor = camera.backgroundColor;
            var life = new GameObject("Ambient life").AddComponent<AmbientLife>();
            life.wingMaterial = FxMaterial("Map_FX_Wing", "Gnomes Day/Foliage", mm => { mm.SetFloat("_Wind", 0); mm.SetFloat("_Translucency", .6f); });
            life.moteMaterial = FxMaterial("Map_FX_Mote", "Gnomes Day/Mote", null);
            life.leafMaterial = FxMaterial("Map_FX_Leaf", "Gnomes Day/Foliage", mm => { mm.SetFloat("_Wind", 0); mm.SetFloat("_Translucency", .5f); });
            OakGrade(root);
            OakClouds(root, new Vector3(m.ox + m.sx * .5f, 0, m.oz + m.sz * .5f), 2200f, 900f);
            GlowSpotsComponent(root);
            V2Views(m, root);

            EditorSceneManager.SaveScene(scene, ValleyV2Scene);
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != ValleyV2Scene).ToList();
            scenes.Add(new EditorBuildSettingsScene(ValleyV2Scene, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log($"Valley v2 built: {nx * nz} terrain tiles, {falls} waterfalls, {instances} instances, {lanterns} lanterns, spawn {spawn}, {(DateTime.Now - t0).TotalSeconds:F0} s");
        }

        public static void BuildValleyV2Batch()
        {
            try { BuildValleyV2(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        private static void OakCampV2(V2Map m, Transform parent, Vector3 c, Vector3 dir, int seed)
        {
            var rnd = new Random(seed * 31 + 7);
            float R() => (float)rnd.NextDouble();
            var camp = new GameObject("Rest camp").transform; camp.SetParent(parent, false); camp.position = c;
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            Vector3 G(Vector3 p) => new(p.x, m.H(p.x, p.z), p.z);
            float yaw = Quaternion.LookRotation(dir).eulerAngles.y;
            PK("PK_Campfire", camp, G(c), R() * 360);
            var flame = new WMesh.Builder();
            WMesh.Blob(flame, Vector3.zero, new Vector3(.2f, .42f, .2f), new Color(1, .5f, .12f), new Color(1, .9f, .5f), .45f, seed, 2);
            var fl = WMesh.Object("Flame", OvMesh(flame, "V2_CampFlame"), ovGlow, camp, false);
            fl.transform.position = G(c) + Vector3.up * .45f;
            var fireLight = PointLight(camp, G(c) + Vector3.up * .9f, new Color(1, .58f, .25f), 11, 2.4f);
            var fk = camp.gameObject.AddComponent<OakFlicker>(); fk.lightSource = fireLight; fk.flame = fl.transform; fk.baseIntensity = 2.4f;
            glowSpots.Add((G(c) + Vector3.up * .6f, new Color(1, .55f, .2f), 1.2f));
            PK("PK_Tent", camp, G(c + side * 3.6f + dir * 1.2f), yaw - 90 + (R() - .5f) * 25);
            PK("PK_LogStep", camp, G(c - side * 1.9f), yaw + 90);
            PK("PK_LogStep", camp, G(c + dir * 1.9f + side * .4f), yaw);
            PK("PK_Barrel", camp, G(c - side * 3f + dir * 2.4f), R() * 360);
            PK("PK_Crate", camp, G(c - side * 3.6f + dir * 1.3f), R() * 360);
            PK("PK_Sacks", camp, G(c + side * 1.6f + dir * 3.2f), R() * 360);
            var box = camp.gameObject.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = new Vector3(14, 5, 14); box.center = Vector3.up * 2f;
            camp.gameObject.AddComponent<WorldCheckpoint>().label = parent.name.Replace("Event: ", "");
            buildingClear.Add(new Vector3(c.x, 8, c.z));
        }

        private static int DressV2(V2Map m, Transform root)
        {
            var protos = new List<OakForest.Proto>();
            int P(OakForest.Proto p) { if (p == null) return -1; protos.Add(p); return protos.Count - 1; }
            int spA = P(BmProto("BM_Spruce_Carpathian_A", 2, new[] { 45f, 900f }));
            int spB = P(BmProto("BM_Spruce_Carpathian_B", 2, new[] { 40f, 800f }));
            int bA = P(BmProto("BM_Boulder_A", 1, new[] { 350f }));
            int bB = P(BmProto("BM_Boulder_B", 1, new[] { 220f }));
            int fern = P(BmProto("BM_Fern_A", 1, new[] { 60f }, false));
            int cliff = P(BmProto("BM_Cliff_Limestone", 2, new[] { 120f, 1400f }));
            int pin = P(BmProto("BM_Pinnacle_Limestone", 2, new[] { 120f, 1400f }));
            int shroom = P(BmProto("BM_GiantMushroom_A", 1, new[] { 600f }));
            var (bushMesh, bushMats) = PkMesh("PK_Bush_0");
            int bush = bushMesh ? P(new OakForest.Proto { name = "PK_Bush_0", lods = new[] { bushMesh }, lodEnd = new[] { 90f }, materials = bushMats, shadows = false }) : -1;
            float Hh(int p) => protos[p].lods[0].bounds.size.y;
            var rnd = new Random(2027);
            float R() => (float)rnd.NextDouble();
            var pid = new List<int>(); var pos = new List<Vector3>(); var yaw = new List<float>(); var scl = new List<float>();
            void Add(int p, Vector3 at, float s, float ry) { if (p < 0) return; pid.Add(p); pos.Add(at); scl.Add(s); yaw.Add(ry); }
            var hash = new Dictionary<(int, int), List<Vector3>>();
            bool Free(float x, float z, float r)
            {
                int ix = (int)Mathf.Floor(x / 10), iz = (int)Mathf.Floor(z / 10);
                for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++)
                        if (hash.TryGetValue((ix + a, iz + b), out var l)) foreach (var q in l) if ((q.x - x) * (q.x - x) + (q.z - z) * (q.z - z) < (r + q.y) * (r + q.y)) return false;
                return true;
            }
            void Reserve(float x, float z, float r)
            {
                var k = ((int)Mathf.Floor(x / 10), (int)Mathf.Floor(z / 10));
                if (!hash.TryGetValue(k, out var l)) hash[k] = l = new List<Vector3>();
                l.Add(new Vector3(x, r, z));
            }
            var colRoot = new GameObject("Forest colliders").transform; colRoot.SetParent(root, false);
            var cells = new Dictionary<(int, int), GameObject>();
            void Trunk(Vector3 p, float radius, float h)
            {
                var k = ((int)Mathf.Floor(p.x / 32), (int)Mathf.Floor(p.z / 32));
                if (!cells.TryGetValue(k, out var go)) { go = new GameObject($"Trunks {k.Item1},{k.Item2}"); go.transform.SetParent(colRoot, false); cells[k] = go; }
                var cc = go.AddComponent<CapsuleCollider>(); cc.center = p + Vector3.up * h * .5f; cc.radius = radius; cc.height = h;
            }
            void Hull(int p, Vector3 at, float s, float ry, bool convex)
            {
                var go = new GameObject(protos[p].name); go.transform.SetParent(colRoot, false);
                go.transform.SetPositionAndRotation(at, Quaternion.Euler(0, ry, 0)); go.transform.localScale = Vector3.one * s;
                var mc = go.AddComponent<MeshCollider>(); mc.sharedMesh = protos[p].lods[^1]; mc.convex = convex;
                go.layer = WorldMap.GroundLayer;
            }
            bool Clear(float x, float z) => !buildingClear.Any(b => (b.x - x) * (b.x - x) + (b.z - z) * (b.z - z) < b.y * b.y);
            int trees = 0, rocks = 0, cliffs = 0;
            const float step = 3.5f;
            for (float gz = m.oz + 4; gz < m.oz + m.sz - 4; gz += step)
                for (float gx = m.ox + 4; gx < m.ox + m.sx - 4; gx += step)
                {
                    float x = gx + (R() - .5f) * step, z = gz + (R() - .5f) * step;
                    float h = m.H(x, z);
                    if (h < m.water + .7f) continue;
                    Vector3 n = m.Normal(x, z);
                    float slope = Mathf.Acos(Mathf.Clamp(n.y, -1, 1)) * Mathf.Rad2Deg;
                    Color mk = m.Mask(x, z);
                    if (mk.r > .2f || mk.a > .3f || !Clear(x, z)) continue;
                    float pathD = m.PathDist(x, z);
                    if (pathD < 4.5f) continue;
                    float pick = R();
                    // cliff bases: limestone blocks and needles where the wall meets the scree
                    if (slope > 40f)
                    {
                        // only at the foot of the walls (talus band), never stuck on the faces
                        if (slope < 56f && pick < .006f && Free(x, z, 9f))
                        {
                            int p = R() < .7f ? cliff : pin; if (p < 0) continue;
                            float s = Mathf.Lerp(.7f, 1.4f, R());
                            var at = new Vector3(x, h - Hh(p) * s * .25f, z);
                            float ry = Quaternion.LookRotation(new Vector3(n.x, 0, n.z)).eulerAngles.y + (R() - .5f) * 40;
                            Add(p, at, s, ry); Hull(p, at, s, ry, false); Reserve(x, z, 9f); cliffs++;
                        }
                        continue;
                    }
                    float forest = Mathf.Clamp01((Fbm(x * .006f + 90, z * .006f + 50, 3) - .30f) * 3.2f);
                    float clump = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.38f, .62f, Fbm(x * .02f + 31, z * .02f + 17, 3)));
                    float dens = forest * Mathf.Lerp(.25f, 1.2f, clump) * Mathf.SmoothStep(1, 0, Mathf.InverseLerp(620f, 760f, h)) * Mathf.SmoothStep(1, 0, Mathf.InverseLerp(34f, 44f, slope));
                    dens *= 1 - mk.g * .5f;                       // meadow-variation mask keeps open meadows open
                    if (pathD < 14f) dens = Mathf.Min(1.1f, dens * 1.3f + .08f);
                    if (pick < dens * .75f)
                    {
                        int p = R() < .55f ? spA : spB; if (p < 0) continue;
                        float s = Mathf.Lerp(.6f, 1.15f, R()) * (h > 500 ? .8f : 1f);
                        float rad = Hh(p) * s * .06f + .8f;
                        if (!Free(x, z, rad)) continue;
                        Reserve(x, z, rad);
                        Add(p, new Vector3(x, h - .3f, z), s, R() * 360);
                        Trunk(new Vector3(x, h - .3f, z), Mathf.Max(.2f, Hh(p) * s * .018f), Hh(p) * s * .5f);
                        trees++;
                        if (fern >= 0 && R() < .55f) { float a = R() * 6.28f, r = rad + 1 + R() * 2; float fx = x + Mathf.Cos(a) * r, fz = z + Mathf.Sin(a) * r; Add(fern, new Vector3(fx, m.H(fx, fz) - .05f, fz), .8f + R() * .9f, R() * 360); }
                        continue;
                    }
                    float rockP = slope > 30 ? .03f : .006f;
                    if (pick < dens * .75f + rockP)
                    {
                        int p = R() < .5f ? bA : bB; if (p < 0) continue;
                        float s = Mathf.Lerp(.5f, 1.6f, R() * R());
                        float rad = protos[p].lods[0].bounds.extents.magnitude * s * .6f;
                        if (pathD < 3.5f + rad || !Free(x, z, rad)) continue;
                        Reserve(x, z, rad);
                        float sink = Hh(p) * s * (.12f + .45f * Mathf.Clamp01(slope / 45f));
                        var at = new Vector3(x, h - sink, z); float ry = R() * 360;
                        Add(p, at, s, ry);
                        if (Hh(p) * s > .7f) Hull(p, at, s, ry, true);
                        rocks++;
                        continue;
                    }
                    if (dens > .3f && pick > .965f && bush >= 0) Add(bush, new Vector3(x, h - .1f, z), .8f + R() * .8f, R() * 360);
                    else if (dens > .5f && pick > .9985f && shroom >= 0 && Free(x, z, 8f) && slope < 18)
                    {
                        float s = Mathf.Lerp(.5f, 1.1f, R());
                        Add(shroom, new Vector3(x, h - .3f, z), s, R() * 360);
                        Trunk(new Vector3(x, h - .3f, z), 1.4f * s, 9f * s); Reserve(x, z, 8f);
                    }
                }
            // cliff cladding: rock meshes laid over the steep walls (terrain textures stretch on vertical faces)
            int clad = 0;
            if (cliff >= 0)
            {
                var cb = protos[cliff].lods[0].bounds;
                for (float z = m.oz + 8; z < m.oz + m.sz - 8; z += 15)
                    for (float x = m.ox + 8; x < m.ox + m.sx - 8; x += 15)
                    {
                        float px = x + (R() - .5f) * 8, pz = z + (R() - .5f) * 8;
                        Vector3 n = m.Normal(px, pz);
                        if (n.y > .5f) continue;                                    // walls only (> 60 deg)
                        float h = m.H(px, pz);
                        if (h < m.water + 2) continue;
                        Vector3 outDir = new Vector3(n.x, 0, n.z).normalized;
                        float s = Mathf.Lerp(1.3f, 2.2f, R());
                        float ry = Quaternion.LookRotation(outDir).eulerAngles.y + (R() < .5f ? 0 : 180) + (R() - .5f) * 20;
                        var at = new Vector3(px, h - cb.size.y * s * .45f, pz) - outDir * (cb.size.z * s * .45f);
                        Add(cliff, at, s, ry); clad++;
                    }
            }
            Debug.Log($"Valley v2 cliff cladding: {clad} rock pieces on the walls");
            var forestGo = new GameObject("Valley v2 forest (instanced)").AddComponent<OakForest>();
            forestGo.transform.SetParent(root, false);
            forestGo.transform.position = Vector3.zero;
            forestGo.protos = protos.ToArray(); forestGo.proto = pid.ToArray(); forestGo.position = pos.ToArray(); forestGo.yaw = yaw.ToArray(); forestGo.scale = scl.ToArray();
            forestGo.originX = m.ox; forestGo.originZ = m.oz; forestGo.size = Mathf.Max(m.sx, m.sz);
            // grass and flowers near the player
            var kit = ValleyKit();
            KitPiece[] G(params string[] names) => names.Where(kit.ContainsKey).Select(k => kit[k]).ToArray();
            var gp = G("MV_SM_GrassClump_0", "MV_SM_GrassClump_1", "MV_SM_GrassClump_2", "MV_SM_GrassClump_3");
            var fp = G("MV_SM_Flowers_bell", "MV_SM_Flowers_daisy", "MV_SM_Flowers_star", "MV_SM_Flowers_butter");
            var grass = new GameObject("Valley grass (instanced)").AddComponent<ValleyGrass>();
            grass.transform.SetParent(root, false);
            grass.grassMeshes = gp.Select(k => k.mesh).ToArray(); grass.grassHeights = gp.Select(k => k.height).ToArray();
            grass.flowerMeshes = fp.Select(k => k.mesh).ToArray(); grass.flowerHeights = fp.Select(k => k.height).ToArray();
            grass.grassMaterial = gp.Length > 0 ? OakGrassTint(gp[0].materials[0], "OV_Grass", new Color(.52f, .58f, .38f)) : null;
            grass.flowerMaterial = fp.Length > 0 ? fp[0].materials[0] : null;
            grass.radius = 45f; grass.grassDensity = .8f; grass.flowerDensity = .12f; grass.grassSize = .62f;
            Debug.Log($"Valley v2 dressing: {trees} spruces, {rocks} boulders, {cliffs} cliff pieces, {pos.Count} instances");
            return pos.Count;
        }

        // Thread waterfalls (the video's Staubbach look): find lips where the ground drops > 140 m within 70 m, keep 5 spread
        // along the walls, hang a ribbon of water down the face (slightly out from the rock), mist at the foot.
        private static readonly List<(Vector3 lip, Vector3 outDir, Vector3 foot)> v2Falls = new();

        private static int V2Waterfalls(V2Map m, Transform root)
        {
            var cands = new List<(Vector3 lip, Vector3 outDir, float drop)>();
            for (float z = m.oz + 300; z < m.oz + m.sz - 300; z += 12)
                for (float x = m.ox + 100; x < m.ox + m.sx - 100; x += 12)
                {
                    float h = m.H(x, z);
                    if (h < 220 || h > 700) continue;
                    Vector3 n = m.Normal(x, z);
                    Vector3 down = new Vector3(n.x, 0, n.z);
                    if (down.sqrMagnitude < 1e-4f) continue;
                    down.Normalize();
                    float below = m.H(x + down.x * 70, z + down.z * 70);
                    float drop = h - below;
                    // a lip: fairly level on top, a wall in front
                    float back = m.H(x - down.x * 15, z - down.z * 15);
                    if (drop > 140 && Mathf.Abs(back - h) < 12) cands.Add((new Vector3(x, h, z), down, drop));
                }
            var chosen = new List<(Vector3 lip, Vector3 outDir, float drop)>();
            v2Falls.Clear();
            foreach (var c in cands.OrderByDescending(c => c.drop))
            {
                if (chosen.Any(o => Vector2.Distance(new Vector2(o.lip.x, o.lip.z), new Vector2(c.lip.x, c.lip.z)) < 380)) continue;
                chosen.Add(c);
                if (chosen.Count >= 5) break;
            }
            var parent = new GameObject("Waterfalls").transform; parent.SetParent(root, false);
            var water = OvMat("OV_FallWater", "Gnomes Day/Water", Color.white, mm => { if (mm.HasProperty("_Flow")) mm.SetVector("_Flow", new Vector4(0, -2.5f, 0, 0)); });
            var mist = OvMat("OV_FallMist", "Gnomes Day/MagicMist", new Color(.9f, .95f, 1f, .55f), mm => { mm.SetColor("_Glow", new Color(.8f, .9f, 1f, 1)); mm.SetFloat("_Scale", .08f); mm.SetFloat("_Speed", .05f); mm.SetFloat("_Soft", 3f); });
            int k = 0;
            foreach (var (lip, outDir, drop) in chosen)
            {
                var b = new WMesh.Builder();
                Vector3 side = Vector3.Cross(Vector3.up, outDir);
                float y = lip.y + .4f, along = 0;
                Vector3 p = lip + outDir * 1.5f;
                int prev = -1;
                for (int s = 0; s < 80; s++)
                {
                    float ground = m.H(p.x, p.z);
                    float w = Mathf.Lerp(2.5f, 9f, Mathf.Clamp01(along / drop));
                    int i0 = b.Add(new Vector3(p.x, y, p.z) - side * w * .5f, Color.white);
                    b.Add(new Vector3(p.x, y, p.z) + side * w * .5f, Color.white);
                    if (prev >= 0) b.Quad(prev, i0, i0 + 1, prev + 1);
                    prev = i0;
                    if (y <= ground + .5f) break;
                    // free fall in front of the face: drift out a little as it falls
                    float stepDown = 4f;
                    y -= stepDown; along += stepDown;
                    p += outDir * .35f;
                    float g = m.H(p.x, p.z);
                    if (g > y - 1.5f) p += outDir * 1.5f;   // keep it off the rock
                }
                var fall = WMesh.Object($"Waterfall {++k}", OvMesh(b, "V2_Fall"), water, parent, false);
                fall.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                // mist and a pool glow at the foot
                var mb = new WMesh.Builder();
                Vector3 foot = new Vector3(p.x, m.H(p.x, p.z) + 1.2f, p.z);
                for (int l = 0; l < 3; l++)
                {
                    float r = 14 + l * 8, yy = foot.y + l * 2.5f;
                    int i0 = mb.Add(foot + new Vector3(-r, yy - foot.y, -r), Color.white); mb.Add(foot + new Vector3(r, yy - foot.y, -r), Color.white);
                    mb.Add(foot + new Vector3(r, yy - foot.y, r), Color.white); mb.Add(foot + new Vector3(-r, yy - foot.y, r), Color.white);
                    mb.Quad(i0, i0 + 3, i0 + 2, i0 + 1);
                }
                var mo = WMesh.Object($"Waterfall mist {k}", OvMesh(mb, "V2_FallMist"), mist, parent, false);
                mo.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                buildingClear.Add(new Vector3(foot.x, 14, foot.z));
                v2Falls.Add((lip, outDir, foot));
            }
            Debug.Log($"Valley v2 waterfalls: {chosen.Count} of {cands.Count} lip candidates");
            return chosen.Count;
        }

        private static void V2Views(V2Map m, Transform root)
        {
            var views = new GameObject("Bench views").transform; views.SetParent(root, false);
            int idx = 1;
            void V(Vector2 eye, float up, Vector2 at, float atUp)
            {
                var e = new GameObject($"GD_View_{idx}").transform; e.SetParent(views, false); e.position = new Vector3(eye.x, m.H(eye.x, eye.y) + up, eye.y);
                var l = new GameObject($"GD_ViewLook_{idx}").transform; l.SetParent(views, false); l.position = new Vector3(at.x, m.H(at.x, at.y) + atUp, at.y);
                idx++;
            }
            var p = m.path;
            V(p[0], 1.6f, p[3], 30);                                                  // start, looking up the valley
            V(p[2], 1.6f, p[5], 60);
            V(p[4], 1.6f, m.village, 20);
            V(m.village + new Vector2(-30, -40), 1.6f, m.village + new Vector2(10, 30), 4);   // in the village
            V(m.lake + new Vector2(-60, -60), 1.6f, m.lake, 5);
            V(p[1] + new Vector2(-260, 0), 90f, m.village, 0);                         // high on the western ledge: the vista
            V(m.village + new Vector2(0, 250), 2f, m.village + new Vector2(0, 1200), 400);   // up-valley to the snow
            foreach (var (lip, outDir, foot) in v2Falls.Take(2))
            {
                Vector3 eye = foot + outDir * 260f;
                V(new Vector2(eye.x, eye.z), 1.6f, new Vector2(lip.x, lip.z), -(m.H(lip.x, lip.z) - lip.y) - 80f);   // a waterfall from the valley floor
            }
        }
    }
}
