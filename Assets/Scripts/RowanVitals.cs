using UnityEngine;
using UnityEngine.UIElements;

namespace GnomesDay
{
    [RequireComponent(typeof(RowanTraversal))]
    public sealed class RowanVitals : MonoBehaviour
    {
        private RowanTraversal rowan;
        private TrailCargo cargo;
        private PanelSettings settings;
        public PanelSettings panelAsset;
        private ThemeStyleSheet theme;
        private GameObject surface;
        private VisualElement hud;
        private float shownStamina;
        private static readonly Color Ink = new Color(.108f, .085f, .071f, .95f);
        private static readonly Color Leather = new Color(.237f, .166f, .127f);
        private static readonly Color Edge = new Color(.47f, .35f, .274f);
        private static readonly Color Gold = new Color(.95f, .74f, .455f);
        private static readonly Color Cream = new Color(.98f, .86f, .66f);

        private void Start()
        {
            rowan = GetComponent<RowanTraversal>();
            cargo = GetComponent<TrailCargo>();
            shownStamina = rowan.Stamina;
            if (GameUI.Active) return; // the new UI Toolkit HUD replaces this painter
            settings = panelAsset;
            if (!settings)
            {
                settings = ScriptableObject.CreateInstance<PanelSettings>();
                theme = ScriptableObject.CreateInstance<ThemeStyleSheet>();
                settings.themeStyleSheet = theme;
                settings.scaleMode = PanelScaleMode.ConstantPixelSize;
                settings.sortingOrder = 1;
            }
            surface = new GameObject("Gnomes Day / HUD panel");
            surface.SetActive(false);
            var document = surface.AddComponent<UIDocument>();
            document.panelSettings = settings;
            surface.SetActive(true);
            document.rootVisualElement.StretchToParentSize();
            hud = new VisualElement { pickingMode = PickingMode.Ignore };
            hud.StretchToParentSize();
            hud.generateVisualContent += Paint;
            document.rootVisualElement.Add(hud);
        }

        private void Update()
        {
            if (hud == null) return;
            hud.style.display = TrailFrontEnd.BlocksGameplay ? DisplayStyle.None : DisplayStyle.Flex;
            shownStamina = Mathf.Lerp(shownStamina, rowan.Stamina,
                1 - Mathf.Exp(-Time.unscaledDeltaTime * (rowan.Stamina > shownStamina ? 7f : 15f)));
            hud.MarkDirtyRepaint();
        }

        private void OnDestroy()
        {
            if (surface) Destroy(surface);
            if (settings && settings != panelAsset) Destroy(settings);
            if (theme) Destroy(theme);
        }

