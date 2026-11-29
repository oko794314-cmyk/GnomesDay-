using UnityEngine;

namespace GnomesDay
{
    // Anything Rowan can use with E (levers, rune stones, doors, chests, signs...).
    // Implement it on a MonoBehaviour that has a collider on itself or a child.
    public interface IInteractable
    {
        // Short verb phrase for the HUD prompt, e.g. "Потягнути важіль".
        string Prompt { get; }
        // Return false while the object is busy or locked; the prompt is then hidden.
        bool CanInteract(RowanTraversal gnome);
        // Called once per E press. Rowan has already reached towards InteractPoint.
        void Interact(RowanTraversal gnome);
        // Where the hand reaches (world space). Usually the handle or the stone's face.
        Vector3 InteractPoint { get; }
    }

    // Finds the interactable Rowan is looking at (or standing next to) and routes E to it.
    // Item pickup (TrailCargo) keeps priority when an item is targeted; climbing is suppressed
    // for the rest of that E hold so pulling a lever never makes Rowan grab the wall behind it.
    [RequireComponent(typeof(RowanTraversal))]
    public sealed class RowanInteractor : MonoBehaviour
    {
        public const float LookRange = 2.6f, NearRange = 1.35f;
        private RowanTraversal rowan;
        private TrailCargo cargo;
        private Camera view;
        private readonly Collider[] nearby = new Collider[24];
        public IInteractable Current { get; private set; }
        public string CurrentPrompt => Current != null ? Current.Prompt : null;

        private void Start()
        {
            rowan = GetComponent<RowanTraversal>();
            cargo = GetComponent<TrailCargo>();
            view = Camera.main;
        }

        private void Update()
        {
            Current = null;
            if (!rowan || TrailFrontEnd.BlocksGameplay || rowan.IsTumbling || rowan.IsRecovering || rowan.IsClimbing) return;
            if (cargo && (cargo.InventoryOpen || cargo.HasPickupTarget || cargo.HandsFull)) return;
            if (!view) view = Camera.main;
            Current = Find();
            if (Current == null) return;
            bool press = Input.GetKeyDown(KeyCode.E) || Input.inputString.Contains("у") || Input.inputString.Contains("У");
#if UNITY_EDITOR
            press |= PreviewPress;
            PreviewPress = false;
#endif
            if (!press) return;
            if (cargo) cargo.ClaimInteract();
            rowan.Reach(Current.InteractPoint);
            Current.Interact(rowan);
        }

#if UNITY_EDITOR
        public bool PreviewPress { private get; set; }
#endif

        private IInteractable Find()
        {
            if (view && Physics.SphereCast(view.transform.position, .12f, view.transform.forward, out RaycastHit hit, LookRange,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
            {
                var target = hit.collider.GetComponentInParent<IInteractable>();
                if (target != null && target.CanInteract(rowan) &&
                    (target.InteractPoint - transform.position).sqrMagnitude < LookRange * LookRange) return target;
            }
            // Nothing under the crosshair: take the closest usable thing in front of Rowan.
            int count = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up * .8f + transform.forward * .4f, NearRange,
                nearby, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            IInteractable best = null;
            float bestScore = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var candidate = nearby[i].GetComponentInParent<IInteractable>();
                if (candidate == null || !candidate.CanInteract(rowan)) continue;
                Vector3 to = candidate.InteractPoint - transform.position;
                if (Vector3.Dot(to.normalized, transform.forward) < .1f) continue;
                if (to.sqrMagnitude < bestScore) { bestScore = to.sqrMagnitude; best = candidate; }
            }
            return best;
        }
    }
}
