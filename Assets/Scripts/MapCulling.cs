using UnityEngine;

namespace GnomesDay
{
    // Per-layer draw distances for the Blender maps: kit props are sorted by size into layers by MapBuilder
    // (29 = medium props, 30 = small props / ground cover), so grass and pebbles stop drawing long before trees do.
    [RequireComponent(typeof(Camera))]
    public sealed class MapCulling : MonoBehaviour
    {
        public const int MediumLayer = 29, SmallLayer = 30;
        public float mediumDistance = 260f, smallDistance = 75f;

        private void OnEnable()
        {
            var cam = GetComponent<Camera>();
            var d = new float[32];
            d[MediumLayer] = mediumDistance;
            d[SmallLayer] = smallDistance;
            cam.layerCullDistances = d;
            cam.layerCullSpherical = true;
            cam.depthTextureMode |= DepthTextureMode.Depth;   // soft mist / shaft edges
        }
    }
}
