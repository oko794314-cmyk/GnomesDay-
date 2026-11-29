using System.Collections.Generic;
using UnityEngine;

namespace GnomesDay
{
    // Small living details around the player: butterflies that wander over flower patches, fireflies that wake at
    // dusk, and drifting pollen / magic motes. Everything is spawned procedurally (no extra assets) and stays near the
    // camera, so the cost is constant however big the map is.
    public sealed class AmbientLife : MonoBehaviour
    {
        public Transform follow;
        public int butterflies = 14;
        public float radius = 22f;
        public Color[] wingColors = { new(1f, .55f, .2f), new(.55f, .35f, 1f), new(.35f, .85f, 1f), new(1f, .85f, .3f), new(1f, .45f, .7f) };
        public TrailAtmosphere atmosphere;
        public Material wingMaterial, moteMaterial;   // assigned by MapBuilder so the shaders ship with the build

        private readonly List<Butterfly> flock = new();
        private ParticleSystem motes, fireflies;
        private Material wingMat, moteMat;

        private sealed class Butterfly
        {
            public Transform root, left, right;
            public Vector3 target;
            public float speed, phase, rest;
        }

        private void Start()
        {
            if (!follow && Camera.main) follow = Camera.main.transform;
            if (!atmosphere) atmosphere = FindFirstObjectByType<TrailAtmosphere>();
            wingMat = wingMaterial ? wingMaterial : new Material(Shader.Find("Standard"));
            moteMat = moteMaterial;
            var wing = WingMesh();
            for (int i = 0; i < butterflies; i++)
            {
                var b = new Butterfly { root = new GameObject("Butterfly").transform };
                b.root.SetParent(transform, false);
                var col = wingColors[i % wingColors.Length];
                foreach (int side in new[] { -1, 1 })
                {
                    var w = new GameObject(side < 0 ? "L" : "R").transform;
                    w.SetParent(b.root, false);
                    w.gameObject.AddComponent<MeshFilter>().sharedMesh = wing;
                    var r = w.gameObject.AddComponent<MeshRenderer>();
                    r.sharedMaterial = wingMat;
                    var block = new MaterialPropertyBlock();
                    block.SetColor("_Color", col);
                    block.SetColor("_Glow", col * .35f);
                    r.SetPropertyBlock(block);
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    w.localScale = new Vector3(side, 1, 1);
                    if (side < 0) b.left = w; else b.right = w;
                }
                b.root.localScale = Vector3.one * Random.Range(.09f, .15f);
                b.root.position = Around(follow ? follow.position : transform.position);
                b.target = Around(b.root.position);
                b.speed = Random.Range(.9f, 1.6f); b.phase = Random.value * 10;
                flock.Add(b);
            }
            motes = Particles("Pollen motes", new Color(1f, .92f, .6f, .55f), 260, .035f, .09f, .25f);
            fireflies = Particles("Fireflies", new Color(.85f, 1f, .45f, 1f), 160, .05f, .11f, .5f);
        }

        private Vector3 Around(Vector3 c)
        {
            var p = c + new Vector3(Random.Range(-radius, radius), 0, Random.Range(-radius, radius));
            float ground = Physics.Raycast(p + Vector3.up * 40, Vector3.down, out var hit, 120) ? hit.point.y : c.y;
            return new Vector3(p.x, ground + Random.Range(.4f, 2.6f), p.z);
        }

        private static Mesh WingMesh()
        {
            var m = new Mesh { name = "Butterfly wing" };
            m.vertices = new[] { new Vector3(0, 0, 0), new Vector3(1.1f, .15f, .55f), new Vector3(1.0f, .05f, -.1f), new Vector3(.7f, -.05f, -.75f), new Vector3(.2f, 0, -.45f) };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3, 0, 3, 4 };
            m.colors = new[] { Color.white * .7f, Color.white, Color.white, Color.white, Color.white * .8f };
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        private ParticleSystem Particles(string name, Color color, int max, float size0, float size1, float speed)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true; main.maxParticles = max; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6, 12);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size0, size1);
            main.startColor = color;
            var emission = ps.emission; emission.rateOverTime = max / 9f;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(radius * 2, 4, radius * 2);
            var noise = ps.noise; noise.enabled = true; noise.strength = .35f; noise.frequency = .25f; noise.scrollSpeed = .1f;
            var fade = ps.colorOverLifetime; fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .2f), new GradientAlphaKey(1, .8f), new GradientAlphaKey(0, 1) });
            fade.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            if (moteMat) r.sharedMaterial = moteMat;
            return ps;
        }

        private void Update()
        {
            Vector3 c = follow ? follow.position : transform.position;
            float night = atmosphere ? (atmosphere.Night ? 1 : 0) : 0;
            if (motes) { motes.transform.position = c + Vector3.up * 1.2f; var e = motes.emission; e.rateOverTime = Mathf.Lerp(30, 8, night); }
            if (fireflies) { fireflies.transform.position = c + Vector3.up * 1.2f; var e = fireflies.emission; e.rateOverTime = Mathf.Lerp(1, 22, night); }
            float t = Time.time;
            foreach (var b in flock)
            {
                bool resting = b.rest > 0;
                if (resting) b.rest -= Time.deltaTime;
                else
                {
                    Vector3 to = b.target - b.root.position;
                    if (to.magnitude < .4f)
                    {
                        b.target = (b.root.position - c).magnitude > radius * 1.3f ? Around(c) : Around(b.root.position);
                        if (Random.value < .25f) b.rest = Random.Range(1.5f, 4f);
                    }
                    Vector3 flutter = new Vector3(Mathf.Sin(t * 3.1f + b.phase), Mathf.Sin(t * 4.3f + b.phase * 2) * .8f, Mathf.Cos(t * 2.7f + b.phase)) * .35f;
                    Vector3 v = to.normalized * b.speed + flutter;
                    b.root.position += v * Time.deltaTime;
                    if (v.sqrMagnitude > .01f) b.root.rotation = Quaternion.Slerp(b.root.rotation, Quaternion.LookRotation(new Vector3(v.x, 0, v.z)), Time.deltaTime * 4);
                }
                float flap = resting ? Mathf.Sin(t * 2 + b.phase) * 20 + 50 : Mathf.Sin(t * 22 + b.phase) * 65;
                b.left.localRotation = Quaternion.Euler(0, 0, flap);
                b.right.localRotation = Quaternion.Euler(0, 0, -flap);
            }
        }
    }
}
