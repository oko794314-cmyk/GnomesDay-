using UnityEngine;
using UnityEngine.Rendering;

namespace GnomesDay
{
    // The map's light probes are baked in daylight. At night they are scaled down and tinted moon-blue so probe-lit
    // objects (gnome, grass, mushrooms, props) follow the time of day.
    public static class GDProbeTint
    {
        private static LightProbes source;
        private static SphericalHarmonicsL2[] day;
        private static float applied = -1;

        public static void Apply(float night)
        {
            var probes = LightmapSettings.lightProbes;
            if (probes == null || probes.count == 0) return;
            if (probes != source || day == null || day.Length != probes.count)
            {
                source = probes;
                day = probes.bakedProbes;
                applied = -1;
            }
            if (Mathf.Abs(applied - night) < .01f) return;
            applied = night;
            float k = Mathf.Lerp(1f, .3f, night);
            Vector3 tint = Vector3.Lerp(Vector3.one, new Vector3(.75f, .88f, 1.25f), night) * k;
            var outp = new SphericalHarmonicsL2[day.Length];
            for (int i = 0; i < day.Length; i++)
            {
                var sh = day[i];
                for (int c = 0; c < 9; c++)
                {
                    sh[0, c] *= tint.x; sh[1, c] *= tint.y; sh[2, c] *= tint.z;
                }
                outp[i] = sh;
            }
            probes.bakedProbes = outp;
        }
    }
}
