using UnityEngine;

namespace GnomesDay.World
{
    // The Great Oak at the head of the Mushroom Valley: a sky beacon shows it from anywhere, and bringing the golden
    // acorn within reach of its roots (carried, stowed or rolled there) ends the expedition. While a gnome carries the
    // acorn, a small HUD line shows the distance left.
    public sealed class GreatOakGoal : MonoBehaviour
    {
        public GoldenAcorn acorn;
        public Material beamMaterial;
        public float radius = 14f, top = 55f;
        public float ReachedAt { get; private set; } = -1;
        private float startedAt;
        private LineRenderer beacon;
        private GUIStyle big, small;

        private void Start()
        {
            startedAt = Time.time;
            var go = new GameObject("Sky beacon");
            go.transform.SetParent(transform, false);
            beacon = go.AddComponent<LineRenderer>();
            beacon.sharedMaterial = beamMaterial;
            beacon.positionCount = 2;
            beacon.useWorldSpace = true;
            beacon.widthCurve = AnimationCurve.Linear(0, 3.5f, 1, 1.2f);
            beacon.startColor = beacon.endColor = new Color(.9f, .95f, 1f, .7f);
            beacon.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            beacon.SetPosition(0, transform.position + Vector3.up * top * .8f);
            beacon.SetPosition(1, transform.position + Vector3.up * (top + 160f));
        }

        private void Update()
        {
            if (ReachedAt >= 0 || !acorn) return;
            Vector3 d = acorn.transform.position - transform.position;
            if (new Vector2(d.x, d.z).magnitude < radius && Mathf.Abs(d.y) < 20f)
            {
                ReachedAt = Time.time;
                acorn.MarkDelivered();
                beacon.widthCurve = AnimationCurve.Linear(0, 9f, 1, 4f);
                beacon.startColor = beacon.endColor = new Color(1f, .85f, .45f, 1f);
            }
        }

        public float DistanceToAcorn => acorn ? Vector3.Distance(acorn.transform.position, transform.position) : -1;

        private void OnGUI()
        {
            if (TrailFrontEnd.BlocksGameplay) return;
            big ??= new GUIStyle(GUI.skin.label) { fontSize = 40, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            small ??= new GUIStyle(GUI.skin.label) { fontSize = 17, alignment = TextAnchor.UpperCenter };
            if (ReachedAt >= 0)
            {
                big.normal.textColor = new Color(1, .92f, .7f);
                float t = ReachedAt - startedAt;
                GUI.Label(new Rect(0, Screen.height * .28f, Screen.width, 130),
                    $"Жолудь удома!\nВеликий Дуб прокинувся · {Mathf.FloorToInt(t / 60)} хв {Mathf.FloorToInt(t % 60)} с", big);
                return;
            }
            var cargo = FindFirstObjectByType<TrailCargo>();
            if (acorn && cargo && (cargo.Held == acorn.GetComponent<ForageItem>() || IsStowed(cargo)))
                GUI.Label(new Rect(0, 46, Screen.width, 30), $"До Великого Дуба: {Mathf.RoundToInt(DistanceToAcorn)} м", small);
        }

        private bool IsStowed(TrailCargo cargo)
        {
            var it = acorn.GetComponent<ForageItem>();
            for (int i = 0; i < cargo.SlotCount; i++) if (cargo.ItemAt(i) == it) return true;
            return false;
        }
    }
}
