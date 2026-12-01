using UnityEngine;

namespace GnomesDay.World
{
    // Calm life for the valley props: campfire / lantern light flicker and a breathing flame, gently swinging hanging
    // lanterns and banners. One component per prop, all driven by noise so no two flicker in step.
    public sealed class OakFlicker : MonoBehaviour
    {
        public Light lightSource;
        public Transform flame;            // scaled ("breathes")
        public Transform swing;            // rotated a few degrees (hanging lantern, banner)
        public float baseIntensity = 2f, flicker = .35f, speed = 7f, swingDegrees = 4f;
        private float seed;
        private Vector3 flameScale;
        private Quaternion swingRest;

        private void Start()
        {
            seed = Random.value * 100f;
            if (flame) flameScale = flame.localScale;
            if (swing) swingRest = swing.localRotation;
        }

        private void Update()
        {
            float t = Time.time * speed + seed;
            float n = Mathf.PerlinNoise(t, seed) * .7f + Mathf.PerlinNoise(t * 2.7f, seed + 3) * .3f;
            if (lightSource) lightSource.intensity = baseIntensity * (1 - flicker * .5f + flicker * n);
            if (flame) flame.localScale = new Vector3(flameScale.x * (.9f + .2f * n), flameScale.y * (.8f + .45f * n), flameScale.z * (.9f + .2f * n));
            if (swing)
            {
                float s = Time.time * .9f + seed;
                swing.localRotation = swingRest * Quaternion.Euler(Mathf.Sin(s) * swingDegrees, 0, Mathf.Sin(s * .7f + 1) * swingDegrees * .6f);
            }
        }
    }
}
