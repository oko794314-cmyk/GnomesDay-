using UnityEngine;

namespace GnomesDay
{
    public static class TrailUI
    {
        public static readonly Color Dark = new Color(.065f, .091f, .078f, .94f);
        public static readonly Color Paper = new Color(.95f, .87f, .70f);
        private static Texture2D pack;

        public static void Fill(Rect rect, Color tint)
        {
            Color previous = GUI.color;
            GUI.color = tint;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        public static void PackIcon(Rect rect)
        {
            if (!pack)
            {
                pack = new Texture2D(80, 80, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
                for (int y = 0; y < 80; y++)
                for (int x = 0; x < 80; x++)
                {
                    Vector2 p = new Vector2(x - 39.5f, y - 39.5f);
                    float R(float cx, float cy, float sx, float sy, float radius)
                    {
                        Vector2 d = new Vector2(Mathf.Abs(p.x - cx) - sx + radius, Mathf.Abs(p.y - cy) - sy + radius);
                        return Mathf.Max(0, d.x) * Mathf.Max(0, d.x) + Mathf.Max(0, d.y) * Mathf.Max(0, d.y) - radius * radius;
                    }
                    Color c = Color.clear;
                    if (R(0, -1, 29, 29, 11) < 0) c = new Color(.11f, .12f, .084f, .87f);
                    if (R(0, -1, 25, 26, 10) < 0) c = new Color(.30f, .16f, .09f);
                    if (R(0, 8, 25, 14, 8) < 0) c = new Color(.67f, .42f, .23f);
                    if (R(0, -13, 14, 8, 5) < 0) c = new Color(.53f, .29f, .14f);
                    if (R(-12, 3, 2.3f, 15, 1.2f) < 0 || R(12, 3, 2.3f, 15, 1.2f) < 0) c = new Color(.33f, .17f, .095f);
                    if (R(-12, 0, 3.7f, 3.0f, 1.1f) < 0 || R(12, 0, 3.7f, 3.0f, 1.1f) < 0) c = new Color(.94f, .69f, .33f);
                    if (c.a > 0) c *= .93f + .13f * Mathf.PerlinNoise(x * .18f, y * .18f);
                    pack.SetPixel(x, y, c);
                }
                pack.Apply(false, true);
            }
            GUI.DrawTexture(rect, pack);
        }
    }

}
