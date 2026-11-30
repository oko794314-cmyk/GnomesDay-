using UnityEngine;

namespace GnomesDay.World
{
    // The living golden acorn: the expedition carries it to the Great Oak. It glows and breathes light, casts a guiding
    // beam toward the Oak while held in the hands, gives a little hop now and then when it lies free on the ground, and raises a tall beacon
    // when no gnome is near it so it can be found again. It is a normal ForageItem: carried, stowed and synced like any.
    [RequireComponent(typeof(ForageItem))]
    public sealed class GoldenAcorn : MonoBehaviour
    {
        public Transform oak;
        public Material beamMaterial;
        public float beamLength = 14f;
        public bool Delivered { get; private set; }

        private ForageItem item;
        private LineRenderer beam, beacon;
        private Light glow;
        private float nextHop;
        private const int Points = 14;

        private void Start()
        {
            item = GetComponent<ForageItem>();
            glow = new GameObject("Acorn glow").AddComponent<Light>();
            glow.transform.SetParent(transform, false);
            glow.transform.localPosition = Vector3.up * .22f;
            glow.type = LightType.Point; glow.color = new Color(1f, .8f, .42f); glow.range = 6f; glow.shadows = LightShadows.None;
            beam = Line("Guiding beam", Points, .32f, .04f);
            beacon = Line("Beacon", 2, .5f, .2f);
            nextHop = Time.time + 3f;
        }

        private LineRenderer Line(string name, int count, float start, float end)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var l = go.AddComponent<LineRenderer>();
            l.sharedMaterial = beamMaterial;
            l.positionCount = count;
            l.useWorldSpace = true;
            l.textureMode = LineTextureMode.Stretch;
            l.widthCurve = AnimationCurve.Linear(0, start, 1, end);
            l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            l.receiveShadows = false;
            return l;
        }

        public void MarkDelivered()
        {
            Delivered = true;
            if (beam) beam.enabled = false;
        }

        private void Update()
        {
            float t = Time.time;
            if (glow) glow.intensity = (Delivered ? 3f : 1.5f) + .55f * Mathf.Sin(t * 2.3f);
            Vector3 from = transform.position + Vector3.up * .25f;
            // the guiding beam shines only while a gnome holds the acorn in the hands (not on the ground, not in a pack)
            bool held = item.Owner && item.Owner.Held == item;
            if (beam) beam.enabled = held && !Delivered;
            if (oak && beam && beam.enabled)
            {
                // a gentle rising arc toward the Oak, with a slow living wobble
                Vector3 to = oak.position + Vector3.up * 8f;
                Vector3 dir = to - from;
                float dist = dir.magnitude;
                dir /= Mathf.Max(dist, .01f);
                float len = Mathf.Min(beamLength, dist);
                Vector3 side = Vector3.Cross(Vector3.up, dir).normalized;
                for (int i = 0; i < Points; i++)
                {
                    float s = i / (Points - 1f);
                    Vector3 p = from + dir * len * s + Vector3.up * (Mathf.Sin(s * Mathf.PI) * 1.1f + s * .9f)
                        + side * Mathf.Sin(t * 1.3f + s * 5f) * .15f * s;
                    beam.SetPosition(i, p);
                }
            }
            // lost and alone: a beacon to find it again
            bool alone = !item.Owner && NearestGnome() > 22f;
            beacon.enabled = alone;
            if (alone) { beacon.SetPosition(0, from); beacon.SetPosition(1, from + Vector3.up * 70f); }
            // alive: a small hop and wiggle every few seconds when lying free
            var body = item.Body;
            if (!item.Owner && body && !body.isKinematic && t > nextHop && body.linearVelocity.sqrMagnitude < .05f)
            {
                body.AddForce(Vector3.up * 1.7f + Random.insideUnitSphere * .35f, ForceMode.VelocityChange);
                body.AddTorque(Random.insideUnitSphere * 2.2f, ForceMode.VelocityChange);
                nextHop = t + Random.Range(3.5f, 6.5f);
            }
        }

        private float NearestGnome()
        {
            float best = float.MaxValue;
            foreach (var r in FindObjectsByType<RowanTraversal>(FindObjectsSortMode.None))
                best = Mathf.Min(best, Vector3.Distance(r.transform.position, transform.position));
            foreach (var g in FindObjectsByType<Net.NetworkGnome>(FindObjectsSortMode.None))
                best = Mathf.Min(best, Vector3.Distance(g.transform.position, transform.position));
            return best;
        }
    }
}
