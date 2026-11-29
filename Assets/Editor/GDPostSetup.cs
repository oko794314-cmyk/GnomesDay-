using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.PostProcessing;

namespace GnomesDay.Editor
{
    // Creates the Global Volume profiles (Assets/Art/Post/GD_Post_Day / GD_Post_Night) and Resources/GDPostConfig.
    // Existing profiles are kept as they are, so inspector tweaks survive; "Reset" rewrites them with the defaults.
    public static class GDPostSetup
    {
        private const string Dir = "Assets/Art/Post";

        [MenuItem("Gnomes Day/Setup Post Processing")]
        public static void Setup() => Ensure(false);

        [MenuItem("Gnomes Day/Reset Post Processing Profiles")]
        public static void Reset() => Ensure(true);

        public static void RunBatchReset()
        {
            try { Ensure(true); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        public static void RunBatch()
        {
            try { Ensure(false); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        public static GDPostConfig Ensure(bool reset)
        {
            Directory.CreateDirectory(Dir);
            Directory.CreateDirectory("Assets/Resources");
            var day = Profile("GD_Post_Day", reset, false);
            var night = Profile("GD_Post_Night", reset, true);
            const string cfgPath = "Assets/Resources/GDPostConfig.asset";
            var cfg = AssetDatabase.LoadAssetAtPath<GDPostConfig>(cfgPath);
            if (!cfg) { cfg = ScriptableObject.CreateInstance<GDPostConfig>(); AssetDatabase.CreateAsset(cfg, cfgPath); }
            cfg.resources = AssetDatabase.LoadAssetAtPath<PostProcessResources>("Packages/com.unity.postprocessing/PostProcessing/PostProcessResources.asset");
            cfg.day = day; cfg.night = night;
            EditorUtility.SetDirty(cfg);
            AssetDatabase.SaveAssets();
            Debug.Log($"Post processing: config {(cfg.resources ? "ok" : "MISSING resources")}, profiles {day.name}, {night.name}");
            return cfg;
        }

        private static PostProcessProfile Profile(string name, bool reset, bool isNight)
        {
            string path = $"{Dir}/{name}.asset";
            var p = AssetDatabase.LoadAssetAtPath<PostProcessProfile>(path);
            if (p && !reset) return p;
            if (!p) { p = ScriptableObject.CreateInstance<PostProcessProfile>(); AssetDatabase.CreateAsset(p, path); }
            foreach (var s in p.settings.ToArray()) { p.RemoveSettings(s.GetType()); Object.DestroyImmediate(s, true); }

            var bloom = Add<Bloom>(p);
            On(bloom.intensity, isNight ? 2.4f : 1.1f); On(bloom.threshold, isNight ? .8f : 1.05f);
            On(bloom.softKnee, .6f); On(bloom.diffusion, isNight ? 8f : 7f);
            On(bloom.color, isNight ? new Color(.85f, .9f, 1.1f) : new Color(1.05f, .96f, .85f));

            var cg = Add<ColorGrading>(p);
            On(cg.gradingMode, GradingMode.HighDefinitionRange);
            On(cg.tonemapper, Tonemapper.ACES);
            On(cg.postExposure, isNight ? .2f : .05f);
            On(cg.temperature, isNight ? -14f : 7f);
            On(cg.tint, isNight ? 4f : 2f);
            On(cg.saturation, isNight ? 8f : 12f);
            On(cg.contrast, isNight ? 4f : 10f);
            On(cg.lift, isNight ? new Vector4(.95f, .98f, 1.08f, .02f) : new Vector4(1f, .98f, .96f, .02f));
            On(cg.gain, isNight ? new Vector4(.95f, 1f, 1.1f, 0f) : new Vector4(1.04f, 1f, .94f, 0f));

            var vig = Add<Vignette>(p);
            On(vig.intensity, isNight ? .26f : .16f); On(vig.smoothness, .45f); On(vig.roundness, .9f);
            On(vig.color, isNight ? new Color(.02f, .03f, .08f) : new Color(.12f, .08f, .04f));

            var ao = Add<AmbientOcclusion>(p);
            On(ao.mode, AmbientOcclusionMode.MultiScaleVolumetricObscurance);
            On(ao.intensity, isNight ? .55f : .7f); On(ao.thicknessModifier, 1.4f);
            On(ao.color, isNight ? new Color(.02f, .03f, .07f) : new Color(.07f, .05f, .03f));

            var shafts = Add<GDSunShafts>(p);
            On(shafts.intensity, isNight ? .35f : .9f); On(shafts.length, .75f); On(shafts.sunRadius, .55f);
            On(shafts.tint, isNight ? new Color(.6f, .75f, 1f) : new Color(1f, .86f, .62f));

            EditorUtility.SetDirty(p);
            return p;
        }

        private static T Add<T>(PostProcessProfile p) where T : PostProcessEffectSettings
        {
            var s = p.AddSettings<T>();
            s.enabled.Override(true);
            s.name = typeof(T).Name;
            s.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(s, p);
            return s;
        }

        private static void On<T>(ParameterOverride<T> param, T value) => param.Override(value);
    }
}
