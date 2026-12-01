using System.Collections.Generic;
using UnityEngine;

namespace GnomesDay
{
    public sealed class RowanPhysics : MonoBehaviour
    {
        private sealed class Part
        {
            public Transform target, visual;
            public Rigidbody body;
            public ConfigurableJoint joint;
            public Vector3 recoveryPosition;
            public Vector3 previousTarget;
            public Vector3 bindAnchor;
            public Quaternion recoveryRotation;
            public float stiffness;
            public bool mounted;
        }

        private readonly List<Part> parts = new();
        private Transform puppet;
        private CharacterController controller;
        private float downTime, recoveryTime;
        private const float RecoveryDuration = .62f;
        private const float TorsoStiffness = 30f;
        private RowanTraversal owner;
        // Active ragdoll balance: knocks, shoves and a torso pushed far from its pose fill this up.
        // Past 1 the gnome loses his footing and RowanTraversal switches to the limp ragdoll.
        private float stagger;
        public float Stagger => stagger;
        public event System.Action<Vector3> BalanceLost;
        public bool Limp { get; private set; }
        public bool Recovering => recoveryTime > 0f;
        public float RecoveryProgress => 1f - recoveryTime / RecoveryDuration;
        public Vector3 TorsoPosition => parts[0].body.position;
        public Transform HeadSkin { get; private set; }
        public Transform PackSkin { get; private set; }

        // Build() moves Rowan's meshes off the rig onto the physics bodies (and accessory skins). Co-op needs the
        // original layout to draw other gnomes from the plain rig: each pair is (rig transform, skin now holding
        // the meshes that used to be its children; their local poses relative to the skin match the rig's).
        private readonly List<(Transform target, Transform skin)> skins = new();
        public IReadOnlyList<(Transform target, Transform skin)> Skins => skins;

        public void HideForOwnerCamera()
        {
            foreach (Renderer renderer in HeadSkin.GetComponentsInChildren<Renderer>())
                renderer.gameObject.layer = 2;
        }

        public void ShowForOwnerCamera()
        {
            foreach (Renderer renderer in HeadSkin.GetComponentsInChildren<Renderer>())
                renderer.gameObject.layer = 0;
        }

        public void SetItemCollision(Collider item, bool ignore)
        {
            foreach (Part p in parts) Physics.IgnoreCollision(item, p.body.GetComponent<Collider>(), ignore);
        }

        public void Build(RowanTraversal rowan)
        {
            owner = rowan;
            controller = rowan.GetComponent<CharacterController>();
            puppet = new GameObject("Rowan / physics bodies").transform;
            // The torso is a live body too (active ragdoll): strong muscles pull it to the animated pose, but the
            // world can shove, bump and tip it. Head and pack ride on the torso skin.
            var torso = Create(rowan.body, 5f, new Vector3(0, .24f, 0), new Vector3(.66f, .87f, .65f), TorsoStiffness, 0);
            var armLeft = Create(rowan.leftArm, .55f, new Vector3(.108f, -.187f, 0), new Vector3(.20f, .43f, .20f), 21, 1);
            var armRight = Create(rowan.rightArm, .55f, new Vector3(-.108f, -.187f, 0), new Vector3(.20f, .43f, .20f), 21, 1);
            var footLeft = Create(rowan.leftFoot, .78f, new Vector3(0, -.051f, .046f), new Vector3(.26f, .32f, .42f), 28, 2);
            var footRight = Create(rowan.rightFoot, .78f, new Vector3(0, -.051f, .046f), new Vector3(.26f, .32f, .42f), 28, 2);
            Attach(armLeft, torso, 54, true);
            Attach(armRight, torso, 54, true);
            Attach(footLeft, torso, 43);
            Attach(footRight, torso, 43);
            foreach (Part a in parts)
            {
                a.body.gameObject.AddComponent<RowanContact>().owner = this;
                var collider = a.body.GetComponent<Collider>();
                Physics.IgnoreCollision(collider, controller);
                foreach (Part b in parts)
                    if (a != b) Physics.IgnoreCollision(collider, b.body.GetComponent<Collider>());
            }
        }

