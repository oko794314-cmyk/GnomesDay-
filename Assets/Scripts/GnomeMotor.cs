using UnityEngine;

namespace GnomesDay
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class GnomeMotor : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform visualRoot;

        [Header("Movement")]
        [SerializeField] private float walkSpeed = 3.6f;
        [SerializeField] private float acceleration = 10f;
        [SerializeField] private float braking = 14f;
        [SerializeField] private float turnResponsiveness = 9f;
        [SerializeField] private float gravity = -24f;
        [SerializeField] private float jumpHeight = 1.65f;
        [SerializeField] private float coyoteTime = 0.14f;
        [SerializeField] private float jumpBuffer = 0.14f;

        [Header("Weighted jelly")]
        [SerializeField] private float leanAngle = 11f;
        [SerializeField] private float sideWobble = 4.2f;
        [SerializeField] private float stepFrequency = 8.3f;
        [SerializeField] private float stepBob = 0.065f;
        [SerializeField] private float squash = 0.10f;
        [SerializeField] private float visualSpring = 12f;

        private CharacterController controller;
        private Vector3 planarVelocity;
        private Vector3 visualLocalPosition;
        private Quaternion visualRotation;
        private Vector3 visualScale;
        private float verticalVelocity;
        private float lastGroundedTime;
        private float lastJumpPressedTime = -10f;
        private float stepPhase;
        private float landingKick;
        private bool wasGrounded;

        public Transform VisualRoot
        {
            get => visualRoot;
            set => visualRoot = value;
        }

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            if (visualRoot == null && transform.childCount > 0)
                visualRoot = transform.GetChild(0);

            if (visualRoot != null)
            {
                visualLocalPosition = visualRoot.localPosition;
                visualRotation = visualRoot.localRotation;
                visualScale = visualRoot.localScale;
            }
        }

        private void Update()
        {
            bool grounded = controller.isGrounded;
            if (grounded)
            {
                lastGroundedTime = Time.time;
                if (!wasGrounded && verticalVelocity < -4f)
                    landingKick = Mathf.Clamp01(-verticalVelocity / 18f);
                if (verticalVelocity < 0f)
                    verticalVelocity = -2.5f;
            }

            if (Input.GetButtonDown("Jump"))
                lastJumpPressedTime = Time.time;

            Vector2 rawInput = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            rawInput = Vector2.ClampMagnitude(rawInput, 1f);

            Transform cameraTransform = Camera.main != null ? Camera.main.transform : null;
            Vector3 forward = cameraTransform != null ? Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up).normalized : Vector3.forward;
            Vector3 right = cameraTransform != null ? Vector3.ProjectOnPlane(cameraTransform.right, Vector3.up).normalized : Vector3.right;
            Vector3 desiredDirection = forward * rawInput.y + right * rawInput.x;
            if (desiredDirection.sqrMagnitude > 1f)
                desiredDirection.Normalize();

            Vector3 desiredVelocity = desiredDirection * walkSpeed;
            float response = rawInput.sqrMagnitude > 0.01f ? acceleration : braking;
            planarVelocity = Vector3.MoveTowards(planarVelocity, desiredVelocity, response * Time.deltaTime);

            if (desiredDirection.sqrMagnitude > 0.03f)
            {
                Quaternion targetFacing = Quaternion.LookRotation(desiredDirection, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetFacing, 1f - Mathf.Exp(-turnResponsiveness * Time.deltaTime));
            }

            bool canUseCoyote = Time.time - lastGroundedTime <= coyoteTime;
            bool bufferedJump = Time.time - lastJumpPressedTime <= jumpBuffer;
            if (canUseCoyote && bufferedJump)
            {
                verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
                lastJumpPressedTime = -10f;
                lastGroundedTime = -10f;
                landingKick = -0.45f;
            }

            verticalVelocity += gravity * Time.deltaTime;
            controller.Move((planarVelocity + Vector3.up * verticalVelocity) * Time.deltaTime);

            AnimateJelly(rawInput.magnitude, grounded);
            wasGrounded = grounded;
        }

        private void AnimateJelly(float inputAmount, bool grounded)
        {
            if (visualRoot == null)
                return;

            float speed01 = Mathf.Clamp01(planarVelocity.magnitude / walkSpeed);
            stepPhase += Time.deltaTime * stepFrequency * Mathf.Lerp(0.35f, 1f, speed01);
            float alternating = Mathf.Sin(stepPhase);
            float bob = grounded ? Mathf.Abs(Mathf.Sin(stepPhase)) * stepBob * speed01 : 0f;

            Vector3 localVelocity = transform.InverseTransformDirection(planarVelocity);
            float forwardLean = -localVelocity.z / walkSpeed * leanAngle;
            float turnLean = -localVelocity.x / walkSpeed * leanAngle * 0.75f;
            float wobble = alternating * sideWobble * speed01;
            Quaternion targetRotation = visualRotation * Quaternion.Euler(forwardLean, 0f, turnLean + wobble);

            landingKick = Mathf.MoveTowards(landingKick, 0f, Time.deltaTime * 3.4f);
            float airStretch = grounded ? 0f : Mathf.Clamp(verticalVelocity / 18f, -0.08f, 0.08f);
            float compression = landingKick * squash;
            Vector3 targetScale = Vector3.Scale(visualScale, new Vector3(1f + compression * 0.65f - airStretch * 0.35f, 1f - compression + airStretch, 1f + compression * 0.65f - airStretch * 0.35f));
            Vector3 targetPosition = visualLocalPosition + Vector3.up * (bob - compression * 0.22f);

            float springT = 1f - Mathf.Exp(-visualSpring * Time.deltaTime);
            visualRoot.localRotation = Quaternion.Slerp(visualRoot.localRotation, targetRotation, springT);
            visualRoot.localScale = Vector3.Lerp(visualRoot.localScale, targetScale, springT);
            visualRoot.localPosition = Vector3.Lerp(visualRoot.localPosition, targetPosition, springT);
        }
    }
}

