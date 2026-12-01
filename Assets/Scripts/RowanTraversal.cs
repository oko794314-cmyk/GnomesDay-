using UnityEngine;

namespace GnomesDay
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class RowanTraversal : MonoBehaviour
    {
        public Transform body, leftFoot, rightFoot, leftArm, rightArm, head, beard, hood, pack;
        public Transform PackSkin => puppet?.PackSkin;
        public Transform HeadSkin => puppet?.HeadSkin;
        private TrailCargo cargo;
        public ParticleSystem dust;
        private CharacterController capsule;
        private Vector3 velocity, lean, leanVelocity, wallNormal, spawn, dustPoint;
        private float vertical, phase, climbPhase, squash, squashVelocity, stepStamp, mantleTime;
        private Vector3 mantleStart, mantleEnd;
        private bool climbing, mantling;
        private Vector3 bodyRest, leftRest, rightRest;
        private readonly Vector3[] holds = new Vector3[4];
        private readonly bool[] planted = new bool[4];
        private readonly Vector3[] armMotion = new Vector3[2], armMomentum = new Vector3[2];
        private float stamina = 1f, recovery;
        private float fallingFrom;
        private float standingHeight, crouchBlend;
        private Vector3 standingCenter;
        private bool crouched, airborneTumble;
        private Vector3 ledgeDrift;
        private readonly Vector3[] footContacts = new Vector3[2];
        private readonly bool[] footLocked = new bool[2];
        public float Health { get; private set; } = 1f;
        public float Hunger { get; private set; } = 1f;
        public Vector3 CheckpointPosition => safeGround;
        public const float SafeDrop = 2.6f;
        public void SetItemCollision(Collider item, bool ignore) => puppet.SetItemCollision(item, ignore);
        public void Eat(float amount) => Hunger = Mathf.Min(1, Hunger + amount);

        public void RestoreCheckpoint(Vector3 point, float health, float hunger)
        {
            capsule.enabled = false;
            transform.position = point;
            capsule.enabled = true;
            Health = Mathf.Clamp(health, .05f, 1);
            Hunger = Mathf.Clamp01(hunger);
            safeGround = point;
            fallingFrom = point.y;
            ResetCrouchAndContacts();
            puppet.ResetPose();
        }
        private bool exhausted, sprintExhausted;
        private RowanPhysics puppet;
        private Vector3 safeGround;
        private readonly Vector3[] handAxes = new Vector3[2];
        public bool IsClimbing => climbing;
        public bool IsMantling => mantling;
        // Slide: crouch while running (or crouch on a slope too steep to stand on). Momentum carries, gravity pulls
        // along the slope, friction is low; release crouch, jump or lose the ground to leave it.
        private bool sliding, crouchHeldBefore;
        private Vector3 slideVelocity;
        private float slideAirTime, slideBlend, crouchTap, ledgeCooldown, mantleRate = 2.25f;
        public bool IsSliding => sliding || slide.magnitude > 1.2f;
        public bool IsCrouched => crouched;
        public float SlideSpeed => sliding ? slideVelocity.magnitude : slide.magnitude;
        public Vector3 Velocity => sliding ? slideVelocity : velocity;
        public float Balance => puppet != null ? 1f - Mathf.Clamp01(puppet.Stagger) : 1f;
        // Movement feel: forgiving jump timing, short hops on a tapped Space, slipping on steep rock,
        // and a comic face-plant when sprinting head-first into a wall.
        private const float CoyoteTime = .12f, JumpBufferTime = .14f;
        private float coyote, jumpBuffer, bonkCooldown;
        private Vector3 groundNormal = Vector3.up, slide, pendingBonk;
        private float lungeTime;
        // Gestures: reaching for a lever / rune, and pushing heavy blocks.
        private float reachTime, pushTime = -9f, pushBlend;
        private Vector3 reachPoint;
        public bool IsPushing => Time.time - pushTime < .18f;
        private const float ReachDuration = .55f;

        public void Reach(Vector3 worldPoint)
        {
            reachPoint = worldPoint;
            reachTime = ReachDuration;
            Face(Vector3.ProjectOnPlane(worldPoint - transform.position, Vector3.up), 1f, 60f);
        }
        public bool IsLunging => lungeTime > 0f;
        public float Stamina => stamina;
        public bool ShowStamina => climbing || mantling || stamina < .995f;
        public bool IsTumbling => puppet != null && puppet.Limp;
        public bool IsRecovering => puppet != null && puppet.Recovering;
        public Vector3 CameraFocus => IsTumbling ? puppet.TorsoPosition + Vector3.up * .42f : transform.position + Vector3.up * .94f;
#if UNITY_EDITOR
        public System.Func<(Vector2 move, bool sprint, bool grab, bool jump)> PreviewInput { private get; set; }
        public System.Func<bool> PreviewCrouch { private get; set; }
        public void RefillStaminaForProbe() { stamina = 1f; exhausted = sprintExhausted = false; recovery = 0f; }
        public void ResetForProbe(Vector3 point)
        {
            capsule.enabled = false;
            transform.SetPositionAndRotation(point, Quaternion.identity);
            velocity = Vector3.zero;
            vertical = 0;
            fallingFrom = point.y;
            climbing = mantling = exhausted = sprintExhausted = false;
            ResetCrouchAndContacts();
            capsule.enabled = true;
            puppet.ResetPose();
            Physics.SyncTransforms();
        }
#endif

        private void Awake()
        {
            capsule = GetComponent<CharacterController>();
            standingHeight = capsule.height;
            standingCenter = capsule.center;
            spawn = transform.position;
            bodyRest = body.localPosition;
            leftRest = leftFoot.localPosition;
            rightRest = rightFoot.localPosition;
            handAxes[0] = HandAxis(leftArm, 1);
            handAxes[1] = HandAxis(rightArm, -1);
            safeGround = spawn;
            fallingFrom = spawn.y;
            puppet = gameObject.AddComponent<RowanPhysics>();
            puppet.Build(this);
            puppet.BalanceLost += OnBalanceLost;
            if (!GetComponent<RowanInteractor>()) gameObject.AddComponent<RowanInteractor>();
            cargo = GetComponent<TrailCargo>();
            LoadMotion();
        }

        private static Vector3 HandAxis(Transform arm, int side)
        {
            foreach (MeshRenderer renderer in arm.GetComponentsInChildren<MeshRenderer>())
                if (renderer.name.Contains("mitten"))
                    return arm.InverseTransformPoint(renderer.bounds.center);
            return new Vector3(side * .16f, -.29f, .04f);
        }

        private void Update()
        {
            if (TrailFrontEnd.BlocksGameplay) return;
            float dt = Mathf.Min(Time.deltaTime, .04f);
            if (dt <= 0f) return;
            Hunger = Mathf.MoveTowards(Hunger, 0, dt * .0018f);
            if (transform.position.y < -5f || Input.GetKeyDown(KeyCode.R))
            {
                capsule.enabled = false;
                transform.position = spawn;
                capsule.enabled = true;
                velocity = Vector3.zero;
                vertical = 0;
                climbing = mantling = false;
                stamina = 1; exhausted = sprintExhausted = false; recovery = 0;
                safeGround = spawn;
                fallingFrom = spawn.y;
                ResetCrouchAndContacts();
                puppet.ResetPose();
            }

            Vector2 input = Vector2.ClampMagnitude(new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")), 1);
            Transform cam = Camera.main.transform;
            Vector3 forward = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Vector3 wish = forward * input.y + right * input.x;
            bool sprint = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            bool grab = TrailCargo.InteractHeld && (!cargo || (!cargo.OwnsInteract && !cargo.HandsFull));
            bool jump = Input.GetKeyDown(KeyCode.Space);
            bool jumpHeld = Input.GetKey(KeyCode.Space);
            if (cargo && cargo.InventoryOpen) { wish = Vector3.zero; input = Vector2.zero; grab = jump = sprint = false; }
#if UNITY_EDITOR
            if (PreviewInput != null)
            {
                (input, sprint, grab, jump) = PreviewInput();
                wish = forward * input.y + right * input.x;
                jumpHeld = true;
            }
#endif
            bool grounded = capsule.isGrounded;
            Vector3 before = velocity;
            coyote = grounded ? CoyoteTime : Mathf.Max(0f, coyote - dt);
            jumpBuffer = jump ? JumpBufferTime : Mathf.Max(0f, jumpBuffer - dt);
            if (!grab && stamina > .24f) exhausted = false;
            recovery = Mathf.Max(0, recovery - dt);
            if (grounded && !climbing && recovery <= 0)
                stamina = Mathf.MoveTowards(stamina, Mathf.Lerp(.62f, 1f, Hunger), dt * .40f);
            if (IsTumbling)
            {
                if (puppet.ReadyToStand(dt, safeGround, out Vector3 ground))
                {
                    if (airborneTumble)
                    {
                        ApplyFallDamage(Mathf.Max(SafeDrop, fallingFrom - puppet.TorsoPosition.y + .4f));
                        airborneTumble = false;
                    }
                    velocity = Vector3.zero;
                    vertical = 0;
                    Pose(Vector3.zero, dt, true, false);
                    puppet.Stand(Health <= 0 ? spawn : ground);
                    fallingFrom = transform.position.y;
                    if (Health <= 0) { Health = 1; Hunger = .70f; }
                }
                return;
            }
            if (puppet.Recovering)
            {
                Pose(Vector3.zero, dt, true, false);
                float crouch = Mathf.Sin(Mathf.PI * puppet.RecoveryProgress);
                body.localPosition -= Vector3.up * (.14f * crouch);
                body.localRotation *= Quaternion.Euler(24f * crouch, 0, 0);
                return;
            }
            if (grounded && !climbing && !mantling && Physics.Raycast(transform.position + Vector3.up * .28f, Vector3.down,
                    out RaycastHit floor, .45f) && floor.normal.y > .72f)
                safeGround = transform.position;

            slideBlend = Mathf.MoveTowards(slideBlend, sliding ? 1f : 0f, dt * 6f);
            if (mantling)
            {
                mantleTime = Mathf.Min(1, mantleTime + dt * mantleRate);
                float t = Mathf.SmoothStep(0, 1, mantleTime);
                Vector3 next = Vector3.Lerp(mantleStart, mantleEnd, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.48f, .92f, t)));
                float raised = mantleEnd.y + .16f;
                next.y = t < .48f
                    ? Mathf.Lerp(mantleStart.y, raised, Mathf.SmoothStep(0, 1, t / .48f))
                    : Mathf.Lerp(raised, mantleEnd.y, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.90f, 1f, t)));
                capsule.Move(next - transform.position);
                fallingFrom = transform.position.y;
                mantling = mantleTime < 1f;
                Pose(Vector3.zero, dt, false, true);
                return;
            }

            bool crouchRequested = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.C);
