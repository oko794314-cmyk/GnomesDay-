using UnityEngine;

namespace GnomesDay
{
    [DefaultExecutionOrder(80)]
    public sealed class TrailCamera : MonoBehaviour
    {
        public Transform target;
        private float yaw, pitch;
        private bool captured;
        private TrailCargo cargo;
        private RowanTraversal rowan;
        private RowanLook look;
        private RowanPhysics physics;
        [SerializeField] private bool firstPerson = true;
        private float viewDistance;

        public bool IsFirstPerson => firstPerson;
        public string ViewLabel => firstPerson ? "1-ша особа" : "3-тя особа";

        private void Start()
        {
            rowan = target.GetComponent<RowanTraversal>();
            physics = target.GetComponent<RowanPhysics>();
            SetView(firstPerson, true);
            look = target.GetComponent<RowanLook>();
            cargo = target.GetComponent<TrailCargo>();
            yaw = target.eulerAngles.y;
            Capture(!TrailFrontEnd.BlocksGameplay);
        }

        private void Update()
        {
            bool blocked = TrailFrontEnd.BlocksGameplay || (cargo && cargo.InventoryOpen);
            if (blocked)
            {
                if (captured) Capture(false);
                return;
            }
            if (!captured) Capture(true);
            // V is the comfortable single-key toggle; 1 and 3 are direct, familiar choices.
            if (Input.GetKeyDown(KeyCode.V)) SetView(!firstPerson);
            if (Input.GetKeyDown(KeyCode.Alpha1)) SetView(true);
            if (Input.GetKeyDown(KeyCode.Alpha3)) SetView(false);
            if (captured)
            {
                yaw += Input.GetAxisRaw("Mouse X") * 2.25f * TrailFrontEnd.Sensitivity;
                pitch = Mathf.Clamp(pitch - Input.GetAxisRaw("Mouse Y") * 2.05f * TrailFrontEnd.Sensitivity, -84f, 84f);
            }
            float yawOffset = Mathf.DeltaAngle(target.eulerAngles.y, yaw);
            if (rowan && !rowan.IsClimbing && !rowan.IsTumbling && !rowan.IsRecovering && Mathf.Abs(yawOffset) > 62)
            {
                target.rotation = Quaternion.Euler(0, yaw - Mathf.Sign(yawOffset) * 62, 0);
                yawOffset = Mathf.DeltaAngle(target.eulerAngles.y, yaw);
            }
            if (look) look.ApplyAngles(new Vector2(pitch, yawOffset));
        }

        private void LateUpdate()
        {
            if (TrailFrontEnd.BlocksGameplay) return;
            Quaternion aim = Quaternion.Euler(pitch, yaw, 0);
            Vector3 pivot = rowan && rowan.HeadSkin ? rowan.HeadSkin.position : target.position + Vector3.up;
            Vector3 desired;
            if (firstPerson)
            {
                desired = pivot + Vector3.up * .045f + Quaternion.Euler(0, yaw, 0) * Vector3.forward * .105f;
            }
            else
            {
                // A short, shoulder-height trailing camera keeps the whole gnome in view without a "Roblox" distance.
                pivot = target.position + Vector3.up * .78f;
                desired = pivot + Quaternion.Euler(pitch * .16f, yaw, 0) * new Vector3(0, .11f, -2.42f);
            }
            Vector3 cast = desired - pivot;
            float radius = firstPerson ? .055f : .18f;
            if (Physics.SphereCast(pivot, radius, cast.normalized, out RaycastHit hit,
                    cast.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                desired = pivot + cast.normalized * Mathf.Max(firstPerson ? 0 : .45f, hit.distance - .06f);
            viewDistance = Mathf.Lerp(viewDistance, (desired - pivot).magnitude, 1 - Mathf.Exp(-Time.deltaTime * 16f));
            Vector3 position = Vector3.Lerp(transform.position, desired, 1 - Mathf.Exp(-Time.deltaTime * 20f));
            transform.SetPositionAndRotation(position, aim);
        }

        // Cargo must follow the body in third person.  Following the camera there places a held item behind Rowan.
        public Vector3 HeldItemPoint()
        {
            if (firstPerson)
                // Keep the item deliberately in the player's forward view, not below the camera or behind its pivot.
                return transform.TransformPoint(new Vector3(.21f, -.26f, .76f));
            return target.TransformPoint(new Vector3(.27f, .57f, .58f));
        }

        private void SetView(bool first, bool force = false)
        {
            if (!force && firstPerson == first) return;
            firstPerson = first;
            if (physics)
            {
                if (firstPerson) physics.HideForOwnerCamera();
                else physics.ShowForOwnerCamera();
            }
        }

        private void Capture(bool value)
        {
            captured = value;
            if (Application.isBatchMode) return;
            Cursor.lockState = value ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !value;
        }

        private void OnDisable() => Capture(false);
    }
}
