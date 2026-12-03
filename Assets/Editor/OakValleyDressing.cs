using System;
using System.Collections.Generic;
using System.Linq;
using GnomesDay.World;
using UnityEditor;
using UnityEngine;
using D = GnomesDay.World.OakValleyDesign;
using Random = System.Random;

namespace GnomesDay.Editor
{
    // «Садівник» v1 for the Sleeping Oak Valley: rule-based, seeded placement of the pack-1 spruces and rocks plus the
    // existing kit understory (ferns, mushrooms, glow caps, crystals, fallen logs), drawn by OakForest with GPU
    // instancing; trunk capsules / rock hulls as collider-only objects; instanced grass and flowers (ValleyGrass);
    // the forest lake; low mist sheets in the hollows. Rules per candidate (3 m jittered grid):
    //   zone density x forest noise x altitude x slope; a clear corridor along every route, a denser wall of trees
    //   just beyond it; nothing on sites, event spots, the river bed or the lake; rocks on steep ground, river banks
    //   and the high rims. Same seed -> same forest for every player.
    public static partial class TrailBuilder
    {
        private const string KitDir = OakDir + "/Kit";

        private static Mesh KitMesh(string file, out string[] slotNames)
        {
            string fbx = $"{KitDir}/{file}.fbx";
            if (AssetImporter.GetAtPath(fbx) is ModelImporter mi && (!mi.isReadable || mi.importAnimation || mi.importCameras || mi.importLights))
            {
                mi.isReadable = true; mi.importAnimation = false; mi.importCameras = mi.importLights = false;
                mi.SaveAndReimport();
            }
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            var mf = go ? go.GetComponentInChildren<MeshFilter>() : null;
            slotNames = mf ? mf.GetComponent<MeshRenderer>().sharedMaterials.Select(m => m ? m.name : "").ToArray() : Array.Empty<string>();
            if (!mf) Debug.LogWarning("Oak kit missing: " + file);
            return mf ? mf.sharedMesh : null;
        }

