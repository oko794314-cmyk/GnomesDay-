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
        private GUIStyle title, subtitle, button, small;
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
            AudioListener.volume = volume = PlayerPrefs.GetFloat("GnomesDay.volume", .85f);
            if (Application.isBatchMode)
            {
                tableau.gameObject.SetActive(false);
                return;
            }
            PrepareMenuFeedback();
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

        private void Play(bool resume)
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
            SetMenu(false);
            Save();
        }

        private void Start()
        {
            if (!Application.isBatchMode && PlayerPrefs.GetInt("GnomesDay.startNew") == 1)
            {
                PlayerPrefs.DeleteKey("GnomesDay.startNew");
                // Start() before the cargo Start() is safe because a fresh run has an empty pack.
                started = true;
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
            if (System.Array.Exists(Font.GetOSInstalledFontNames(), name => name == "Georgia"))
                displayFont = Font.CreateDynamicFontFromOSFont("Georgia", 64);
        }

        private void OnGUI()
        {
            if (!BlocksGameplay) return;
            title ??= new GUIStyle(GUI.skin.label) { fontSize = 58, font = displayFont ? displayFont : GUI.skin.label.font,
                alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, normal = { textColor = TrailUI.Paper } };
            subtitle ??= new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.MiddleCenter, wordWrap = true, normal = { textColor = new Color(.83f, .79f, .62f) } };
            button ??= new GUIStyle(GUI.skin.label) { fontSize = 19, alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(16, 10, 3, 3), normal = { textColor = TrailUI.Paper } };
            small ??= new GUIStyle(subtitle) { fontSize = 13 };
            float width = Mathf.Clamp(Screen.width * .33f, 265, 418);
            float x = (Screen.width - width) * .5f;
            float y = Mathf.Max(19, Screen.height * .115f);
            Color logo = new Color(.99f, .858f, .624f);
            title.fontSize = Mathf.Clamp(Mathf.RoundToInt(Screen.height * .132f), 37, 94);
            var titleRect = new Rect(Screen.width * .12f, y, Screen.width * .76f, 99);
            title.normal.textColor = new Color(.056f, .039f, .032f, .83f);
            for (int i = 4; i >= 1; --i)
                GUI.Label(new Rect(titleRect.x + i * .5f, titleRect.y + i * 1.3f, titleRect.width, titleRect.height), Logo, title);
            title.normal.textColor = new Color(.52f, .32f, .162f);
            GUI.Label(new Rect(titleRect.x, titleRect.y + 2, titleRect.width, titleRect.height), Logo, title);
            title.normal.textColor = logo;
            GUI.Label(titleRect, Logo, title);
            TrailUI.Fill(new Rect(x + 65, y + 99, width - 130, 1), new Color(.83f, .64f, .39f, .56f));
            y += 128;
            if (options)
            {
                TrailUI.Fill(new Rect(x - 18, y - 12, width + 36, 181), new Color(.055f, .071f, .071f, .91f));
                GUI.Label(new Rect(x, y, width, 22), "Чутливість миші", subtitle);
                Sensitivity = GUI.HorizontalSlider(new Rect(x, y + 26, width, 25), Sensitivity, .35f, 2.2f);
                GUI.Label(new Rect(x, y + 58, width, 22), "Гучність", subtitle);
                AudioListener.volume = volume = GUI.HorizontalSlider(new Rect(x, y + 84, width, 25), volume, 0, 1);
                if (MenuButton(new Rect(x, y + 124, width, 38), "Зберегти й повернутися", true))
                {
                    PlayerPrefs.SetFloat("GnomesDay.sensitivity", Sensitivity);
                    PlayerPrefs.SetFloat("GnomesDay.volume", volume);
                    PlayerPrefs.Save();
                    options = false;
                }
                return;
            }
            if (playOptions)
            {
                if (MenuButton(new Rect(x, y, width, 36), "Офлайн", true)) Play(false);
                MenuButton(new Rect(x, y + 43, width, 36), "Створити хост", enabled: false);
                MenuButton(new Rect(x, y + 86, width, 36), "Підключитися до гри", enabled: false);
                GUI.Label(new Rect(x, y + 126, width, 33), "Мережевий режим ще не підключено.", small);
                if (MenuButton(new Rect(x, y + 163, width, 36), "Назад")) playOptions = false;
                return;
            }
            if (MenuButton(new Rect(x, y, width, 38), "Грати", true)) playOptions = true;
            if (MenuButton(new Rect(x, y + 45, width, 38), "Продовжити", enabled: started || PlayerPrefs.HasKey(SaveKey))) Play(true);
            if (MenuButton(new Rect(x, y + 90, width, 38), "Налаштування")) options = true;
            if (MenuButton(new Rect(x, y + 135, width, 38), "Вихід"))
            {
                Save();
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
        }

        private bool MenuButton(Rect rect, string text, bool primary = false, bool enabled = true)
        {
            bool hover = enabled && rect.Contains(Event.current.mousePosition);
            hoverByButton.TryGetValue(text, out float amount);
            if (Event.current.type == EventType.Repaint)
                hoverByButton[text] = amount = Mathf.MoveTowards(amount, hover ? 1 : 0, Time.unscaledDeltaTime * 7.5f);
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