        private void Paint(MeshGenerationContext context)
        {
            float w = hud.contentRect.width, h = hud.contentRect.height;
            if (w < 10 || h < 10 || TrailFrontEnd.BlocksGameplay || GameUI.Active) return;
            Painter2D p = context.painter2D;
            // Initialize the vector context at the viewport origin before emitting curved paths.
            Rounded(p, new Rect(0, 0, 1, 1), .15f, Color.clear);
            // The old HUD was tuned for a tall 800 px window and became tiny in the in-editor game view.
            float s = Mathf.Min(w / 940f, h / 540f, 1.45f);
            float x = 24 * s, y = h - 86 * s;
            Disc(p, new Vector2(x + 28 * s, y + 30 * s), 28 * s, Ink);
            Disc(p, new Vector2(x + 28 * s, y + 27 * s), 27 * s, Edge);
            Disc(p, new Vector2(x + 28 * s, y + 27 * s), 24.5f * s, Ink);
            Crest(p, new Vector2(x + 28 * s, y + 29 * s), s);
            Bar(p, x + 71 * s, y + 3 * s, 172 * s, 14 * s, rowan.Health, new Color(.87f, .32f, .25f));
            Bar(p, x + 71 * s, y + 23 * s, 172 * s, 14 * s, shownStamina, new Color(.68f, .78f, .34f));
            Bar(p, x + 71 * s, y + 43 * s, 172 * s, 8 * s, rowan.Hunger, new Color(.92f, .61f, .27f));
            Symbol(p, new Vector2(x + 77 * s, y + 10 * s), s * .43f, false);
            Symbol(p, new Vector2(x + 77 * s, y + 27 * s), s * .47f, true);

            if (cargo)
            {
                int count = cargo.SlotCount;
                float size = 62 * s, gap = 9 * s;
                float first = (w - (size * (count + 1) + gap * count)) * .5f;
                float bottom = h - 82 * s;
                Tile(p, new Rect(first, bottom, size, size), 10 * s, cargo.InventoryOpen);
                Pack(p, new Vector2(first + size * .5f, bottom + size * .5f), .84f * s);
                for (int i = 0; i < count; i++)
                {
                    float bx = first + (size + gap) * (i + 1);
                    ForageItem item = cargo.ItemAt(i);
                    Tile(p, new Rect(bx, bottom, size, size), 10 * s, item && i == cargo.SelectedSlot);
                    if (item) Item(p, new Vector2(bx + size * .5f, bottom + size * .51f), s, item.kind);
                    else Cross(p, new Vector2(bx + size * .5f, bottom + size * .50f), 5 * s, Edge, 1.4f * s);
                }
                Vector2 packPos = new Vector2(w - 58 * s, 53 * s);
                Tile(p, new Rect(packPos.x - 29 * s, packPos.y - 28 * s, 58 * s, 57 * s), 13 * s, cargo.InventoryOpen);
                Pack(p, packPos, 1.08f * s);
                if (cargo.InventoryOpen)
                {
                    DrawBag(p, w, h);
                    return;
                }
            }
            Vector2 aim = new Vector2(w * .5f, h * .5f);
            // Balance: appears only while Rowan is wobbling after a knock, so the player can read a near-fall.
            float balance = rowan.Balance;
            if (balance < .93f && !rowan.IsTumbling)
                Bar(p, aim.x - 34 * s, aim.y + 40 * s, 68 * s, 6 * s, balance,
                    Color.Lerp(new Color(.90f, .30f, .22f), new Color(.95f, .80f, .38f), balance));
            if (cargo && cargo.HasPickupTarget)
            {
                Tile(p, new Rect(aim.x - 13 * s, aim.y + 10 * s, 26 * s, 24 * s), 6 * s, true);
                float kx = aim.x - 3.5f * s, ky = aim.y + 16 * s;
                Line(p, new Vector2(kx, ky), new Vector2(kx, ky + 12 * s), Cream, 2 * s);
                for (int i = 0; i < 3; i++)
                    Line(p, new Vector2(kx, ky + i * 6 * s), new Vector2(kx + (i == 1 ? 5 : 8) * s, ky + i * 6 * s), Cream, 2 * s);
            }
            Disc(p, aim, cargo && cargo.HasPickupTarget ? 3.4f * s : 2.4f * s, Ink);
            Disc(p, aim, 1.55f * s, cargo && cargo.HasPickupTarget ? Gold : Cream);
        }

        public static Rect BagRect(float w, float h)
        {
            float size = Mathf.Min(w * .59f, h * .65f, 505);
            return new Rect((w - size) * .5f, (h - size) * .48f, size, size);
        }

        public static Rect BagClose(Rect bag)
        {
            float b = bag.width;
            return new Rect(bag.xMax + b * .022f, bag.y + b * .016f, b * .091f, b * .091f);
        }

        public static Rect BagSlot(Rect bag, int i)
        {
            float b = bag.width;
            return new Rect(bag.x + b * (.178f + (i % 2) * .332f),
                bag.y + b * (.288f + (i / 2) * .302f), b * .311f, b * .273f);
        }

