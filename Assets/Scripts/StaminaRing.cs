using UnityEngine;

namespace GnomesDay
{
    [RequireComponent(typeof(RowanTraversal))]
    public sealed class StaminaRing : MonoBehaviour
    {
        private RowanTraversal rowan;
        private Texture2D ring;
        private int drawn = -1;
        private const int Size = 64;
        private readonly Color32[] pixels = new Color32[Size * Size];

        private void Awake()
        {
            rowan = GetComponent<RowanTraversal>();
            ring = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            ring.wrapMode = TextureWrapMode.Clamp;
        }

        private void OnDestroy() => Destroy(ring);

        private void OnGUI()
        {
            if (TrailFrontEnd.BlocksGameplay || rowan.GetComponent<RowanVitals>() ||
                !rowan.ShowStamina || Event.current.type != EventType.Repaint || !Camera.main) return;
            Camera cam = Camera.main;
            Vector3 p = cam.GetComponent<TrailCamera>()
                ? new Vector3(Screen.width * .56f, Screen.height * .46f, 1)
                : cam.WorldToScreenPoint(transform.position + Vector3.up * 1.10f + cam.transform.right * .77f);
            if (p.z < 0) return;
            int step = Mathf.RoundToInt(rowan.Stamina * 120);
            if (step != drawn) UpdateRing(step);
            float size = Mathf.Clamp(Screen.height * .062f, 33, 56);
            GUI.DrawTexture(new Rect(p.x - size / 2, Screen.height - p.y - size / 2, size, size), ring);
        }

        private void UpdateRing(int step)
        {
            drawn = step;
            Color full = new Color(.73f, .92f, .66f);
            Color low = new Color(1f, .62f, .33f);
            Color filled = Color.Lerp(low, full, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.13f, .62f, step / 120f)));
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                Vector2 p = new Vector2(x - 31.5f, y - 31.5f);
                float d = Mathf.Abs(p.magnitude - 23f);
                float angle = Mathf.Repeat(Mathf.Atan2(p.x, p.y) / (2 * Mathf.PI), 1f);
                bool active = angle < step / 120f;
                Color c = active ? filled : new Color(.10f, .15f, .15f);
                float rim = Mathf.Clamp01(5.6f - d) * .83f;
                float arc = Mathf.Clamp01(3.4f - d);
                c = Color.Lerp(new Color(.035f, .060f, .055f), c, arc);
                c.a = Mathf.Max(rim, arc);
                pixels[y * Size + x] = c;
            }
            ring.SetPixels32(pixels);
            ring.Apply(false);
        }
    }
}
