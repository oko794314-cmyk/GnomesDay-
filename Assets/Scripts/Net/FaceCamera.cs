using UnityEngine;

namespace GnomesDay.Net
{
    // Keeps a name label turned toward the local camera.
    public sealed class FaceCamera : MonoBehaviour
    {
        private void LateUpdate()
        {
            var cam = Camera.main;
            if (cam) transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position);
        }
    }
}