        private void DrawBag(Painter2D p, float w, float h)
        {
            var bag = BagRect(w, h);
            float b = bag.width;
            var c = bag.center;
            float s = b / 400;
            Rounded(p, new Rect(0, 0, w, h), 0, new Color(.028f, .020f, .018f, .63f));
            Rounded(p, RectAt(c, -210, -121, 420, 291, s), 73 * s, new Color(.13f, .075f, .046f));
            Rounded(p, RectAt(c, -192, -155, 384, 347, s), 70 * s, new Color(.28f, .155f, .088f));
            Rounded(p, RectAt(c, -182, -134, 364, 309, s), 61 * s, new Color(.52f, .337f, .23f));
            Rounded(p, RectAt(c, -172, -111, 344, 275, s), 54 * s, new Color(.63f, .439f, .294f));
            Rounded(p, RectAt(c, -162, -104, 324, 252, s), 49 * s, new Color(.43f, .29f, .194f));
            Rounded(p, RectAt(c, -154, -100, 308, 237, s), 44 * s, new Color(.33f, .234f, .16f));
            Rounded(p, RectAt(c, -182, -195, 364, 99, s), 39 * s, new Color(.365f, .194f, .10f));
            Rounded(p, RectAt(c, -176, -191, 352, 75, s), 33 * s, new Color(.69f, .405f, .22f));
            Rounded(p, RectAt(c, -74, -188, 148, 76, s), 22 * s, new Color(.82f, .573f, .33f));
            Crest(p, c + Vector2.up * -150 * s, .95f * s);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 107;
                Rounded(p, RectAt(c, x - 15, -184, 30, 83, s), 8 * s, new Color(.39f, .204f, .103f));
                Rounded(p, RectAt(c, x - 18, -129, 36, 22, s), 5 * s, Gold);
                Rounded(p, RectAt(c, x - 13, -125, 26, 14, s), 3 * s, Leather);
                Rounded(p, RectAt(c, x - 2, -127, 4, 17, s), 1.5f * s, Gold);
                Rounded(p, RectAt(c, x - 14, 139, 28, 40, s), 6 * s, new Color(.43f, .233f, .12f));
            }
            var mouse = new Vector2(Input.mousePosition.x, h - Input.mousePosition.y);
            for (int i = 0; i < cargo.SlotCount; i++)
            {
                Rect slot = BagSlot(bag, i);
                bool hover = slot.Contains(mouse);
                bool selected = i == cargo.SelectedSlot;
                Rounded(p, slot, b * .043f, selected ? Gold : hover ? new Color(.92f, .66f, .36f) : new Color(.44f, .245f, .126f));
                Rounded(p, new Rect(slot.x + 3 * s, slot.y + 3 * s, slot.width - 6 * s, slot.height - 6 * s),
                    b * .038f, new Color(.166f, .102f, .068f));
                Rounded(p, new Rect(slot.x + 6 * s, slot.y + 9 * s, slot.width - 12 * s, slot.height - 15 * s),
                    b * .028f, new Color(.257f, .156f, .093f));
                for (int j = 1; j <= 7; j++)
                {
                    float x = Mathf.Lerp(slot.x + 13 * s, slot.xMax - 13 * s, j / 8f);
                    Line(p, new Vector2(x - 1.5f * s, slot.y + 5.4f * s), new Vector2(x + 1.5f * s, slot.y + 5.4f * s),
                        new Color(.73f, .51f, .30f), 1.0f * s);
                }
                ForageItem item = cargo.ItemAt(i);
                if (item) Item(p, slot.center, 2.17f * s, item.kind);
                else Cross(p, slot.center, 8 * s, Edge, 2 * s);
            }
            Rect close = BagClose(bag);
            Tile(p, close, close.width * .5f, close.Contains(mouse));
            float cross = close.width * .147f;
            Vector2 diagonal = new Vector2(cross, cross);
            Vector2 other = new Vector2(cross, -cross);
            Line(p, close.center - diagonal, close.center + diagonal, Cream, 2.5f * s);
            Line(p, close.center - other, close.center + other, Cream, 2.5f * s);
        }

