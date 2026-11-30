using UnityEngine;
using UnityEngine.SceneManagement;

namespace GnomesDay
{
    [DefaultExecutionOrder(-150)]
    public sealed class TrailFrontEnd : MonoBehaviour
    {
        public Transform tableau;
        public Vector3 menuEye, menuFocus;
        public RowanTraversal rowan;
        public static bool BlocksGameplay { get; private set; }
        public static float Sensitivity { get; private set; } = 1;
        private bool started, options, playOptions;
        private GUIStyle title, subtitle, button, small, tagline, worldTitle, worldText, hint;
        private Texture2D shade, acorn;
        private float fieldOfView = 66;
        private const string Version = "прототип 0.3";

        // Worlds offered on the title screen; a world appears only when its scene is in the build settings.
        public static readonly (string scene, string title, string about)[] Worlds =
        {
            ("MushroomValleyTerrain", "Грибна долина", "Велика долина: віднеси золотий жолудь до Великого Дуба."),
            ("ForestCamp", "Лісовий табір", "Старт біля наметів. Звідси жолудь вирушає вгору."),
            ("MistMarsh", "Туманне болото", "Руїни, верби й світляні гриби. Вночі світиться."),
            ("SkyIsle", "Небесний острів", "Вершина: велике дерево над водою, мости й хатинки."),
            ("HeartwoodRoute", "Шлях Серцедерева", "Сюжетна стежка до старого дуба."),
            ("JuniperTrail", "Ялівцева стежка", "Тренування: стрибки, лазіння, падіння."),
        };
        private float volume;
        private Camera view;
        private AudioSource buttonsAudio;
        private AudioClip clickSound;
        private Texture2D timber;
        private Font displayFont;
        private readonly System.Collections.Generic.Dictionary<string, float> hoverByButton = new();
        private static string SaveKey => SceneManager.GetActiveScene().name == "HeartwoodRoute" ?
            "GnomesDay.heartwood.checkpoint" : "GnomesDay.trail.checkpoint";
        private const string Logo = "Gnomes Day";

        [System.Serializable]
        private sealed class Checkpoint
        {
            public Vector3 position;
            public float health, hunger;
            public TrailCargo.SaveData cargo;
            public int story;
        }

        private void Awake()
        {
            view = GetComponent<Camera>();
            Sensitivity = PlayerPrefs.GetFloat("GnomesDay.sensitivity", 1);
            fieldOfView = PlayerPrefs.GetFloat("GnomesDay.fov", 66);
            AudioListener.volume = volume = PlayerPrefs.GetFloat("GnomesDay.volume", .85f);
            if (Application.isBatchMode)
            {
                tableau.gameObject.SetActive(false);
                return;
            }
            PrepareMenuFeedback();
            GameUI.Create(this);
            SetMenu(true);
        }

