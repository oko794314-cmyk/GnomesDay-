using UnityEngine;

namespace GnomesDay.World
{
    // A hanging climbing rope: thick invisible capsule (so Rowan's grip rays find it, PEAK-style any static solid can
    // be held) with a gently swaying rope drawn by a LineRenderer and a few knots.
    public sealed class ClimbRope : MonoBehaviour
    {
        private LineRenderer line;
        private float length, phase;

        public void Build(float len, Material ropeMat)
        {
            length = len;
            var col = gameObject.AddComponent<CapsuleCollider>();
            col.direction = 1; col.radius = .3f; col.height = len; col.center = Vector3.down * len * .5f;
            line = gameObject.AddComponent<LineRenderer>();
            line.sharedMaterial = ropeMat; line.widthMultiplier = .07f; line.positionCount = 16; line.useWorldSpace = true;
            line.startColor = line.endColor = new Color(.66f, .53f, .34f);
            phase = Random.Range(0, 10f);
            // anchor peg at the top
            var mb = new WMesh.Builder();
            WMesh.Box(mb, Matrix4x4.identity, new Vector3(.5f, .14f, .14f), new Color(.45f, .31f, .2f));
            var peg = new GameObject("Peg");
            peg.transform.SetParent(transform, false);
            peg.AddComponent<MeshFilter>().sharedMesh = mb.Build("Peg");
            peg.AddComponent<MeshRenderer>().sharedMaterial = ropeMat;
            Update();
        }

        private void Update()
        {
            if (!line) return;
            Vector3 top = transform.position;
            for (int i = 0; i < 16; i++)
            {
                float t = i / 15f;
                Vector3 sway = new Vector3(Mathf.Sin(Time.time * .8f + phase), 0, Mathf.Cos(Time.time * .6f + phase)) * .05f * t;
                line.SetPosition(i, top + Vector3.down * length * t + sway);
            }
        }
    }
}