#if UNITY_EDITOR
            if (PreviewCrouch != null) crouchRequested = PreviewCrouch();
#endif
            UpdateCrouch(grounded && (crouchRequested || sliding), dt);
            bool slideJump = sliding && jump;
            jump &= !crouched;
            bool lunge = climbing && jump && input.y > .2f && stamina > .2f && lungeTime <= 0f;
            if (grab && !crouched && !exhausted && (!jump || lunge) &&
                FindClimb(climbing ? -wallNormal : (wish.sqrMagnitude > .1f ? wish : transform.forward), out Vector3 surfaceNormal, out float wallDistance))
            {
                if (!climbing) System.Array.Clear(planted, 0, planted.Length);
                climbing = true;
                // Smooth the averaged normal so bumpy rock does not make Rowan jitter.
                wallNormal = wallNormal == Vector3.zero ? surfaceNormal : Vector3.Slerp(wallNormal, surfaceNormal, 1 - Mathf.Exp(-dt * 14f)).normalized;
                Vector3 upAlong = Vector3.ProjectOnPlane(Vector3.up, wallNormal).normalized;
                Vector3 tangent = Vector3.Cross(upAlong, -wallNormal).normalized;
                velocity = Vector3.zero;
                vertical = 0;
                Face(-wallNormal, dt, 16);
                // Slabs are quick, vertical rock is normal, overhangs are slow and expensive.
                float steepness = wallNormal.y;
                float pace = steepness >= 0 ? Mathf.Lerp(1f, 1.35f, steepness / .78f) : Mathf.Lerp(1f, .55f, -steepness / .45f);
                if (lunge)
                {
                    lungeTime = .26f;
                    stamina -= .16f;
                    squashVelocity -= 1.3f;
                }
                lungeTime = Mathf.Max(0f, lungeTime - dt);
                float burst = lungeTime > 0f ? 3.6f * Mathf.Sin(Mathf.PI * lungeTime / .26f) : 0f;
                Vector3 travel = (tangent * input.x * 1.25f + upAlong * input.y * 1.55f) * pace + upAlong * burst;
                float separation = wallDistance - capsule.radius - .035f;
                capsule.Move((travel - wallNormal * Mathf.Clamp(separation * 12f, -2f, 2f)) * dt);
                fallingFrom = transform.position.y;
                climbPhase += (travel.magnitude + burst * .5f) * dt * 8f;
                float strain = steepness >= 0 ? Mathf.Lerp(1f, .55f, steepness / .78f) : Mathf.Lerp(1f, 1.7f, -steepness / .45f);
                stamina = Mathf.MoveTowards(stamina, 0, dt * Mathf.Lerp(.11f, .26f, input.magnitude) * strain * LoadFactor);
                recovery = .9f;
                if (stamina <= 0)
                {
                    exhausted = true;
                    climbing = false;
                    velocity = wallNormal * 1.22f;
                    vertical = -.85f;
                    return;
                }
                if (input.y > .2f) TryMantle();
                Pose(Vector3.zero, dt, false, true);
                return;
            }

            if (climbing && jump)
            {
                vertical = 5.1f;
                velocity = Vector3.ProjectOnPlane(wallNormal, Vector3.up).normalized * 2.4f;
            }
            if (climbing) wallNormal = Vector3.zero;
            climbing = false;
            lungeTime = 0f;

            // a short buffer: isGrounded flickers at a run, the tap must not be lost on an airborne frame
            crouchTap = crouchRequested && !crouchHeldBefore ? .2f : Mathf.Max(0f, crouchTap - dt);
            crouchHeldBefore = crouchRequested;
            bool steepGround = grounded && groundNormal.y < .72f && groundNormal.y > .2f;
            Vector3 flatVelocity = Vector3.ProjectOnPlane(velocity, Vector3.up);
            if (!sliding && grounded && crouchRequested && !IsPushing && (steepGround || (crouchTap > 0f && flatVelocity.magnitude > 3.3f)))
            {
                sliding = true;
                slideAirTime = 0f;
                slideVelocity = flatVelocity * 1.15f + slide;   // keep the run (and any slope slip) as momentum
                slide = Vector3.zero;
                squashVelocity -= .8f;
            }
            if (sliding && SlideStep(wish, crouchRequested, slideJump, grounded, steepGround, dt, before)) return;
            if (!sprint && stamina > .17f) sprintExhausted = false;
            sprint = sprint && !crouched && !sprintExhausted && stamina > 0 && wish.sqrMagnitude > .08f;
            if (sprint && grounded)
            {
                stamina = Mathf.MoveTowards(stamina, 0, dt * .135f * LoadFactor);
                recovery = .65f;
                if (stamina <= 0) sprintExhausted = true;
            }
            velocity = Vector3.MoveTowards(velocity, wish * (IsPushing ? 1.45f : crouched ? 1.25f : sprint ? 4.8f : 2.65f),
                dt * (grounded ? (wish.sqrMagnitude > .02f ? 13f : 17f) : 5f));
            if (wish.sqrMagnitude > .03f) Face(forward, dt, 11);
            if (grounded && vertical < 0) vertical = -2;
            if (grounded) fallingFrom = transform.position.y;
            else fallingFrom = Mathf.Max(fallingFrom, transform.position.y);
            if (coyote > 0f && jumpBuffer > 0f && !crouched && vertical <= .1f && stamina >= .075f)
            {
                coyote = jumpBuffer = 0f;
                vertical = 6.6f;
                squashVelocity -= 1.15f;
                stamina = Mathf.Max(0, stamina - .075f);
                recovery = Mathf.Max(recovery, .44f);
            }
            // Releasing Space early cuts the rise short; holding it gives the full jump.
            float gravity = !jumpHeld && vertical > 0f ? 21f * 2.1f : 21f;
            vertical = Mathf.Max(-26, vertical - gravity * dt);
            // Steep rock (steeper than the controller's slope limit) cannot be stood on: Rowan slides off it,
            // and a long slide ends in a tumble.
            bool steep = grounded && groundNormal.y < .72f && groundNormal.y > .2f && !crouched;
            if (steep)
            {
                Vector3 downhill = Vector3.ProjectOnPlane(Vector3.down, groundNormal).normalized;
                slide += downhill * (9.81f * Mathf.Sqrt(1f - groundNormal.y * groundNormal.y) * .8f * dt);
                slide = Vector3.ClampMagnitude(slide, 9f);
                if (slide.magnitude > 6.6f)
                {
                    Vector3 push = slide;
                    slide = Vector3.zero;
                    BeginTumble(push + Vector3.up, 5f);
                    return;
                }
            }
            else slide = Vector3.MoveTowards(slide, Vector3.zero, dt * (grounded ? 16f : 3f));
            if (!grounded && vertical < -8.3f)
            {
                float drop = fallingFrom - transform.position.y;
                bool seesFloor = Physics.Raycast(transform.position + Vector3.up * .08f, Vector3.down,
                    out RaycastHit impact, SafeDrop + .08f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                if ((seesFloor && drop + impact.distance - .08f >= SafeDrop) || (!seesFloor && drop >= SafeDrop))
                {
                    airborneTumble = true;
                    BeginTumble(velocity + Vector3.up * vertical, Mathf.Clamp(-vertical * .48f, 4f, 8f));
                    return;
                }
            }
            // Ledge grab: jumping or falling toward a lip within arm's reach pulls Rowan up onto it.
            ledgeCooldown = Mathf.Max(0f, ledgeCooldown - dt);
            if (!grounded && !crouched && vertical < 2.5f && ledgeCooldown <= 0f && wish.sqrMagnitude > .3f && stamina > .08f &&
                FindLedge(wish, .5f, 1.75f, out Vector3 lip, out Vector3 lipNormal) && Vector3.Dot(wish.normalized, -lipNormal) > .45f)
            {
                stamina = Mathf.Max(0f, stamina - .06f);
                recovery = Mathf.Max(recovery, .6f);
                StartMantle(lip);
                Pose(Vector3.zero, dt, false, true);
                return;
            }
            UpdateUnevenFootSupport(dt, grounded, vertical > 0.2f);
            groundNormal = Vector3.up;
            pendingBonk = Vector3.zero;
            CollisionFlags hit = capsule.Move((velocity + ledgeDrift + slide + Vector3.up * vertical) * dt);
            if (pendingBonk != Vector3.zero)
            {
                bonkCooldown = Time.time + 1.2f;
                squashVelocity += 1.6f;
                BeginTumble(pendingBonk + Vector3.up * 1.7f, 5.5f);
                velocity = Vector3.zero;
                return;
            }
            bool landed = (hit & CollisionFlags.Below) != 0;
            if (!grounded && landed && vertical < -3)
            {
                squashVelocity += Mathf.Min(2.5f, -vertical * .24f);
                TriggerLanding(-vertical);
                float drop = fallingFrom - transform.position.y;
                if (drop >= SafeDrop && vertical < -8.3f)
                {
                    ApplyFallDamage(drop);
                    BeginTumble(velocity + transform.forward * 1.1f + Vector3.down * 1.2f, Mathf.Clamp(-vertical * .5f, 4, 10));
                    return;
                }
            }
            if ((hit & CollisionFlags.Above) != 0 && vertical > 0) vertical = 0;
            Pose((velocity - before) / dt, dt, landed, false);
            if (landed && sprint && velocity.magnitude > 3.2f) EmitDust();
        }

        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            Rigidbody body = hit.rigidbody;
            if (body && !body.isKinematic && Mathf.Abs(hit.normal.y) < .55f && !climbing)
            {
                // Lean into loose rigidbodies (push blocks, crates, logs): heavy things creep, light things slide.
                Vector3 dir = Vector3.ProjectOnPlane(hit.moveDirection, Vector3.up);
                if (dir.sqrMagnitude > .01f && velocity.sqrMagnitude > .04f)
                {
                    dir.Normalize();
                    float target = Mathf.Lerp(1.6f, .75f, Mathf.InverseLerp(5f, 120f, body.mass));
                    float along = Vector3.Dot(body.linearVelocity, dir);
                    body.AddForceAtPosition(dir * (Mathf.Max(0f, target - along) * 9f), hit.point, ForceMode.Acceleration);
                    pushTime = Time.time;
                }
                return;
            }
            if (hit.normal.y > .2f)
            {
                if (hit.moveDirection.y < -.3f) groundNormal = hit.normal;
                return;
            }
            if (climbing || mantling || crouched || IsTumbling || Time.time < bonkCooldown) return;
            if (hit.normal.y < -.4f) return;
            // Only a full-speed, head-on sprint into a wall knocks Rowan over.
            float into = -Vector3.Dot(velocity, hit.normal);
            if (into > 4.1f && Vector3.Dot(transform.forward, -hit.normal) > .8f)
                pendingBonk = hit.normal * (into * .5f);
        }

        private void OnBalanceLost(Vector3 push)
        {
            if (IsTumbling || climbing || mantling) return;
            Vector3 direction = Vector3.ProjectOnPlane(push, Vector3.up);
            if (direction.sqrMagnitude < .01f) direction = -transform.forward;
            BeginTumble(velocity * .6f + direction.normalized * 1.6f + Vector3.up * 1.2f, 4.5f);
        }

        // Knock Rowan around from gameplay code (thrown acorn, another gnome, a falling branch).
        public void Shove(Vector3 velocityChange, float balanceCost = .5f) => puppet.Push(velocityChange, balanceCost);

        private void ApplyFallDamage(float drop)
        {
            Health = Mathf.Max(0, Health - Mathf.Clamp(.09f + (drop - SafeDrop) * .065f, .09f, .52f));
        }

        private void UpdateCrouch(bool requested, float dt)
        {
            float radius = capsule.radius;
            float lowHeight = Mathf.Max(radius * 2f, standingHeight - .28f);
            if (crouched && !requested)
            {
                Vector3 top = transform.TransformPoint(capsule.center + Vector3.up * (capsule.height * .5f - radius));
                requested = Physics.SphereCast(top, (radius - capsule.skinWidth) * transform.lossyScale.x,
                    Vector3.up, out _, (standingHeight - capsule.height) * transform.lossyScale.y,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            }
            crouched = requested;
            crouchBlend = Mathf.MoveTowards(crouchBlend, crouched ? 1f : 0f, dt * 7f);
            float height = Mathf.Lerp(standingHeight, lowHeight, crouchBlend);
            if (Mathf.Approximately(capsule.height, height)) return;
            capsule.height = height;
            capsule.center = standingCenter - Vector3.up * ((standingHeight - height) * .5f);
        }

        private void ResetCrouchAndContacts()
        {
            ledgeDrift = Vector3.zero;
            slide = pendingBonk = slideVelocity = Vector3.zero;
            sliding = false;
            slideBlend = 0f;
            groundNormal = Vector3.up;
            airborneTumble = crouched = false;
            crouchBlend = 0f;
            capsule.height = standingHeight;
            capsule.center = standingCenter;
            System.Array.Clear(footLocked, 0, footLocked.Length);
        }

        private void BeginTumble(Vector3 impulse, float spin)
        {
            Vector3 axis = Vector3.Cross(Vector3.up, Vector3.ProjectOnPlane(impulse, Vector3.up)).normalized;
            puppet.Drop(impulse, (axis.sqrMagnitude > .01f ? axis : transform.right) * spin);
        }

        // PEAK-style grip: any solid, static surface can be held unless it is marked NoClimb. A 3x3 fan of rays
        // around the chest averages the surface normal, so bumpy rock, roots and slabs all read as one face.
        private bool FindClimb(Vector3 direction, out Vector3 normal, out float distance)
        {
            normal = Vector3.zero; distance = 0f;
            direction = Vector3.ProjectOnPlane(direction, Vector3.up);
            if (direction.sqrMagnitude < 1e-4f) direction = transform.forward;
            direction.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, direction).normalized;
            Vector3 origin = transform.position + Vector3.up * .84f;
            int hits = 0;
            float nearest = 9f;
            Vector3 sum = Vector3.zero;
            for (int i = -1; i <= 1; i++)
            for (int j = -1; j <= 1; j++)
            {
                Vector3 o = origin + side * (i * .2f) + Vector3.up * (j * .3f);
                // lower rays tilt down a little so they also find slabs that lean away
                Vector3 d = (direction + Vector3.down * (j < 0 ? .35f : 0f)).normalized;
                if (!Physics.Raycast(o, d, out RaycastHit hit, .95f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                if (!Climbable(hit.collider)) continue;
                hits++;
                sum += hit.normal;
                if (j == 0) nearest = Mathf.Min(nearest, hit.distance);
            }
            if (hits < 3 || nearest > .9f) return false;
            normal = (sum / hits).normalized;
            distance = nearest;
            // floor-like faces are walked on, ceilings cannot be held
            return normal.y < .78f && normal.y > -.45f;
        }

        public static bool Climbable(Collider c)
        {
            if (!c || c.isTrigger) return false;
            if (c.attachedRigidbody && !c.attachedRigidbody.isKinematic) return false;
            return c.GetComponentInParent<NoClimb>() == null;
        }

        private bool FindWall(Vector3 direction, out RaycastHit hit)
        {
            return Physics.Raycast(transform.position + Vector3.up * .84f, direction, out hit, .78f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && hit.collider.GetComponentInParent<ClimbSurface>() != null && Mathf.Abs(hit.normal.y) < .57f;
        }

        private void TryMantle()
        {
            if (FindLedge(-wallNormal, .45f, 1.6f, out Vector3 top, out _)) StartMantle(top);   // on the wall: lip within a pull of the hands
        }

        private void StartMantle(Vector3 top)
        {
            mantleStart = transform.position; mantleEnd = top; mantleTime = 0; mantling = true; climbing = false;
            // a low lip is a quick hop-up, a high one a slower pull
            mantleRate = Mathf.Lerp(2.7f, 1.9f, Mathf.InverseLerp(.5f, 1.9f, top.y - transform.position.y));
            velocity = slide = slideVelocity = Vector3.zero;
            vertical = 0f;
            sliding = false;
            ledgeCooldown = .4f;
        }

        // A lip Rowan can pull up onto: a wall in front (sphere casts at shin, chest and head height), a walkable
        // top found by a sphere cast down just behind the wall face, free space above the wall face (the cast
        // must start in the open) and room to stand on top.
        private bool FindLedge(Vector3 direction, float minRise, float maxRise, out Vector3 top, out Vector3 normal)
        {
            top = normal = Vector3.zero;
            direction = Vector3.ProjectOnPlane(direction, Vector3.up);
            if (direction.sqrMagnitude < 1e-4f) return false;
            direction.Normalize();
            Vector3 feet = transform.position;
            const int mask = Physics.DefaultRaycastLayers;
            const QueryTriggerInteraction triggers = QueryTriggerInteraction.Ignore;
            bool found = false;
            RaycastHit wall = default;
            for (int i = 0; i < 3 && !found; i++)
            {
                if (!Physics.SphereCast(feet + Vector3.up * (.35f + i * .55f), .16f, direction, out RaycastHit hit, .75f, mask, triggers)) continue;
                if (Mathf.Abs(hit.normal.y) > .6f || !Climbable(hit.collider)) continue;
                wall = hit;
                found = true;
            }
            if (!found) return false;
            normal = Vector3.ProjectOnPlane(wall.normal, Vector3.up).normalized;
            if (normal.sqrMagnitude < .5f) normal = -direction;
            Vector3 inside = wall.point - normal * .3f;
            Vector3 from = new Vector3(inside.x, feet.y + maxRise + .45f, inside.z);
            if (Physics.CheckSphere(from, .14f, mask, triggers)) return false;   // the wall goes on above the reach
            if (!Physics.SphereCast(from, .14f, Vector3.down, out RaycastHit lip, maxRise + .45f - minRise + .14f, mask, triggers)) return false;
            if (lip.normal.y < .65f || !Climbable(lip.collider)) return false;
            float rise = lip.point.y - feet.y;
            if (rise < minRise || rise > maxRise) return false;
            top = new Vector3(inside.x, lip.point.y + .055f, inside.z);
            return !Physics.CheckCapsule(top + Vector3.up * .38f, top + Vector3.up * 1.35f, .27f, mask, triggers);
        }

        // One frame of crouch-sliding. Returns false when the slide ends this frame (normal movement takes over).
        private bool SlideStep(Vector3 wish, bool crouchHeld, bool jump, bool grounded, bool steepGround, float dt, Vector3 before)
        {
            Vector3 n = grounded ? groundNormal : Vector3.up;
            // gravity along the slope: the horizontal part of g·sin(slope) along the fall line
            Vector3 fallLine = Vector3.ProjectOnPlane(Vector3.ProjectOnPlane(Vector3.down, n), Vector3.up);
            if (grounded) slideVelocity += fallLine * (9.81f * dt);
            float friction = grounded ? (steepGround ? .9f : 3.2f) : .4f;
            slideVelocity = Vector3.MoveTowards(slideVelocity, Vector3.zero, friction * dt);
            if (wish.sqrMagnitude > .05f && slideVelocity.sqrMagnitude > .01f)
                slideVelocity = Vector3.RotateTowards(slideVelocity, wish.normalized * slideVelocity.magnitude, 1.1f * dt, 0f);
            slideVelocity = Vector3.ClampMagnitude(slideVelocity, 11f);
            slideAirTime = grounded ? 0f : slideAirTime + dt;
            float speed = slideVelocity.magnitude;
            if (jump || slideAirTime > .3f || !crouchHeld || (!steepGround && speed < 1.1f))
            {
                sliding = false;
                velocity = slideVelocity;
                if (jump && slideAirTime < CoyoteTime && stamina >= .075f)
                {
                    // slide-jump keeps the momentum
                    vertical = 6.3f;
                    coyote = jumpBuffer = 0f;
                    squashVelocity -= 1f;
                    stamina = Mathf.Max(0f, stamina - .075f);
                    recovery = Mathf.Max(recovery, .44f);
                }
                return false;
            }
            if (grounded && vertical < 0f) vertical = -2f;
            vertical = Mathf.Max(-26f, vertical - 21f * dt);
            Vector3 along = grounded && speed > .01f ? Vector3.ProjectOnPlane(slideVelocity, n).normalized * speed : slideVelocity;
            velocity = slideVelocity;
            if (slideVelocity.sqrMagnitude > .1f) Face(slideVelocity, dt, 8f);
            if (grounded) fallingFrom = transform.position.y;
            groundNormal = Vector3.up;
            pendingBonk = Vector3.zero;
            CollisionFlags hit = capsule.Move((along + Vector3.up * vertical) * dt);
            // a wall soaks up the slide instead of letting Rowan grind along it at full speed
            Vector3 actual = Vector3.ProjectOnPlane(capsule.velocity, Vector3.up);
            if ((hit & CollisionFlags.Sides) != 0 && actual.magnitude < speed * .7f) slideVelocity = actual;
            bool landed = (hit & CollisionFlags.Below) != 0;
            Pose((velocity - before) / dt, dt, landed, false);
            if (landed && speed > 3f) EmitDust();
            return true;
        }

        private void Face(Vector3 direction, float dt, float response)
        {
            direction.y = 0;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), 1 - Mathf.Exp(-dt * response));
        }

        // ------------------------------------------------------------------ authored motion layer
        // The base pose comes from clips authored in Blender (Resources/RowanMotion.json). Physical layers stay
        // procedural on top of it: acceleration lean, landing squash, ground-adapted planted feet, wall holds,
        // carry grip, spring follow-through on the beard, hood and pack, and the ragdoll springs in RowanPhysics.
        private const float Tau = Mathf.PI * 2f;
        private RowanMotion motion;
        private RowanMotion.Clip idleClip, walkClip, runClip, riseClip, fallClip, landClip, climbClip, mantleClip;
        private RowanPose pose;
        private float idleTime, airTime, airBlend, landTime = 99f, landStrength;
        private Vector3 bodyPosSmooth, bodyScaleSmooth = Vector3.one;
        private Quaternion bodyRotSmooth = Quaternion.identity;
        private bool bodySmoothReady;
        private float lastYaw;

        private void LoadMotion()
        {
            motion = RowanMotion.Shared;
            if (motion == null)
            {
                Debug.LogWarning("RowanMotion.json was not found in Resources; Rowan uses the legacy procedural pose.");
                return;
            }
            idleClip = motion.Get("idle"); walkClip = motion.Get("walk"); runClip = motion.Get("run");
            riseClip = motion.Get("air_rise"); fallClip = motion.Get("air_fall"); landClip = motion.Get("land");
            climbClip = motion.Get("climb"); mantleClip = motion.Get("mantle");
            if (idleClip == null || walkClip == null || runClip == null || riseClip == null || fallClip == null ||
                landClip == null || climbClip == null || mantleClip == null)
            {
                Debug.LogWarning("RowanMotion.json is missing clips; Rowan uses the legacy procedural pose.");
                motion = null;
                return;
            }
            pose = RowanPose.Create();
        }

        private void TriggerLanding(float impactSpeed)
        {
            landTime = 0f;
            landStrength = Mathf.Clamp(.35f + (impactSpeed - 3f) * .09f, .35f, 1f);
        }

        private void Pose(Vector3 acceleration, float dt, bool grounded, bool onWall)
        {
            if (motion == null) { PoseLegacy(acceleration, dt, grounded, onWall); return; }
            float speed = velocity.magnitude;
            if (grounded) phase += speed * dt * Mathf.Lerp(5.8f, 4.9f, Mathf.InverseLerp(2.6f, 4.8f, speed)) * (1f - slideBlend);
            idleTime += dt;
            airTime = grounded || onWall ? 0f : airTime + dt;
            landTime += dt;
            // CharacterController.isGrounded flickers on steps and slopes; ease in/out of the air pose instead of popping.
            airBlend = Mathf.MoveTowards(airBlend, grounded || onWall ? 0f : 1f, dt * (grounded ? 12f : 7f));

            pose.Clear();
            float move = Mathf.Clamp01(speed / 1.1f) * (1f - slideBlend);   // sliding feet do not stride
            // Turning on the spot shuffles the feet instead of sliding them round.
            float yaw = transform.eulerAngles.y;
            float yawRate = Mathf.DeltaAngle(lastYaw, yaw) / dt;
            lastYaw = yaw;
            float turnStep = grounded && !onWall ? Mathf.Clamp01((Mathf.Abs(yawRate) - 35f) / 150f) * (1f - move) : 0f;
            if (turnStep > 0f) phase += Mathf.Abs(yawRate) * Mathf.Deg2Rad * dt * 2.2f;
            move = Mathf.Max(move, turnStep * .7f);
            float runK = Mathf.InverseLerp(3.0f, 4.6f, speed);
            if (mantling) motion.Blend(mantleClip, mantleTime, 1f, ref pose);
            else if (onWall) motion.Blend(climbClip, climbPhase / Tau, 1f, ref pose);
            else
            {
                float ground = 1f - airBlend;
                motion.Blend(idleClip, idleTime / idleClip.duration, ground * (1f - move), ref pose);
                motion.Blend(walkClip, phase / Tau, ground * move * (1f - runK), ref pose);
                motion.Blend(runClip, phase / Tau, ground * move * runK, ref pose);
                float rise = Mathf.Clamp01((vertical + 1.5f) / 3f);
                motion.Blend(riseClip, airTime / riseClip.duration, airBlend * rise, ref pose);
                motion.Blend(fallClip, airTime / fallClip.duration, airBlend * (1f - rise), ref pose);
            }
            pose.Normalize();
            if (!onWall && landTime < landClip.duration)
                motion.Additive(landClip, landTime / landClip.duration, landStrength * (1f - airBlend), ref pose);

            Vector3 local = transform.InverseTransformDirection(acceleration);
            float wallTilt = onWall && !mantling && wallNormal != Vector3.zero ? Mathf.Asin(Mathf.Clamp(wallNormal.y, -1, 1)) * Mathf.Rad2Deg * .85f : 0f;
            pushBlend = Mathf.MoveTowards(pushBlend, IsPushing && !onWall ? 1f : 0f, dt * 6f);
            Vector3 target = new Vector3(pushBlend * 15f + (onWall ? -10f + wallTilt - (lungeTime > 0 ? 9f : 0f) : speed * .9f + local.z * .40f), 0, -local.x * .75f);
            target.x = Mathf.Lerp(target.x, -26f, slideBlend);   // sliding: sit back, weight on the heels
            lean = Vector3.SmoothDamp(lean, target, ref leanVelocity, .12f, 140f, dt);
            squashVelocity += (-145f * squash - 12f * squashVelocity) * dt;
            squash += squashVelocity * dt;
            float compression = Mathf.Clamp(squash + (grounded ? 0f : -vertical * .005f), -.15f, .18f);
            Quaternion bodyRot = Quaternion.Euler(lean + Vector3.right * (11f * crouchBlend)) * pose.Rot(RowanChannel.Body);
            Vector3 bodyScale = Vector3.Scale(pose.bodyScale,
                new Vector3(1 + compression * .53f, 1 - compression, 1 + compression * .53f));
            Vector3 bodyPos = bodyRest + pose.Pos(RowanChannel.Body) + new Vector3(0, -compression * .36f - .24f * crouchBlend - .08f * slideBlend, 0);
            if (!bodySmoothReady)
            {
                bodyPosSmooth = bodyPos; bodyRotSmooth = bodyRot; bodyScaleSmooth = bodyScale; bodySmoothReady = true;
            }
            // Very short smoothing hides state switches (ground <-> wall) without softening the landing squash.
            float follow = 1 - Mathf.Exp(-dt * 26f);
            bodyPosSmooth = Vector3.Lerp(bodyPosSmooth, bodyPos, follow);
            bodyRotSmooth = Quaternion.Slerp(bodyRotSmooth, bodyRot, follow);
            bodyScaleSmooth = Vector3.Lerp(bodyScaleSmooth, bodyScale, follow);
            body.localRotation = bodyRotSmooth;
            body.localScale = bodyScaleSmooth;
            body.localPosition = bodyPosSmooth;

            if (!grounded || onWall) System.Array.Clear(footLocked, 0, footLocked.Length);
            if (onWall && !mantling)
            {
                float cycle = climbPhase;
                Grip(leftArm, 0, 1, cycle, dt, true);
                Grip(rightArm, 1, -1, cycle + Mathf.PI, dt, true);
                Grip(leftFoot, 2, 1, cycle + Mathf.PI, dt, false);
                Grip(rightFoot, 3, -1, cycle, dt, false);
            }
            else
            {
                float locomotion = (1f - airBlend) * move;
                ClipLeg(leftFoot, leftRest, 0, pose.Pos(RowanChannel.FootL), pose.Rot(RowanChannel.FootL), locomotion, grounded, dt);
                ClipLeg(rightFoot, rightRest, 1, pose.Pos(RowanChannel.FootR), pose.Rot(RowanChannel.FootR), locomotion, grounded, dt);
                Quaternion pushL = Quaternion.Euler(-76f, 0f, -10f), pushR = Quaternion.Euler(-76f, 0f, 10f);
                SpringArm(leftArm, 0, Quaternion.Slerp(pose.Rot(RowanChannel.ArmL), pushL, pushBlend), dt);
                SpringArm(rightArm, 1, Quaternion.Slerp(pose.Rot(RowanChannel.ArmR), pushR, pushBlend), dt);
                if (reachTime > 0f)
                {
                    reachTime = Mathf.Max(0f, reachTime - dt);
                    float w = Mathf.Sin(Mathf.PI * (1f - reachTime / ReachDuration));
                    Vector3 offset = rightArm.parent.InverseTransformPoint(reachPoint) - rightArm.localPosition;
                    offset.z = Mathf.Max(.12f, offset.z);
                    Quaternion goal = Quaternion.FromToRotation(handAxes[1], offset);
                    rightArm.localRotation = Quaternion.Slerp(rightArm.localRotation, goal, w * (1 - Mathf.Exp(-dt * 22f)));
                }
                if (cargo && cargo.HandsFull)
                {
                    CarryArm(leftArm, 0, 1, dt);
                    CarryArm(rightArm, 1, -1, dt);
                }
            }
            RotateTo(beard, Quaternion.Euler(-lean.x * .56f - squashVelocity * 3, 0, -lean.z * .85f) * pose.Rot(RowanChannel.Beard), dt, 9);
            RotateTo(hood, Quaternion.Euler(Mathf.Clamp(-lean.x * .17f, -3, 3), 0, 0) * pose.Rot(RowanChannel.Hood), dt, 12);
            RotateTo(pack, Quaternion.Euler(Mathf.Clamp(-lean.x * .23f - squashVelocity, -5, 5), 0,
                Mathf.Clamp(-lean.z * .20f, -3, 3)) * pose.Rot(RowanChannel.Pack), dt, 8);
        }

        // Authored foot path (stride shape, toe-off, arc height) with the original physical support:
        // the forward offset follows the travel direction, height adapts to the floor, and stance feet stay planted.
        private void ClipLeg(Transform leg, Vector3 rest, int index, Vector3 offset, Quaternion rotation,
            float locomotion, bool grounded, float dt)
        {
            Vector3 direction = velocity.sqrMagnitude > .04f ? velocity.normalized : transform.forward;
            Vector3 basePoint = transform.TransformPoint(rest);
            float forward = offset.z * transform.lossyScale.z * (1f - .4f * crouchBlend);
            Vector3 step = basePoint + transform.TransformVector(new Vector3(offset.x, 0, 0)) +
                (grounded ? direction : transform.forward) * forward;
            bool stance = grounded && offset.y < .012f && locomotion > .13f;
            if (grounded && !footLocked[index] && Physics.Raycast(step + Vector3.up * .24f, Vector3.down,
                    out RaycastHit floor, .74f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                floor.normal.y > .55f)
                step.y = Mathf.Clamp(floor.point.y + .23f * transform.lossyScale.y, basePoint.y - .16f, basePoint.y + .14f);
            if (stance && !footLocked[index]) footContacts[index] = step;
            if (stance && (footContacts[index] - basePoint).sqrMagnitude < .16f)
                step = footContacts[index];
            else
                stance = false;
            footLocked[index] = stance;
            step += Vector3.up * (offset.y * transform.lossyScale.y * (1f - .42f * crouchBlend));
            Vector3 localStep = transform.InverseTransformPoint(step);
            localStep = rest + Vector3.ClampMagnitude(localStep - rest, .235f);
            leg.localPosition = Vector3.Lerp(leg.localPosition, localStep, 1 - Mathf.Exp(-dt * 27));
            leg.localRotation = Quaternion.Slerp(leg.localRotation, rotation, 1 - Mathf.Exp(-dt * 20));
        }

        // Underdamped quaternion spring: the arm chases the authored pose and overshoots a little, like a loose sleeve.
        private void SpringArm(Transform arm, int i, Quaternion target, float dt)
        {
            Quaternion current = arm.localRotation;
            (target * Quaternion.Inverse(current)).ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f) angle -= 360f;
            if (!float.IsFinite(axis.x) || axis.sqrMagnitude < 1e-6f) axis = Vector3.zero;
            armMomentum[i] += (axis * (angle * 260f) - armMomentum[i] * 20f) * dt;
            float turn = armMomentum[i].magnitude * dt;
            if (turn > 1e-5f) current = Quaternion.AngleAxis(turn, armMomentum[i].normalized) * current;
            arm.localRotation = current;
            armMotion[i] = current.eulerAngles;
        }

        private static void RotateTo(Transform part, Quaternion goal, float dt, float response)
        {
            part.localRotation = Quaternion.Slerp(part.localRotation, goal, 1 - Mathf.Exp(-dt * response));
        }

        // Original fully procedural pose; used only if the authored motion data is missing.
        private void PoseLegacy(Vector3 acceleration, float dt, bool grounded, bool onWall)
        {
            float speed = velocity.magnitude;
            float effort = Mathf.Clamp01(speed / 2.4f);
            if (grounded) phase += speed * dt * Mathf.Lerp(5.8f, 4.9f, Mathf.InverseLerp(2.6f, 4.8f, speed));
            float cycle = onWall ? climbPhase : phase;
            float wave = Mathf.Sin(cycle);
            float weight = onWall ? 1f : grounded ? effort : 0f;
            Vector3 local = transform.InverseTransformDirection(acceleration);
            Vector3 target = new Vector3(onWall ? -10f : speed * 2.4f + local.z * .40f, 0, -local.x * .75f + wave * weight * 6f);
            lean = Vector3.SmoothDamp(lean, target, ref leanVelocity, .12f, 140f, dt);
            squashVelocity += (-145f * squash - 12f * squashVelocity) * dt;
            squash += squashVelocity * dt;
            float compression = Mathf.Clamp(squash + (grounded ? Mathf.Abs(wave) * effort * .034f : -vertical * .005f), -.15f, .18f);
            body.localRotation = Quaternion.Euler(lean + Vector3.right * (11f * crouchBlend));
            body.localScale = new Vector3(1 + compression * .53f, 1 - compression, 1 + compression * .53f);
            body.localPosition = bodyRest + new Vector3(wave * weight * .047f, -compression * .36f - .24f * crouchBlend, 0);
            if (!grounded || onWall) System.Array.Clear(footLocked, 0, footLocked.Length);
            if (onWall && !mantling)
            {
                Grip(leftArm, 0, 1, cycle, dt, true);
                Grip(rightArm, 1, -1, cycle + Mathf.PI, dt, true);
                Grip(leftFoot, 2, 1, cycle + Mathf.PI, dt, false);
                Grip(rightFoot, 3, -1, cycle, dt, false);
            }
            else
            {
            float stride = onWall ? .13f : Mathf.Lerp(.13f, .28f, Mathf.InverseLerp(1, 4.8f, speed));
            Leg(leftFoot, leftRest, 0, cycle, weight, stride, grounded, dt);
            Leg(rightFoot, rightRest, 1, cycle + Mathf.PI, weight, stride, grounded, dt);
            float falling = Mathf.Clamp01((-vertical - 1) * .21f);
            float flail = grounded ? 0 : falling;
            float reach = onWall ? -144 : Mathf.Lerp(grounded ? 0 : -26, -154, flail);
            SwingArm(leftArm, 0, new Vector3(reach - wave * weight * 26, 0, flail * 28), dt);
            SwingArm(rightArm, 1, new Vector3(reach + wave * weight * 24, 0, -flail * 29), dt);
            if (cargo && cargo.HandsFull)
            {
                CarryArm(leftArm, 0, 1, dt);
                CarryArm(rightArm, 1, -1, dt);
            }
            if (flail > 0)
            {
                AirFoot(leftFoot, leftRest, 1, flail, dt);
                AirFoot(rightFoot, rightRest, -1, flail, dt);
            }
            }
            Rotate(beard, new Vector3(-lean.x * .56f - squashVelocity * 3, 0, -lean.z * .85f), dt, 9);
            Rotate(hood, new Vector3(Mathf.Clamp(-lean.x * .17f, -3, 3), 0, 0), dt, 12);
            Rotate(pack, new Vector3(Mathf.Clamp(-lean.x * .23f - squashVelocity, -5, 5), 0, Mathf.Clamp(-lean.z * .20f, -3, 3)), dt, 8);
        }
        private float LoadFactor => 1 + (cargo ? cargo.CarriedMass * .48f : 0);

        private void CarryArm(Transform arm, int index, int side, float dt)
        {
            Vector3 grip = cargo.GripPoint + transform.right * (side * .079f);
            Vector3 offset = arm.parent.InverseTransformPoint(grip) - arm.localPosition;
            offset.z = Mathf.Max(.17f, offset.z);
            var goal = Quaternion.FromToRotation(handAxes[index], offset);
            arm.localRotation = Quaternion.Slerp(arm.localRotation, goal, 1 - Mathf.Exp(-dt * 14f));
            armMotion[index] = arm.localEulerAngles;
        }

        private void Grip(Transform limb, int index, int side, float cycle, float dt, bool hand)
        {
            float lift = Mathf.Cos(cycle);
            Vector3 probe = transform.TransformPoint(new Vector3(side * (hand ? .34f : .19f),
                (hand ? 1.02f : .29f) + Mathf.Sin(cycle) * (hand ? .23f : .15f), -.18f));
            Vector3 target = probe - wallNormal * .45f;
            if (Physics.Raycast(probe, -wallNormal, out RaycastHit grip, .95f) && Climbable(grip.collider))
                target = grip.point + grip.normal * (hand ? .042f : .084f);
            float reach = hand ? .43f : .38f;
            if (!planted[index] || Vector3.Distance(holds[index], limb.position) > reach + .10f || lift > .21f)
            {
                holds[index] = target + wallNormal * (Mathf.Max(0, lift) * .15f);
                planted[index] = true;
            }
            if (hand)
            {
                Vector3 local = limb.parent.InverseTransformPoint(holds[index]) - limb.localPosition;
                local.z = Mathf.Max(.075f, local.z);
                local.y = Mathf.Max(.11f, local.y);
                Quaternion goal = Quaternion.FromToRotation(handAxes[index], local);
                limb.localRotation = Quaternion.Slerp(limb.localRotation, goal, 1 - Mathf.Exp(-dt * 20));
                armMotion[index] = limb.localEulerAngles;
                armMomentum[index] = Vector3.zero;
            }
            else
            {
                Vector3 rest = side > 0 ? leftRest : rightRest;
                Vector3 local = transform.InverseTransformPoint(holds[index]) - new Vector3(0, -.12f, .13f);
                limb.localPosition = Vector3.Lerp(limb.localPosition, rest + Vector3.ClampMagnitude(local - rest, .26f), 1 - Mathf.Exp(-dt * 23));
                Rotate(limb, new Vector3(-24 - lift * 19, 0, side * 12), dt, 17);
            }
        }

        private void SwingArm(Transform arm, int i, Vector3 target, float dt)
        {
            Vector3 current = armMotion[i];
            Vector3 error = new Vector3(Mathf.DeltaAngle(current.x, target.x), Mathf.DeltaAngle(current.y, target.y), Mathf.DeltaAngle(current.z, target.z));
            armMomentum[i] += (error * 260f - armMomentum[i] * 20f) * dt;
            armMotion[i] += armMomentum[i] * dt;
            arm.localRotation = Quaternion.Euler(armMotion[i]);
        }

        private void AirFoot(Transform leg, Vector3 rest, int side, float flail, float dt)
        {
            Vector3 spread = new Vector3(side * .17f, .08f, side * .04f) * flail;
            leg.localPosition = Vector3.Lerp(leg.localPosition, rest + spread, 1 - Mathf.Exp(-dt * 18));
            leg.localRotation = Quaternion.Slerp(leg.localRotation, Quaternion.Euler(25f, 0, side * 36 * flail), 1 - Mathf.Exp(-dt * 16));
        }

        private void Leg(Transform leg, Vector3 rest, int index, float phase, float weight, float stride, bool grounded, float dt)
        {
            float swing = Mathf.Sin(phase), lift = Mathf.Max(0, Mathf.Cos(phase));
            Vector3 direction = velocity.sqrMagnitude > .04f ? velocity.normalized : transform.forward;
            Vector3 basePoint = transform.TransformPoint(rest);
            Vector3 step = basePoint + direction * (swing * stride * weight * (1f - .4f * crouchBlend));
            bool stance = grounded && lift < .08f && weight > .13f;
            if (grounded && !footLocked[index] && Physics.Raycast(step + Vector3.up * .24f, Vector3.down,
                    out RaycastHit floor, .74f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                floor.normal.y > .55f)
                step.y = Mathf.Clamp(floor.point.y + .23f * transform.lossyScale.y, basePoint.y - .16f, basePoint.y + .14f);
            if (stance && !footLocked[index]) footContacts[index] = step;
            if (stance && (footContacts[index] - basePoint).sqrMagnitude < .16f)
                step = footContacts[index];
            else
                stance = false;
            footLocked[index] = stance;
            step += Vector3.up * (lift * .13f * weight * (1f - .42f * crouchBlend));
            // The previous target could escape far beyond the hip after a collider edge or a rapid turn.
            // Constrain the physical target to an anatomically short gnome leg while retaining the planted-foot feel.
            Vector3 localStep = transform.InverseTransformPoint(step);
            Vector3 fromHip = localStep - rest;
            localStep = rest + Vector3.ClampMagnitude(fromHip, .235f);
            leg.localPosition = Vector3.Lerp(leg.localPosition, localStep, 1 - Mathf.Exp(-dt * 27));
            Rotate(leg, new Vector3(grounded ? -swing * weight * 16f : 15f, 0, 0), dt, 20);
        }

        // Each foot probes its own support.  At an edge, a grounded foot carries the gnome while the unsupported
        // foot makes the controller sag toward the ledge.  This is deliberately a physical correction, not an
        // authored animation: it also works on rocks and uneven terrain.
        private void UpdateUnevenFootSupport(float dt, bool grounded, bool rising)
        {
            Vector3 targetDrift = Vector3.zero;
            if (grounded && !rising && velocity.sqrMagnitude < 1f)
            {
                // Probe the two standing footprints, independent of which boot is in its swing phase.
                bool left = HasFootSupport(transform.TransformPoint(leftRest));
                bool right = HasFootSupport(transform.TransformPoint(rightRest));
                if (left != right)
                {
                    Vector3 towardGap = Vector3.ProjectOnPlane(transform.TransformVector(rightRest - leftRest), Vector3.up);
                    targetDrift = towardGap.normalized * (left ? .44f : -.44f);
                }
            }
            ledgeDrift = rising ? Vector3.zero : Vector3.MoveTowards(ledgeDrift, targetDrift, dt * 1.15f);
        }

        private static bool HasFootSupport(Vector3 foot)
        {
            return Physics.SphereCast(foot + Vector3.up * .12f, .065f, Vector3.down,
                out RaycastHit hit, .38f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.normal.y > .47f;
        }

        private static void Rotate(Transform part, Vector3 euler, float dt, float response)
        {
            part.localRotation = Quaternion.Slerp(part.localRotation, Quaternion.Euler(euler), 1 - Mathf.Exp(-dt * response));
        }

        private void EmitDust()
        {
            int step = Mathf.FloorToInt(phase / Mathf.PI);
            if (step == stepStamp || dust == null) return;
            stepStamp = step;
            dustPoint = transform.position - transform.forward * .30f + transform.right * (step % 2 == 0 ? .16f : -.16f);
            for (int i = 0; i < 6; i++)
            {
                ParticleSystem.EmitParams p = new ParticleSystem.EmitParams
                {
                    position = dustPoint + Vector3.up * .095f + Random.insideUnitSphere * .075f,
                    velocity = -transform.forward * Random.Range(.34f, .9f) + Vector3.up * Random.Range(.13f, .48f),
                    startSize = Random.Range(.12f, .22f), startLifetime = Random.Range(.34f, .56f)
                };
                dust.Emit(p, 1);
            }
        }
    }

}
