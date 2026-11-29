using UnityEngine;

namespace GnomesDay.World
{
    // Sky, sun and fog follow the tier Rowan is on (forest, mushrooms, mesas, mountain, islands), blended near the edges.
    public sealed class MapAtmosphere : MonoBehaviour
    {
        public TrailAtmosphere atm;
        private float applied = -1, next;

        private void Start()
        {
            if (atm) atm.usePresets = true;
            Apply(0);
        }

        private void Update()
        {
            if (!atm || Time.time < next) return;
            next = Time.time + .25f;
            var r = FindFirstObjectByType<RowanTraversal>();
            if (!r) return;
            Vector3 p = r.transform.position;
            // continuous tier value from the z position (and height for the islands)
            float x = Mathf.InverseLerp(500, 600, p.z) + Mathf.InverseLerp(1000, 1090, p.z) + Mathf.InverseLerp(1430, 1520, p.z) +
                      Mathf.InverseLerp(MapDesign.Summit, MapDesign.Summit + 12, p.y);
            if (Mathf.Abs(x - applied) < .01f) return;
            Apply(x);
        }

        private void Apply(float x)
        {
            applied = x;
            if (!atm) return;
            int lo = Mathf.Clamp(Mathf.FloorToInt(x), 0, 4), hi = Mathf.Clamp(lo + 1, 0, 4);
            float t = Mathf.Clamp01(x - lo);
            atm.dayPreset = BiomeAtmosphere.Mix(BiomeAtmosphere.Day(lo), BiomeAtmosphere.Day(hi), t);
            atm.nightPreset = BiomeAtmosphere.Mix(BiomeAtmosphere.Night(lo), BiomeAtmosphere.Night(hi), t);
            atm.Refresh();
        }
    }
}
