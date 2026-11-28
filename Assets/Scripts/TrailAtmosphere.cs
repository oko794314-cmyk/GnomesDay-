using UnityEngine;

namespace GnomesDay
{
    public sealed class TrailAtmosphere : MonoBehaviour
    {
        public Light key, bounce;
        public Camera view;
        public Light[] trailLanterns;
        // Large Blender maps need much thinner fog than the small test trails.
        public float fogScale = 1f;
        private bool night;
        private float blend;
        private bool title;
        private Material sky;
        private Material previousSky;
        public bool Night { get => night; set => night = value; }

        private void Start()
        {
            Shader shader = Resources.Load<Shader>("TrailSky");
            if (shader && shader.isSupported)
            {
                previousSky = RenderSettings.skybox;
                sky = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                RenderSettings.skybox = sky;
                view.clearFlags = CameraClearFlags.Skybox;
            }
            if (!view.GetComponent<TrailFinish>()) view.gameObject.AddComponent<TrailFinish>();
            Apply();
        }

        private void OnDestroy()
        {
            if (!sky) return;
            if (RenderSettings.skybox == sky) RenderSettings.skybox = previousSky;
            Destroy(sky);
        }

        private void Update()
        {
            if (title) return;
            if (Input.GetKeyDown(KeyCode.N)) Night = !Night;
            float next = Mathf.MoveTowards(blend, Night ? 1 : 0, Time.deltaTime * .54f);
            if (next == blend) return;
            blend = next;
            Apply();
        }

        public void SetTitleLighting(bool active)
        {
            title = active;
            Apply();
        }

        private void Apply()
        {
            float t = title ? 1 : Mathf.SmoothStep(0, 1, blend);
            key.color = Color.Lerp(new Color(1, .87f, .69f), new Color(.43f, .62f, 1), t);
            key.intensity = Mathf.Lerp(1.04f, .49f, t);
            key.shadowStrength = Mathf.Lerp(.87f, .91f, t);
            key.transform.rotation = Quaternion.Slerp(Quaternion.Euler(51, -38, 0), Quaternion.Euler(34, 112, 0), t);
            bounce.color = Color.Lerp(new Color(.76f, .85f, 1f), new Color(.27f, .57f, .73f), t);
            bounce.intensity = Mathf.Lerp(.22f, .15f, t);
            RenderSettings.ambientSkyColor = Color.Lerp(new Color(.43f, .49f, .56f), new Color(.18f, .25f, .40f), t);
            RenderSettings.ambientEquatorColor = Color.Lerp(new Color(.26f, .30f, .25f), new Color(.12f, .16f, .225f), t);
            RenderSettings.ambientGroundColor = Color.Lerp(new Color(.225f, .20f, .17f), new Color(.084f, .104f, .14f), t);
            view.backgroundColor = Color.Lerp(new Color(.49f, .57f, .56f), new Color(.07f, .12f, .18f), t);
            RenderSettings.fogColor = view.backgroundColor;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = Mathf.Lerp(.031f, .057f, t) * fogScale;
            if (sky)
            {
                sky.SetColor("_Horizon", view.backgroundColor);
                sky.SetColor("_Zenith", Color.Lerp(new Color(.20f, .35f, .47f), new Color(.022f, .036f, .085f), t));
                sky.SetColor("_SunTint", Color.Lerp(new Color(.66f, .46f, .24f), new Color(.16f, .25f, .42f), t));
                sky.SetVector("_SunDirection", -key.transform.forward);
            }
            foreach (Light light in trailLanterns) light.intensity = Mathf.Lerp(.03f, 2.4f, t);
        }
    }
}