        private static Material OvMat(string name, string shader, Color colour, Action<Material> setup = null)
        {
            string path = $"{OakDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, path); }
            m.shader = Shader.Find(shader);
            m.color = colour;
            m.enableInstancing = true;
            setup?.Invoke(m);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static OakForest.Proto KitProto(string name, int lods, float[] lodEnd, Dictionary<string, Material> byName, bool shadows = true)
        {
            var meshes = new List<Mesh>();
            string[] slots = null;
            for (int l = 0; l < lods; l++)
            {
                var mesh = KitMesh($"{name}_LOD{l}", out var s);
                if (l == 0) slots = s;
                meshes.Add(mesh);
            }
            return new OakForest.Proto
            {
                name = name, lods = meshes.ToArray(), lodEnd = lodEnd, shadows = shadows, shadowLodMax = 1,
                materials = slots.Select(s => byName.TryGetValue(s.Replace(" (Instance)", ""), out var m) ? m : byName.Values.First()).ToArray(),
            };
        }

        private static void DressOakValley(OakValleyField f, Transform root)
        {
            var t0 = DateTime.Now;
            AssetDatabase.Refresh();
            var bark = OvMat("OV_U_Bark", "Gnomes Day/Clay", new Color(.62f, .55f, .5f), m => { m.SetFloat("_Glossiness", .08f); m.SetFloat("_Grain", 18); });
            var needles = OvMat("OV_U_Needles", "Gnomes Day/Foliage", new Color(.62f, .70f, .62f), m =>
            {
                m.SetFloat("_Wind", .00035f); m.SetFloat("_WindSpeed", .9f); m.SetFloat("_Translucency", .22f); m.SetFloat("_Glossiness", .1f); m.SetFloat("_Grain", 6);
            });
            var rock = OvMat("OV_U_Rock", "Gnomes Day/Clay", new Color(.72f, .68f, .64f), m => { m.SetFloat("_Glossiness", .06f); m.SetFloat("_Grain", 9); });
            var moss = OvMat("OV_U_Moss", "Gnomes Day/Clay", new Color(.62f, .72f, .58f), m => { m.SetFloat("_Glossiness", .04f); m.SetFloat("_Grain", 22); });
            SurfaceLibrary.Apply(bark, "bark"); SurfaceLibrary.Apply(rock, "mossrock"); SurfaceLibrary.Apply(moss, "mossrock");
            rock.SetFloat("_TopAmount", .4f); moss.SetFloat("_TopAmount", .75f);
            var byName = new Dictionary<string, Material> { ["OV_Bark"] = bark, ["OV_Needles"] = needles, ["OV_Rock"] = rock, ["OV_Moss"] = moss };

            // ---------------------------------------------------------------- prototypes
            var protos = new List<OakForest.Proto>();
            int P(OakForest.Proto p) { protos.Add(p); return protos.Count - 1; }
            float[] treeLod = { 32f, 95f, 650f };
            int[] spruce = { P(KitProto("OV_Spruce_0", 3, treeLod, byName)), P(KitProto("OV_Spruce_1", 3, treeLod, byName)),
                P(KitProto("OV_Spruce_2", 3, treeLod, byName)), P(KitProto("OV_Spruce_3", 3, treeLod, byName)) };
            int young = P(KitProto("OV_Spruce_Young", 3, new[] { 26f, 70f, 260f }, byName));
            int dead = P(KitProto("OV_Spruce_Dead", 3, new[] { 40f, 120f, 500f }, byName));
            float[] rockLod = { 45f, 420f };
            int[] boulders = { P(KitProto("OV_Boulder_0", 2, rockLod, byName)), P(KitProto("OV_Boulder_1", 2, new[] { 30f, 220f }, byName)), P(KitProto("OV_Boulder_2", 2, rockLod, byName)) };
            int[] slabs = { P(KitProto("OV_Slab_0", 2, rockLod, byName)), P(KitProto("OV_Slab_1", 2, rockLod, byName)) };
            int[] crags = { P(KitProto("OV_Crag_0", 2, rockLod, byName)), P(KitProto("OV_Crag_1", 2, new[] { 60f, 600f }, byName)) };
            // understory from the existing kit (single LOD)
            var kit = ValleyKit();
            int KitP(string n, float end, bool shadows)
            {
                if (!kit.TryGetValue(n, out var k)) return -1;
                return P(new OakForest.Proto { name = n, lods = new[] { k.mesh }, lodEnd = new[] { end }, materials = k.materials, shadows = shadows, shadowLodMax = 0 });
            }
            int[] ferns = new[] { KitP("MV_SM_GiantFern_0", 70, false), KitP("MV_SM_GiantFern_1", 70, false), KitP("MV_SM_GiantFern_2", 70, false) }.Where(i => i >= 0).ToArray();
            int[] shrooms = new[] { KitP("MV_SM_ShroomCluster_coral_001", 90, false), KitP("MV_SM_ShroomCluster_gold_001", 90, false), KitP("MV_SM_ShroomCluster_violet_001", 90, false), KitP("MV_SM_ShelfShroom_gold_001", 90, false) }.Where(i => i >= 0).ToArray();
            int glowCap = KitP("MV_SM_GlowShroom_001", 140, false);
            int[] crystals = new[] { KitP("FB_SM_Crystals_0", 120, false), KitP("FB_SM_Crystals_1", 120, false), KitP("FB_SM_Crystals_2", 120, false) }.Where(i => i >= 0).ToArray();
            int fallen = KitP("MV_SM_FallenTree", 160, true);
            // model-pack understory (surfaced materials), instanced
            int PkP(string n, float end, bool shadows)
            {
                var (mesh, mats) = PkMesh(n);
                if (!mesh) return -1;
                return P(new OakForest.Proto { name = n, lods = new[] { mesh }, lodEnd = new[] { end }, materials = mats, shadows = shadows, shadowLodMax = 0 });
            }
            int[] bushes = new[] { PkP("PK_Bush_0", 90, false), PkP("PK_Bush_1", 90, false) }.Where(i => i >= 0).ToArray();
            int pkFern = PkP("PK_Fern", 60, false), stump = PkP("PK_Stump", 120, true), mossClump = PkP("PK_MossClump", 70, false), bigRoot = PkP("PK_BigRoot", 160, true);
            if (pkFern >= 0) ferns = ferns.Append(pkFern).Append(pkFern).ToArray();
            int[] parasols = new[] { KitP("MV_SM_Parasol_violet_001", 700, true), KitP("MV_SM_Parasol_coral_001", 700, true), KitP("MV_SM_Bell_teal_001", 500, true) }.Where(i => i >= 0).ToArray();
            float H(int p) => Mathf.Max(.05f, protos[p].lods[0] ? protos[p].lods[0].bounds.size.y : 1);

            // ---------------------------------------------------------------- placement
            var rnd = new Random(2026);
            float R() => (float)rnd.NextDouble();
            var pid = new List<int>(); var pos = new List<Vector3>(); var yaw = new List<float>(); var scl = new List<float>();
            var hash = new Dictionary<(int, int), List<Vector3>>();     // xz + radius of trunks / rocks
            bool Free(float x, float z, float r)
            {
                int ix = (int)(x / 8), iz = (int)(z / 8);
                for (int a = -1; a <= 1; a++)
                    for (int b = -1; b <= 1; b++)
                        if (hash.TryGetValue((ix + a, iz + b), out var l))
                            foreach (var q in l) if ((q.x - x) * (q.x - x) + (q.z - z) * (q.z - z) < (r + q.y) * (r + q.y)) return false;
                return true;
            }
            void Reserve(float x, float z, float r)
            {
                var k = ((int)(x / 8), (int)(z / 8));
                if (!hash.TryGetValue(k, out var l)) hash[k] = l = new List<Vector3>();
                l.Add(new Vector3(x, r, z));
            }
            var colliderCells = new Dictionary<(int, int), GameObject>();
            var colRoot = new GameObject("Forest colliders").transform; colRoot.SetParent(root, false);
            void Trunk(Vector3 p, float radius, float height)
            {
                var k = ((int)(p.x / 32), (int)(p.z / 32));
                if (!colliderCells.TryGetValue(k, out var go))
                {
                    go = new GameObject($"Trunks {k.Item1},{k.Item2}"); go.transform.SetParent(colRoot, false);
                    colliderCells[k] = go;
                }
                var cc = go.AddComponent<CapsuleCollider>();
                cc.center = p + Vector3.up * height * .5f; cc.radius = radius; cc.height = height;
            }
            var rockCols = new GameObject("Rock colliders").transform; rockCols.SetParent(root, false);
            void Add(int p, Vector3 at, float s, float ry)
            {
                pid.Add(p); pos.Add(at); scl.Add(s); yaw.Add(ry);
            }
            void RockCollider(int p, Vector3 at, float s, float ry)
            {
                var lod1 = protos[p].lods[^1];
                var go = new GameObject(protos[p].name);
                go.transform.SetParent(rockCols, false);
                go.transform.SetPositionAndRotation(at, Quaternion.Euler(0, ry, 0));
                go.transform.localScale = Vector3.one * s;
                var mc = go.AddComponent<MeshCollider>(); mc.sharedMesh = lod1; mc.convex = true;
                go.layer = WorldMap.GroundLayer;
            }
            // event spots and sites stay clear
            var clear = D.Events.Select(e => new Vector3(e.x, 9f, e.z)).Concat(D.Sites.Select(s => new Vector3(s.c.x, s.inner + 4f, s.c.y)))
                .Concat(buildingClear).Concat(Glades.Select(g => new Vector3(g.c.x, g.r * .8f, g.c.y))).Concat(new[] { new Vector3(D.Lake.x, D.LakeR + 3, D.Lake.y), new Vector3(D.Notch.x, 14, D.Notch.y), new Vector3(D.CaveHall.x, 0, D.CaveHall.y) }).ToList();
            bool Clear(float x, float z) { foreach (var c in clear) if ((c.x - x) * (c.x - x) + (c.z - z) * (c.z - z) < c.y * c.y) return false; return true; }
            int trees = 0, rocks = 0, under = 0;
            const float step = 3f;
            int N = OakValleyField.N;
            for (float gz = 2; gz < D.Size - 2; gz += step)
                for (float gx = 2; gx < D.Size - 2; gx += step)
                {
                    float x = gx + (R() - .5f) * step, z = gz + (R() - .5f) * step;
                    int gi = OakValleyField.Idx(x, z);
                    float h = f.At(x, z);
                    Vector3 n = f.Normal(x, z);
                    float slope = Mathf.Acos(Mathf.Clamp(n.y, -1, 1)) * Mathf.Rad2Deg;
                    float route = f.routeDist[gi];
                    float river = f.riverDist[gi];
                    if (river < D.RiverHalfWidth + 1.5f || !Clear(x, z)) continue;
                    bool inCave = false;
                    for (int c = 0; c < D.Caves.Length && !inCave; c++) inCave = D.Nearest(D.CaveXYZ(c), x, z).d < D.CaveHalfWidth + 2.5f;
                    if (inCave) continue;
                    int zone = D.ZoneAt(x, z);
                    float zoneD = zone switch { 2 => 1f, 5 => .85f, 7 => .55f, 1 => .55f, 3 => .65f, 4 => .14f, 6 => .3f, 8 => .25f, _ => .4f };
                    float forestNoise = Mathf.Clamp01((Fbm(x * .009f + 90, z * .009f + 50, 3) - .36f) * 3.2f);
                    float groves = zone == 4 ? Mathf.Clamp01((Fbm(x * .02f + 7, z * .02f + 1, 2) - .58f) * 6f) * .8f : 0;
                    // clumps and clearings (style guide: groups, not an even scatter)
                    float clump = D.S(.36f, .62f, Fbm(x * .022f + 31, z * .022f + 17, 3));
                    float dens = Mathf.Max(zoneD * forestNoise * Mathf.Lerp(.25f, 1.25f, clump), groves);
                    dens *= D.S(530, 440, h) * D.S(40, 28, slope);
                    if (route < 4.2f) dens = 0;
                    else if (route < 14f) dens = Mathf.Min(1.15f, dens * 1.35f + .1f);
                    float pick = R();
                    // ---- trees
                    if (pick < dens * .5f)
                    {
                        int p; float s;
                        float edge = route < 14f ? 1 : 0;
                        float kind = R();
                        if (kind < .06f) { p = dead; s = Mathf.Lerp(.7f, 1.15f, R()); }
                        else if (kind < .2f + edge * .15f || dens < .3f && kind < .45f) { p = young; s = Mathf.Lerp(.6f, 1.4f, R()); }
                        else { p = spruce[rnd.Next(spruce.Length)]; s = Mathf.Lerp(.72f, 1.18f, R()); }
                        float rad = H(p) * s * .05f + .8f;
                        if (!Free(x, z, rad)) continue;
                        Reserve(x, z, rad);
                        Add(p, new Vector3(x, h - .25f, z), s, R() * 360f);
                        Trunk(new Vector3(x, h - .3f, z), Mathf.Max(.18f, H(p) * s * .022f), H(p) * s * .55f);
                        trees++;
                        // understory beneath
                        if (ferns.Length > 0 && R() < .5f && dens > .45f)
                        {
                            float a = R() * Mathf.PI * 2, r = rad + 1.2f + R() * 2f;
                            float fx = x + Mathf.Cos(a) * r, fz = z + Mathf.Sin(a) * r;
                            if (f.routeDist[OakValleyField.Idx(fx, fz)] > 3.5f)
                            {
                                int fp = ferns[rnd.Next(ferns.Length)];
                                Add(fp, new Vector3(fx, f.At(fx, fz) - .05f, fz), Mathf.Lerp(1.4f, 2.8f, R()) / H(fp), R() * 360f); under++;
                            }
                        }
                        continue;
                    }
                    // ---- rocks: steep ground, river banks, rims, scattered in forests and meadows
                    float rockP = slope > 48 ? 0f : slope > 30 ? .03f : river < 16 ? .06f : h > 470 ? .012f : dens > .4f ? .012f : .006f;
                    if (pick < dens * .5f + rockP)
                    {
                        int p = slope > 34 || h > 470 ? crags[rnd.Next(crags.Length)] : river < 16 && R() < .5f ? slabs[rnd.Next(slabs.Length)] : boulders[rnd.Next(boulders.Length)];
                        float s = Mathf.Lerp(.6f, 1.5f, R() * R());
                        float rad = protos[p].lods[0].bounds.extents.magnitude * s * .6f;
                        if (route < 3.5f + rad || !Free(x, z, rad)) continue;
                        Reserve(x, z, rad);
                        float ry = R() * 360f;
                        // sink by the slope so the downhill side never floats
                        float sink = protos[p].lods[0].bounds.size.y * s * (.12f + .45f * Mathf.Clamp01(slope / 45f));
                        var at = new Vector3(x, h - sink, z);
                        Add(p, at, s, ry);
                        if (s * protos[p].lods[0].bounds.size.y > .6f) RockCollider(p, at, s, ry);
                        rocks++;
                        continue;
                    }
                    // ---- forest floor magic: mushrooms, glow caps (more in the dark forest and the massif), fallen logs
                    if (dens > .25f && route > 3.5f)
                    {
                        float q = R();
                        if (q > .9f && bushes.Length > 0) { int p = bushes[rnd.Next(bushes.Length)]; Add(p, new Vector3(x, h - .1f, z), .8f + R() * .9f, R() * 360f); under++; continue; }
                        if (q > .86f && mossClump >= 0) { Add(mossClump, new Vector3(x, h - .05f, z), .8f + R() * 1.2f, R() * 360f); under++; continue; }
                        if (q > .845f && stump >= 0 && Free(x, z, 1.2f)) { float ss = .8f + R() * .7f; Add(stump, new Vector3(x, h - .1f, z), ss, R() * 360f); Trunk(new Vector3(x, h - .1f, z), .55f * ss, .7f * ss); Reserve(x, z, 1.2f); under++; continue; }
                        if (q > .84f && bigRoot >= 0 && Free(x, z, 3f) && slope < 25) { Add(bigRoot, new Vector3(x, h - .3f, z), 1f + R() * .6f, R() * 360f); Reserve(x, z, 3f); under++; continue; }
                        if (q < .035f && shrooms.Length > 0) { int p = shrooms[rnd.Next(shrooms.Length)]; Add(p, new Vector3(x, h - .05f, z), Mathf.Lerp(.9f, 2.2f, R()) / H(p), R() * 360f); under++; }
                        else if (q < .06f && glowCap >= 0) { Add(glowCap, new Vector3(x, h - .05f, z), Mathf.Lerp(.8f, 1.8f, R()) / H(glowCap), R() * 360f); under++; }
                        else if (q < .066f && fallen >= 0 && Free(x, z, 3f) && slope < 18)
                        {
                            float ry = R() * 360f, s = Mathf.Lerp(1f, 1.5f, R()) / H(fallen);
                            var at = new Vector3(x, h - .1f, z);
                            Add(fallen, at, s, ry);
                            var go = new GameObject("Fallen log"); go.transform.SetParent(rockCols, false);
                            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0, ry, 0)); go.transform.localScale = Vector3.one * s;
                            go.AddComponent<MeshCollider>().sharedMesh = kit["MV_SM_FallenTree"].mesh;
                            Reserve(x, z, 3f); under++;
                        }
                    }
                    else if (zone == 4 && groves > .3f && parasols.Length > 0 && R() < .012f && Free(x, z, 5f) && route > 10)
                    {
                        // giant magic mushrooms in the meadow groves
                        int p = parasols[rnd.Next(parasols.Length)];
                        float s = Mathf.Lerp(6f, 14f, R()) / H(p);
                        Add(p, new Vector3(x, h - .3f, z), s, R() * 360f);
                        Trunk(new Vector3(x, h - .3f, z), .6f * s * H(p) * .04f + .3f, H(p) * s * .6f);
                        Reserve(x, z, 5f); under++;
                    }
                }
            // crystals along the caves (the crystal caves glow)
            for (int c = 0; c < D.Caves.Length; c++)
            {
                var pts = D.CaveXYZ(c);
                for (int s = 0; s < pts.Length - 1; s++)
                {
                    Vector3 a = pts[s], b = pts[s + 1];
                    float len = Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
                    Vector3 dir = new Vector3(b.x - a.x, 0, b.z - a.z).normalized, side = Vector3.Cross(Vector3.up, dir);
                    for (float d = 2; d < len; d += 5f)
                    {
                        if (crystals.Length == 0) break;
                        Vector3 p = Vector3.Lerp(a, b, d / len) + side * (R() < .5f ? -1 : 1) * (D.CaveHalfWidth - .3f);
                        int cp = crystals[rnd.Next(crystals.Length)];
                        Add(cp, new Vector3(p.x, f.At(p.x, p.z) - .05f, p.z), Mathf.Lerp(.8f, 2.2f, R()) / H(cp), R() * 360f);
                        under++;
                    }
                }
            }
            var forest = new GameObject("Oak valley forest (instanced)").AddComponent<OakForest>();
            forest.transform.SetParent(root, false);
            forest.protos = protos.ToArray();
            forest.proto = pid.ToArray(); forest.position = pos.ToArray(); forest.yaw = yaw.ToArray(); forest.scale = scl.ToArray();
            forest.size = D.Size;

