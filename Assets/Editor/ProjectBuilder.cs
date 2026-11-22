using System.IO;
using GnomesDay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace GnomesDay.Editor
{
    public static class ProjectBuilder
    {
        private const string ScenePath = "Assets/Scenes/TestForest.unity";

        [MenuItem("Gnomes Day/Build Test Forest")]
        public static void Build()
        {
            Directory.CreateDirectory("Assets/Scenes");
            Directory.CreateDirectory("Assets/Materials");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Material ground = MakeMaterial("M_Moss", new Color(0.18f, 0.34f, 0.16f), 0.82f);
            Material stone = MakeMaterial("M_Stone", new Color(0.31f, 0.34f, 0.36f), 0.9f);
            Material wood = MakeMaterial("M_Wood", new Color(0.30f, 0.16f, 0.08f), 0.88f);
            Material mushroom = MakeMaterial("M_Mushroom", new Color(0.64f, 0.10f, 0.07f), 0.72f);

            CreateGround(ground);
            CreateCourse(stone, wood, mushroom);
            GameObject player = CreatePlayer();
            CreateCamera(player.transform);
            CreateLighting();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            Selection.activeGameObject = player;
            AssetDatabase.SaveAssets();
            Debug.Log("Gnomes Day test forest created successfully.");
        }

        private static Material MakeMaterial(string name, Color color, float smoothness)
        {
            string path = $"Assets/Materials/{name}.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            material.color = color;
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 1f - smoothness);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void CreateGround(Material material)
        {
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Mossy Clearing";
            ground.transform.localScale = new Vector3(3.5f, 1f, 3.5f);
            ground.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static void CreateCourse(Material stone, Material wood, Material mushroom)
        {
            CreateBlock("Low Step", new Vector3(4f, 0.35f, 2f), new Vector3(2.2f, 0.7f, 2.2f), stone);
            CreateBlock("High Step", new Vector3(6.4f, 0.8f, 2f), new Vector3(2.2f, 1.6f, 2.2f), stone);
            CreateBlock("Climb Wall", new Vector3(9.2f, 1.65f, 2f), new Vector3(1.1f, 3.3f, 4.5f), stone);
            CreateBlock("Balance Log", new Vector3(-4f, 0.65f, 3f), new Vector3(0.85f, 0.85f, 7f), wood, new Vector3(0f, 0f, 90f));

            for (int i = 0; i < 7; i++)
            {
                float angle = i * Mathf.PI * 2f / 7f;
                Vector3 p = new Vector3(Mathf.Cos(angle) * 12f, 0.45f, Mathf.Sin(angle) * 12f);
                CreateBlock($"Forest Rock {i + 1}", p, new Vector3(1.6f + (i % 3) * 0.35f, 0.9f + (i % 2) * 0.45f, 1.4f), stone, new Vector3(i * 7f, i * 19f, i * 11f));
            }

            for (int i = 0; i < 5; i++)
            {
                Vector3 p = new Vector3(-7f + i * 2.1f, 0.35f, -5.5f + (i % 2) * 1.4f);
                GameObject stem = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                stem.name = $"Mushroom {i + 1} Stem";
                stem.transform.position = p;
                stem.transform.localScale = new Vector3(0.18f, 0.35f, 0.18f);
                GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                cap.name = $"Mushroom {i + 1} Cap";
                cap.transform.position = p + Vector3.up * 0.47f;
                cap.transform.localScale = new Vector3(0.65f, 0.22f, 0.65f);
                cap.GetComponent<Renderer>().sharedMaterial = mushroom;
            }
        }

        private static GameObject CreateBlock(string name, Vector3 position, Vector3 scale, Material material, Vector3 rotation = default)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(rotation));
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go;
        }

        private static GameObject CreatePlayer()
        {
            GameObject player = new GameObject("Gnome Player");
            player.transform.position = new Vector3(0f, 0.05f, -3f);
            CharacterController cc = player.AddComponent<CharacterController>();
            cc.radius = 0.48f;
            cc.height = 2.05f;
            cc.center = new Vector3(0f, 1.03f, 0f);
            cc.stepOffset = 0.34f;
            cc.slopeLimit = 48f;

            GameObject visualContainer = new GameObject("Jelly Visual Root");
            visualContainer.transform.SetParent(player.transform, false);
            visualContainer.transform.localScale = Vector3.one * 0.72f;

            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Trail Gnome Sculpt.blend");
            if (model != null)
            {
                GameObject instance = PrefabUtility.InstantiatePrefab(model) as GameObject;
                instance.name = "Trail Gnome Sculpt";
                instance.transform.SetParent(visualContainer.transform, false);
                instance.transform.localPosition = Vector3.zero;
                instance.transform.localRotation = Quaternion.identity;
                foreach (Camera importedCamera in instance.GetComponentsInChildren<Camera>(true)) importedCamera.gameObject.SetActive(false);
                foreach (Light importedLight in instance.GetComponentsInChildren<Light>(true)) importedLight.gameObject.SetActive(false);
                foreach (Transform importedTransform in instance.GetComponentsInChildren<Transform>(true))
                {
                    // The Blender master file still contains the original blocking cube.
                    // Keep authored parts such as Cube.002+ (the backpack), but hide this stray object.
                    if (importedTransform.name == "Cube")
                        importedTransform.gameObject.SetActive(false);
                }
            }
            else
            {
                GameObject capsule = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                capsule.name = "Import Placeholder";
                capsule.transform.SetParent(visualContainer.transform, false);
                capsule.transform.localPosition = Vector3.up;
            }

            GnomeMotor motor = player.AddComponent<GnomeMotor>();
            motor.VisualRoot = visualContainer.transform;
            return player;
        }

        private static void CreateCamera(Transform target)
        {
            GameObject cameraObject = new GameObject("Main Camera");
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.nearClipPlane = 0.08f;
            camera.farClipPlane = 220f;
            camera.fieldOfView = 52f;
            cameraObject.transform.position = new Vector3(0f, 4f, -9f);
            ThirdPersonCamera follow = cameraObject.AddComponent<ThirdPersonCamera>();
            follow.Target = target;
            cameraObject.AddComponent<AudioListener>();
        }

        private static void CreateLighting()
        {
            GameObject sun = new GameObject("Warm Sun");
            Light light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.83f, 0.62f);
            light.intensity = 1.35f;
            light.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.34f, 0.42f, 0.5f);
            RenderSettings.ambientEquatorColor = new Color(0.24f, 0.30f, 0.23f);
            RenderSettings.ambientGroundColor = new Color(0.12f, 0.10f, 0.08f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.34f, 0.40f, 0.34f);
            RenderSettings.fogDensity = 0.008f;
        }
    }
}

