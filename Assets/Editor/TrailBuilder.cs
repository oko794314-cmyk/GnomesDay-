using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace GnomesDay.Editor
{
    public static partial class TrailBuilder
    {
        public const string ScenePath = "Assets/Scenes/JuniperTrail.unity";
        public const string OakScenePath = "Assets/Scenes/HeartwoodRoute.unity";
        private const string Art = "Assets/TrailArt";
        private static readonly Dictionary<string, int> MeshCounts = new();
        private static Dictionary<string, Mesh> existingMeshes;
        private static string geometryPath;

        [MenuItem("Gnomes Day/Build Juniper Trail")]
        public static void Build() => BuildScene(false);

        [MenuItem("Gnomes Day/Build Heartwood Route")]
        public static void BuildOak() => BuildScene(true);

        public static void BuildVisualRoutes()
        {
            BuildScene(false);
            BuildScene(true);
        }

        private static void BuildScene(bool oak)
        {
            if (!Application.isBatchMode && !EditorApplication.isPlaying && EditorSceneManager.GetActiveScene().isDirty &&
                !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Art);
            AssetDatabase.Refresh();
            MeshCounts.Clear();
            string scenePath = oak ? OakScenePath : ScenePath;
            geometryPath = Art + (oak ? "/HeartwoodGeometry.asset" : "/TrailGeometry.asset");
            existingMeshes = AssetDatabase.LoadAllAssetsAtPath(geometryPath)
                .OfType<Mesh>().GroupBy(m => m.name).ToDictionary(group => group.Key, group => group.First());
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var stone = Clay("Shale", "656B79", .01f, 14);
            var cliff = Clay("Slate", "747680", .01f, 19);
            var moss = Clay("Moss", "506247", .05f, 29);
            var trail = Clay("Trail", "906E50", .06f, 26);
            var bark = Clay("Cedar", "674637", .03f, 28);
            var needles = Clay("Fir", "345C4D", .01f, 13);
            var needles2 = Clay("Fern", "527456", .01f, 15);
            var needles3 = Clay("Juniper", "416968", .01f, 16);
            var coral = Clay("Chanterelle", "CE744E", .15f, 34);
            var stem = Clay("Linen", "DCBF8E", .07f, 34);
            var terrain = new GameObject("Juniper basin");
            CreateTerrain(terrain.transform, moss, trail, oak);
            DressForestFloor(terrain.transform, oak);
            if (oak) BuildHeartwoodWorld(terrain.transform, stone, cliff, moss, bark, needles, needles2, needles3, mushroom: coral);
            for (int i = 0; !oak && i < 5; ++i)
            {
                float height = .71f + i * .60f;
                var rock = Rock("Climb / " + (i + 1), new Vector3(-3.4f + i * 1.63f, height * .5f - .09f, 4.35f + i * .62f),
                    new Vector3(2.12f, height, 2.35f), i % 2 == 0 ? stone : cliff, 12 + i * 17, terrain.transform, true);
                rock.gameObject.AddComponent<ClimbSurface>();
            }
            if (!oak) BuildTraversalCourse(terrain.transform, stone, cliff, bark);
            var random = new Random(1712);
            float Rand(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            for (int i = 0; i < 44; ++i)
            {
                float angle = i * 2.39996f, radius = Rand(8.7f, 17.8f);
                var p = new Vector3(Mathf.Cos(angle) * radius, 0, Mathf.Sin(angle) * radius);
                p.y = oak ? HeartwoodHeight(p.x, p.z) : Height(p.x, p.z);
                float h = Rand(1.75f, 4.6f);
                var node = new GameObject("Fir " + (i + 1)).transform;
                node.SetParent(terrain.transform);
                node.SetPositionAndRotation(p, Quaternion.Euler(Rand(-7f, 7f), Rand(0, 360), Rand(-7f, 7f)));
                Transform trunk = Rock("Trunk", Vector3.up * h * .25f, new Vector3(.24f, h * .64f, .25f), bark, i, node);
                var trunkCollision = trunk.gameObject.AddComponent<CapsuleCollider>();
                trunkCollision.radius = .115f; trunkCollision.height = h * .68f;
                for (int j = 0; j < 4; ++j)
                    Crown(node, h * (.40f + j * .155f), h * (.29f - j * .043f), h * .46f,
                        (i + j / 2) % 3 == 0 ? needles2 : i % 3 == 1 ? needles3 : needles, i + j);
            }

            for (int i = 0; i < 68; ++i)
            {
                float x = Rand(-12, 12), z = Rand(-8, 15);
                if (Mathf.Abs(x - PathCenter(z)) < 1.65f || (z > 2.7f && z < 9 && Mathf.Abs(x) < 5) ||
                    (oak && z > 8.0f && Mathf.Abs(x) < 7)) continue;
                float size = Rand(.18f, .95f);
                float floor = oak ? HeartwoodHeight(x, z) : Height(x, z);
                Rock("Mossy erratic", new Vector3(x, floor + size * .22f, z),
                    new Vector3(size * 1.25f, size * .59f, size), i % 4 == 0 ? stone : moss, i, terrain.transform, size > .55f);
                if (i % 3 != 0) continue;
                for (int j = 0; j < 3; j++)
                {
                    var p = new Vector3(x + .35f + j * .18f, floor, z + j * .14f);
                    float h = Rand(.15f, .35f);
                    Rock("Stem", p + Vector3.up * h * .5f, new Vector3(.12f, h, .12f), stem, j, terrain.transform);
                    Rock("Cap", p + Vector3.up * h, new Vector3(h * 1.23f, h * .49f, h * 1.17f), coral, j, terrain.transform);
                }
            }

            var player = Player();
            if (oak) player.position = new Vector3(.24f, .055f, -10.7f);
            BuildForage();
            BuildSmallItems();
            var view = new GameObject("Trail Camera");
            view.tag = "MainCamera";
            view.transform.position = player.position + Vector3.up * .94f + Quaternion.Euler(17, 0, 0) * Vector3.back * 4.6f;
            view.transform.LookAt(player.position + Vector3.up * .9f);
            var camera = view.AddComponent<Camera>();
            camera.fieldOfView = 66; camera.nearClipPlane = .035f;
            camera.cullingMask &= ~(1 << 2);
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.63f, .71f, .69f);
            view.AddComponent<AudioListener>();
            view.AddComponent<TrailCamera>().target = player;
            var frontEnd = view.AddComponent<TrailFrontEnd>();
            frontEnd.rowan = player.GetComponent<RowanTraversal>();
            frontEnd.tableau = BuildTableau(moss, wood: bark, stone, needles, needles2, coral);
            frontEnd.menuEye = frontEnd.tableau.position + new Vector3(.33f, 1.48f, -5.3f);
            frontEnd.menuFocus = frontEnd.tableau.position + new Vector3(.31f, .82f, 0);
            var sun = new GameObject("Late afternoon").AddComponent<Light>();
            sun.type = LightType.Directional; sun.color = new Color(1, .87f, .7f); sun.intensity = 1.12f;
            sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(51, -38, 0);
            var bounce = new GameObject("Sky bounce").AddComponent<Light>();
            bounce.type = LightType.Directional; bounce.color = new Color(.76f, .85f, 1f);
            bounce.intensity = .33f; bounce.transform.rotation = Quaternion.Euler(32, 153, 0);
            var atmosphere = view.AddComponent<TrailAtmosphere>();
            atmosphere.key = sun; atmosphere.bounce = bounce; atmosphere.view = camera;
            atmosphere.trailLanterns = new Light[3];
            for (int i = 0; i < atmosphere.trailLanterns.Length; i++)
            {
                Vector3 p = new Vector3(i == 1 ? -2.25f : 2.30f, 0, -4f + i * 4.25f);
                p.y = Height(p.x, p.z);
                var lantern = new GameObject("Amber trail lantern " + (i + 1)).transform;
                lantern.position = p;
                Rock("Lantern timber", new Vector3(0, .42f, 0), new Vector3(.14f, .83f, .14f), bark, i, lantern);
                Rock("Lantern glass", new Vector3(0, .94f, 0), new Vector3(.26f, .30f, .24f), stem, i, lantern);
                Rock("Lantern hood", new Vector3(0, 1.10f, 0), new Vector3(.34f, .15f, .32f), bark, i, lantern);
                var glow = new GameObject("Lantern glow").AddComponent<Light>();
                glow.transform.SetParent(lantern, false);
                glow.transform.localPosition = Vector3.up * .96f - Vector3.right * Mathf.Sign(p.x) * .23f;
                glow.type = LightType.Point; glow.color = new Color(1f, .62f, .26f); glow.range = 5f; glow.intensity = .03f;
                atmosphere.trailLanterns[i] = glow;
            }
            if (oak) BuildHeartwoodStory(terrain.transform, player.GetComponent<RowanTraversal>(), stone, bark);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.53f, .60f, .67f);
            RenderSettings.ambientEquatorColor = new Color(.35f, .39f, .33f);
            RenderSettings.ambientGroundColor = new Color(.26f, .22f, .18f);
            RenderSettings.fog = true; RenderSettings.fogColor = camera.backgroundColor; RenderSettings.fogDensity = .026f;
            EditorSceneManager.SaveScene(scene, scenePath);
            var scenes = EditorBuildSettings.scenes.Where(x => x.path != scenePath).ToList();
            if (oak) scenes.Add(new EditorBuildSettingsScene(scenePath, true));
            else scenes.Insert(0, new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log($"Trail scene saved: {scenePath}");
        }

        private static Material Clay(string name, string hex, float smooth, float grain)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out Color color);
            return Clay(name, color, smooth, grain);
        }

        private static void BuildTraversalCourse(Transform parent, Material stone, Material cliff, Material wood)
        {
            Transform Solid(string name, Vector3 position, Vector3 scale, Material material, int seed, Vector3 angles = default)
            {
                var piece = Rock(name, position, scale, material, seed, parent, true);
                piece.localRotation = Quaternion.Euler(angles);
                return piece;
            }
            // A sequence of gaps, a balance beam, and a high shelf with a clear landing zone.
            for (int i = 0; i < 4; i++)
            {
                float h = .48f + .24f * i;
                Solid("Jump line / " + (i + 1), new Vector3(-5.8f - i * .44f, h * .5f, -3.3f + i * 1.86f),
                    new Vector3(1.12f, h, 1.18f), i % 2 == 0 ? stone : cliff, 120 + i);
            }
            Solid("Balance / timber beam", new Vector3(-8.28f, .91f, 3.27f),
                new Vector3(.65f, .26f, 3.8f), wood, 167, new Vector3(-7, 10, 0));
            Solid("Balance / low landing", new Vector3(-8.68f, .73f, 5.45f),
                new Vector3(1.48f, 1.1f, 1.36f), stone, 172);
            for (int i = 0; i < 3; i++)
            {
                float h = 1.05f + i * 1.02f;
                Transform shelf = Solid("Drop course / ledge " + (i + 1), new Vector3(6.1f + i * 1.55f, h * .5f, .55f + i * 1.03f),
                    new Vector3(1.85f, h, 2.55f), i % 2 == 0 ? cliff : stone, 196 + i);
                shelf.gameObject.AddComponent<ClimbSurface>();
            }
            Solid("Drop course / sliding slab", new Vector3(7.75f, .62f, 4.56f),
                new Vector3(2.45f, .32f, 3.1f), cliff, 213, new Vector3(-23, 4, 0));
            for (int i = 0; i < 4; i++)
            {
                var slab = Solid("Traverse / wall " + (i + 1), new Vector3(4.4f + i * 1.8f, 1.28f, 9.4f + .36f * Mathf.Sin(i)),
                    new Vector3(1.95f, 2.65f, 1.8f), i % 2 == 0 ? stone : cliff, 235 + i,
                    new Vector3(0, i % 2 == 0 ? -8 : 8, 0));
                slab.gameObject.AddComponent<ClimbSurface>();
            }
        }

        private static Material Clay(string name, Color color, float smooth, float grain)
        {
            string path = Art + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(Shader.Find("Gnomes Day/Clay"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.color = color; m.SetFloat("_Glossiness", smooth); m.SetFloat("_Grain", grain);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Transform Player()
        {
            var root = new GameObject("Rowan / player").transform;
            root.gameObject.layer = 2;
            root.position = new Vector3(.25f, .06f, -4.4f);
            root.localScale = Vector3.one * .88f;
            var cc = root.gameObject.AddComponent<CharacterController>();
            cc.radius = .33f; cc.center = Vector3.up * .83f; cc.height = 1.66f;
            cc.stepOffset = .29f; cc.skinWidth = .035f;
            var mover = root.gameObject.AddComponent<RowanTraversal>();
            root.gameObject.AddComponent<StaminaRing>();
            Transform Group(string name, Transform parent, Vector3 pivot)
            {
                var t = new GameObject(name).transform; t.SetParent(parent, false);
                t.position = root.TransformPoint(pivot); return t;
            }
            mover.body = Group("Torso spring", root, Vector3.up * .44f);
            mover.leftFoot = Group("Left foot", root, new Vector3(.19f, .23f, -.02f));
            mover.rightFoot = Group("Right foot", root, new Vector3(-.19f, .23f, -.02f));
            mover.leftArm = Group("Left shoulder", mover.body, new Vector3(.32f, .75f, 0));
            mover.rightArm = Group("Right shoulder", mover.body, new Vector3(-.32f, .75f, 0));
            mover.head = Group("View / head", mover.body, new Vector3(0, 1.105f, .012f));
            mover.beard = Group("Beard spring", mover.head, new Vector3(0, .98f, .23f));
            mover.hood = Group("Hood spring", mover.head, new Vector3(0, 1.17f, 0));
            mover.pack = Group("Pack spring", mover.body, new Vector3(0, .73f, -.25f));
            BuildPackMouth(mover.pack);
            root.gameObject.AddComponent<RowanLook>().head = mover.head;
            root.gameObject.AddComponent<TrailCargo>();
            root.gameObject.AddComponent<RowanVitals>().panelAsset = MakeHudPanel();

            const string modelPath = "Assets/Characters/Rowan.fbx";
            var settings = (ModelImporter)AssetImporter.GetAtPath(modelPath);
            if (settings != null && !settings.isReadable)
            {
                settings.isReadable = true;
                settings.SaveAndReimport();
            }
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (!asset) throw new InvalidOperationException("Rowan.fbx is required.");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            model.transform.position = root.position;
            var parts = model.GetComponentsInChildren<MeshRenderer>();
            if (parts.Length < 30) throw new InvalidOperationException("Incomplete FBX import: " + parts.Length);
            var bounds = parts[0].bounds;
            foreach (var renderer in parts) bounds.Encapsulate(renderer.bounds);
            if (bounds.size.y < .01f) throw new InvalidOperationException("Invalid Rowan bounds.");
            model.transform.localScale *= 1.88f * root.localScale.y / bounds.size.y;
            var face = parts.FirstOrDefault(r => r.name.StartsWith("Nose", StringComparison.OrdinalIgnoreCase));
            if (!face) throw new InvalidOperationException("Missing nose in FBX.");
            if (face.bounds.center.z < root.position.z) model.transform.Rotate(0, 180, 0, Space.World);
            int moved = 0;
            foreach (var renderer in parts)
            {
                string name = renderer.name;
                bool left = renderer.bounds.center.x > root.position.x;
                Transform parent = mover.body;
                if (name.StartsWith("Boot")) parent = left ? mover.leftFoot : mover.rightFoot;
                if (name.StartsWith("Sleeve") || name.StartsWith("Hand")) parent = left ? mover.leftArm : mover.rightArm;
                if (name.StartsWith("Beard")) parent = mover.beard;
                if (name.StartsWith("Hood")) parent = mover.hood;
                if (name.StartsWith("Head") || name.StartsWith("Nose") || name.StartsWith("Eye") || name.StartsWith("Moustache"))
                    parent = mover.head;
                if (name.StartsWith("Pack") && !name.Contains("shoulder strap")) parent = mover.pack;
                if (parent != mover.body) moved++;
                renderer.transform.SetParent(parent, true);
                renderer.sharedMaterials = renderer.sharedMaterials.Select(source =>
                {
                    if (!source) return Clay("Fallback", "C5A578", .06f, 55);
                    string safe = new string(source.name.Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray());
                    return Clay(safe, source.color, source.name.Contains("brass") ? .38f : .10f, 57);
                }).ToArray();
            }
            Object.DestroyImmediate(model);
            if (moved < 20 || mover.leftFoot.childCount == 0 || mover.rightFoot.childCount == 0 ||
                mover.leftArm.childCount == 0 || mover.rightArm.childCount == 0)
                throw new InvalidOperationException("Rowan articulation groups are incomplete.");
            mover.dust = MakeDust(root);
            return root;
        }

        private static void BuildPackMouth(Transform pack)
        {
            var saddle = Clay("Pack mouth leather", "825337", .18f, 59);
            var edge = Clay("Pack mouth lining", "382519", .14f, 63);
            var mouth = new GameObject("Pack / inlaid collar").transform;
            mouth.SetParent(pack, false);
            mouth.localPosition = new Vector3(0, .147f, -.143f);
            mouth.localScale = new Vector3(1.2f, 1, .58f);
            Revolve("Pack / rolled mouth", mouth, Vector3.zero, saddle, new[]
            {
                new Vector2(.202f, -.050f), new Vector2(.205f, -.004f), new Vector2(.196f, .027f),
                new Vector2(.178f, .031f), new Vector2(.164f, .019f), new Vector2(.157f, -.041f)
            });
            Revolve("Pack / dark lining", mouth, Vector3.zero, edge, new[]
            {
                new Vector2(.165f, .003f), new Vector2(.139f, -.034f), new Vector2(.095f, -.049f), new Vector2(0, -.049f)
            });
        }

        private static Transform BuildTableau(Material moss, Material wood, Material stone, Material fir, Material fern, Material ember)
        {
            var display = new GameObject("Menu / tea at the trailhead").transform;
            display.position = new Vector3(62, 0, 12);
            Rock("Menu / moss clearing", new Vector3(0, -.26f, 1.6f), new Vector3(19, .54f, 19), moss, 824, display);
            DressForestFloor(display, false, true);
            for (int i = 0; i < 13; i++)
            {
                var tree = new GameObject("Menu / fir silhouette").transform;
                tree.SetParent(display, false);
                tree.localPosition = new Vector3(-7 + i * 1.13f, 0, 3.1f + Mathf.Sin(i * 2f) * 1.6f);
                float height = 2.3f + Mathf.PerlinNoise(i * .67f, 5) * 2f;
                Rock("Menu / bark", Vector3.up * .54f, new Vector3(.23f, 1.4f, .24f), wood, 850 + i, tree);
                for (int layer = 0; layer < 3; layer++)
                    Crown(tree, .57f + height * layer * .21f, height * (.32f - layer * .065f), height * .64f,
                        i % 2 == 0 ? fir : fern, 861 + i);
            }
            Rock("Menu / seat log", new Vector3(2.48f, .225f, -.09f), new Vector3(1.69f, .44f, .44f), wood, 907, display);
            Rock("Menu / tea stone", new Vector3(3.45f, .17f, -.64f), new Vector3(.61f, .34f, .63f), stone, 908, display);
            var mug = Clay("Camp enamel", "D39A5A", .26f, 48);
            var tea = Clay("Camp tea", "633927", .45f, 36);
            BuildCup(display, new Vector3(3.45f, .33f, -.64f), mug, tea);
            for (int i = 0; i < 7; i++)
            {
                float angle = i * 2 * Mathf.PI / 7;
                Rock("Menu / hearth stones", new Vector3(-.88f + .31f * Mathf.Cos(angle), .07f, -.91f + .26f * Mathf.Sin(angle)),
                    new Vector3(.23f, .15f, .22f), stone, 950 + i, display);
            }
            Rock("Menu / embers", new Vector3(-.88f, .065f, -.91f), new Vector3(.41f, .12f, .31f), ember, 971, display);
            var warmth = new GameObject("Menu / hearth glow").AddComponent<Light>();
            warmth.transform.SetParent(display, false); warmth.transform.localPosition = new Vector3(-.88f, .38f, -.91f);
            warmth.type = LightType.Point; warmth.range = 4; warmth.intensity = 2.6f; warmth.color = new Color(1, .58f, .27f);
            var glow = Clay("Lantern honey glass", "EBB667", .25f, 28);
            glow.SetColor("_Glow", new Color(1.17f, .44f, .11f));
            EditorUtility.SetDirty(glow);
            var coolGlow = Clay("Blue spore glow", "456988", .15f, 44);
            coolGlow.SetColor("_Glow", new Color(.09f, .24f, .53f));
            EditorUtility.SetDirty(coolGlow);
            var cottage = new GameObject("Menu / moss-roof cottage").transform;
            cottage.SetParent(display, false); cottage.localPosition = new Vector3(4.1f, 0, 3.0f);
            cottage.localRotation = Quaternion.Euler(0, -15, 0);
            Rock("Hillside cottage / body", new Vector3(0, .92f, .30f), new Vector3(4.4f, 2.2f, 2.55f), wood, 115, cottage);
            Rock("Hillside cottage / turf", new Vector3(0, 1.92f, .24f), new Vector3(4.58f, 1.1f, 2.75f), moss, 117, cottage);
            Rock("Hillside cottage / round door", new Vector3(.17f, .64f, -1.02f), new Vector3(1.07f, 1.29f, .12f), wood, 122, cottage);
            Rock("Hillside cottage / window", new Vector3(-.82f, .99f, -.963f), new Vector3(.43f, .44f, .12f), glow, 129, cottage);
            Rock("Hillside cottage / window cross", new Vector3(-.82f, .99f, -1.02f), new Vector3(.06f, .43f, .10f), wood, 131, cottage);
            for (int i = 0; i <= 8; i++)
            {
                float angle = i * Mathf.PI / 8f;
                var p = new Vector3(.17f + Mathf.Cos(angle) * .668f, .56f + Mathf.Sin(angle) * .76f, -1.10f);
                Rock("Hillside cottage / lintel stone", p, new Vector3(.29f, .24f, .22f), stone, 138 + i, cottage)
                    .localRotation = Quaternion.Euler(0, 0, angle * Mathf.Rad2Deg - 90);
            }
            Rock("Hillside cottage / heart lantern", new Vector3(.94f, 1.02f, -1.17f), new Vector3(.17f, .25f, .18f), glow, 149, cottage);
            AddAmberLight(cottage, new Vector3(.68f, .89f, -1.49f), 6);
            Rock("Hillside cottage / chimney", new Vector3(1.14f, 2.34f, .91f), new Vector3(.43f, .88f, .44f), stone, 149, cottage);
            for (int i = 0; i < 3; i++)
            {
                Vector3 p = new Vector3(-2.82f - i * .26f, 0, -.30f + i * .33f);
                float h = .28f + i * .062f;
                Rock("Menu / spore stem", p + Vector3.up * h * .45f, new Vector3(.09f, h, .10f), stone, 163 + i, display);
                Rock("Menu / luminous cap", p + Vector3.up * h, new Vector3(h * 1.4f, h * .54f, h * 1.35f), coolGlow, 168 + i, display);
            }
            Rock("Menu / ancient alder foot", new Vector3(-4.2f, .69f, .25f), new Vector3(2f, 1.55f, 1.8f), wood, 178, display);
            Rock("Menu / ancient alder trunk", new Vector3(-4.4f, 2.24f, .34f), new Vector3(1.30f, 4.9f, 1.58f), wood, 179, display)
                .localRotation = Quaternion.Euler(0, 13, 9);
            Rock("Menu / ancient bough", new Vector3(-3.29f, 4.17f, .62f), new Vector3(3.9f, .66f, .79f), wood, 180, display)
                .localRotation = Quaternion.Euler(0, -9, 25);
            Rock("Menu / ancient alder canopy", new Vector3(-2.59f, 4.95f, .8f), new Vector3(6.8f, 1.94f, 3.57f), fir, 181, display);
            Revolve("Menu / ember lick", display, new Vector3(-.88f, .09f, -.91f), glow,
                new[] { new Vector2(.10f, 0), new Vector2(.11f, .077f), new Vector2(.066f, .17f), new Vector2(.042f, .257f), new Vector2(0, .37f) }, .22f, 3);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Rowan.fbx"));
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            model.name = "Menu / seated Rowan";
            model.transform.SetParent(display, false);
            model.transform.localPosition = new Vector3(2.50f, .18f, -.06f);
            var parts = model.GetComponentsInChildren<MeshRenderer>();
            Bounds bounds = parts[0].bounds;
            foreach (var part in parts) bounds.Encapsulate(part.bounds);
            model.transform.localScale *= 1.44f / bounds.size.y;
            var nose = parts.First(part => part.name.StartsWith("Nose"));
            model.transform.localRotation = Quaternion.Euler(0, nose.bounds.center.z > model.transform.position.z ? 194 : 14, 0);
            foreach (var part in parts)
            {
                part.sharedMaterials = part.sharedMaterials.Select(source => source
                    ? Clay(new string(source.name.Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray()), source.color, .10f, 57)
                    : moss).ToArray();
                if (part.name.StartsWith("Boot"))
                {
                    part.transform.position += model.transform.forward * -.19f + Vector3.up * .015f;
                    part.transform.rotation = Quaternion.AngleAxis(19, model.transform.right) * part.transform.rotation;
                }
            }
            return display;
        }

        private static PanelSettings MakeHudPanel()
        {
            const string path = Art + "/TrailHudPanel.asset";
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(path);
            if (panel) return panel;
            panel = ScriptableObject.CreateInstance<PanelSettings>();
            var theme = ScriptableObject.CreateInstance<ThemeStyleSheet>();
            theme.name = "Trail vector theme";
            AssetDatabase.CreateAsset(panel, path);
            AssetDatabase.AddObjectToAsset(theme, panel);
            panel.themeStyleSheet = theme;
            panel.scaleMode = PanelScaleMode.ConstantPixelSize;
            panel.sortingOrder = 1;
            EditorUtility.SetDirty(panel);
            return panel;
        }

        private static void AddAmberLight(Transform parent, Vector3 point, float intensity)
        {
            var light = new GameObject("Warm lantern light").AddComponent<Light>();
            light.transform.SetParent(parent, false);
            light.transform.localPosition = point;
            light.type = LightType.Point; light.color = new Color(1, .63f, .31f);
            light.range = 5.6f; light.intensity = intensity;
        }

        private static void BuildSmallItems()
        {
            var amber = Clay("Chanterelle cap", "DA8F37", .14f, 64);
            var honey = Clay("Chanterelle stalk", "E7B962", .08f, 73);
            var enamel = Clay("Field cup glaze", "527C75", .38f, 58);
            var tea = Clay("Field cup lining", "C6A984", .22f, 59);
            Transform chanterelle = NewItem("Chanterelle / collectible", "Лисичка", ForageItem.Kind.Chanterelle,
                new Vector3(-.70f, .02f, -2.30f), .33f, .105f);
            Revolve("Chanterelle / fluted stalk", chanterelle, Vector3.zero, honey,
                new[] { new Vector2(0, 0), new Vector2(.048f, 0), new Vector2(.061f, .039f), new Vector2(.048f, .12f),
                    new Vector2(.085f, .27f), new Vector2(.114f, .296f), new Vector2(0, .296f) }, .085f, 12);
            Revolve("Chanterelle / folded funnel", chanterelle, Vector3.zero, amber,
                new[] { new Vector2(0, .25f), new Vector2(.106f, .263f), new Vector2(.156f, .296f), new Vector2(.181f, .335f),
                    new Vector2(.169f, .362f), new Vector2(.13f, .349f), new Vector2(.091f, .316f), new Vector2(0, .302f) }, .115f, 6);
            Transform cup = NewItem("Enamel cup / collectible", "Емальована кружка", ForageItem.Kind.Cup,
                new Vector3(1.17f, .02f, -1.17f), .46f, .10f);
            BuildCup(cup, Vector3.zero, enamel, tea);
        }

        private static Transform NewItem(string id, string label, ForageItem.Kind kind, Vector3 position, float mass, float radius)
        {
            var go = new GameObject(id);
            go.transform.position = position;
            Rigidbody body = go.AddComponent<Rigidbody>();
            body.mass = mass; body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.centerOfMass = Vector3.up * .10f;
            var collider = go.AddComponent<CapsuleCollider>();
            collider.center = Vector3.up * (radius + .02f);
            collider.radius = radius; collider.height = radius * 2.7f;
            var item = go.AddComponent<ForageItem>(); item.label = label; item.kind = kind; item.gripHeight = .10f;
            return go.transform;
        }

        private static void BuildCup(Transform parent, Vector3 p, Material glaze, Material lining)
        {
            Revolve("Cup / enamel shell", parent, p, glaze,
                new[] { new Vector2(0, .012f), new Vector2(.067f, .012f), new Vector2(.086f, .03f), new Vector2(.091f, .169f),
                    new Vector2(.095f, .182f), new Vector2(.088f, .192f), new Vector2(.078f, .18f),
                    new Vector2(.069f, .047f), new Vector2(0, .042f) });
            Revolve("Cup / inset", parent, p, lining, new[] { new Vector2(.072f, .052f), new Vector2(0, .052f) });
            var handle = new GameObject("Cup / rolled handle").transform;
            handle.SetParent(parent, false); handle.localPosition = p + new Vector3(.104f, .105f, 0);
            handle.localRotation = Quaternion.Euler(90, 0, 0);
            Revolve("Cup / handle loop", handle, Vector3.zero, glaze,
                new[] { new Vector2(.055f, -.013f), new Vector2(.062f, 0), new Vector2(.052f, .014f),
                    new Vector2(.039f, .014f), new Vector2(.033f, 0), new Vector2(.039f, -.014f), new Vector2(.055f, -.013f) });
        }

        private static void BuildForage()
        {
            var vermilion = Clay("Amanita vermilion", "C44335", .24f, 50);
            var gills = Clay("Amanita warm gills", "CEAE82", .08f, 78);
            var ivory = Clay("Amanita fleck ivory", "F6DFC0", .15f, 86);
            var stem = Clay("Amanita stem", "DBC6A6", .10f, 71);
            var root = new GameObject("Amanita / physical forage");
            float x = .75f, z = -2.80f;
            root.transform.position = new Vector3(x, Height(x, z) + .025f, z);
            var body = root.AddComponent<Rigidbody>();
            body.mass = .85f; body.angularDamping = .48f; body.linearDamping = .17f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var stemCollider = root.AddComponent<CapsuleCollider>();
            stemCollider.center = new Vector3(0, .223f, 0); stemCollider.height = .45f; stemCollider.radius = .092f;
            var crownCollider = root.AddComponent<SphereCollider>();
            crownCollider.center = new Vector3(0, .478f, 0); crownCollider.radius = .216f;
            body.centerOfMass = new Vector3(0, .18f, 0);
            root.AddComponent<ForageItem>();
            Revolve("Amanita / tapered stem", root.transform, Vector3.zero, stem, new[]
            {
                new Vector2(0,.012f), new Vector2(.098f,.012f), new Vector2(.116f,.049f), new Vector2(.101f,.093f),
                new Vector2(.078f,.171f), new Vector2(.066f,.272f), new Vector2(.075f,.387f), new Vector2(.060f,.461f), new Vector2(0,.47f)
            }, .044f, 1);
            Revolve("Amanita / soft annulus", root.transform, Vector3.zero, ivory, new[]
            {
                new Vector2(.065f,.275f), new Vector2(.111f,.249f), new Vector2(.128f,.253f),
                new Vector2(.131f,.274f), new Vector2(.092f,.302f), new Vector2(.068f,.315f)
            }, .12f, 2);
            Revolve("Amanita / pleated underside", root.transform, Vector3.zero, gills, new[]
            {
                new Vector2(0,.425f), new Vector2(.09f,.410f), new Vector2(.177f,.391f), new Vector2(.252f,.375f),
                new Vector2(.295f,.387f), new Vector2(.298f,.405f), new Vector2(.251f,.435f), new Vector2(0,.455f)
            }, .022f, 24);
            var crown = Revolve("Amanita / satin red dome", root.transform, Vector3.zero, vermilion, new[]
            {
                new Vector2(0,.414f), new Vector2(.19f,.400f), new Vector2(.274f,.384f), new Vector2(.299f,.397f),
                new Vector2(.305f,.421f), new Vector2(.288f,.467f), new Vector2(.249f,.520f), new Vector2(.191f,.568f),
                new Vector2(.116f,.601f), new Vector2(.047f,.617f), new Vector2(0,.620f)
            }, .043f, 3);
            crown.SetParent(null, true);
            var hitMesh = crown.gameObject.AddComponent<MeshCollider>();
            hitMesh.sharedMesh = crown.GetComponent<MeshFilter>().sharedMesh;
            Physics.SyncTransforms();
            var random = new Random(938);
            for (int i = 0; i < 18; i++)
            {
                float theta = i * 2.39996f;
                float radius = Mathf.Sqrt(i / 18f) * .26f;
                var local = new Vector3(Mathf.Cos(theta) * radius, .85f, Mathf.Sin(theta) * radius);
                var ray = new Ray(root.transform.TransformPoint(local), Vector3.down);
                if (!hitMesh.Raycast(ray, out RaycastHit hit, .6f)) continue;
                float size = .024f + (float)random.NextDouble() * .039f;
                var mark = Rock("Amanita / pressed ivory scales", root.transform.InverseTransformPoint(hit.point - hit.normal * .002f),
                    new Vector3(size, .012f + size * .12f, size * .83f), ivory, 610 + i, root.transform);
                mark.rotation = Quaternion.FromToRotation(Vector3.up, hit.normal);
            }
            Object.DestroyImmediate(hitMesh);
            crown.SetParent(root.transform, true);
        }

        private static Transform Revolve(string name, Transform parent, Vector3 position, Material material,
            Vector2[] profile, float irregularity = 0, int waves = 3)
        {
            const int sides = 64;
            var vertices = new Vector3[profile.Length * sides];
            var faces = new List<int>();
            for (int ring = 0; ring < profile.Length; ring++)
            for (int j = 0; j < sides; j++)
            {
                float a = j * Mathf.PI * 2 / sides;
                float r = profile[ring].x * (1 + irregularity * Mathf.Sin(a * waves + .34f));
                int i = ring * sides + j;
                vertices[i] = new Vector3(Mathf.Cos(a) * r, profile[ring].y + .004f * Mathf.Sin(a * 4) * Mathf.Clamp01(r * 4), Mathf.Sin(a) * r);
                if (ring == profile.Length - 1) continue;
                int k = ring * sides + (j + 1) % sides;
                faces.AddRange(new[] { i, i + sides, k, k, i + sides, k + sides });
            }
            var mesh = new Mesh { vertices = vertices, triangles = faces.ToArray() };
            return MeshObject(name, parent, position, mesh, material);
        }

        private static ParticleSystem MakeDust(Transform parent)
        {
            var go = new GameObject("Footfall / soft dust");
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.startColor = new Color(1f, 1f, 1f, .88f);
            main.simulationSpace = ParticleSystemSimulationSpace.World; main.loop = true; main.playOnAwake = true; main.maxParticles = 96;
            var emission = ps.emission; emission.enabled = false;
            var color = ps.colorOverLifetime; color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(.19f, 0), new GradientAlphaKey(.89f, .15f), new GradientAlphaKey(0, 1) });
            color.color = gradient;
            var size = ps.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1.8f, AnimationCurve.EaseInOut(0, .42f, 1, 1));
            string path = Art + "/SoftDust.asset";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (!tex)
            {
                tex = new Texture2D(40, 40, TextureFormat.RGBA32, false);
                for (int y = 0; y < 40; y++)
                for (int x = 0; x < 40; x++)
                {
                    float d = new Vector2((x + .5f) / 20 - 1, (y + .5f) / 20 - 1).magnitude;
                    float n = Mathf.PerlinNoise(x * .13f, y * .13f);
                    tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Pow(Mathf.Clamp01(1 - d), 1.35f) * (.82f + n * .18f)));
                }
                tex.wrapMode = TextureWrapMode.Clamp; tex.Apply(); AssetDatabase.CreateAsset(tex, path);
            }
            var mat = AssetDatabase.LoadAssetAtPath<Material>(Art + "/SoftDust.mat");
            if (!mat)
            {
                mat = new Material(Shader.Find("Gnomes Day/Footfall Dust"));
                AssetDatabase.CreateAsset(mat, Art + "/SoftDust.mat");
            }
            mat.shader = Shader.Find("Gnomes Day/Footfall Dust");
            mat.mainTexture = tex;
            EditorUtility.SetDirty(mat);
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
            return ps;
        }

        private static float PathCenter(float z) => .9f * Mathf.Sin(z * .31f);
        private static float Height(float x, float z)
        {
            float edge = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(3.1f, 12, Mathf.Abs(x - PathCenter(z))));
            return edge * (.27f + Mathf.PerlinNoise(x * .14f + 20, z * .15f + 40) * .84f);
        }

        private static void CreateTerrain(Transform parent, Material moss, Material path, bool oak)
        {
            const int n = 177;
            float step = 42.4f / (n - 1);
            var v = new Vector3[n * n];
            var colors = new Color[v.Length];
            var land = new System.Collections.Generic.List<int>();
            for (int z = 0; z < n; z++)
            for (int x = 0; x < n; x++)
            {
                float wx = (x - n / 2) * step, wz = (z - n / 2) * step;
                v[z * n + x] = new Vector3(wx, oak ? HeartwoodHeight(wx, wz) : Height(wx, wz), wz);
                float w = 1.25f + Mathf.PerlinNoise(wz * .6f + 20, 2) * .65f;
                colors[z * n + x] = new Color(1, 1, 1, 1 - Mathf.InverseLerp(w - .26f, w + .24f, Mathf.Abs(wx - PathCenter(wz))));
                if (x == n - 1 || z == n - 1) continue;
                int a = z * n + x;
                land.AddRange(new[] { a, a + n, a + 1, a + 1, a + n, a + n + 1 });
            }
            var m = new Mesh { vertices = v, colors = colors, triangles = land.ToArray() };
            var blend = Clay("Basin", moss.color, .02f, 25);
            blend.SetColor("_TrailTint", path.color);
            blend.SetFloat("_TrailMix", 1);
            var t = MeshObject("Moss and packed trail", parent, Vector3.zero, m, blend);
            t.gameObject.AddComponent<MeshCollider>().sharedMesh = t.GetComponent<MeshFilter>().sharedMesh;
        }

        private static Transform Rock(string name, Vector3 p, Vector3 scale, Material mat, int seed, Transform parent, bool collide = false)
        {
            var vertices = new System.Collections.Generic.List<Vector3>();
            var triangles = new System.Collections.Generic.List<int>();
            // Cube-sphere parameterization provides a flat enough face and shoulder for climbing.
            const int n = 7;
            for (int face = 0; face < 6; face++)
            {
                Vector3 normal = face == 0 ? Vector3.up : face == 1 ? Vector3.down : face == 2 ? Vector3.right :
                    face == 3 ? Vector3.left : face == 4 ? Vector3.forward : Vector3.back;
                Vector3 a = Vector3.Cross(normal, face < 2 ? Vector3.forward : Vector3.up);
                Vector3 b = Vector3.Cross(normal, a);
                int start = vertices.Count;
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    Vector3 v = normal + a * (x / 3f - 1) + b * (y / 3f - 1);
                    float noise = Mathf.PerlinNoise(v.x * 2 + seed, v.z * 2 + v.y + 20) - .5f;
                    v = Vector3.Lerp(v, v.normalized, collide ? .26f : .57f) * (.5f + noise * .09f);
                    vertices.Add(Vector3.Scale(v, scale));
                    if (x == n - 1 || y == n - 1) continue;
                    int i = start + y * n + x;
                    triangles.AddRange(new[] { i, i + 1, i + n, i + 1, i + n + 1, i + n });
                }
            }
            var m = new Mesh { vertices = vertices.ToArray(), triangles = triangles.ToArray() };
            var t = MeshObject(name, parent, p, m, mat);
            if (collide) t.gameObject.AddComponent<MeshCollider>().sharedMesh = t.GetComponent<MeshFilter>().sharedMesh;
            return t;
        }

        private static void Crown(Transform parent, float y, float radius, float height, Material mat, int seed)
        {
            float[] levels = { -.065f, -.025f, .054f, .128f, .22f, .38f, .55f, .73f, .89f, 1f };
            float[] widths = { .07f, .52f, .94f, 1f, .91f, .75f, .57f, .34f, .17f, .006f };
            const int sides = 23;
            Vector3[] v = new Vector3[levels.Length * sides];
            Color[] tint = new Color[v.Length];
            var faces = new System.Collections.Generic.List<int>();
            float bendX = .24f * Mathf.Sin(seed * 2.41f), bendZ = .21f * Mathf.Cos(seed * 1.71f);
            for (int i = 0; i < levels.Length; i++)
            for (int j = 0; j < sides; j++)
            {
                float a = Mathf.PI * 2 * j / sides;
                float r = radius * widths[i] * (1 + .095f * Mathf.Cos(a * 5 + seed + i * .23f) +
                    .064f * Mathf.Sin(3 * a - seed) + .06f * Mathf.Cos(a + seed));
                int p = i * sides + j;
                float rise = Mathf.Max(0, levels[i]);
                float ripple = radius * widths[i] * (.115f * Mathf.Sin(a * 5 + seed) + .075f * Mathf.Cos(a * 3 + seed));
                v[p] = new Vector3(r * Mathf.Cos(a) + bendX * rise * radius, height * levels[i] + ripple,
                    r * Mathf.Sin(a) + bendZ * rise * radius);
                float d = Mathf.Lerp(.79f, 1.07f, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.065f, .85f, levels[i])));
                tint[p] = new Color(d * .96f, d, d * .95f, 1);
                if (i == levels.Length - 1) continue;
                int q = i * sides + (j + 1) % sides;
                faces.AddRange(new[] { p, p + sides, q, q, p + sides, q + sides });
            }
            MeshObject("Layered needles", parent, Vector3.up * y, new Mesh { vertices = v, colors = tint, triangles = faces.ToArray() }, mat);
        }

        private static Transform MeshObject(string name, Transform parent, Vector3 position, Mesh mesh, params Material[] mats)
        {
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            MeshCounts.TryGetValue(name, out int count);
            MeshCounts[name] = count + 1;
            mesh.name = name + " " + count;
            if (existingMeshes.TryGetValue(mesh.name, out Mesh existing))
            {
                EditorUtility.CopySerialized(mesh, existing);
                Object.DestroyImmediate(mesh);
                mesh = existing;
            }
            else AssetDatabase.AddObjectToAsset(mesh, GeometryAsset());
            var go = new GameObject(name);
            go.transform.SetParent(parent, false); go.transform.localPosition = position;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            return go.transform;
        }

        private static Mesh GeometryAsset()
        {
            string path = geometryPath;
            var anchor = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!anchor) { anchor = new Mesh { name = "Trail geometry" }; AssetDatabase.CreateAsset(anchor, path); }
            return anchor;
        }
    }
}
