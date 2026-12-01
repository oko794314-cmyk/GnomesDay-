using System;
using UnityEngine;

namespace GnomesDay.World
{
    // Placing your own rope: with a rope coil in the hands, stand at the lip of a drop and press G. The rope is pegged at
    // the lip and hangs down (up to 30 m); it is a ClimbRope, so every gnome can climb it. In co-op the owner's
    // NetworkGnome broadcasts the placement (Placed event) so the rope appears for everyone.
    [RequireComponent(typeof(RowanTraversal))]
    public sealed class RopePlacer : MonoBehaviour
    {
        public Material ropeMaterial;
        public static event Action<Vector3, float, string> Placed;   // anchor, length, consumed coil name

        private TrailCargo cargo;
        private string hint;
        private float hintUntil;
        private GUIStyle style;

        private void Start() => cargo = GetComponent<TrailCargo>();

        public bool HoldingRope => cargo && cargo.Held && cargo.Held.kind == ForageItem.Kind.Rope;

        private void Update()
        {
            if (TrailFrontEnd.BlocksGameplay || !HoldingRope) return;
            if (Input.GetKeyDown(KeyCode.G)) TryPlace();
        }

        public bool TryPlace()
        {
            if (!HoldingRope) return false;
            Vector3 fwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            Vector3 chest = transform.position + Vector3.up * .6f;
            const int mask = Physics.DefaultRaycastLayers;
            for (float d = .5f; d <= 1.8f; d += .2f)
            {
                if (Physics.Raycast(chest, fwd, d, mask, QueryTriggerInteraction.Ignore)) break;   // a wall, not a drop
                Vector3 probe = chest + fwd * d;
                if (!Physics.Raycast(probe, Vector3.down, out RaycastHit hit, 45f, mask, QueryTriggerInteraction.Ignore)) continue;
                float drop = transform.position.y - hit.point.y;
                if (drop < 2.5f) continue;
                Vector3 anchor = new Vector3(probe.x, transform.position.y + .05f, probe.z);
                float len = Mathf.Min(drop + .4f, 30f);
                Spawn(anchor, len, ropeMaterial);
                string coil = cargo.Held.name;
                cargo.ConsumeHeld();
                Placed?.Invoke(anchor, len, coil);
                Say("Мотузку закріплено");
                return true;
            }
            Say("Підійди до самого краю урвища");
            return false;
        }

        public static GameObject Spawn(Vector3 anchor, float length, Material mat)
        {
            var go = new GameObject("Placed rope");
            go.transform.position = anchor;
            go.AddComponent<ClimbRope>().Build(length, mat);
            return go;
        }

        private void Say(string text) { hint = text; hintUntil = Time.time + 2.5f; }

        private void OnGUI()
        {
            if (TrailFrontEnd.BlocksGameplay) return;
            style ??= new GUIStyle(GUI.skin.label) { fontSize = 17, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            if (Time.time < hintUntil) GUI.Label(new Rect(0, Screen.height * .66f, Screen.width, 30), hint, style);
            else if (HoldingRope) GUI.Label(new Rect(0, Screen.height * .66f, Screen.width, 30), "G — закріпити мотузку на краю", style);
        }
    }
}
