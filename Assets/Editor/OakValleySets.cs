using System.Collections.Generic;
using System.Linq;
using GnomesDay.World;
using UnityEditor;
using UnityEngine;
using D = GnomesDay.World.OakValleyDesign;

namespace GnomesDay.Editor
{
    // Hand-made dressing sets of the Sleeping Oak Valley from the Blender model pack (Assets/ModelPack), re-surfaced with
    // the storybook-realism textures (SurfaceLibrary: bark, wood, stone + moss, canvas, iron): rest camps (tent, fire,
    // lantern, barrel, crates, sacks, banner, log seats), the ford's stepping stones, ruins arches / stairs / roots,
    // magic glades of glowing mushrooms, viewpoint railings. Fire and lanterns flicker, lanterns and banners swing.
    public static partial class TrailBuilder
    {
        private static Dictionary<string, Material> pkMats;
        private static readonly List<(Vector3 p, Color c, float size)> glowSpots = new();

        // surfaced copies of the pack's family materials (the originals stay untouched)
        private static Material PkMat(Material src)
        {
            if (!src) return src;
            pkMats ??= new Dictionary<string, Material>();
            string name = src.name.Replace(" (Instance)", "");
            if (pkMats.TryGetValue(name, out var m)) return m;
            string path = $"{OakDir}/OV_{name}.mat";
            m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(src); AssetDatabase.CreateAsset(m, path); }
            m.CopyPropertiesFromMaterial(src); m.shader = src.shader;
            string key = name switch
            {
                "PK_Wood" => "wood", "PK_Stone" => "mossrock", "PK_Fabric" => "canvas", "PK_Metal" => "iron", "PK_Mushroom" => "mushroom",
                _ => null,
            };
            if (key != null) SurfaceLibrary.Apply(m, key);
            if (name == "PK_Foliage") { m.shader = Shader.Find("Gnomes Day/Foliage"); m.SetFloat("_Wind", .06f); m.SetFloat("_Translucency", .3f); m.color = new Color(.40f, .48f, .27f); }
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return pkMats[name] = m;
        }

        private static GameObject PK(string name, Transform parent, Vector3 pos, float yaw, float scale = 1f, bool collide = true)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/ModelPack/Prefabs/{name}.prefab");
            if (!prefab) { Debug.LogWarning("Model pack missing: " + name); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            go.transform.localScale = Vector3.one * scale;
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
            {
                r.sharedMaterials = r.sharedMaterials.Select(PkMat).ToArray();
                if (collide && !r.GetComponent<Collider>()) r.gameObject.AddComponent<MeshCollider>().sharedMesh = r.GetComponent<MeshFilter>().sharedMesh;
            }
            if (!collide) foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            return go;
        }

        // the pack mesh (single part) and its surfaced materials, for the instanced forest
        private static (Mesh mesh, Material[] mats) PkMesh(string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/ModelPack/Prefabs/{name}.prefab");
            var mf = prefab ? prefab.GetComponentInChildren<MeshFilter>() : null;
            if (!mf) return (null, null);
            return (mf.sharedMesh, mf.GetComponent<MeshRenderer>().sharedMaterials.Select(PkMat).ToArray());
        }

        private static Light PointLight(Transform parent, Vector3 at, Color c, float range, float intensity)
        {
            var l = new GameObject("Light").AddComponent<Light>();
            l.transform.SetParent(parent, false); l.transform.position = at;
            l.type = LightType.Point; l.color = c; l.range = range; l.intensity = intensity; l.shadows = LightShadows.None;
            return l;
        }