        private static void Bar(Painter2D p, float x, float y, float w, float h, float fraction, Color fill)
        {
            Rounded(p, new Rect(x - 2, y - 2, w + 4, h + 4), h * .52f + 2, Ink);
            Rounded(p, new Rect(x, y, w, h), h * .5f, Leather);
            float amount = w * Mathf.Clamp01(fraction);
            if (amount < .5f) return;
            Rounded(p, new Rect(x, y, amount, h), Mathf.Min(amount * .5f, h * .5f), fill);
            if (amount > 8)
                Rounded(p, new Rect(x + 3, y + 1, amount - 6, h * .22f), h * .11f, new Color(1, .95f, .78f, .30f));
        }

        private static void Tile(Painter2D p, Rect r, float radius, bool selected)
        {
            Rounded(p, new Rect(r.x, r.y + 3, r.width, r.height), radius, new Color(.055f, .035f, .023f, .68f));
            Rounded(p, r, radius, selected ? Gold : Edge);
            Rounded(p, new Rect(r.x + 2, r.y + 2, r.width - 4, r.height - 4), radius - 2, Ink);
            Rounded(p, new Rect(r.x + 4, r.y + 4, r.width - 8, r.height - 8), radius - 3, new Color(.235f, .145f, .100f, .72f));
        }

        private static void Crest(Painter2D p, Vector2 center, float s)
        {
            Disc(p, center + new Vector2(0, 5) * s, 16 * s, new Color(.83f, .67f, .51f));
            Disc(p, center + new Vector2(0, 11) * s, 11 * s, Cream);
            Shape(p, center, s, new Color(.60f, .19f, .115f), new[] { new Vector2(-18, 1), new Vector2(-8, -16),
                new Vector2(0, -24), new Vector2(9, -18), new Vector2(17, 1), new Vector2(0, 4) });
            Disc(p, center + new Vector2(-6, 5) * s, 1.6f * s, Ink);
            Disc(p, center + new Vector2(6, 5) * s, 1.6f * s, Ink);
            Disc(p, center + new Vector2(0, 10) * s, 3.5f * s, new Color(.68f, .36f, .24f));
        }

        private static void Symbol(Painter2D p, Vector2 c, float s, bool lightning)
        {
            if (lightning)
                Shape(p, c, s, Cream, new[] { new Vector2(1, -8), new Vector2(-5, 1), new Vector2(0, 1),
                    new Vector2(-1, 8), new Vector2(6, -2), new Vector2(1, -2) });
            else
            {
                Disc(p, c + new Vector2(-3, -2) * s, 4 * s, Cream);
                Disc(p, c + new Vector2(3, -2) * s, 4 * s, Cream);
                Shape(p, c, s, Cream, new[] { new Vector2(-7, -1), new Vector2(7, -1), new Vector2(0, 7) });
            }
        }

        private static void Pack(Painter2D p, Vector2 c, float s)
        {
            Rounded(p, RectAt(c, -6, -20, 12, 12, s), 5 * s, Gold);
            Rounded(p, RectAt(c, -4, -18, 8, 9, s), 3 * s, Ink);
            Rounded(p, RectAt(c, -16, -14, 32, 32, s), 8 * s, new Color(.51f, .27f, .14f));
            Rounded(p, RectAt(c, -17, -15, 34, 17, s), 7 * s, new Color(.76f, .46f, .23f));
            Rounded(p, RectAt(c, -10, 5, 20, 10, s), 4 * s, new Color(.66f, .37f, .19f));
            for (int i = -1; i <= 1; i += 2)
            {
                Rounded(p, RectAt(c, i * 9 - 2, -12, 4, 17, s), s, Leather);
                Rounded(p, RectAt(c, i * 9 - 3, -1, 6, 5, s), s, Gold);
            }
        }

