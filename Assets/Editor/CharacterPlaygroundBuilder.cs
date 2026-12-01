using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GnomesDay.Editor
{
    public static class CharacterPlaygroundBuilder
    {
        private const string ScenePath = "Assets/Scenes/CharacterPlayground.unity";
        private const string CharacterPath = "Assets/Characters/Rowan_CharacterOverhaul.fbx";

        [MenuItem("Gnomes Day/Build Character Playground")]
        public static void Build()
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterPath);
            if (!source) throw new System.InvalidOperationException("Character overhaul FBX has not imported yet.");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var floor = MakeMaterial("Playground moss", new Color(.19f, .34f, .24f), .08f);
            var timber = MakeMaterial("Playground timber", new Color(.25f, .12f, .06f), .12f);
            var stone = MakeMaterial("Playground stone", new Color(.24f, .29f, .33f), .04f);
            var glow = MakeMaterial("Playground rune", new Color(.21f, .72f, .74f), .21f);

            Cube("Moss test floor", Vector3.zero, new Vector3(18, .32f, 18), floor);
            Cube("Step one", new Vector3(-3, .3f, 3.7f), new Vector3(2.4f, .6f, 1.1f), timber);
            Cube("Step two", new Vector3(-3, .75f, 4.65f), new Vector3(2.4f, 1.5f, 1.1f), timber);
            Cube("Step three", new Vector3(-3, 1.35f, 5.6f), new Vector3(2.4f, 2.7f, 1.1f), timber);
            Cube("Climb wall", new Vector3(3.6f, 2.25f, 4.8f), new Vector3(3.3f, 4.5f, .55f), stone);
            Cube("Soft ramp", new Vector3(4.7f, .47f, -3.6f), new Vector3(4.5f, .94f, 3), floor).transform.rotation = Quaternion.Euler(0, 0, -13);
            Cube("Rune platform", new Vector3(0, .18f, -3.7f), new Vector3(2.8f, .36f, 2.8f), glow);

            var character = (GameObject)PrefabUtility.InstantiatePrefab(source);
            character.name = "Rowan Character Overhaul";
            character.transform.position = new Vector3(0, .16f, 0);
            // Blender's animated armature exports with its rest-forward axis on Unity's XZ plane.
            // Rotate the imported root once so clips keep their authored local axes.
            character.transform.rotation = Quaternion.Euler(-90, 180, 0);
            var renderers = character.GetComponentsInChildren<Renderer>();
            var bounds = renderers.Aggregate(new Bounds(character.transform.position, Vector3.zero), (value, renderer) =>
            {
                value.Encapsulate(renderer.bounds);
                return value;
            });
            character.transform.localScale *= 1.45f / Mathf.Max(.001f, bounds.size.y);

            var animator = character.GetComponentInChildren<Animator>();
            if (animator)
            {
                string controllerPath = "Assets/Characters/Rowan_CharacterOverhaul.controller";
                var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath) ?? AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
                controller.layers[0].stateMachine.states.ToList().ForEach(state => controller.layers[0].stateMachine.RemoveState(state.state));
                foreach (var clip in AssetDatabase.LoadAllAssetsAtPath(CharacterPath).OfType<AnimationClip>().Where(clip => clip.name.StartsWith("GD_")))
                {
                    var state = controller.layers[0].stateMachine.AddState(clip.name);
                    state.motion = clip;
                    state.speed = clip.name == "GD_Run" ? 1.15f : 1f;
                    if (clip.name == "GD_Idle") controller.layers[0].stateMachine.defaultState = state;
                }
                animator.runtimeAnimatorController = controller;
            }

            var key = new GameObject("Warm key light").AddComponent<Light>();
            key.type = LightType.Directional;
            key.transform.rotation = Quaternion.Euler(48, -36, 0);
            key.color = new Color(1f, .76f, .51f);
            key.intensity = 1.25f;
            key.shadows = LightShadows.Soft;
            var fill = new GameObject("Cool fill light").AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.transform.rotation = Quaternion.Euler(34, 138, 0);
            fill.color = new Color(.44f, .67f, 1f);
            fill.intensity = .42f;

            var camera = new GameObject("Playground Camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.transform.position = new Vector3(2.05f, 1.45f, -3.25f);
            camera.transform.LookAt(character.transform.position + Vector3.up * .72f);
            camera.fieldOfView = 49;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.05f, .09f, .13f);
            camera.gameObject.AddComponent<AudioListener>();

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.18f, .28f, .42f);
            RenderSettings.ambientEquatorColor = new Color(.12f, .18f, .16f);
            RenderSettings.ambientGroundColor = new Color(.045f, .055f, .06f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(.07f, .11f, .14f);
            RenderSettings.fogDensity = .024f;
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("Character Playground saved with " + renderers.Length + " renderers.");
        }

        private static GameObject Cube(string name, Vector3 position, Vector3 scale, Material material)
        {
            var objectInstance = GameObject.CreatePrimitive(PrimitiveType.Cube);
            objectInstance.name = name;
            objectInstance.transform.position = position;
            objectInstance.transform.localScale = scale;
            objectInstance.GetComponent<Renderer>().sharedMaterial = material;
            return objectInstance;
        }

        private static Material MakeMaterial(string name, Color color, float smoothness)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name, color = color };
            material.SetFloat("_Smoothness", smoothness);
            return material;
        }
    }
}