            // ---------------------------------------------------------------- grass and flowers (instanced, wind)
            var grassField = new GameObject("Valley grass (instanced)").AddComponent<ValleyGrass>();
            grassField.transform.SetParent(root, false);
            KitPiece[] G(params string[] names) => names.Where(kit.ContainsKey).Select(k => kit[k]).ToArray();
            var gp = G("MV_SM_GrassClump_0", "MV_SM_GrassClump_1", "MV_SM_GrassClump_2", "MV_SM_GrassClump_3");
            var fp2 = G("MV_SM_Flowers_bell", "MV_SM_Flowers_daisy", "MV_SM_Flowers_star", "MV_SM_Flowers_butter");
            grassField.grassMeshes = gp.Select(k => k.mesh).ToArray(); grassField.grassHeights = gp.Select(k => k.height).ToArray();
            grassField.flowerMeshes = fp2.Select(k => k.mesh).ToArray(); grassField.flowerHeights = fp2.Select(k => k.height).ToArray();
            grassField.grassMaterial = gp.Length > 0 ? OakGrassTint(gp[0].materials[0], "OV_Grass", new Color(.52f, .58f, .38f)) : null;
            grassField.flowerMaterial = fp2.Length > 0 ? fp2[0].materials[0] : null;
            grassField.radius = 42f; grassField.grassDensity = .75f; grassField.flowerDensity = .1f; grassField.grassSize = .62f;

