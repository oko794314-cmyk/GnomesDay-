using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GnomesDay.Editor
{
    // Real-time quality for the Sleeping Oak Valley (and every map on the same URP assets):
    //   STP upscaling + temporal AA (thin grass / needles stop shimmering; High keeps its 0.85 render scale),
    //   3 shadow cascades out to 85 m at 2048, and the valley's own grade (deeper Carpathian greens, warm light,
    //   cool shadows, gentle vignette) instead of the over-saturated storybook day profile.
    public static partial class TrailBuilder
    {
        private static void OakRenderQuality()
        {
            foreach (var path in new[] { "Assets/Art/URP/GD_URP.asset", "Assets/Art/URP/GD_URP_High.asset" })
            {
                var a = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
                if (!a) continue;
                a.upscalingFilter = UpscalingFilterSelection.STP;
                a.msaaSampleCount = 1;
                a.shadowCascadeCount = 3;
                a.shadowDistance = path.Contains("High") ? 80f : 95f;
                var so = new SerializedObject(a);
                so.FindProperty("m_MainLightShadowmapResolution").intValue = 2048;
                so.FindProperty("m_Cascade3Split").vector2Value = new Vector2(.09f, .3f);
                var soft = so.FindProperty("m_SoftShadowQuality");
                if (soft != null) soft.intValue = 3;   // High
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(a);
            }
            AssetDatabase.SaveAssets();
        }

        private static void OakGrade(Transform root)
        {
            string path = OakDir + "/OV_Grade.asset";
            var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (!p) { p = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(p, path); }
            T Get<T>() where T : VolumeComponent
            {
                if (p.TryGet(out T c)) return c;
                c = p.Add<T>(true); c.name = typeof(T).Name; AssetDatabase.AddObjectToAsset(c, p); return c;
            }
            var ca = Get<ColorAdjustments>();
            ca.postExposure.Override(.05f); ca.saturation.Override(2f); ca.contrast.Override(20f);
            var smh = Get<ShadowsMidtonesHighlights>();
            smh.shadows.Override(new Vector4(.95f, .98f, 1.08f, -.02f));
            smh.midtones.Override(new Vector4(1.02f, 1f, .96f, 0f));
            smh.highlights.Override(new Vector4(1.05f, 1.02f, .94f, .02f));
            var vig = Get<Vignette>(); vig.intensity.Override(.2f); vig.smoothness.Override(.5f);
            EditorUtility.SetDirty(p);
            var v = new GameObject("Oak valley grade (volume)").AddComponent<Volume>();
            v.transform.SetParent(root, false);
            v.isGlobal = true; v.priority = 20; v.sharedProfile = p;
        }

        // a deeper, less lime copy of the kit grass for this valley
        private static Material OakGrassTint(Material src, string name, Color tint)
        {
            if (!src) return src;
            string path = $"{OakDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(src); AssetDatabase.CreateAsset(m, path); }
            m.CopyPropertiesFromMaterial(src); m.shader = src.shader;
            if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