        private void SetMenu(bool open)
        {
            BlocksGameplay = open;
            Time.timeScale = open ? 0 : 1;
            tableau.gameObject.SetActive(open);
            GetComponent<TrailAtmosphere>().SetTitleLighting(open);
            Cursor.lockState = open ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = open;
            if (!open) options = playOptions = false;
            page = Page.Main;
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape) && started && !rowan.GetComponent<TrailCargo>().InventoryOpen)
            {
                if (!BlocksGameplay) Save();
                SetMenu(!BlocksGameplay);
            }
            if (!BlocksGameplay) return;
            Vector3 offset = Vector3.right * (Mathf.Sin(Time.unscaledTime * .23f) * .18f);
            view.transform.position = menuEye + offset;
            view.transform.LookAt(menuFocus);
        }

        private void Save()
        {
            if (!started || rowan.IsTumbling || rowan.IsClimbing) return;
            var data = new Checkpoint { position = rowan.CheckpointPosition, health = rowan.Health, hunger = rowan.Hunger,
                cargo = rowan.GetComponent<TrailCargo>().CaptureSave() };
            var story = FindFirstObjectByType<HeartwoodStory>();
            if (story) data.story = story.Progress;
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(data));
            PlayerPrefs.Save();
        }

        // ---- API used by GameUI
        public bool Started => started;
        public bool HasSave => PlayerPrefs.HasKey(SaveKey);
        public float FieldOfView => fieldOfView;
        public void CloseMenu() { if (started) SetMenu(false); }
        public void PlayClick() { if (buttonsAudio && clickSound) buttonsAudio.PlayOneShot(clickSound, .7f); }
        public void SetSensitivity(float v) { Sensitivity = v; PlayerPrefs.SetFloat("GnomesDay.sensitivity", v); }
        public void SetVolume(float v) { AudioListener.volume = volume = v; PlayerPrefs.SetFloat("GnomesDay.volume", v); }
        public void SetFieldOfView(float v) { fieldOfView = v; PlayerPrefs.SetFloat("GnomesDay.fov", v); if (started && view) view.fieldOfView = v; }
        public void Quit()
        {
            Save();
            PlayerPrefs.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public void Play(bool resume)
        {
            if (!resume && started)
            {
                Time.timeScale = 1;
                PlayerPrefs.SetInt("GnomesDay.startNew", 1);
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
                return;
            }
            if (resume && !started && PlayerPrefs.HasKey(SaveKey))
            {
                var checkpoint = JsonUtility.FromJson<Checkpoint>(PlayerPrefs.GetString(SaveKey));
                if (checkpoint != null)
                {
                    rowan.RestoreCheckpoint(checkpoint.position, checkpoint.health, checkpoint.hunger);
                    rowan.GetComponent<TrailCargo>().RestoreSave(checkpoint.cargo);
                    var story = FindFirstObjectByType<HeartwoodStory>();
                    if (story) story.Restore(checkpoint.story);
                }
            }
            started = true;
            view.fieldOfView = fieldOfView;
            SetMenu(false);
            Save();
        }

        public void PlayWorld(string scene)
        {
            if (scene == SceneManager.GetActiveScene().name) { Play(false); return; }
            Time.timeScale = 1;
            PlayerPrefs.SetInt("GnomesDay.startNew", 1);
            SceneManager.LoadScene(scene);
        }

        private void Start()
        {
            if (!Application.isBatchMode && PlayerPrefs.GetInt("GnomesDay.startNew") == 1)
            {
                PlayerPrefs.DeleteKey("GnomesDay.startNew");
                // Start() before the cargo Start() is safe because a fresh run has an empty pack.
                started = true;
                view.fieldOfView = PlayerPrefs.GetFloat("GnomesDay.fov", 66);
                SetMenu(false);
            }
        }

        private void OnApplicationQuit() => Save();
        private void OnDestroy()
        {
            BlocksGameplay = false; Time.timeScale = 1;
            if (clickSound) Destroy(clickSound);
            if (timber) Destroy(timber);
            if (displayFont) Destroy(displayFont);
            if (shade) Destroy(shade);
            if (acorn) Destroy(acorn);
            if (pill) Destroy(pill);
            if (knob) Destroy(knob);
            if (edgeShade) Destroy(edgeShade);
        }

        private void PrepareMenuFeedback()
        {
            buttonsAudio = gameObject.AddComponent<AudioSource>();
            buttonsAudio.playOnAwake = false;
            buttonsAudio.spatialBlend = 0;
            const int frequency = 22050;
            float[] samples = new float[2850];
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)frequency;
                float envelope = Mathf.Min(1, t * 380) * Mathf.Exp(-t * 34);
                samples[i] = envelope * (.28f * Mathf.Sin(2 * Mathf.PI * 194 * t) +
                    .13f * Mathf.Sin(2 * Mathf.PI * 303 * t) + .06f * Mathf.Sin(2 * Mathf.PI * 481 * t));
            }
            clickSound = AudioClip.Create("Juniper wood tap", samples.Length, 1, frequency, false);
            clickSound.SetData(samples, 0);
            timber = new Texture2D(192, 52, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            var colors = new Color32[timber.width * timber.height];
            for (int y = 0; y < timber.height; y++)
            for (int x = 0; x < timber.width; x++)
            {
                float u = x / 191f, v = y / 51f;
                float curl = Mathf.PerlinNoise(u * 3.3f, v * 2.1f);
                float grain = Mathf.PerlinNoise(u * 5, v * 41 + curl * 4);
                float rim = Mathf.Min(Mathf.Min(x, 191 - x) * .38f, Mathf.Min(y, 51 - y));
                float edge = Mathf.Clamp01(rim / 4.3f);
                float tone = (.66f + .27f * grain) * (.67f + .33f * edge);
                Color pixel = new Color(tone, tone * .89f, tone * .78f, Mathf.SmoothStep(0, 1, rim * .52f));
                colors[y * timber.width + x] = pixel;
            }
            timber.SetPixels32(colors);
            timber.Apply(false, true);
            // Soft dark wash behind the menu column, fading to the sides so the world stays visible.
            shade = new Texture2D(256, 4, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < 256; x++)
            {
                float u = Mathf.Abs(x / 255f - .5f) * 2f;
                float a = Mathf.SmoothStep(.62f, 0f, u);
                for (int y = 0; y < 4; y++) shade.SetPixel(x, y, new Color(.035f, .03f, .028f, a));
            }
            shade.Apply(false, true);
            acorn = MakeAcorn(96);
            if (System.Array.Exists(Font.GetOSInstalledFontNames(), name => name == "Georgia"))
                displayFont = Font.CreateDynamicFontFromOSFont("Georgia", 64);
        }

        // ---------------------------------------------------------------- title / pause screen
        // Left column with the logo and big rounded clay buttons; sub-pages (worlds, settings) open as a panel on
        // the right so the column never jumps around. Everything is generated at runtime, no texture assets needed.
        private Texture2D pill, edgeShade, knob;
        private GUIStyle pillStyle, sliderStyle, thumbStyle, cardTitle, cardText, cardTag, columnButton, sectionTitle;
        private enum Page { Main, Worlds, Settings }
        private Page page;

        private static Texture2D MakePill(int size, float radius)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(0, Mathf.Abs(x + .5f - size * .5f) - (size * .5f - radius));
                float dy = Mathf.Max(0, Mathf.Abs(y + .5f - size * .5f) - (size * .5f - radius));
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(radius - d);
                float shade = Mathf.Lerp(.86f, 1f, y / (float)size); // soft top light, clay-like
                tex.SetPixel(x, y, new Color(shade, shade, shade, a));
            }
            tex.Apply(false, true);
            return tex;
        }

        private void PrepareStyles()
        {
            if (pillStyle != null) return;
            pill = MakePill(64, 22);
            knob = MakePill(32, 16);
            edgeShade = new Texture2D(256, 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < 256; x++)
            {
                float a = Mathf.SmoothStep(.78f, 0f, x / 255f);
                edgeShade.SetPixel(x, 0, new Color(.03f, .025f, .02f, a));
                edgeShade.SetPixel(x, 1, new Color(.03f, .025f, .02f, a));
            }
            edgeShade.Apply(false, true);
            pillStyle = new GUIStyle { normal = { background = pill }, border = new RectOffset(22, 22, 22, 22) };
            sliderStyle = new GUIStyle(GUI.skin.horizontalSlider) { normal = { background = pill }, border = new RectOffset(22, 22, 22, 22),
                fixedHeight = 12, margin = new RectOffset(0, 0, 8, 8) };
            thumbStyle = new GUIStyle(GUI.skin.horizontalSliderThumb) { normal = { background = knob }, hover = { background = knob },
                active = { background = knob }, fixedWidth = 22, fixedHeight = 22 };
            columnButton = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(26, 10, 0, 0), font = displayFont ? displayFont : GUI.skin.label.font };
            cardTitle = new GUIStyle(GUI.skin.label) { fontSize = 21, fontStyle = FontStyle.Bold, wordWrap = false,
                font = displayFont ? displayFont : GUI.skin.label.font, normal = { textColor = TrailUI.Paper } };
            cardText = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true, normal = { textColor = new Color(.86f, .81f, .70f) } };
            cardTag = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(.18f, .10f, .05f) } };
            sectionTitle = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold,
                font = displayFont ? displayFont : GUI.skin.label.font, normal = { textColor = new Color(.99f, .86f, .62f) } };
        }

        private void Panel(Rect r, Color c)
        {
            Color prev = GUI.color;
            GUI.color = new Color(0, 0, 0, c.a * .45f);
            GUI.Box(new Rect(r.x + 3, r.y + 6, r.width, r.height), GUIContent.none, pillStyle);
            GUI.color = c;
            GUI.Box(r, GUIContent.none, pillStyle);
            GUI.color = prev;
        }

        private void OnGUI()
        {
            if (!BlocksGameplay || GameUI.Active) return;
            PrepareStyles();
            title ??= new GUIStyle(GUI.skin.label) { font = displayFont ? displayFont : GUI.skin.label.font,
                alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold };
            small ??= new GUIStyle(GUI.skin.label) { fontSize = 13, normal = { textColor = new Color(.88f, .84f, .72f, .8f) } };
            tagline ??= new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Italic, normal = { textColor = new Color(.96f, .88f, .70f) } };
            float w = Screen.width, h = Screen.height;
            GUI.DrawTexture(new Rect(0, 0, w * .62f, h), edgeShade);
            float left = Mathf.Max(36, w * .06f);
            float column = Mathf.Clamp(w * .26f, 280, 430);

            // logo: acorn + two-tone title
            float logoSize = Mathf.Clamp(h * .105f, 52, 108);
            float top = Mathf.Max(24, h * .09f);
            if (acorn)
                GUI.DrawTexture(new Rect(left, top + Mathf.Sin(Time.unscaledTime * 1.6f) * 3f, logoSize, logoSize), acorn);
            title.fontSize = Mathf.Clamp(Mathf.RoundToInt(h * .095f), 40, 96);
            var titleRect = new Rect(left + logoSize + 12, top - 6, w * .6f, logoSize + 12);
            title.normal.textColor = new Color(.08f, .05f, .03f, .8f);
            GUI.Label(new Rect(titleRect.x + 3, titleRect.y + 5, titleRect.width, titleRect.height), Logo, title);
            title.normal.textColor = new Color(.99f, .86f, .62f);
            GUI.Label(titleRect, Logo, title);
            GUI.Label(new Rect(left + 4, top + logoSize + 10, column + 200, 28), "Донеси жолудь на вершину світу", tagline);

            // main column
            float y = Mathf.Max(top + logoSize + 70, h * .38f);
            float bh = Mathf.Clamp(h * .062f, 44, 60), gap = bh * .28f;
            if (ColumnButton(new Rect(left, y, column, bh), started ? "Повернутися в гру" : "Грати", true, page == Page.Worlds))
            {
                if (started) SetMenu(false);
                else page = page == Page.Worlds ? Page.Main : Page.Worlds;
            }
            y += bh + gap;
            if (started && ColumnButton(new Rect(left, y, column, bh), "Інший світ", false, page == Page.Worlds))
                page = page == Page.Worlds ? Page.Main : Page.Worlds;
            if (started) y += bh + gap;
            bool canResume = !started && PlayerPrefs.HasKey(SaveKey);
            if (canResume && ColumnButton(new Rect(left, y, column, bh), "Продовжити збереження")) Play(true);
            if (canResume) y += bh + gap;
            if (ColumnButton(new Rect(left, y, column, bh), "Налаштування", false, page == Page.Settings))
                page = page == Page.Settings ? Page.Main : Page.Settings;
            y += bh + gap;
            if (ColumnButton(new Rect(left, y, column, bh), "Вихід"))
            {
                Save();
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }

            // right panel
            float px = left + column + Mathf.Max(40, w * .04f);
            float pw = Mathf.Min(w - px - left, 760);
            if (page == Page.Worlds) DrawWorlds(new Rect(px, Mathf.Max(top + logoSize + 70, h * .38f) - 46, pw, h * .5f));
            if (page == Page.Settings) DrawSettings(new Rect(px, Mathf.Max(top + logoSize + 70, h * .38f) - 46, Mathf.Min(pw, 520), 330));

            GUI.Label(new Rect(left, h - 34, w - left * 2, 22),
                "WASD рух · Shift біг · Space стрибок / ривок на скелі · E тримати, щоб лізти · Ctrl присісти · Tab рюкзак · V камера · N ніч", small);
            GUI.Label(new Rect(w - 220, h - 34, 200, 22), Version, new GUIStyle(small) { alignment = TextAnchor.UpperRight });
        }

        private void DrawWorlds(Rect area)
        {
            GUI.Label(new Rect(area.x, area.y, area.width, 34), "Обери світ", sectionTitle);
            string current = SceneManager.GetActiveScene().name;
            float cw = (area.width - 16) * .5f, ch = 112;
            int i = 0;
            foreach (var world in Worlds)
            {
                if (world.scene != current && !Application.CanStreamedLevelBeLoaded(world.scene)) continue;
                var card = new Rect(area.x + (i % 2) * (cw + 16), area.y + 46 + (i / 2) * (ch + 14), cw, ch);
                bool hover = card.Contains(Event.current.mousePosition);
                bool here = world.scene == current;
                Panel(card, hover ? new Color(.30f, .22f, .16f, .96f) : new Color(.15f, .11f, .085f, .90f));
                if (acorn) GUI.DrawTexture(new Rect(card.x + 16, card.y + 16, 30, 30), acorn);
                GUI.Label(new Rect(card.x + 54, card.y + 14, card.width - 64, 30), world.title, cardTitle);
                GUI.Label(new Rect(card.x + 18, card.y + 52, card.width - 36, card.height - 58), world.about, cardText);
                if (here)
                {
                    Panel(new Rect(card.xMax - 92, card.y + 14, 78, 24), new Color(.95f, .70f, .42f, 1));
                    GUI.Label(new Rect(card.xMax - 92, card.y + 14, 78, 24), "ти тут", cardTag);
                }
                if (GUI.Button(card, GUIContent.none, GUIStyle.none))
                {
                    if (buttonsAudio) buttonsAudio.PlayOneShot(clickSound, .7f);
                    PlayWorld(world.scene);
                }
                i++;
            }
            float by = area.y + 46 + ((i + 1) / 2) * (ch + 14);
            GUI.Label(new Rect(area.x, by, area.width, 22), "Кооператив з'явиться згодом.", small);
        }

        private void DrawSettings(Rect area)
        {
            Panel(area, new Color(.13f, .10f, .08f, .92f));
            GUI.Label(new Rect(area.x + 24, area.y + 16, area.width, 34), "Налаштування", sectionTitle);
            float y = area.y + 68, x = area.x + 24, sw = area.width - 48;
            Sensitivity = Slider(new Rect(x, y, sw, 52), "Чутливість миші", Sensitivity, .35f, 2.2f, Sensitivity.ToString("0.00"));
            volume = Slider(new Rect(x, y + 62, sw, 52), "Гучність", volume, 0, 1, Mathf.RoundToInt(volume * 100) + "%");
            AudioListener.volume = volume;
            fieldOfView = Slider(new Rect(x, y + 124, sw, 52), "Поле зору", fieldOfView, 55, 95, Mathf.RoundToInt(fieldOfView) + "°");
            if (ColumnButton(new Rect(x, area.yMax - 70, sw, 48), "Зберегти", true))
            {
                PlayerPrefs.SetFloat("GnomesDay.sensitivity", Sensitivity);
                PlayerPrefs.SetFloat("GnomesDay.fov", fieldOfView);
                PlayerPrefs.SetFloat("GnomesDay.volume", volume);
                PlayerPrefs.Save();
                if (started) view.fieldOfView = fieldOfView;
                page = Page.Main;
            }
        }

        private float Slider(Rect r, string label, float value, float min, float max, string shown)
        {
            GUI.Label(new Rect(r.x, r.y, r.width, 22), label, cardText);
            GUI.Label(new Rect(r.x, r.y, r.width, 22), shown, new GUIStyle(cardText) { alignment = TextAnchor.UpperRight });
            var track = new Rect(r.x, r.y + 30, r.width, 12);
            Color prev = GUI.color;
            GUI.color = new Color(.35f, .27f, .21f, 1);
            GUI.Box(track, GUIContent.none, pillStyle);
            GUI.color = new Color(.93f, .66f, .38f, 1);
            GUI.Box(new Rect(track.x, track.y, Mathf.Max(12, track.width * Mathf.InverseLerp(min, max, value)), track.height), GUIContent.none, pillStyle);
            GUI.color = new Color(1, .93f, .80f, 1);
            float result = GUI.HorizontalSlider(new Rect(track.x, track.y - 5, track.width, 22), value, min, max, GUIStyle.none, thumbStyle);
            GUI.color = prev;
            return result;
        }

        private bool ColumnButton(Rect rect, string text, bool primary = false, bool selected = false)
        {
            bool hover = rect.Contains(Event.current.mousePosition);
            hoverByButton.TryGetValue(text, out float amount);
            if (Event.current.type == EventType.Repaint)
                hoverByButton[text] = amount = Mathf.MoveTowards(amount, hover || selected ? 1 : 0, Time.unscaledDeltaTime * 8f);
            var r = new Rect(rect.x + amount * 10, rect.y, rect.width, rect.height);
            Color fill = primary ? new Color(.93f, .63f, .34f, .97f) : new Color(.17f, .125f, .095f, .88f);
            fill = Color.Lerp(fill, primary ? new Color(1f, .74f, .45f, 1) : new Color(.34f, .245f, .18f, .95f), amount);
            Panel(r, fill);
            columnButton.normal.textColor = primary ? new Color(.20f, .10f, .04f) : Color.Lerp(TrailUI.Paper, new Color(1, .9f, .7f), amount);
            if (acorn && amount > .05f)
            {
                Color prev = GUI.color; GUI.color = new Color(1, 1, 1, amount);
                GUI.DrawTexture(new Rect(r.xMax - r.height * .85f, r.y + r.height * .2f, r.height * .6f, r.height * .6f), acorn);
                GUI.color = prev;
            }
            GUI.Label(r, text, columnButton);
            bool click = GUI.Button(rect, GUIContent.none, GUIStyle.none);
            if (click && buttonsAudio) buttonsAudio.PlayOneShot(clickSound, .7f);
            return click;
        }

        // A small clay acorn drawn once into a texture: the game's emblem on the title screen.
        private static Texture2D MakeAcorn(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[size * size];
            for (int py = 0; py < size; py++)
            for (int px = 0; px < size; px++)
            {
                float u = (px + .5f) / size * 2 - 1, v = (py + .5f) / size * 2 - 1;
                Color c = Color.clear;
                // nut: egg shape, pointed at the bottom
                float nx = u / .58f, ny = (v + .18f) / .66f;
                float nut = nx * nx * (1 + Mathf.Max(0, -ny) * .55f) + ny * ny;
                if (nut < 1)
                {
                    float light = Mathf.Clamp01(.62f + .45f * (-u * .5f + v * .7f) * (1 - nut * .4f));
                    c = Color.Lerp(new Color(.50f, .27f, .12f), new Color(.93f, .63f, .33f), light);
                    if (Mathf.Abs(u + .18f) < .06f && v > -.4f && v < .2f) c = Color.Lerp(c, Color.white, .25f);
                    c.a = Mathf.Clamp01((1 - nut) * 18);
                }
                // cap: dome with a crosshatch, plus the stem
                float cx = u / .70f, cy = (v - .34f) / .30f;
                float cap = cx * cx + Mathf.Max(0, cy) * cy * 1.2f + Mathf.Max(0, -cy - .55f) * 40;
                if (cap < 1 && cy > -.85f)
                {
                    float hatch = Mathf.Abs(Mathf.Sin((u + v) * 22)) * Mathf.Abs(Mathf.Sin((u - v) * 22));
                    c = Color.Lerp(new Color(.33f, .21f, .12f), new Color(.62f, .45f, .28f), .55f + .3f * v - hatch * .35f);
                    c.a = Mathf.Clamp01((1 - cap) * 14);
                }
                if (Mathf.Abs(u - .05f + (v - .72f) * .5f) < .055f && v > .6f && v < .9f) c = new Color(.36f, .22f, .12f, 1);
                pixels[py * size + px] = c;
            }
            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return tex;
        }

        private bool MenuButton(Rect rect, string text, bool primary = false, bool enabled = true)
        {
            bool hover = enabled && rect.Contains(Event.current.mousePosition);
            string id = text.Length > 0 ? text : rect.y.ToString("F0");
            hoverByButton.TryGetValue(id, out float amount);
            if (Event.current.type == EventType.Repaint)
                hoverByButton[id] = amount = Mathf.MoveTowards(amount, hover ? 1 : 0, Time.unscaledDeltaTime * 7.5f);
            Color panel = primary ? new Color(.92f, .68f, .44f) : new Color(.48f, .335f, .245f);
            panel = Color.Lerp(panel, new Color(.98f, .77f, .50f), amount * .43f);
            if (!enabled) panel = new Color(.35f, .27f, .23f, .85f);
            var board = new Rect(rect.x - 3 * amount, rect.y, rect.width + 6 * amount, rect.height);
            Color previous = GUI.color;
            GUI.color = new Color(.10f, .048f, .024f, .81f);
            GUI.DrawTexture(new Rect(board.x - 2, board.y + 4, board.width + 4, board.height), timber);
            GUI.color = panel;
            GUI.DrawTexture(board, timber);
            var glint = new Color(.93f, .68f, .40f, primary ? .58f : .16f + amount * .42f);
            TrailUI.Fill(new Rect(board.x + 9, board.y + 2, board.width - 18, 1), glint);
            TrailUI.Fill(new Rect(board.x + 9, board.yMax - 3, board.width - 18, 1), new Color(.093f, .051f, .035f, .66f));
            GUI.color = previous;
            button.normal.textColor = enabled ? (primary ? new Color(.16f, .079f, .039f) : TrailUI.Paper) : new Color(.61f, .57f, .52f);
            bool click = enabled && GUI.Button(rect, GUIContent.none, GUIStyle.none);
            GUI.Label(rect, text, button);
            if (click && buttonsAudio) buttonsAudio.PlayOneShot(clickSound, .7f);
            return click;
        }
    }
}