        private Part Create(Transform target, float mass, Vector3 center, Vector3 dimensions, float stiffness, int axis)
        {
            var go = new GameObject(target.name + " / rigidbody") { layer = 2 };
            go.transform.SetParent(puppet, false);
            go.transform.SetPositionAndRotation(target.position, target.rotation);
            var body = go.AddComponent<Rigidbody>();
            body.mass = mass; body.useGravity = false; body.isKinematic = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.maxAngularVelocity = 17;
            body.solverIterations = 12;
            var capsule = go.AddComponent<CapsuleCollider>();
            float scale = transform.lossyScale.x;
            capsule.direction = axis == 2 ? 2 : 1;
            capsule.radius = Mathf.Min(dimensions.x, dimensions.z) * scale * .5f;
            capsule.height = (axis == 2 ? dimensions.z : dimensions.y) * scale;
            capsule.center = center * scale;
            // A separate visual transform preserves the character's authored scale.
            var visual = new GameObject(target.name + " / skin").transform;
            visual.SetParent(go.transform, false);
            visual.localScale = target.lossyScale;
            var children = new List<Transform>();
            foreach (Transform child in target) children.Add(child);
            foreach (Transform child in children)
            {
                if (child.GetComponent<MeshRenderer>())
                    child.SetParent(visual, true);
                else if (parts.Count == 0 && child == GetComponent<RowanTraversal>().head)
                    HeadSkin = TransferAccessory(child, visual);
                else if (parts.Count == 0 && child == GetComponent<RowanTraversal>().pack)
                    PackSkin = TransferAccessory(child, visual);
            }
            skins.Add((target, visual));
            var part = new Part { target = target, body = body, visual = visual, stiffness = stiffness, previousTarget = target.position };
            parts.Add(part);
            return part;
        }

        private Transform TransferAccessory(Transform target, Transform parent)
        {
            var skin = new GameObject(target.name + " / skin").transform;
            skin.SetParent(parent, false);
            skin.SetPositionAndRotation(target.position, target.rotation);
            skins.Add((target, skin));
            var children = new List<Transform>();
            foreach (Transform child in target) children.Add(child);
            foreach (Transform child in children)
                if (child.GetComponent<Renderer>()) child.SetParent(skin, true);
                else TransferAccessory(child, skin);
            var follow = skin.gameObject.AddComponent<RowanAccessory>();
            follow.target = target;
            return skin;
        }

        private static void Attach(Part part, Part torso, float limit, bool mounted = false)
        {
            var joint = part.body.gameObject.AddComponent<ConfigurableJoint>();
            joint.connectedBody = torso.body;
            joint.autoConfigureConnectedAnchor = false;
            joint.anchor = Vector3.zero;
            joint.connectedAnchor = torso.body.transform.InverseTransformPoint(part.body.position);
            part.bindAnchor = joint.connectedAnchor;
            joint.lowAngularXLimit = new SoftJointLimit { limit = -limit };
            joint.highAngularXLimit = new SoftJointLimit { limit = limit };
            joint.angularYLimit = new SoftJointLimit { limit = limit };
            joint.angularZLimit = new SoftJointLimit { limit = limit };
            part.joint = joint;
            part.mounted = mounted;
            SetJoint(part, false);
        }

