using UnityEngine;

namespace GnomesDay.World
{
    // Sky, sun and fog colours follow the biome Rowan is in, blending over the first stretch of each biome.
    public sealed class BiomeAtmosphere : MonoBehaviour
    {
        public WorldGen world;
        private TrailAtmosphere atm;
        private int hint;
        private float blendBiome = -1;

        internal static TrailAtmosphere.TimePreset Day(int b) => b switch
        {
            0 => P(42, -35, 4.2f, .65f, .006f, new(1f, .92f, .78f), new(.78f, .86f, 1f), new(.78f, .88f, .86f), new(.36f, .56f, .82f), new(.72f, .82f, .76f)),
            1 => P(36, -10, 3.9f, .75f, .008f, new(1f, .86f, .78f), new(.90f, .80f, 1f), new(.96f, .82f, .88f), new(.44f, .44f, .82f), new(.86f, .76f, .92f)),
            2 => P(30, 20, 3.6f, .7f, .011f, new(.98f, .92f, .86f), new(.80f, .86f, 1f), new(.78f, .84f, .92f), new(.38f, .52f, .80f), new(.80f, .86f, .95f)),
            3 => P(55, -50, 4.4f, .55f, .004f, new(1f, .95f, .88f), new(.82f, .88f, 1f), new(.82f, .90f, .97f), new(.30f, .50f, .86f), new(.82f, .88f, .94f)),
            _ => P(18, 160, 3.8f, .8f, .003f, new(1f, .80f, .58f), new(.86f, .80f, 1f), new(1f, .80f, .62f), new(.34f, .44f, .86f), new(.96f, .84f, .78f)),
        };

        internal static TrailAtmosphere.TimePreset Night(int b)
        {
            var d = Day(b);
            return P(30, d.sunAzimuth + 140, 1.4f, .5f, d.mist * 1.3f, new(.55f, .68f, 1f), new(.32f, .42f, .7f),
                Color.Lerp(d.horizon, new Color(.08f, .12f, .24f), .82f), new(.02f, .04f, .10f), Color.Lerp(d.mistColor, new Color(.10f, .14f, .26f), .8f));
        }

        private static TrailAtmosphere.TimePreset P(float elev, float az, float sun, float fill, float mist, Color sunC, Color fillC, Color hor, Color zen, Color mistC)
            => new() { sunElevation = elev, sunAzimuth = az, sunEnergy = sun, fillEnergy = fill, mist = mist, glow = 1, sun = sunC, fill = fillC, horizon = hor, zenith = zen, mistColor = mistC };

        internal static TrailAtmosphere.TimePreset Mix(TrailAtmosphere.TimePreset a, TrailAtmosphere.TimePreset b, float t) => new()
        {
            sunElevation = Mathf.Lerp(a.sunElevation, b.sunElevation, t), sunAzimuth = Mathf.LerpAngle(a.sunAzimuth, b.sunAzimuth, t),
            sunEnergy = Mathf.Lerp(a.sunEnergy, b.sunEnergy, t), fillEnergy = Mathf.Lerp(a.fillEnergy, b.fillEnergy, t),
            mist = Mathf.Lerp(a.mist, b.mist, t), glow = 1,
            sun = Color.Lerp(a.sun, b.sun, t), fill = Color.Lerp(a.fill, b.fill, t), horizon = Color.Lerp(a.horizon, b.horizon, t),
            zenith = Color.Lerp(a.zenith, b.zenith, t), mistColor = Color.Lerp(a.mistColor, b.mistColor, t),
        };

        private void Start()
        {
            atm = world ? world.atmosphere : null;
            if (atm) atm.usePresets = true;
            Apply(0);
        }

        private void Update()
        {
            if (!world || !atm || world.route.Count == 0) return;
            var r = FindFirstObjectByType<RowanTraversal>();
            if (!r) return;
            hint = world.NearestSample(r.transform.position, hint);
            float s = world.route[hint].s;
            int b = world.route[hint].biome;
            if (world.IsSky(r.transform.position, hint)) b = 4;
            float start = b < world.biomeStartS.Count ? world.biomeStartS[b] : s;
            float t = b == 0 ? 1 : Mathf.Clamp01((s - start + 40) / 80f);
            float target = b - 1 + t;
            if (Mathf.Abs(target - blendBiome) < .01f) return;
            Apply(target);
        }

        private void Apply(float x)
        {
            blendBiome = x;
            if (!atm) return;
            int lo = Mathf.Clamp(Mathf.FloorToInt(x), 0, 4), hi = Mathf.Clamp(lo + 1, 0, 4);
            float t = Mathf.Clamp01(x - lo);
            atm.dayPreset = Mix(Day(lo), Day(hi), t);
            atm.nightPreset = Mix(Night(lo), Night(hi), t);
            atm.Refresh();
        }
    }
}
