using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GnomesDay.Editor
{
    // URP migration (stage 3): creates Assets/Art/URP/GD_URP.asset + GD_URP_Renderer.asset (forward, SSAO, sun-shaft
    // full screen pass), assigns it to Graphics and every Quality level, builds the day / night Volume profiles
    // (GDPostSetup) and moves the few Standard-shader materials to URP/Lit. Safe to run again (updates in place).
    // Menu: Gnomes Day/Setup URP     batch: -executeMethod GnomesDay.Editor.GDURPSetup.RunBatch
    public static class GDURPSetup
    {
        private const string Dir = "Assets/Art/URP";
        private const string AssetPath = Dir + "/GD_URP.asset";
        private const string RendererPath = Dir + "/GD_URP_Renderer.asset";
        private const string HighPath = Dir + "/GD_URP_High.asset";
        private const string ShaftMaterialPath = Dir + "/GD_SunShafts.mat";
        private const string UrpPackage = "Packages/com.unity.render-pipelines.universal";

        [MenuItem("Gnomes Day/Setup URP")]
        public static void Setup() => Ensure();

        public static void RunBatch()
        {
            try { Ensure(); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        public static UniversalRenderPipelineAsset Ensure()
        {
            Directory.CreateDirectory(Dir);
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (!renderer)
            {
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                renderer.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(UrpPackage + "/Runtime/Data/PostProcessData.asset");
                AssetDatabase.CreateAsset(renderer, RendererPath);
                ResourceReloader.TryReloadAllNullIn(renderer, UrpPackage);
            }
            renderer.renderingMode = RenderingMode.Forward;
            renderer.depthPrimingMode = DepthPrimingMode.Disabled;
            renderer.copyDepthMode = CopyDepthMode.AfterOpaques;   // MagicMist and soft particles read depth in transparents

            var ssao = Feature<ScreenSpaceAmbientOcclusion>(renderer, "SSAO");
            var so = new SerializedObject(ssao);
            so.FindProperty("m_Settings.Intensity").floatValue = 1.4f;
            so.FindProperty("m_Settings.Radius").floatValue = .3f;
            so.FindProperty("m_Settings.DirectLightingStrength").floatValue = .2f;
            so.FindProperty("m_Settings.Downsample").boolValue = true;     // GTX 1650-class budget
            so.FindProperty("m_Settings.Falloff").floatValue = 60f;
            so.FindProperty("m_Settings.Samples").enumValueIndex = 2;       // Low (4 samples): GTX 1650 budget
            so.FindProperty("m_Settings.BlurQuality").enumValueIndex = 1;   // Gaussian
            so.ApplyModifiedPropertiesWithoutUndo();

            var shafts = Feature<FullScreenPassRendererFeature>(renderer, "GD Sun Shafts");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(ShaftMaterialPath);
            if (!mat)
            {
                mat = new Material(Shader.Find("Hidden/GnomesDay/SunShafts"));
                AssetDatabase.CreateAsset(mat, ShaftMaterialPath);
            }
            shafts.passMaterial = mat;
            shafts.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingPostProcessing;
            shafts.requirements = ScriptableRenderPassInput.Color | ScriptableRenderPassInput.Depth;
            shafts.fetchColorBuffer = true;
            EditorUtility.SetDirty(renderer);

            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetPath);
            if (!asset)
            {
                asset = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(asset, AssetPath);
            }
            asset.supportsHDR = true;
            asset.msaaSampleCount = 1;            // SMAA on the camera instead
            asset.renderScale = 1f;
            asset.supportsCameraDepthTexture = true;
            asset.supportsCameraOpaqueTexture = false;
            asset.shadowDistance = 75f;
            asset.shadowCascadeCount = 3;
            asset.useSRPBatcher = true;
            var a = new SerializedObject(asset);
            a.FindProperty("m_MainLightShadowmapResolution").intValue = 2048;
            a.FindProperty("m_AdditionalLightsRenderingMode").intValue = (int)LightRenderingMode.PerPixel;
            a.FindProperty("m_AdditionalLightsPerObjectLimit").intValue = 6;
            a.FindProperty("m_AdditionalLightShadowsSupported").boolValue = false;
            a.FindProperty("m_SoftShadowsSupported").boolValue = true;
            a.FindProperty("m_Cascade3Split").vector2Value = new Vector2(.12f, .38f);
            a.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);

            // "High" and below: the same renderer at 0.85 render scale, 2 shadow cascades / 60 m (GTX 1650-class at 1080p).
            // "Very High" and "Ultra" keep the full asset. The Windows default quality is High.
            var high = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(HighPath);
            if (!high) { high = UniversalRenderPipelineAsset.Create(renderer); AssetDatabase.CreateAsset(high, HighPath); }
            EditorUtility.CopySerialized(asset, high);
            high.name = "GD_URP_High";
            high.renderScale = .85f;
            high.shadowDistance = 60f;
            high.shadowCascadeCount = 2;
            EditorUtility.SetDirty(high);

            GraphicsSettings.defaultRenderPipeline = asset;
            int current = QualitySettings.GetQualityLevel();
            int highIndex = System.Array.IndexOf(QualitySettings.names, "High");
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = highIndex >= 0 && i <= highIndex ? high : asset;
            }
            QualitySettings.SetQualityLevel(current, false);
            // (the Windows default quality "Standalone: 3" = High is set in ProjectSettings/QualitySettings.asset)

            GDPostSetup.Ensure(false);
            int converted = ConvertStandardMaterials();
            AssetDatabase.SaveAssets();
            Debug.Log($"URP setup: {AssetPath} active on {QualitySettings.names.Length} quality levels, renderer features " +
                      string.Join(", ", renderer.rendererFeatures.Where(f => f).Select(f => f.name)) + $", {converted} Standard materials moved to URP/Lit");
            return asset;
        }

        private static T Feature<T>(UniversalRendererData renderer, string name) where T : ScriptableRendererFeature
        {
            var existing = renderer.rendererFeatures.OfType<T>().FirstOrDefault();
            if (existing) return existing;
            var feature = ScriptableObject.CreateInstance<T>();
            feature.name = name;
            AssetDatabase.AddObjectToAsset(feature, renderer);
            renderer.rendererFeatures.Add(feature);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long id);
            var so = new SerializedObject(renderer);
            var map = so.FindProperty("m_RendererFeatureMap");
            map.arraySize++;
            map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id;
            so.ApplyModifiedPropertiesWithoutUndo();
            feature.Create();
            renderer.SetDirty();
            return feature;
        }

        // Built-in Standard -> URP/Lit, keeping colour, albedo texture, smoothness and normal map.
        private static int ConvertStandardMaterials()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            int n = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!m || !m.shader || (m.shader.name != "Standard" && m.shader.name != "Hidden/InternalErrorShader" &&
                                        !File.ReadAllText(path).Contains("fileID: 46, guid: 0000000000000000f000000000000000"))) continue;
                Color c = m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
                Texture main = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
                Texture bump = m.HasProperty("_BumpMap") ? m.GetTexture("_BumpMap") : null;
                float smooth = m.HasProperty("_Glossiness") ? m.GetFloat("_Glossiness") : .3f;
                m.shader = lit;
                m.SetColor("_BaseColor", c);
                if (main) m.SetTexture("_BaseMap", main);
                if (bump) { m.SetTexture("_BumpMap", bump); m.EnableKeyword("_NORMALMAP"); }
                m.SetFloat("_Smoothness", smooth);
                EditorUtility.SetDirty(m);
                n++;
            }
            return n;
        }
    }
}