        private static void SetJoint(Part part, bool limp)
        {
            ConfigurableJoint joint = part.joint;
            if (!limp) joint.connectedAnchor = part.bindAnchor;
            joint.xMotion = joint.yMotion = joint.zMotion = limp || part.mounted ? ConfigurableJointMotion.Locked : ConfigurableJointMotion.Free;
            joint.angularXMotion = joint.angularYMotion = joint.angularZMotion =
                limp ? ConfigurableJointMotion.Limited : ConfigurableJointMotion.Free;
            // While limp the limbs keep a little muscle tone, so they flop but do not fold into the body.
            joint.rotationDriveMode = RotationDriveMode.Slerp;
            joint.slerpDrive = new JointDrive { positionSpring = limp ? 26f : 0f, positionDamper = limp ? 2.6f : 0f, maximumForce = 60f };
            joint.targetRotation = Quaternion.identity;
        }

        private void FixedUpdate()
        {
            if (parts.Count == 0 || Limp) return;
            if (Recovering)
            {
                recoveryTime = Mathf.Max(0, recoveryTime - Time.fixedDeltaTime);
                float t = Mathf.SmoothStep(0, 1, 1 - recoveryTime / RecoveryDuration);
                foreach (Part p in parts)
                {
                    p.body.MovePosition(Vector3.Lerp(p.recoveryPosition, p.target.position, t));
                    p.body.MoveRotation(Quaternion.Slerp(p.recoveryRotation, p.target.rotation, t));
                    p.previousTarget = p.target.position;
                }
                if (!Recovering)
                    foreach (Part p in parts)
                    {
                        if (p.joint) SetJoint(p, false);
                        p.body.isKinematic = false;
                        p.body.linearVelocity = p.body.angularVelocity = Vector3.zero;
                    }
                return;
            }
            float dt = Time.fixedDeltaTime;
            stagger = Mathf.MoveTowards(stagger, 0f, dt * .55f);
            foreach (Part p in parts)
            {
                p.visual.localScale = p.target.lossyScale;
                Vector3 delta = p.target.position - p.body.position;
                if (delta.sqrMagnitude > 2.25f) { Snap(p); continue; }
                if (p == parts[0] && CanStagger)
                {
                    // A torso pushed well away from its pose (a wall corner, a log, a shove) costs balance.
                    float drift = delta.magnitude / Mathf.Max(.01f, transform.lossyScale.y);
                    if (drift > .2f) AddStagger((drift - .2f) * dt * 9f, -delta);
                }
                float damping = 1.72f * p.stiffness;
                Vector3 targetVelocity = Vector3.ClampMagnitude((p.target.position - p.previousTarget) / Time.fixedDeltaTime, 8f);
                p.previousTarget = p.target.position;
                p.body.AddForce(Vector3.ClampMagnitude(delta * (p.stiffness * p.stiffness) -
                    (p.body.linearVelocity - targetVelocity) * damping, 220), ForceMode.Acceleration);
                Quaternion error = p.target.rotation * Quaternion.Inverse(p.body.rotation);
                error.ToAngleAxis(out float angle, out Vector3 axis);
                if (angle > 180) angle -= 360;
                if (Mathf.Abs(angle) > .001f)
                    p.body.AddTorque(Vector3.ClampMagnitude(axis * (angle * Mathf.Deg2Rad * p.stiffness * p.stiffness) -
                        p.body.angularVelocity * damping, 420), ForceMode.Acceleration);
            }
        }

        private bool CanStagger => owner && !owner.IsClimbing && !owner.IsMantling && !Limp && !Recovering;

        // Called by RowanContact when another body hits one of Rowan's parts.
        internal void Impact(Rigidbody part, Collision collision)
        {
            if (!CanStagger || collision.rigidbody == null || collision.rigidbody.isKinematic) return;
            float kick = collision.impulse.magnitude / part.mass;
            if (kick < 1.6f) return;
            AddStagger((kick - 1.6f) * .32f, -collision.relativeVelocity * .6f);
        }

        // External shove (thrown item, another gnome, a blast...). Balance is lost when stagger passes 1.
        public void Push(Vector3 velocityChange, float balanceCost = .5f)
        {
            if (Limp) return;
            foreach (Part p in parts) p.body.AddForce(velocityChange * (p == parts[0] ? 1f : 1.35f), ForceMode.VelocityChange);
            AddStagger(balanceCost, velocityChange);
        }

