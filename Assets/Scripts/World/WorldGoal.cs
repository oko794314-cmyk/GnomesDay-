using UnityEngine;

namespace GnomesDay.World
{
    // The Great Oak on the last floating island: reaching it ends the day's climb.
    [RequireComponent(typeof(BoxCollider))]
    public sealed class WorldGoal : MonoBehaviour
    {
        private float reachedAt = -1, startedAt;

        private void Start() => startedAt = Time.time;

        private void OnTriggerEnter(Collider other)
        {
            if (reachedAt >= 0 || !other.GetComponentInParent<RowanTraversal>()) return;
            reachedAt = Time.time;
        }

        private void OnGUI()
        {
            if (reachedAt < 0) return;
            var style = new GUIStyle(GUI.skin.label) { fontSize = 40, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            style.normal.textColor = new Color(1, .92f, .7f);
            float t = reachedAt - startedAt;
            var w = WorldGen.Instance;
            GUI.Label(new Rect(0, Screen.height * .3f, Screen.width, 120),
                $"Великий Дуб!\nДень {(w ? w.Seed : 0)} пройдено за {Mathf.FloorToInt(t / 60)} хв {Mathf.FloorToInt(t % 60)} с", style);
        }
    }
}
