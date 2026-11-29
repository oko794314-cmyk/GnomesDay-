using System.Collections.Generic;
using UnityEngine;

namespace GnomesDay.World
{
    // Rope bridge with individual planks that sag, sway in the wind and dip under Rowan's weight. Planks are moved
    // kinematically (no rigidbodies), so the CharacterController simply stands on them; only bridges near the player
    // are animated. Hand ropes are LineRenderers following the plank ends.
    public sealed class SwayBridge : MonoBehaviour
    {
        public float sag = .6f, dipDepth = .32f, wind = .05f;
        private readonly List<Transform> planks = new();
        private readonly List<float> u = new();
        private Vector3 a, b, side;
        private LineRenderer[] lines;
        private Transform player;
        private float weight, phase;

        public void Build(Vector3 start, Vector3 end, float sagAmount, Material plankMat, Material ropeMat)
        {
            a = start; b = end; sag = sagAmount;
            Vector3 d = b - a; float len = d.magnitude;
            Vector3 flat = new Vector3(d.x, 0, d.z).normalized;
            side = Vector3.Cross(Vector3.up, flat);
            int n = Mathf.Max(4, Mathf.RoundToInt(len / .46f));
            var mb = new WMesh.Builder();
            WMesh.Box(mb, Matrix4x4.identity, new Vector3(1.35f, .07f, .36f), new Color(.52f, .37f, .23f));
            var mesh = mb.Build("Plank");
            for (int i = 0; i <= n; i++)
            {
                var p = new GameObject($"Plank {i}");
                p.transform.SetParent(transform, false);
                p.AddComponent<MeshFilter>().sharedMesh = mesh;
                p.AddComponent<MeshRenderer>().sharedMaterial = plankMat;
                var box = p.AddComponent<BoxCollider>(); box.size = new Vector3(1.35f, .12f, .4f);
                p.AddComponent<NoClimb>();
                // a slightly random tint/twist per plank
                p.transform.localScale = new Vector3(Random.Range(.9f, 1.05f), 1, 1);
                planks.Add(p.transform);
                u.Add(i / (float)n);
            }
            lines = new LineRenderer[4];
            for (int k = 0; k < 4; k++)
            {
                var lg = new GameObject($"Rope {k}");
                lg.transform.SetParent(transform, false);
                var lr = lg.AddComponent<LineRenderer>();
                lr.sharedMaterial = ropeMat; lr.widthMultiplier = k < 2 ? .05f : .035f; lr.positionCount = n + 1;
                lr.startColor = lr.endColor = new Color(.62f, .50f, .32f);
                lr.numCapVertices = 2;
                lines[k] = lg.GetComponent<LineRenderer>();
            }
            phase = Random.Range(0, 10f);
            Pose(0, 0);
        }

        private Vector3 Deck(float t, float dipAt, float w)
        {
            Vector3 p = Vector3.Lerp(a, b, t);
            float bell = 4 * t * (1 - t);
            p.y -= sag * bell;
            p.y -= dipDepth * w * Mathf.Exp(-Mathf.Pow((t - dipAt) / .16f, 2)) * Mathf.Sin(Mathf.PI * t);
            p += side * Mathf.Sin(Time.time * .9f + phase + t * 3) * wind * bell;
            return p;
        }

        private void Pose(float dipAt, float w)
        {
            Vector3 fwd = (b - a).normalized;
            for (int i = 0; i < planks.Count; i++)
            {
                float t = u[i];
                Vector3 p = Deck(t, dipAt, w);
                Vector3 q = Deck(Mathf.Min(1, t + .02f), dipAt, w) - Deck(Mathf.Max(0, t - .02f), dipAt, w);
                planks[i].SetPositionAndRotation(p, Quaternion.LookRotation(q.sqrMagnitude > 1e-6f ? q.normalized : fwd, Vector3.up) *
                    Quaternion.Euler(0, 0, Mathf.Sin(Time.time * 1.3f + phase + t * 5) * 1.5f * w));
            }
            for (int i = 0; i < planks.Count; i++)
            {
                Vector3 p = planks[i].position;
                float bell = 4 * u[i] * (1 - u[i]);
                lines[0].SetPosition(i, p + side * .7f + Vector3.up * (.95f + sag * .45f * bell));
                lines[1].SetPosition(i, p - side * .7f + Vector3.up * (.95f + sag * .45f * bell));
                lines[2].SetPosition(i, p + side * .62f + Vector3.down * .04f);
                lines[3].SetPosition(i, p - side * .62f + Vector3.down * .04f);
            }
        }

        private void LateUpdate()
        {
            if (!player)
            {
                var r = FindFirstObjectByType<RowanTraversal>();
                if (!r) return;
                player = r.transform;
            }
            Vector3 pp = player.position;
            Vector3 ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(pp - a, ab) / ab.sqrMagnitude);
            Vector3 onDeck = Deck(t, t, weight);
            float lateral = Vector3.Distance(new Vector3(pp.x, 0, pp.z), new Vector3(onDeck.x, 0, onDeck.z));
            bool on = lateral < 1.1f && Mathf.Abs(pp.y - onDeck.y) < 1.4f && t > 0 && t < 1;
            weight = Mathf.MoveTowards(weight, on ? 1 : 0, Time.deltaTime * 2.5f);
            float distance = Mathf.Min((pp - a).magnitude, (pp - b).magnitude);
            if (distance > 60 && weight <= 0) return;
            Pose(t, weight);
        }
    }
}
