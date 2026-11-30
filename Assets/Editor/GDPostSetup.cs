using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GnomesDay.Editor
{
    // Creates the URP Volume profiles (Assets/Art/Post/GD_URP_Day / GD_URP_Night) and Resources/GDPostConfig.
    // Existing profiles are kept as they are, so inspector tweaks survive; "Reset" rewrites them with the defaults.
    // Light Fantasy day (warm, saturated, coloured shadows), fairy-tale night (cool, readable); Neutral tonemapping.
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
            var day = Profile("GD_URP_Day", reset, false);
            var night = Profile("GD_URP_Night", reset, true);
            const string cfgPath = "Assets/Resources/GDPostConfig.asset";
            var cfg = AssetDatabase.LoadAssetAtPath<GDPostConfig>(cfgPath);
            if (!cfg) { cfg = ScriptableObject.CreateInstance<GDPostConfig>(); AssetDatabase.CreateAsset(cfg, cfgPath); }
            cfg.day = day; cfg.night = night;
            EditorUtility.SetDirty(cfg);
            AssetDatabase.SaveAssets();
            Debug.Log($"Post processing (URP): profiles {day.name}, {night.name}");
            return cfg;
        }

        private static VolumeProfile Profile(string name, bool reset, bool isNight)
        {
            string path = $"{Dir}/{name}.asset";
            var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (p && !reset) return p;
            if (!p) { p = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(p, path); }
            foreach (var c in p.components.ToArray()) { p.Remove(c.GetType()); Object.DestroyImmediate(c, true); }

            // Day = "Light Fantasy" (Kena / Trine): warm sun, rich colour, clear light/shadow contrast, soft coloured
            // (cool violet-blue) shadows. Night = fairy-tale dark but readable: cool, low saturation, glows bloom.
            // Neutral tonemapping keeps the storybook mid-tones (ACES crushed them on these scenes).
            var bloom = Add<Bloom>(p);
            bloom.intensity.Override(isNight ? 1.0f : .6f);
            bloom.threshold.Override(isNight ? .8f : .95f);
            bloom.scatter.Override(isNight ? .75f : .7f);
            bloom.tint.Override(isNight ? new Color(.85f, .9f, 1.1f) : new Color(1.06f, .95f, .82f));

            var tone = Add<Tonemapping>(p);
            tone.mode.Override(TonemappingMode.Neutral);

            var wb = Add<WhiteBalance>(p);
            wb.temperature.Override(isNight ? -18f : 4f);
            wb.tint.Override(isNight ? 6f : -3f);

            var ca = Add<ColorAdjustments>(p);
            ca.postExposure.Override(isNight ? .95f : .65f);
            ca.saturation.Override(isNight ? 2f : 30f);
            ca.contrast.Override(isNight ? 6f : 16f);

            var split = Add<SplitToning>(p);
            split.shadows.Override(isNight ? new Color(.42f, .47f, .62f) : new Color(.50f, .50f, .60f));
            split.highlights.Override(isNight ? new Color(.72f, .82f, 1f) : new Color(1f, .92f, .78f));
            split.balance.Override(isNight ? -10f : 0f);

            var smh = Add<ShadowsMidtonesHighlights>(p);
            smh.shadows.Override(isNight ? new Vector4(.98f, 1f, 1.1f, .1f) : new Vector4(1f, 1f, 1.04f, .06f));
            smh.midtones.Override(isNight ? new Vector4(1f, 1f, 1.04f, .02f) : new Vector4(1.02f, 1f, .97f, .03f));
            smh.highlights.Override(isNight ? new Vector4(1f, 1f, 1f, 0f) : new Vector4(1.04f, 1.01f, .95f, 0f));

            var vig = Add<Vignette>(p);
            vig.intensity.Override(isNight ? .26f : .12f);
            vig.smoothness.Override(.45f);
            vig.color.Override(isNight ? new Color(.02f, .03f, .08f) : new Color(.14f, .09f, .05f));

            var shafts = Add<GDSunShafts>(p);
            shafts.intensity.Override(isNight ? .35f : .9f);
            shafts.length.Override(.75f);
            shafts.sunRadius.Override(.55f);
            shafts.tint.Override(isNight ? new Color(.6f, .75f, 1f) : new Color(1f, .86f, .62f));

            EditorUtility.SetDirty(p);
            return p;
        }

        private static T Add<T>(VolumeProfile p) where T : VolumeComponent
        {
            var c = p.Add<T>(true);
            c.name = typeof(T).Name;
            c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(c, p);
            return c;
        }
    }
}
