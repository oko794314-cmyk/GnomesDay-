using System.Collections.Generic;
using System.Linq;
using GnomesDay.World;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace GnomesDay.Editor
{
    // Gameplay content of the Mushroom Valley (stage 3): the Great Oak with its sky beacon and the goal, the living
    // golden acorn at the start camp, four abandoned camps (respawn points, gear: rope coils and chanterelles), ropes
    // already hung on cliff bands, and the rope placer on the player. Sites are flattened in VH (see ValleySites).
    public static partial class TrailBuilder
    {
        private static readonly Vector2 OakSite = new(560f, 800f);
        private static readonly (Vector2 at, string name)[] AbandonedCamps =
        {
            (new Vector2(250f, 380f), "Табір Ліхтарників"),
            (new Vector2(690f, 300f), "Табір Пасічника"),
            (new Vector2(215f, 640f), "Табір Мандрівців"),
            (new Vector2(650f, 600f), "Табір Грибників"),
        };

        // flattened building sites: (centre, inner radius, outer radius)
        private static IEnumerable<(Vector2 c, float inner, float outer)> ValleySites()
        {
            yield return (OakSite, 20f, 44f);
            foreach (var (at, _) in AbandonedCamps) yield return (at, 9f, 22f);
        }

        private static bool NearSite(float x, float z, float pad)
        {
            foreach (var (c, inner, _) in ValleySites())
                if (Vector2.Distance(c, new Vector2(x, z)) < inner + pad) return true;
            return Vector2.Distance(Camp, new Vector2(x, z)) < 16f + pad;
        }

        private static Dictionary<Vector2, float> siteHeights;

        private static float FlattenSites(float x, float z, float h)
        {
            siteHeights ??= new Dictionary<Vector2, float>();
            foreach (var (c, inner, outer) in ValleySites())
            {
                float d = Vector2.Distance(c, new Vector2(x, z));
                if (d >= outer) continue;
                if (!siteHeights.TryGetValue(c, out float target)) siteHeights[c] = target = VHCore(c.x, c.y);
                h = Mathf.Lerp(h, target, Mathf.SmoothStep(1, 0, Mathf.InverseLerp(inner, outer, d)));
            }
            return h;
        }

        private static Material BeamMaterial(string name, Color colour, float fade)
        {
            string path = $"{ValleyDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find("Gnomes Day/Beam")); AssetDatabase.CreateAsset(m, path); }
            m.shader = Shader.Find("Gnomes Day/Beam");
            m.SetColor("_Color", colour);
            m.SetFloat("_Fade", fade);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material ClayAt(string name, Color colour, float smooth, Color glow)
        {
            string path = $"{ValleyDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find("Gnomes Day/Clay")); AssetDatabase.CreateAsset(m, path); }
            m.shader = Shader.Find("Gnomes Day/Clay");
            m.color = colour; m.SetFloat("_Glossiness", smooth); m.SetFloat("_Grain", 40); m.SetColor("_Glow", glow);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        // ---------------------------------------------------------------- Great Oak + golden acorn
        private static GreatOakGoal BuildOakAndAcorn(Transform root, Dictionary<string, KitPiece> kit, out GoldenAcorn acorn)
        {
            acorn = null;
            var oak = new GameObject("Great Oak").transform;
            oak.SetParent(root, false);
            float y = VH(OakSite.x, OakSite.y);
            oak.position = new Vector3(OakSite.x, y, OakSite.y);
            const float height = 58f;
            if (kit.TryGetValue("MV_SM_BroadTree_0_crv_001", out var tree))
            {
                var body = new GameObject("Great Oak / tree");
                body.transform.SetParent(oak, false);
                body.transform.localPosition = Vector3.down * .8f;
                body.transform.localScale = Vector3.one * (height / tree.height);
                body.AddComponent<MeshFilter>().sharedMesh = tree.mesh;
                // the canopy glows faintly gold: the oak is waiting for its acorn
                body.AddComponent<MeshRenderer>().sharedMaterials = tree.materials.Select(m =>
                {
                    if (!m || !m.name.ToLowerInvariant().Contains("leaves")) return m;
                    var v = ClayLike(m, "MV_GreatOak_Leaves");
                    v.SetColor("_Color", new Color(.46f, .60f, .28f));
                    v.SetColor("_Glow", new Color(.10f, .08f, .02f));
                    return v;
                }).ToArray();
                body.AddComponent<MeshCollider>().sharedMesh = tree.mesh;
            }
            var goal = oak.gameObject.AddComponent<GreatOakGoal>();
            goal.top = height;
            goal.beamMaterial = BeamMaterial("MV_Beam_Sky", new Color(1.0f, 1.05f, 1.2f, .32f), .9f);

            // the acorn waits at the start camp, on a stump by the fire
            var mb = new WMesh.Builder();
            WMesh.Blob(mb, new Vector3(0, .16f, 0), new Vector3(.13f, .17f, .13f), new Color(1f, .74f, .26f), new Color(.98f, .58f, .16f), .03f, 7, 3);
            WMesh.Cap(mb, new Vector3(0, .27f, 0), .155f, .06f, .05f, new Color(.56f, .37f, .18f), new Color(.46f, .30f, .15f), new Color(.36f, .24f, .12f), 4, 20);
            WMesh.Tube(mb, new[] { new Vector3(0, .32f, 0), new Vector3(.01f, .38f, .01f), new Vector3(.03f, .41f, 0) }, new[] { .018f, .014f, .01f }, new Color(.4f, .27f, .13f), 6);
            var mesh = Store(mb.Build("Valley_GoldenAcorn"));
            Vector2 at = Camp + new Vector2(2.4f, 3.2f);
            var go = new GameObject("Golden acorn");
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(at.x, VH(at.x, at.y) + .35f, at.y);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = ClayAt("MV_GoldenAcorn", Color.white, .5f, new Color(.42f, .26f, .05f));
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 1.2f; rb.interpolation = RigidbodyInterpolation.Interpolate; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var col = go.AddComponent<CapsuleCollider>(); col.center = Vector3.up * .2f; col.radius = .14f; col.height = .42f;
            var item = go.AddComponent<ForageItem>(); item.label = "Золотий жолудь"; item.kind = ForageItem.Kind.Acorn; item.gripHeight = .14f;
            acorn = go.AddComponent<GoldenAcorn>();
            acorn.oak = oak;
            acorn.beamMaterial = BeamMaterial("MV_Beam_Acorn", new Color(1.6f, 1.05f, .35f, .55f), 1.3f);
            goal.acorn = acorn;
            return goal;
        }

        private static Material ClayLike(Material source, string name)
        {
            string path = $"{ValleyDir}/{name}.mat";
            var v = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!v) { v = new Material(source); AssetDatabase.CreateAsset(v, path); }
            v.CopyPropertiesFromMaterial(source);
            v.shader = source.shader;
            EditorUtility.SetDirty(v);
            return v;
        }

        // ---------------------------------------------------------------- items
        private static Mesh coilMesh, shroomMesh;

        private static ForageItem GearItem(Transform parent, string id, string label, ForageItem.Kind kind, Vector3 p, Material mat)
        {
            if (!coilMesh)
            {
                var b = new WMesh.Builder();
                var pts = new List<Vector3>(); var radii = new List<float>();
                for (int i = 0; i <= 54; i++)
                {
                    float a = i / 54f * Mathf.PI * 2 * 3.2f;
                    pts.Add(new Vector3(Mathf.Cos(a) * .16f, .03f + i / 54f * .1f, Mathf.Sin(a) * .16f));
                    radii.Add(.026f);
                }
                WMesh.Tube(b, pts, radii, new Color(.70f, .55f, .34f), 6, .004f, 3);
                coilMesh = Store(b.Build("Valley_RopeCoil"));
                var s = new WMesh.Builder();
                WMesh.Tube(s, new[] { Vector3.zero, new Vector3(0, .08f, 0), new Vector3(.005f, .14f, 0) }, new[] { .028f, .022f, .03f }, new Color(.98f, .86f, .62f), 8);
                WMesh.Cap(s, new Vector3(0, .15f, 0), .08f, .02f, .025f, new Color(.98f, .62f, .2f), new Color(.95f, .55f, .18f), new Color(.92f, .7f, .4f), 9, 16);
                shroomMesh = Store(s.Build("Valley_Chanterelle"));
            }
            var go = new GameObject(id);
            go.transform.SetParent(parent, false);
            go.transform.position = p;
            go.AddComponent<MeshFilter>().sharedMesh = kind == ForageItem.Kind.Rope ? coilMesh : shroomMesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = kind == ForageItem.Kind.Rope ? 1.4f : .3f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            if (kind == ForageItem.Kind.Rope) { var c = go.AddComponent<CapsuleCollider>(); c.direction = 0; c.center = Vector3.up * .08f; c.radius = .09f; c.height = .36f; }
            else { var c = go.AddComponent<CapsuleCollider>(); c.center = Vector3.up * .09f; c.radius = .07f; c.height = .2f; }
            var item = go.AddComponent<ForageItem>(); item.label = label; item.kind = kind; item.gripHeight = .08f;
            return item;
        }

        // ---------------------------------------------------------------- abandoned camps
        private static GameObject Kit(string file, Transform parent, Vector3 p, float yaw, bool solid = true)
        {
            string fbx = $"Assets/Maps/ForestCamp/Kit/{file}.fbx";
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            var f = src ? src.GetComponentInChildren<MeshFilter>() : null;
            if (!f) return null;
            var go = new GameObject(file);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(p, Quaternion.Euler(0, yaw, 0));
            go.AddComponent<MeshFilter>().sharedMesh = f.sharedMesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = src.GetComponentInChildren<MeshRenderer>().sharedMaterials
                .Select(ToClay).Select(Textured).Select(Sway).Select(Special).ToArray();
            if (solid) go.AddComponent<MeshCollider>().sharedMesh = f.sharedMesh;
            return go;
        }

        private static int BuildAbandonedCamps(Transform root, Material gearMat, Material shroomMat, Dictionary<string, KitPiece> kit)
        {
            var rnd = new Random(77);
            float R() => (float)rnd.NextDouble();
            int gear = 0;
            Vector3 G(Vector2 c, float dx, float dz) => new(c.x + dx, VH(c.x + dx, c.y + dz), c.y + dz);
            for (int k = 0; k < AbandonedCamps.Length; k++)
            {
                var (c, name) = AbandonedCamps[k];
                var camp = new GameObject(name).transform;
                camp.SetParent(root, false);
                float yaw = R() * 360f;
                // cold fire: ring of stones with a tripod over it
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI / 4;
                    if (kit.TryGetValue("MV_SM_MossBoulder_1_002", out var stone))
                    {
                        var s = new GameObject("fire stone");
                        s.transform.SetParent(camp, false);
                        s.transform.SetPositionAndRotation(G(c, Mathf.Cos(a) * .8f, Mathf.Sin(a) * .8f), Quaternion.Euler(0, R() * 360, 0));
                        s.transform.localScale = Vector3.one * (.38f / stone.height);
                        s.AddComponent<MeshFilter>().sharedMesh = stone.mesh;
                        s.AddComponent<MeshRenderer>().sharedMaterial = ClayAt("MV_FireStone", new Color(.42f, .41f, .40f), .1f, Color.black);
                    }
                }
                var ash = new GameObject("cold ashes");
                ash.transform.SetParent(camp, false);
                ash.transform.position = G(c, 0, 0) + Vector3.up * .02f;
                ash.AddComponent<MeshFilter>().sharedMesh = AshMesh();
                ash.AddComponent<MeshRenderer>().sharedMaterial = ClayAt("MV_Ash", Color.white, .05f, new Color(.04f, .012f, 0f));
                Quaternion ry = Quaternion.Euler(0, yaw, 0);
                Vector3 Off(float x, float z) { var o = ry * new Vector3(x, 0, z); return G(c, o.x, o.z); }
                Kit("FB_SM_LanternPost", camp, Off(3.2f, 1.5f), yaw);
                Kit("FB_SM_Bench", camp, Off(0, -2.4f), yaw);
                Kit(k % 2 == 0 ? "FB_SM_Cart" : "FB_SM_Haybale", camp, Off(-3.6f, 1.2f), yaw + 30);
                Kit("FB_SM_DChest", camp, Off(2.2f, -2.6f), yaw - 20);
                Kit("FC_SM_StumpSmall_c_004", camp, Off(-1.8f, -1.6f), R() * 360);
                Kit("FB_SM_Signpost", camp, Off(5.5f, -3.5f), yaw + 180);
                var tent = new GameObject("old tent");
                tent.transform.SetParent(camp, false);
                tent.transform.SetPositionAndRotation(Off(-1.4f, 3.8f), Quaternion.Euler(0, yaw + 8, 0));
                tent.AddComponent<MeshFilter>().sharedMesh = TentMesh();
                tent.AddComponent<MeshRenderer>().sharedMaterial = ClayAt("MV_Canvas", Color.white, .06f, Color.black);
                tent.AddComponent<MeshCollider>().sharedMesh = TentMesh();
                Kit("FB_SM_PaperLantern", camp, Off(3.2f, 1.5f) + Vector3.up * 2.1f, yaw, false);
                // gear left behind: rope coils on the chest, chanterelles by the bench
                for (int i = 0; i < 2; i++)
                {
                    GearItem(camp, $"Rope coil / {name} / {i + 1}", "Моток мотузки", ForageItem.Kind.Rope, Off(2.0f + i * .5f, -2.0f) + Vector3.up * .9f, gearMat);
                    gear++;
                }
                for (int i = 0; i < 3; i++)
                {
                    GearItem(camp, $"Chanterelle / {name} / {i + 1}", "Лисичка", ForageItem.Kind.Chanterelle, Off(-.6f + i * .45f, -1.7f) + Vector3.up * .15f, shroomMat);
                    gear++;
                }
                // a respawn point
                var cp = new GameObject("Checkpoint").transform;
                cp.SetParent(camp, false);
                cp.position = G(c, 0, 0) + Vector3.up * 1.5f;
                var box = cp.gameObject.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = new Vector3(9, 4, 9);
                cp.gameObject.AddComponent<WorldCheckpoint>().label = name;
            }
            return gear;
        }

        private static Mesh tentMesh, ashMesh;

        // a faded canvas A-frame on two wooden poles, open at the front
        private static Mesh TentMesh()
        {
            if (tentMesh) return tentMesh;
            var b = new WMesh.Builder();
            Color canvas = new(.80f, .71f, .54f), patch = new(.66f, .52f, .38f), wood = new(.45f, .31f, .19f);
            Vector3 a0 = new(-1.5f, 1.45f, 0), a1 = new(1.5f, 1.45f, 0);
            Vector3 l0 = new(-1.5f, 0, -1.2f), l1 = new(1.5f, 0, -1.2f), r0 = new(-1.5f, 0, 1.2f), r1 = new(1.5f, 0, 1.2f);
            int Q(Vector3 p, Color c) => b.Add(p, c);
            b.Quad(Q(l0, canvas), Q(l1, canvas), Q(a1, patch), Q(a0, canvas));
            b.Quad(Q(r1, canvas), Q(r0, canvas), Q(a0, canvas), Q(a1, patch));
            b.Tri(Q(l0, patch), Q(a0, canvas), Q(r0, canvas));   // back wall
            WMesh.Tube(b, new[] { new Vector3(1.55f, 0, 0), new Vector3(1.55f, 1.6f, 0) }, new[] { .05f, .045f }, wood, 6);
            WMesh.Tube(b, new[] { new Vector3(-1.55f, 0, 0), new Vector3(-1.55f, 1.6f, 0) }, new[] { .05f, .045f }, wood, 6);
            WMesh.Tube(b, new[] { new Vector3(-1.6f, 1.47f, 0), new Vector3(1.6f, 1.47f, 0) }, new[] { .04f, .04f }, wood, 6);
            return tentMesh = Store(b.Build("Valley_Tent"));
        }

        // a flat bed of grey ash with a few charred log ends
        private static Mesh AshMesh()
        {
            if (ashMesh) return ashMesh;
            var b = new WMesh.Builder();
            WMesh.Cap(b, Vector3.zero, .62f, .05f, .02f, new Color(.30f, .29f, .28f), new Color(.38f, .36f, .34f), new Color(.2f, .2f, .2f), 5, 18);
            for (int i = 0; i < 3; i++)
            {
                float a = i * 2.1f;
                Vector3 d = new(Mathf.Cos(a), 0, Mathf.Sin(a));
                WMesh.Tube(b, new[] { d * .1f + Vector3.up * .06f, d * .55f + Vector3.up * .04f }, new[] { .05f, .055f }, new Color(.12f, .09f, .07f), 6);
            }
            return ashMesh = Store(b.Build("Valley_Ash"));
        }

        // ---------------------------------------------------------------- ropes on the cliff bands
        private static int HangCliffRopes(Transform root, Material ropeMat)
        {
            var set = new GameObject("Cliff ropes").AddComponent<RopeSet>();
            set.transform.SetParent(root, false);
            set.ropeMaterial = ropeMat;
            var anchors = new List<Vector3>(); var lengths = new List<float>();
            var placed = new List<Vector2>();
            for (float z = 40; z < VSize - 40 && placed.Count < 16; z += 9)
                for (float x = 40; x < VSize - 40 && placed.Count < 16; x += 9)
                {
                    float cx = (x - VSize * .5f) / (VSize * .5f), cz = (z - VSize * .5f) / (VSize * .5f);
                    if (cx * cx + cz * cz > .86f * .86f) continue;
                    Vector3 n = Normal(x, z);
                    if (n.y > .62f || NearSite(x, z, 10) || RiverDistance(x, z) < 20f) continue;
                    Vector2 up = -new Vector2(n.x, n.z).normalized;
                    // the lip: walk uphill until the ground flattens
                    Vector2 p = new(x, z); bool lip = false;
                    for (int s = 0; s < 30; s++) { p += up; if (Normal(p.x, p.y).y > .82f) { lip = true; break; } }
                    if (!lip) continue;
                    // the foot: walk downhill from the face
                    Vector2 q = new(x, z); bool foot = false;
                    for (int s = 0; s < 35; s++) { q -= up; if (Normal(q.x, q.y).y > .78f) { foot = true; break; } }
                    if (!foot) continue;
                    float top = VH(p.x, p.y), bottom = VH(q.x, q.y), drop = top - bottom;
                    if (drop < 4.5f || drop > 34f) continue;
                    if (placed.Any(o => Vector2.Distance(o, p) < 40f)) continue;
                    // pegged at the lip, hanging just out over the edge down the face
                    Vector2 a = p - up * .5f;
                    anchors.Add(new Vector3(a.x, top + .1f, a.y));
                    lengths.Add(drop + .3f);
                    placed.Add(p);
                }
            set.anchors = anchors.ToArray();
            set.lengths = lengths.ToArray();
            return placed.Count;
        }
    }
}
