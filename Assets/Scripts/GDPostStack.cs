using UnityEngine;
using UnityEngine.Rendering.PostProcessing;

namespace GnomesDay
{
    // Global Volume for the Built-in pipeline (Post Processing Stack v2): Bloom, Color Grading with ACES tonemapping,
    // light Vignette, ambient occlusion and Gnomes Day sun shafts. Two global volumes (day / night profiles from
    // Resources/GDPostConfig, editable in the inspector) are cross-faded by TrailAtmosphere's time of day.
    public sealed class GDPostStack : MonoBehaviour
    {
        public PostProcessVolume day, night;
        public static Vector3 SunDirection = new Vector3(.4f, .6f, .3f);   // towards the sun, world space
        public static Color SunColor = new Color(1f, .85f, .6f);
        public static float NightBlend;

        public static bool Attach(Camera cam)
        {
            var cfg = Resources.Load<GDPostConfig>("GDPostConfig");
            if (!cam || !cfg || !cfg.resources || !cfg.day) return false;
            var layer = cam.GetComponent<PostProcessLayer>();
            if (!layer)
            {
                layer = cam.gameObject.AddComponent<PostProcessLayer>();
                layer.Init(cfg.resources);
            }
            layer.volumeTrigger = cam.transform;
            layer.volumeLayer = 1 << cfg.volumeLayer;
            layer.antialiasingMode = PostProcessLayer.Antialiasing.SubpixelMorphologicalAntialiasing;
            layer.subpixelMorphologicalAntialiasing.quality = SubpixelMorphologicalAntialiasing.Quality.Medium;
            layer.stopNaNPropagation = true;
            cam.allowHDR = true;
            cam.depthTextureMode |= DepthTextureMode.Depth;
            if (cam.GetComponent<TrailFinish>()) cam.GetComponent<TrailFinish>().enabled = false;

            var stack = FindAnyObjectByType<GDPostStack>();
            if (!stack)
            {
                var go = new GameObject("GD_GlobalVolume") { layer = cfg.volumeLayer };
                stack = go.AddComponent<GDPostStack>();
                stack.day = Volume(go, cfg.day, 10);
                stack.night = Volume(go, cfg.night ? cfg.night : cfg.day, 11);
            }
            stack.SetNight(NightBlend);
            return true;
        }

        private static PostProcessVolume Volume(GameObject go, PostProcessProfile profile, float priority)
        {
            var v = go.AddComponent<PostProcessVolume>();
            v.isGlobal = true;
            v.priority = priority;
            v.sharedProfile = profile;
            return v;
        }

        public void SetNight(float t)
        {
            NightBlend = t;
            if (day) day.weight = 1;
            if (night) night.weight = t;
        }

        // Called by TrailAtmosphere whenever the light changes.
        public static void Sync(Light sun, float nightBlend)
        {
            if (sun)
            {
                SunDirection = -sun.transform.forward;
                SunColor = sun.color;
            }
            NightBlend = nightBlend;
            GDProbeTint.Apply(nightBlend);
            var stack = FindAnyObjectByType<GDPostStack>();
            if (stack) stack.SetNight(nightBlend);
        }
    }
}