            // ---------------------------------------------------------------- lake water + low mist
            var lb = new WMesh.Builder();
            int c0 = lb.Add(new Vector3(D.Lake.x, f.lakeLevel, D.Lake.y), Color.white);
            for (int k = 0; k < 48; k++)
            {
                float a = k * Mathf.PI * 2 / 48;
                lb.Add(new Vector3(D.Lake.x + Mathf.Cos(a) * (D.LakeR + 12), f.lakeLevel, D.Lake.y + Mathf.Sin(a) * (D.LakeR + 12)), Color.white);
            }
            for (int k = 0; k < 48; k++) lb.Tri(c0, c0 + 1 + (k + 1) % 48, c0 + 1 + k);
            var lake = new GameObject("Смерекове озеро (water)");
            lake.transform.SetParent(root, false);
            lake.AddComponent<MeshFilter>().sharedMesh = OvMesh(lb, "Oak_Lake");
            var lakeMat = OvMat("OV_LakeWater", "Gnomes Day/Water", Color.white, m => { if (m.HasProperty("_Flow")) m.SetVector("_Flow", new Vector4(.05f, .02f, 0, 0)); });
            lake.AddComponent<MeshRenderer>().sharedMaterial = lakeMat;
            int sheets = MistSheets(f, root);
            Debug.Log($"Oak valley dressing: {trees} spruces, {rocks} rocks, {under} understory (ferns, mushrooms, glow caps, crystals, logs), " +
                      $"{pos.Count} instances in {protos.Count} prototypes, {colliderCells.Count} trunk-collider cells, {sheets} mist sheets, {(DateTime.Now - t0).TotalSeconds:F0} s");
        }