        private static void Item(Painter2D p, Vector2 c, float s, ForageItem.Kind kind)
        {
            if (kind == ForageItem.Kind.Cup)
            {
                Rounded(p, RectAt(c, 5, -6, 15, 17, s), 6 * s, new Color(.39f, .57f, .45f));
                Rounded(p, RectAt(c, 10, -3, 7, 11, s), 3 * s, Ink);
                Rounded(p, RectAt(c, -13, -12, 26, 27, s), 6 * s, new Color(.28f, .53f, .47f));
                Rounded(p, RectAt(c, -14, -13, 29, 7, s), 3 * s, Cream);
                Rounded(p, RectAt(c, -10, -12, 21, 4, s), 2 * s, Leather);
                return;
            }
            Rounded(p, RectAt(c, -6, -1, 12, 18, s), 5 * s, new Color(.86f, .66f, .41f));
            Color cap = kind == ForageItem.Kind.Amanita ? new Color(.79f, .23f, .17f) : new Color(.94f, .58f, .19f);
            p.fillColor = cap;
            p.BeginPath();
            p.MoveTo(c + new Vector2(-17, 2) * s);
            p.BezierCurveTo(c + new Vector2(-15, -21) * s, c + new Vector2(14, -25) * s, c + new Vector2(17, 2) * s);
            p.BezierCurveTo(c + new Vector2(13, 8) * s, c + new Vector2(-13, 8) * s, c + new Vector2(-17, 2) * s);
            p.ClosePath();
            p.Fill();
            if (kind == ForageItem.Kind.Amanita)
            {
                Disc(p, c + new Vector2(-8, -7) * s, 2.8f * s, Cream);
                Disc(p, c + new Vector2(3, -12) * s, 2.5f * s, Cream);
                Disc(p, c + new Vector2(10, -3) * s, 1.9f * s, Cream);
            }
        }

        private static Rect RectAt(Vector2 c, float x, float y, float w, float h, float s) =>
            new Rect(c.x + x * s, c.y + y * s, w * s, h * s);

        private static void Rounded(Painter2D p, Rect r, float radius, Color color)
        {
            float q = Mathf.Min(radius, Mathf.Min(r.width, r.height) * .5f);
            p.fillColor = color;
            p.BeginPath();
            p.MoveTo(new Vector2(r.x + q, r.y));
            p.LineTo(new Vector2(r.xMax - q, r.y));
            p.QuadraticCurveTo(new Vector2(r.xMax, r.y), new Vector2(r.xMax, r.y + q));
            p.LineTo(new Vector2(r.xMax, r.yMax - q));
            p.QuadraticCurveTo(new Vector2(r.xMax, r.yMax), new Vector2(r.xMax - q, r.yMax));
            p.LineTo(new Vector2(r.x + q, r.yMax));
            p.QuadraticCurveTo(new Vector2(r.x, r.yMax), new Vector2(r.x, r.yMax - q));
            p.LineTo(new Vector2(r.x, r.y + q));
            p.QuadraticCurveTo(r.position, new Vector2(r.x + q, r.y));
            p.ClosePath();
            p.Fill();
        }

        private static void Disc(Painter2D p, Vector2 c, float r, Color color) =>
            Rounded(p, new Rect(c.x - r, c.y - r, 2 * r, 2 * r), r, color);

        private static void Line(Painter2D p, Vector2 a, Vector2 b, Color color, float width)
        {
            p.strokeColor = color;
            p.lineWidth = width;
            p.BeginPath();
            p.MoveTo(a);
            p.LineTo(b);
            p.Stroke();
        }

        private static void Cross(Painter2D p, Vector2 c, float r, Color color, float width)
        {
            Line(p, c - Vector2.right * r, c + Vector2.right * r, color, width);
            Line(p, c - Vector2.up * r, c + Vector2.up * r, color, width);
        }

        private static void Shape(Painter2D p, Vector2 c, float s, Color color, Vector2[] points)
        {
            p.fillColor = color;
            p.BeginPath();
            p.MoveTo(c + points[0] * s);
            for (int i = 1; i < points.Length; i++) p.LineTo(c + points[i] * s);
            p.ClosePath();
            p.Fill();
        }
    }
}