        // ---------------------------------------------------------------- rest camp
        private static void OakCamp(OakValleyField f, Transform parent, Vector3 c, Vector3 dir, int seed)
        {
            var rnd = new System.Random(seed * 31 + 7);
            float R() => (float)rnd.NextDouble();
            var camp = new GameObject("Rest camp").transform; camp.SetParent(parent, false); camp.position = c;
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            Vector3 G(Vector3 p) => new(p.x, f.At(p.x, p.z), p.z);
            float yaw = Quaternion.LookRotation(dir).eulerAngles.y;
            // fire in the middle, tent behind, seats around
            var fire = PK("PK_Campfire", camp, G(c), R() * 360);
            var flame = new WMesh.Builder();
            WMesh.Blob(flame, Vector3.zero, new Vector3(.2f, .42f, .2f), new Color(1, .5f, .12f), new Color(1, .9f, .5f), .45f, seed, 2);
            var fl = WMesh.Object("Flame", OvMesh(flame, "Oak_CampFlame"), ovGlow, camp, false);
            fl.transform.position = G(c) + Vector3.up * .45f;
            var fireLight = PointLight(camp, G(c) + Vector3.up * .9f, new Color(1, .58f, .25f), 11, 2.4f);
            var fk = camp.gameObject.AddComponent<OakFlicker>(); fk.lightSource = fireLight; fk.flame = fl.transform; fk.baseIntensity = 2.4f;
            glowSpots.Add((G(c) + Vector3.up * .6f, new Color(1, .55f, .2f), 1.2f));
            PK("PK_Tent", camp, G(c + side * 3.6f + dir * 1.2f), yaw - 90 + (R() - .5f) * 25);
            PK("PK_LogStep", camp, G(c - side * 1.9f), yaw + 90 + (R() - .5f) * 20);
            PK("PK_LogStep", camp, G(c + dir * 1.9f + side * .4f), yaw + (R() - .5f) * 20);
            PK("PK_Barrel", camp, G(c - side * 3f + dir * 2.4f), R() * 360);
            PK("PK_Crate", camp, G(c - side * 3.6f + dir * 1.3f), R() * 360);
            PK("PK_Crate", camp, G(c - side * 3.5f + dir * 1.4f) + Vector3.up * .66f, R() * 360);
            PK("PK_Sacks", camp, G(c + side * 1.6f + dir * 3.2f), R() * 360);
            var post = PK("PK_LanternPost", camp, G(c - dir * 2.6f + side * 2.2f), yaw + 180);
            if (post)
            {
                var ll = PointLight(post.transform, post.transform.position + Vector3.up * 2.3f + post.transform.right * .5f, new Color(1, .75f, .42f), 8, 1.4f);
                var lk = post.AddComponent<OakFlicker>(); lk.lightSource = ll; lk.baseIntensity = 1.4f; lk.flicker = .15f; lk.speed = 3;
                glowSpots.Add((ll.transform.position, new Color(1, .75f, .4f), .8f));
            }
            var banner = PK("PK_Banner", camp, G(c + side * 5.3f - dir * .5f) + Vector3.up * .0f, yaw + 90, 1f, false);
            if (banner) { var bk = banner.AddComponent<OakFlicker>(); bk.swing = banner.transform; bk.swingDegrees = 3; }
            var box = camp.gameObject.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = new Vector3(14, 5, 14); box.center = Vector3.up * 2f;
            camp.gameObject.AddComponent<WorldCheckpoint>().label = parent.name.Replace("Event: ", "");
        }

        // ---------------------------------------------------------------- ford: a line of stepping stones beside the path
        private static void FordStones(OakValleyField f, Transform parent, Vector3 c, Vector3 dir, Vector3 side, float width)
        {
            var rnd = new System.Random(3);
            for (int i = -6; i <= 6; i++)
            {
                Vector3 p = c + dir * (i * 1.35f) + side * (width * .5f + 1.4f + ((float)rnd.NextDouble() - .5f) * .5f);
                float water = D.Nearest(D.River, p.x, p.z).y;
                float bed = f.At(p.x, p.z);
                var s = PK(i % 2 == 0 ? "PK_SteppingStone_0" : "PK_SteppingStone_1", parent, new Vector3(p.x, Mathf.Max(bed, water - .12f), p.z), (float)rnd.NextDouble() * 360, 1.2f);
            }
        }

