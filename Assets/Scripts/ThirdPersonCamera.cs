using UnityEngine;

namespace GnomesDay
{
    public sealed class ThirdPersonCamera : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private Vector3 focusOffset = new Vector3(0f, 1.25f, 0f);
        [SerializeField] private float distance = 5.8f;
        [SerializeField] private float height = 1.35f;
        [SerializeField] private float followSharpness = 8f;
        [SerializeField] private float orbitSensitivity = 110f;
        private float yaw = 180f;
        private float pitch = 16f;

        public Transform Target
        {
            get => target;
            set => target = value;
        }

        private void LateUpdate()
        {
            if (target == null)
                return;

            if (Input.GetMouseButton(1))
            {
                yaw += Input.GetAxis("Mouse X") * orbitSensitivity * Time.deltaTime;
                pitch -= Input.GetAxis("Mouse Y") * orbitSensitivity * 0.7f * Time.deltaTime;
                pitch = Mathf.Clamp(pitch, -5f, 55f);
            }

            distance = Mathf.Clamp(distance - Input.mouseScrollDelta.y * 0.45f, 3.4f, 9f);
            Quaternion orbit = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 focus = target.position + focusOffset;
            Vector3 desiredPosition = focus + orbit * new Vector3(0f, height, -distance);
            float t = 1f - Mathf.Exp(-followSharpness * Time.deltaTime);
            transform.position = Vector3.Lerp(transform.position, desiredPosition, t);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(focus - desiredPosition, Vector3.up), t);
        }
    }
}

