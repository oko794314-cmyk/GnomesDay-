using UnityEngine;

namespace GnomesDay
{
    public sealed class HeartwoodStory : MonoBehaviour
    {
        public RowanTraversal rowan;
        public Transform[] clues;
        public GameObject acornAtHome, tracks, restoredHeart;
        public ParticleSystem rain;
        public Light lightning;
        public int Progress { get; private set; }
        private float stormTime, toast, hintTime;
        private bool stormStarted;
        private GUIStyle heading, body;
        private AudioSource source;
        private AudioClip stormSound;
        private TrailCargo cargo;
        private TrailAtmosphere atmosphere;
        private const float Reach = 2.05f;
        private const float StormDuration = 5.1f;

        private static readonly string[] Prompts =
        {
            "Оглянути порожній постамент", "Оглянути зламану гілку", "Прочитати слід у руїнах", "Відновити Серце Лісу"
        };
        private static readonly string[] Discoveries =
        {
            "Буря вщухла. Серце Лісу зникло, а в багні лишилися ведмежі сліди.",
            "Ведмідь поспішав до Дуба. На зламаній гілці лишився золотий пил.",
            "Уламок жолудя теплий. Ведмідь приніс його до Дуба, щоб урятувати від туману.",
            "Дуб прийняв жолудь. Серце Лісу знову світиться."
        };

        private void Start()
        {
            cargo = rowan.GetComponent<TrailCargo>();
            atmosphere = Camera.main.GetComponent<TrailAtmosphere>();
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            const int rate = 11025;
            var signal = new float[rate * 4];
            var random = new System.Random(864);
            float bass = 0;
            for (int i = 0; i < signal.Length; i++)
            {
                float t = i / (float)rate;
                float noise = (float)random.NextDouble() * 2 - 1;
                bass = Mathf.Lerp(bass, noise, .045f);
                float envelope = Mathf.Min(t * 2, 1) * Mathf.Exp(-t * .57f);
                signal[i] = envelope * (bass * .54f + noise * .052f);
            }
            stormSound = AudioClip.Create("Heartwood / distant thunder", signal.Length, 1, rate, false);
            stormSound.SetData(signal, 0);
            ApplyWorld();
        }

        public void Restore(int progress)
        {
            Progress = Mathf.Clamp(progress, 0, clues.Length + 1);
            stormStarted = Progress > 0;
            stormTime = stormStarted ? StormDuration : 0;
            ApplyWorld();
        }

        private void Update()
        {
            if (TrailFrontEnd.BlocksGameplay) return;
            if (Progress == 0)
            {
                atmosphere.SetTitleLighting(true);
                if (!stormStarted)
                {
                    stormStarted = true;
                    rain.Play();
                    source.PlayOneShot(stormSound, .64f);
                }
                stormTime += Time.deltaTime;
                lightning.intensity = Flash(.85f) * 1.3f + Flash(2.42f) * 2.15f + Flash(2.68f) * 1.25f;
                acornAtHome.SetActive(stormTime < 2.55f);
                if (stormTime >= StormDuration)
                {
                    lightning.intensity = 0;
                    rain.Stop();
                    atmosphere.SetTitleLighting(false);
                    Progress = 1;
                    toast = 7;
                    ApplyWorld();
                }
                return;
            }
            toast = Mathf.Max(0, toast - Time.deltaTime);
            hintTime = Mathf.Max(0, hintTime - Time.deltaTime);
            if (!cargo.InventoryOpen && Input.GetKeyDown(KeyCode.Q) && Progress <= clues.Length) hintTime = 2.8f;
            if (Input.GetKeyDown(KeyCode.E) && !cargo.HandsFull && !cargo.OwnsInteract && !cargo.InventoryOpen)
                TryInspect(rowan.transform.position);
        }

        private float Flash(float at) => Mathf.Exp(-Mathf.Pow((stormTime - at) * 14f, 2));

        private bool InRange(Vector3 pos) => Progress >= 1 && Progress <= clues.Length &&
            Vector3.Distance(pos, clues[Progress - 1].position) <= Reach;

        public bool TryInspect(Vector3 position)
        {
            if (!InRange(position)) return false;
            Progress++;
            toast = 7;
            hintTime = 0;
            ApplyWorld();
            return true;
        }

        private void ApplyWorld()
        {
            acornAtHome.SetActive(Progress == 0 && stormTime < 2.55f);
            tracks.SetActive(Progress >= 1);
            restoredHeart.SetActive(Progress > clues.Length);
        }

        private void OnGUI()
        {
            if (TrailFrontEnd.BlocksGameplay || Event.current.type != EventType.Repaint) return;
            heading ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 16, fontStyle = FontStyle.Bold,
                normal = { textColor = TrailUI.Paper } };
            body ??= new GUIStyle(heading) { fontSize = 15, fontStyle = FontStyle.Normal, wordWrap = true };
            if (Progress == 0)
            {
                float opacity = Mathf.Clamp01(stormTime * 1.7f) * Mathf.Clamp01((StormDuration - stormTime) * 2f);
                var frame = new Rect((Screen.width - 280) / 2f, Screen.height * .16f, 280, 38);
                TrailUI.Fill(frame, new Color(.055f, .060f, .069f, opacity * .82f));
                GUI.Label(frame, "Ніч бурі", heading);
                return;
            }
            if (toast > 0)
            {
                float width = Mathf.Min(640, Screen.width - 32);
                var frame = new Rect((Screen.width - width) / 2f, Screen.height * .115f, width, 56);
                TrailUI.Fill(frame, TrailUI.Dark);
                GUI.Label(frame, Discoveries[Mathf.Max(0, Progress - 2)], body);
            }
            if (Progress <= clues.Length && !cargo.InventoryOpen && !cargo.HandsFull && InRange(rowan.transform.position))
            {
                var frame = new Rect(Screen.width * .25f, Screen.height * .58f, Screen.width * .5f, 35);
                GUI.Label(frame, "E  ·  " + Prompts[Progress - 1], heading);
            }
            if (hintTime > 0 && Progress <= clues.Length && Camera.main)
            {
                Vector3 direction = clues[Progress - 1].position - rowan.transform.position;
                float angle = Vector3.SignedAngle(Vector3.ProjectOnPlane(Camera.main.transform.forward, Vector3.up),
                    Vector3.ProjectOnPlane(direction, Vector3.up), Vector3.up);
                var frame = new Rect(Screen.width * .5f + Mathf.Clamp(angle / 110f, -1, 1) * Screen.width * .18f - 18,
                    Screen.height * .39f, 36, 25);
                var previous = GUI.color;
                GUI.color = new Color(1, .79f, .32f, Mathf.Clamp01(hintTime));
                GUI.Label(frame, "◆", heading);
                GUI.color = previous;
            }
        }

        private void OnDestroy()
        {
            if (stormSound) Destroy(stormSound);
        }
    }
}