        // ---------------------------------------------------------------- ruins: arches, stairs, roots, moss
        private static void RuinsDressing(OakValleyField f, Transform root)
        {
            var ruins = new GameObject("Ruins dressing").transform; ruins.SetParent(root, false);
            Vector3 c = new(D.RuinsPlaza.x, 0, D.RuinsPlaza.z);
            Vector3 G(Vector3 p) => new(p.x, f.At(p.x, p.z), p.z);
            var rnd = new System.Random(19);
            float R() => (float)rnd.NextDouble();
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI * 2 / 6 + .3f;
                Vector3 p = c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (D.RuinsR + 4);
                PK("PK_RuinArch", ruins, G(p) - Vector3.up * .2f, -a * Mathf.Rad2Deg + 90, 1.25f + R() * .35f);
            }
            for (int i = 0; i < 10; i++)
            {
                float a = R() * Mathf.PI * 2, r = D.RuinsR * (.4f + R() * .8f);
                Vector3 p = c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r;
                PK(R() < .5f ? "PK_MossClump" : "PK_Boulder_" + rnd.Next(3), ruins, G(p), R() * 360, .8f + R() * .8f, R() > .5f);
            }
            for (int i = 0; i < 4; i++)
            {
                float a = i * 1.6f + .7f;
                Vector3 p = c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (D.RuinsR + 9);
                PK("PK_BigRoot", ruins, G(p) - Vector3.up * .3f, -a * Mathf.Rad2Deg, 1.4f);
            }
            // stairs climbing the lookout tower's base
            Vector3 t = new(930, 0, 1066);
            for (int i = 0; i < 3; i++) PK("PK_Stairs", ruins, G(t + new Vector3(-4.2f - i * 1.6f, 0, 0)) + Vector3.up * (0 - i * .2f), 90, 1.4f);
            PK("PK_TorchStand", ruins, G(c + new Vector3(3, 0, -3)), 0);
            PK("PK_TorchStand", ruins, G(c + new Vector3(-3, 0, 3)), 0);
            glowSpots.Add((G(c + new Vector3(3, 0, -3)) + Vector3.up * 1.4f, new Color(1, .6f, .3f), .8f));
            glowSpots.Add((G(c + new Vector3(-3, 0, 3)) + Vector3.up * 1.4f, new Color(1, .6f, .3f), .8f));
        }

        // ---------------------------------------------------------------- magic glades: glowing mushrooms, red caps, moss
        public static readonly (Vector2 c, float r)[] Glades =
        {
            (new(452, 540), 16), (new(300, 390), 12), (new(1180, 560), 18), (new(702, 790), 8), (new(520, 1115), 10),
            (new(640, 470), 12), (new(1250, 850), 14), (new(830, 1150), 12), (new(470, 930), 9),
        };

        private static void MagicGlades(OakValleyField f, Transform root)
        {
            var parent = new GameObject("Magic glades").transform; parent.SetParent(root, false);
            var rnd = new System.Random(44);
            float R() => (float)rnd.NextDouble();
            foreach (var (c, r) in Glades)
            {
                var g = new GameObject($"Glade {c}").transform; g.SetParent(parent, false);
                int n = Mathf.RoundToInt(r * 1.6f);
                for (int i = 0; i < n; i++)
                {
                    float a = R() * Mathf.PI * 2, d = Mathf.Sqrt(R()) * r;
                    Vector3 p = new(c.x + Mathf.Cos(a) * d, 0, c.y + Mathf.Sin(a) * d);
                    if (f.routeDist[OakValleyField.Idx(p.x, p.z)] < 3.5f) continue;
                    p.y = f.At(p.x, p.z);
                    bool glow = R() < .6f;
                    float s = glow ? .6f + R() * R() * 3.2f : .7f + R() * 1.6f;
                    PK(glow ? "PK_GlowShroom" : "PK_RedShroom", g, p, R() * 360, s, s > 1.6f);
                    if (glow && s > 1.2f) glowSpots.Add((p + Vector3.up * 1.4f * s, R() < .5f ? new Color(.45f, .75f, 1f) : new Color(.75f, .5f, 1f), .7f + s * .3f));
                }
                for (int i = 0; i < 5; i++)
                {
                    float a = R() * Mathf.PI * 2, d = R() * r;
                    Vector3 p = new(c.x + Mathf.Cos(a) * d, 0, c.y + Mathf.Sin(a) * d); p.y = f.At(p.x, p.z);
                    PK("PK_MossClump", g, p, R() * 360, 1 + R(), false);
                }
            }
        }

        // ---------------------------------------------------------------- viewpoint railings + signposts
        private static void Viewpoints(OakValleyField f, Transform root)
        {
            var parent = new GameObject("Viewpoints").transform; parent.SetParent(root, false);
            foreach (var e in D.Events.Where(e => e.kind == D.Obstacle.Viewpoint))
            {
                var (dir, width) = RouteDirAt(e.x, e.z, e.routes);
                Vector3 side = Vector3.Cross(Vector3.up, dir);
                Vector3 c = new(e.x, 0, e.z);
                Vector3 G(Vector3 p) => new(p.x, f.At(p.x, p.z), p.z);
                Vector3 a = c + side * (width * .5f + 2.5f) - dir * 3f;
                for (int i = 0; i < 4; i++)
                {
                    Vector3 p = a + dir * (i * 2f);
                    PK("PK_FencePost", parent, G(p), 0);
                    if (i < 3)
                    {
                        Vector3 q = a + dir * (i * 2f + 1f);
                        var rail = PK("PK_FenceRail", parent, G(q) + Vector3.up * 1.0f, Quaternion.LookRotation(Vector3.Cross(dir, Vector3.up)).eulerAngles.y + 90);
                    }
                }
                PK("PK_Signpost", parent, G(c + side * (width * .5f + 1.2f) + dir * 2f), Quaternion.LookRotation(-dir).eulerAngles.y);
            }
        }

        // warm way-lights along every route (style guide: warm route, cool depth; colour with a job)
        private static void RouteLanterns(OakValleyField f, Transform root)
        {
            var parent = new GameObject("Route lanterns").transform; parent.SetParent(root, false);
            int n = 0;
            foreach (var r in D.Routes)
            {
                var pts = D.RoutePoints(r);
                float walked = 0, next = 60f;
                for (int s = 0; s < pts.Length - 1; s++)
                {
                    Vector3 a = pts[s], b = pts[s + 1];
                    if (r.nodes[s + 1].kind is D.Kind.Cave or D.Kind.Climb or D.Kind.Bridge) { walked += Vector3.Distance(a, b); next = walked + 40f; continue; }
                    Vector3 dir = new Vector3(b.x - a.x, 0, b.z - a.z); float len = dir.magnitude; dir /= Mathf.Max(.01f, len);
                    Vector3 side = Vector3.Cross(Vector3.up, dir);
                    while (next < walked + len)
                    {
                        Vector3 p = Vector3.Lerp(a, b, (next - walked) / len) - side * (r.width * .5f + 1.1f);
                        next += 130f;
                        if (D.Events.Any(e => (e.x - p.x) * (e.x - p.x) + (e.z - p.z) * (e.z - p.z) < 64)) continue;
                        p.y = f.At(p.x, p.z);
                        var post = PK("PK_LanternPost", parent, p, Quaternion.LookRotation(side).eulerAngles.y);
                        if (!post) continue;
                        var l = PointLight(post.transform, post.transform.position + Vector3.up * 2.3f + post.transform.right * .5f, new Color(1, .72f, .38f), 9, 1.3f);
                        var k = post.AddComponent<OakFlicker>(); k.lightSource = l; k.baseIntensity = 1.3f; k.flicker = .12f; k.speed = 3;
                        glowSpots.Add((l.transform.position, new Color(1, .72f, .38f), .8f));
                        n++;
                    }
                    walked += len;
                }
            }
            Debug.Log($"Oak valley route lanterns: {n}");
        }

        private static void GlowSpotsComponent(Transform root)
        {
            var gl = new GameObject("Glow lights (pooled)").AddComponent<GlowLights>();
            gl.transform.SetParent(root, false);
            gl.spots = glowSpots.Select(s => s.p).ToArray();
            gl.colors = glowSpots.Select(s => s.c).ToArray();
            gl.sizes = glowSpots.Select(s => s.size).ToArray();
            gl.moteMaterial = FxMaterial("Map_FX_Mote", "Gnomes Day/Mote", null);
            gl.maxLights = 8; gl.reach = 40f;
        }
    }
}
