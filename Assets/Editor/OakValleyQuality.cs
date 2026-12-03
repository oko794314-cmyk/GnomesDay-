using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using D = GnomesDay.World.OakValleyDesign;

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
            // PEAK-like: milky, slightly desaturated, lifted shadows, cream highlights (no harsh contrast)
            ca.postExposure.Override(0f); ca.saturation.Override(-4f); ca.contrast.Override(14f);
            var lgg = Get<LiftGammaGain>();
            lgg.lift.Override(new Vector4(1f, 1.01f, 1.05f, .035f));
            lgg.gain.Override(new Vector4(1.04f, 1.01f, .95f, 0f));
            var smh = Get<ShadowsMidtonesHighlights>();
            smh.shadows.Override(new Vector4(.95f, .98f, 1.08f, -.02f));
            smh.midtones.Override(new Vector4(1.02f, 1f, .96f, 0f));
            smh.highlights.Override(new Vector4(1.05f, 1.02f, .94f, .02f));
            var vig = Get<Vignette>(); vig.intensity.Override(.16f); vig.smoothness.Override(.5f);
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

        // Painted clouds: soft procedural cloud textures on big billboards in a ring high around the valley.
        private static void OakClouds(Transform root) => OakClouds(root, new Vector3(D.Size * .5f, 0, D.Size * .5f), 1300f, 520f);

        private static void OakClouds(Transform root, Vector3 centre, float ringRadius, float baseHeight)
        {
            var parent = new GameObject("Painted clouds").transform; parent.SetParent(root, false);
            var mats = new Material[4];
            for (int k = 0; k < mats.Length; k++)
            {
                string texPath = $"{OakDir}/OV_Cloud_{k}.png";
                if (!System.IO.File.Exists(texPath))
                {
                    const int W = 512, H = 256;
                    var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
                    var rnd = new System.Random(k * 13 + 5);
                    var puffs = new System.Collections.Generic.List<Vector3>();
                    for (int i = 0; i < 14; i++)
                        puffs.Add(new Vector3((float)(.15 + rnd.NextDouble() * .7) * W, (float)(.35 + rnd.NextDouble() * .25) * H, (float)(.10 + rnd.NextDouble() * .16) * W));
                    for (int y = 0; y < H; y++)
                        for (int x = 0; x < W; x++)
                        {
                            float a = 0;
                            foreach (var p in puffs)
                            {
                                float d = new Vector2((x - p.x) * .8f, (y - p.y) * 1.6f).magnitude / p.z;
                                a = Mathf.Max(a, 1 - d * d);
                            }
                            float n = Mathf.PerlinNoise(x * .02f + k * 9, y * .02f) * .5f + Mathf.PerlinNoise(x * .06f, y * .06f + k) * .25f;
                            a = Mathf.Clamp01((a + n - .45f) * 2.2f) * Mathf.Clamp01(y / (H * .25f)) * Mathf.Clamp01((H - y) / (H * .2f));
                            float shade = Mathf.Lerp(.78f, 1f, Mathf.Clamp01(y / (float)H * 1.4f));   // flat, shadowed bellies
                            tex.SetPixel(x, y, new Color(shade, shade * .99f, shade * .97f, a));
                        }
                    tex.Apply();
                    System.IO.File.WriteAllBytes(texPath, tex.EncodeToPNG());
                    Object.DestroyImmediate(tex);
                    AssetDatabase.ImportAsset(texPath);
                    if (AssetImporter.GetAtPath(texPath) is TextureImporter ti) { ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport(); }
                }
                var m = AssetDatabase.LoadAssetAtPath<Material>($"{OakDir}/OV_Cloud_{k}.mat");
                if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, $"{OakDir}/OV_Cloud_{k}.mat"); }
                m.shader = Shader.Find("Universal Render Pipeline/Unlit");
                m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
                m.SetColor("_BaseColor", new Color(1f, .98f, .95f, .92f));
                m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.SetFloat("_Cull", 0); m.renderQueue = 2990;
                EditorUtility.SetDirty(m);
                mats[k] = m;
            }
            var quad = new Mesh { name = "OV_CloudQuad" };
            quad.SetVertices(new[] { new Vector3(-.5f, -.5f, 0), new Vector3(.5f, -.5f, 0), new Vector3(.5f, .5f, 0), new Vector3(-.5f, .5f, 0) });
            quad.SetUVs(0, new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
            quad.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0); quad.RecalculateNormals(); quad.RecalculateBounds();
            quad = Store(quad);
            var rnd2 = new System.Random(71);
            for (int i = 0; i < 26; i++)
            {
                float a = i / 26f * Mathf.PI * 2 + (float)rnd2.NextDouble() * .2f, r = ringRadius + (float)rnd2.NextDouble() * ringRadius * .55f;
                Vector3 p = centre + new Vector3(Mathf.Cos(a) * r, baseHeight + (float)rnd2.NextDouble() * 380f, Mathf.Sin(a) * r);
                var go = new GameObject("Cloud");
                go.transform.SetParent(parent, false);
                go.transform.position = p;
                go.transform.rotation = Quaternion.LookRotation(p - new Vector3(centre.x, p.y, centre.z));
                float s = 500f + (float)rnd2.NextDouble() * 500f;
                go.transform.localScale = new Vector3(s, s * .5f, 1);
                go.AddComponent<MeshFilter>().sharedMesh = quad;
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mats[i % mats.Length];
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            }
        }
    }
}