        private void AddStagger(float amount, Vector3 direction)
        {
            if (!CanStagger) return;
            stagger += amount;
            if (stagger < 1f) return;
            stagger = 0f;
            BalanceLost?.Invoke(direction);
        }

        public void Drop(Vector3 velocity, Vector3 torque)
        {
            stagger = 0f;
            Limp = true;
            downTime = 0;
            recoveryTime = 0;
            controller.enabled = false;
            Part torso = parts[0];
            foreach (Part p in parts)
            {
                p.body.isKinematic = false;
                p.body.useGravity = true;
                p.body.linearDamping = .24f;
                p.body.angularDamping = .7f;
                if (p.joint)
                {
                    p.joint.connectedAnchor = torso.body.transform.InverseTransformPoint(p.body.position);
                    SetJoint(p, true);
                }
                p.body.linearVelocity = velocity;
                p.body.angularVelocity = torque * (p == torso ? 1 : .75f);
            }
        }

        public bool ReadyToStand(float dt, Vector3 fallback, out Vector3 ground)
        {
            downTime += dt;
            Rigidbody torso = parts[0].body;
            ground = fallback;
            if (torso.position.y < -5f) return true;
            if (downTime < .63f) return false;
            if (!Physics.Raycast(torso.worldCenterOfMass + Vector3.up * .20f, Vector3.down, out RaycastHit hit, 1.5f))
                return downTime > 3f;
            if (downTime < 1.6f && (torso.linearVelocity.sqrMagnitude > .95f || torso.angularVelocity.sqrMagnitude > 9f)) return false;
            if (hit.normal.y > .65f)
            {
                Vector3 candidate = hit.point + Vector3.up * .045f;
                if (!Physics.CheckCapsule(candidate + Vector3.up * .32f, candidate + Vector3.up * 1.15f, .25f))
                    ground = candidate;
            }
            return true;
        }

        public void Stand(Vector3 ground)
        {
            foreach (Part p in parts)
            {
                if (p.joint) SetJoint(p, false);
                p.recoveryPosition = p.body.position;
                p.recoveryRotation = p.body.rotation;
                p.body.useGravity = false;
                p.body.isKinematic = true;
                p.body.linearDamping = 0;
                p.body.angularDamping = .05f;
            }
            transform.position = ground;
            controller.enabled = true;
            Limp = false;
            recoveryTime = RecoveryDuration;
        }

        public void ResetPose()
        {
            Limp = false; recoveryTime = 0; stagger = 0;
            foreach (Part p in parts)
            {
                if (p.joint) SetJoint(p, false);
                p.body.useGravity = false;
                p.body.isKinematic = false;
                Snap(p);
            }
        }

        private static void Snap(Part p)
        {
            p.body.position = p.target.position;
            p.body.rotation = p.target.rotation;
            p.previousTarget = p.target.position;
            if (p.body.isKinematic) return;
            p.body.linearVelocity = Vector3.zero;
            p.body.angularVelocity = Vector3.zero;
        }

        private void OnDestroy()
        {
            if (puppet) Destroy(puppet.gameObject);
        }
    }

    // Forwards collisions of a Rowan body part to the balance model.
    public sealed class RowanContact : MonoBehaviour
    {
        public RowanPhysics owner;
        private Rigidbody body;
        private void Awake() => body = GetComponent<Rigidbody>();
        private void OnCollisionEnter(Collision collision) { if (owner) owner.Impact(body, collision); }
    }

    [DefaultExecutionOrder(-100)]
    public sealed class RowanAccessory : MonoBehaviour
    {
        public Transform target;
        private void LateUpdate()
        {
            transform.localPosition = target.localPosition;
            transform.localRotation = target.localRotation;
        }
    }
}
