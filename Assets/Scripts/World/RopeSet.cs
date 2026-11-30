using UnityEngine;

namespace GnomesDay.World
{
    // Ropes placed by the level builder (pegged at cliff lips): built at load from anchors and lengths, because a
    // ClimbRope's line and peg are runtime objects.
    public sealed class RopeSet : MonoBehaviour
    {
        public Vector3[] anchors = System.Array.Empty<Vector3>();
        public float[] lengths = System.Array.Empty<float>();
        public Material ropeMaterial;

        private void Start()
        {
            for (int i = 0; i < anchors.Length && i < lengths.Length; i++)
            {
                var go = new GameObject("Cliff rope");
                go.transform.SetParent(transform, false);
                go.transform.position = anchors[i];
                go.AddComponent<ClimbRope>().Build(lengths[i], ropeMaterial);
            }
        }
    }
}