        // flat, slowly flowing mist sheets in the hollows (forest floor, river, lake, under the escarpment)
        private static int MistSheets(OakValleyField f, Transform root)
        {
            var mat = OvMat("OV_LowMist", "Gnomes Day/MagicMist", new Color(.72f, .80f, .92f, .42f), m =>
            {
                m.SetColor("_Glow", new Color(.62f, .55f, .85f, 1)); m.SetFloat("_Scale", .03f); m.SetFloat("_Speed", .012f); m.SetFloat("_Soft", 5f);
            });
            var b = new WMesh.Builder();
            int count = 0;
            var rnd = new Random(5);
            for (float z = 40; z < D.Size - 40; z += 70)
                for (float x = 40; x < D.Size - 40; x += 70)
                {
                    float px = x + (float)(rnd.NextDouble() - .5) * 30, pz = z + (float)(rnd.NextDouble() - .5) * 30;
                    int zone = D.ZoneAt(px, pz);
                    float h = f.At(px, pz);
                    // the mist lies low: forest, river, lake hollows, and the foot of the escarpment
                    bool low = zone is 2 or 3 || f.riverDist[OakValleyField.Idx(px, pz)] < 60 || Vector2.Distance(new Vector2(px, pz), D.Lake) < 90;
                    if (!low || h > 330) continue;
                    // the mist lies in hollows and over water, never on the path itself
                    if (f.routeDist[OakValleyField.Idx(px, pz)] < 30f) continue;
                    // sheet height: a little above the lowest ground around
                    float lowest = h;
                    for (int k = 0; k < 8; k++) { float a = k * Mathf.PI / 4; lowest = Mathf.Min(lowest, f.At(px + Mathf.Cos(a) * 40, pz + Mathf.Sin(a) * 40)); }
                    float y = lowest + .9f + (float)rnd.NextDouble() * .8f;   // below the gnome's eyes: never a ceiling
                    for (int layer = 0; layer < 2; layer++)
                    {
                        float yy = y + layer * 1.6f, half = 52 + layer * 10;
                        int i0 = b.Add(new Vector3(px - half, yy, pz - half), Color.white);
                        b.Add(new Vector3(px + half, yy, pz - half), Color.white);
                        b.Add(new Vector3(px + half, yy, pz + half), Color.white);
                        b.Add(new Vector3(px - half, yy, pz + half), Color.white);
                        b.Quad(i0, i0 + 3, i0 + 2, i0 + 1);
                        count++;
                    }
                }
            var go = WMesh.Object("Low mist (hollows)", OvMesh(b, "Oak_Mist"), mat, root, false);
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return count;
        }
    }
}
