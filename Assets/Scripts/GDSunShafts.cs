using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace GnomesDay
{
    // Sun shafts settings as a URP Volume override (day / night profiles). The effect itself is a Full Screen Pass
    // renderer feature (Resources/GDSunShafts.shader on the GD URP renderer): the sky seen around the sun is
    // radially gathered toward the sun's screen position and added back, tinted by the sun colour.
    // GDPostStack feeds the per-frame values (sun screen position, fade, tint) as global shader properties.
    [Serializable, VolumeComponentMenu("Gnomes Day/Sun Shafts")]
    public sealed class GDSunShafts : VolumeComponent
    {
        public ClampedFloatParameter intensity = new(.9f, 0f, 3f);
        public ClampedFloatParameter length = new(.75f, .05f, 1.5f);
        public ClampedFloatParameter sunRadius = new(.55f, .1f, 1f);
        public ColorParameter tint = new(new Color(1f, .86f, .62f));

        private static readonly int SunPos = Shader.PropertyToID("_GDSunPos");
        private static readonly int Tint = Shader.PropertyToID("_GDShaftTint");
        private static readonly int Length = Shader.PropertyToID("_GDShaftLength");

        // Called once per frame for the gameplay camera.
        public static void Feed(Camera cam)
        {
            var s = VolumeManager.instance.stack?.GetComponent<GDSunShafts>();
            float fade = 0f;
            Vector3 vp = Vector3.zero;
            if (cam && s != null && s.intensity.value > 0f)
            {
                Vector3 dir = GDPostStack.SunDirection.normalized;
                vp = cam.WorldToViewportPoint(cam.transform.position + dir * 1000f);
                float facing = Mathf.Clamp01(Vector3.Dot(cam.transform.forward, dir) * 1.6f);
                fade = vp.z > 0 ? facing * Mathf.Lerp(1f, .35f, GDPostStack.NightBlend) : 0f;
            }
            Shader.SetGlobalVector(SunPos, new Vector4(vp.x, vp.y, s != null ? s.sunRadius.value : .55f, fade));
            Color tint = s != null ? s.tint.value * Color.Lerp(Color.white, GDPostStack.SunColor, .6f) * s.intensity.value : Color.black;
            Shader.SetGlobalColor(Tint, tint);
            Shader.SetGlobalFloat(Length, s != null ? s.length.value : .75f);
        }
    }
}
