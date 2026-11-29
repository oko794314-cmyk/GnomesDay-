using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.PostProcessing;

namespace GnomesDay
{
    // Volumetric-looking sun shafts for Post Processing v2: the sky seen around the sun (through canopy gaps, past cliffs)
    // is radially blurred toward the sun's screen position and added back, tinted by the sun colour.
    [Serializable]
    [PostProcess(typeof(GDSunShaftsRenderer), PostProcessEvent.BeforeStack, "Gnomes Day/Sun Shafts")]
    public sealed class GDSunShafts : PostProcessEffectSettings
    {
        [Range(0f, 3f)] public FloatParameter intensity = new FloatParameter { value = .9f };
        [Range(.05f, 1.5f)] public FloatParameter length = new FloatParameter { value = .75f };
        [Range(.1f, 1f)] public FloatParameter sunRadius = new FloatParameter { value = .55f };
        public ColorParameter tint = new ColorParameter { value = new Color(1f, .86f, .62f) };

        public override bool IsEnabledAndSupported(PostProcessRenderContext context) =>
            enabled.value && intensity.value > 0;
    }

    public sealed class GDSunShaftsRenderer : PostProcessEffectRenderer<GDSunShafts>
    {
        private static readonly int SunPos = Shader.PropertyToID("_SunPos");
        private static readonly int Params = Shader.PropertyToID("_ShaftParams");
        private static readonly int Tint = Shader.PropertyToID("_ShaftTint");
        private static readonly int ShaftTex = Shader.PropertyToID("_ShaftTex");
        private static readonly int TmpA = Shader.PropertyToID("_GDShaftA");
        private static readonly int TmpB = Shader.PropertyToID("_GDShaftB");
        private Shader shader;

        public override DepthTextureMode GetCameraFlags() => DepthTextureMode.Depth;

        public override void Init() => shader = Shader.Find("Hidden/GnomesDay/SunShafts");

        public override void Render(PostProcessRenderContext context)
        {
            var cmd = context.command;
            var cam = context.camera;
            if (!shader) { cmd.BlitFullscreenTriangle(context.source, context.destination); return; }
            Vector3 dir = GDPostStack.SunDirection.normalized;
            Vector3 vp = cam.WorldToViewportPoint(cam.transform.position + dir * 1000f);
            float facing = Mathf.Clamp01(Vector3.Dot(cam.transform.forward, dir) * 1.6f);
            float fade = facing * Mathf.Lerp(1f, .35f, GDPostStack.NightBlend);
            if (vp.z < 0 || fade <= .001f) { cmd.BlitFullscreenTriangle(context.source, context.destination); return; }

            var sheet = context.propertySheets.Get(shader);
            sheet.properties.SetVector(SunPos, new Vector4(vp.x, vp.y, settings.sunRadius.value, fade));
            Color tint = settings.tint.value * Color.Lerp(Color.white, GDPostStack.SunColor, .6f) * settings.intensity.value;
            sheet.properties.SetColor(Tint, tint);

            int w = context.width / 4, h = context.height / 4;
            cmd.GetTemporaryRT(TmpA, w, h, 0, FilterMode.Bilinear, context.sourceFormat);
            cmd.GetTemporaryRT(TmpB, w, h, 0, FilterMode.Bilinear, context.sourceFormat);
            cmd.BlitFullscreenTriangle(context.source, TmpA, sheet, 0);   // sky mask around the sun
            float len = settings.length.value;
            for (int i = 0; i < 3; i++)
            {
                float step = len * Mathf.Pow(.45f, i) / 12f;
                sheet.properties.SetVector(Params, new Vector4(step, 0, 0, 0));
                cmd.BlitFullscreenTriangle(i % 2 == 0 ? TmpA : TmpB, i % 2 == 0 ? TmpB : TmpA, sheet, 1);
            }
            cmd.SetGlobalTexture(ShaftTex, TmpB);
            cmd.BlitFullscreenTriangle(context.source, context.destination, sheet, 2);
            cmd.ReleaseTemporaryRT(TmpA);
            cmd.ReleaseTemporaryRT(TmpB);
        }
    }
}
