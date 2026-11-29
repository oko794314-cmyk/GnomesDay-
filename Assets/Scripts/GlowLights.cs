using System.Collections.Generic;
using UnityEngine;

namespace GnomesDay
{
    // Coloured light around glowing mushrooms, crystals, lanterns and magic spots, plus spores drifting off them and dust
    // floating in the sun shafts. MapBuilder records the emitter positions/colours; at runtime a small pool of point
    // lights follows the nearest emitters (constant cost however many glow props the map has) and gets stronger at night.
    public sealed class GlowLights : MonoBehaviour
    {
        public Vector3[] spots = System.Array.Empty<Vector3>();
        public Color[] colors = System.Array.Empty<Color>();
        public float[] sizes = System.Array.Empty<float>();
        public Vector3[] dustSpots = System.Array.Empty<Vector3>();
        public float[] dustSizes = System.Array.Empty<float>();
        public Material moteMaterial;
        public int maxLights = 8;
        public float reach = 38f;

        private Light[] pool;
        private ParticleSystem spores, dust;
        private Transform cam;
        private float next;
        private readonly List<int> near = new();

        private void Start()
        {
            pool = new Light[maxLights];
            for (int i = 0; i < maxLights; i++)
            {
                var l = new GameObject("Glow light " + i).AddComponent<Light>();
                l.transform.SetParent(transform, false);
                l.type = LightType.Point; l.shadows = LightShadows.None; l.renderMode = LightRenderMode.ForcePixel;
                l.enabled = false;
                pool[i] = l;
            }
            spores = Particles("Spores", 220, .03f, .075f, 3f, 7f);
            dust = Particles("Dust in light", 300, .018f, .045f, 6f, 12f);
        }

        private ParticleSystem Particles(string name, int max, float s0, float s1, float life0, float life1)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.playOnAwake = false; main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life0, life1);
            main.startSize = new ParticleSystem.MinMaxCurve(s0, s1);
            main.startSpeed = 0;
            var em = ps.emission; em.enabled = false;
            var noise = ps.noise; noise.enabled = true; noise.strength = .18f; noise.frequency = .35f; noise.scrollSpeed = .08f;
            var fade = ps.colorOverLifetime; fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .25f), new GradientAlphaKey(1, .7f), new GradientAlphaKey(0, 1) });
            fade.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            if (moteMaterial) r.sharedMaterial = moteMaterial;
            ps.Play();
            return ps;
        }

        private void Update()
        {
            if (!cam) { if (Camera.main) cam = Camera.main.transform; else return; }
            Vector3 c = cam.position;
            float night = GDPostStack.NightBlend;
            if (Time.time >= next)
            {
                next = Time.time + .4f;
                near.Clear();
                float r2 = reach * reach;
                for (int i = 0; i < spots.Length; i++)
                    if ((spots[i] - c).sqrMagnitude < r2) near.Add(i);
                near.Sort((a, b) => (spots[a] - c).sqrMagnitude.CompareTo((spots[b] - c).sqrMagnitude));
                for (int k = 0; k < pool.Length; k++)
                {
                    var l = pool[k];
                    if (k >= near.Count) { l.enabled = false; continue; }
                    int i = near[k];
                    l.enabled = true;
                    l.transform.position = spots[i] + Vector3.up * .3f;
                    Color col = colors.Length > i ? colors[i] : Color.white;
                    float m = Mathf.Max(col.r, Mathf.Max(col.g, col.b));
                    l.color = m > 0 ? col / m : Color.white;
                    l.range = Mathf.Clamp((sizes.Length > i ? sizes[i] : 1) * 3f, 3f, 9f);
                }
            }
            // fade pool lights with distance so swapping emitters never pops
            for (int k = 0; k < pool.Length; k++)
            {
                var l = pool[k];
                if (!l.enabled) continue;
                float d = (l.transform.position - c).magnitude;
                l.intensity = Mathf.Lerp(.55f, 1.8f, night) * Mathf.Clamp01((reach - d) / 8f);
            }
            Emit(spores, spots, sizes, colors, Mathf.Lerp(4f, 14f, night), .9f);
            Emit(dust, dustSpots, dustSizes, null, Mathf.Lerp(10f, 1f, night), .35f);
        }

        private void Emit(ParticleSystem ps, Vector3[] at, float[] size, Color[] cols, float perSecond, float alpha)
        {
            if (!ps || at.Length == 0 || !cam) return;
            int n = Mathf.Min(near.Count, 6);
            if (at == dustSpots)
            {
                // dust: nearest shafts by plain distance check
                for (int i = 0; i < at.Length; i++)
                {
                    if ((at[i] - cam.position).sqrMagnitude > 45f * 45f || Random.value > perSecond * Time.deltaTime) continue;
                    float s = dustSizes.Length > i ? dustSizes[i] : 2f;
                    Spawn(ps, at[i] + new Vector3(Random.Range(-s, s) * .4f, Random.Range(-s, s) * .8f, Random.Range(-s, s) * .4f),
                        new Color(1f, .93f, .75f, alpha), new Vector3(0, -.02f, 0));
                }
                return;
            }
            for (int k = 0; k < n; k++)
            {
                int i = near[k];
                if (Random.value > perSecond * Time.deltaTime) continue;
                float s = size.Length > i ? size[i] : 1f;
                Color col = cols != null && cols.Length > i ? cols[i] : Color.white;
                float m = Mathf.Max(.01f, Mathf.Max(col.r, Mathf.Max(col.g, col.b)));
                col = col / m; col.a = alpha;
                Spawn(ps, at[i] + Random.insideUnitSphere * s * .6f, col, new Vector3(0, Random.Range(.05f, .18f), 0));
            }
        }

        private static void Spawn(ParticleSystem ps, Vector3 p, Color c, Vector3 v)
        {
            var e = new ParticleSystem.EmitParams { position = p, startColor = c, velocity = v, applyShapeToPosition = false };
            ps.Emit(e, 1);
        }
    }
}
