using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GnomesDay
{
    // Global post-processing for URP: two global Volumes (day / night profiles from Resources/GDPostConfig, editable in
    // the inspector) cross-faded by TrailAtmosphere's time of day. Profiles: Bloom, ACES tonemapping, white balance,
    // colour adjustments, lift/gamma/gain, vignette and Gnomes Day sun shafts. SSAO and the sun-shaft pass are
    // renderer features of the GD URP renderer (Assets/Art/URP); temporal AA is set on the camera here.
    public sealed class GDPostStack : MonoBehaviour
    {
        public Volume day, night;
        private Camera cam;
        public static Vector3 SunDirection = new Vector3(.4f, .6f, .3f);   // towards the sun, world space
        public static Color SunColor = new Color(1f, .85f, .6f);
        public static float NightBlend;

        public static bool Attach(Camera camera)
        {
            var cfg = Resources.Load<GDPostConfig>("GDPostConfig");
            if (!camera || !cfg || !cfg.day) return false;
            var data = camera.GetUniversalAdditionalCameraData();
            if (data)
            {
                data.renderPostProcessing = true;
                // temporal AA (with STP upscaling in the URP asset): thin grass and needles stop shimmering
                data.antialiasing = AntialiasingMode.TemporalAntiAliasing;
                data.antialiasingQuality = AntialiasingQuality.High;
                data.stopNaN = true;
                data.volumeLayerMask = 1 << cfg.volumeLayer;
                data.volumeTrigger = camera.transform;
                data.requiresDepthTexture = true;
            }
            camera.allowHDR = true;
            if (camera.GetComponent<TrailFinish>()) camera.GetComponent<TrailFinish>().enabled = false;

            var stack = FindAnyObjectByType<GDPostStack>();
            if (!stack)
            {
                var go = new GameObject("GD_GlobalVolume") { layer = cfg.volumeLayer };
                stack = go.AddComponent<GDPostStack>();
                stack.day = Volume(go, cfg.day, 10);
                stack.night = Volume(go, cfg.night ? cfg.night : cfg.day, 11);
            }
            stack.cam = camera;
            stack.SetNight(NightBlend);
            return true;
        }

        private static Volume Volume(GameObject go, VolumeProfile profile, float priority)
        {
            var v = go.AddComponent<Volume>();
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

        private void LateUpdate()
        {
            if (!cam) cam = Camera.main;
            GDSunShafts.Feed(cam);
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
