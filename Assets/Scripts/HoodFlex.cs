using UnityEngine;

namespace GnomesDay
{
    // The brim stays on its physical head mount while the unsupported crown bends.
    public sealed class HoodFlex : MonoBehaviour
    {
        private Rigidbody mount;
        private Mesh mesh;
        private Vector3[] rest, deformed;
        private float[] weights;
        private Vector3 previousVelocity, bend, momentum;

        public void Bind(Rigidbody body, MeshFilter crown)
        {
            if (!crown.sharedMesh.isReadable) return;
            mount = body;
            mesh = crown.mesh;
            mesh.MarkDynamic();
            rest = mesh.vertices;
            deformed = new Vector3[rest.Length];
            weights = new float[rest.Length];
            for (int i = 0; i < rest.Length; i++)
            {
                float y = mount.transform.InverseTransformPoint(transform.TransformPoint(rest[i])).y;
                float t = Mathf.InverseLerp(.20f, .59f, y);
                weights[i] = t * t;
            }
        }

        private void FixedUpdate()
        {
            if (!mesh) return;
            float dt = Time.fixedDeltaTime;
            Vector3 acceleration = (mount.linearVelocity - previousVelocity) / dt;
            previousVelocity = mount.linearVelocity;
            Vector3 drive = mount.transform.InverseTransformDirection(-acceleration * .0032f +
                Vector3.Cross(mount.angularVelocity, mount.transform.up) * -.018f);
            drive.y *= .3f;
            Vector3 target = Vector3.ClampMagnitude(drive, .10f);
            momentum += ((target - bend) * 108f - momentum * 11f) * dt;
            bend += momentum * dt;
            Vector3 inMesh = transform.InverseTransformVector(mount.transform.TransformDirection(bend));
            for (int i = 0; i < rest.Length; i++) deformed[i] = rest[i] + inMesh * weights[i];
            mesh.vertices = deformed;
            mesh.RecalculateBounds();
        }

        private void OnDestroy()
        {
            if (mesh) Destroy(mesh);
        }
    }
}
