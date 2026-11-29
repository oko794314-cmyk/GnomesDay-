using UnityEngine;

namespace GnomesDay.World
{
    // Campfire at the start of every biome: walking past it makes it the respawn point after a fall into the void.
    [RequireComponent(typeof(BoxCollider))]
    public sealed class WorldCheckpoint : MonoBehaviour
    {
        public string label;
        public static Vector3? Last;
        public static string LastLabel;
        private float shownUntil;

        private void OnTriggerEnter(Collider other)
        {
            if (!other.GetComponentInParent<RowanTraversal>()) return;
            if (Last.HasValue && (Last.Value - transform.position).sqrMagnitude < 1) return;
            Last = transform.position + Vector3.up * .3f + transform.right * 1.5f;
            LastLabel = label;
            shownUntil = Time.time + 4;
        }

        private void OnGUI()
        {
            if (Time.time > shownUntil) return;
            var style = new GUIStyle(GUI.skin.label) { fontSize = 34, alignment = TextAnchor.UpperCenter, fontStyle = FontStyle.Bold };
            style.normal.textColor = new Color(1, .9f, .7f, Mathf.Clamp01(shownUntil - Time.time));
            GUI.Label(new Rect(0, Screen.height * .12f, Screen.width, 60), label, style);
        }
    }
}
