using UnityEngine;

namespace GnomesDay.World
{
    // F3 shows / hides the level-design markers (labels, totems, zone rings) so the valley reads as a world.
    public sealed class OakDesignMarkers : MonoBehaviour
    {
        public GameObject[] markers = System.Array.Empty<GameObject>();
        public bool visible;

        private void Start() => Apply();

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F3)) { visible = !visible; Apply(); }
        }

        private void Apply()
        {
            foreach (var m in markers) if (m) m.SetActive(visible);
        }
    }
}
