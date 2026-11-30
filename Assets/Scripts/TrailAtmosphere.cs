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

        // Time-of-day presets authored in Blender (<Map>_time_of_day.json, baked by MapBuilder).
        // N blends between them with the same 0..1 "night" parameter the Blender scene uses.
        [System.Serializable]
        public sealed class TimePreset
        {
            public float sunElevation = 40, sunAzimuth = -35, sunEnergy = 4, fillEnergy = .6f, mist = .006f, glow = 1;
            public Color sun = Color.white, fill = Color.white, horizon = Color.gray, zenith = Color.blue, mistColor = Color.gray;
        }
        public bool usePresets;
        public TimePreset dayPreset = new(), nightPreset = new();
        public Material[] glowMaterials = System.Array.Empty<Material>();
        private Color[] glowBase;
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
            // Global Volume (Post Processing v2) when configured, else the built-in TrailFinish grade
            if (!GDPostStack.Attach(view) && !view.GetComponent<TrailFinish>()) view.gameObject.AddComponent<TrailFinish>();
            glowBase = new Color[glowMaterials.Length];
            for (int i = 0; i < glowMaterials.Length; i++)
                if (glowMaterials[i] && glowMaterials[i].HasProperty("_Glow"))
                {
                    // instance the material so play mode never writes into the asset
                    glowMaterials[i] = new Material(glowMaterials[i]);
                    glowBase[i] = glowMaterials[i].GetColor("_Glow");
                }
            if (usePresets) RebindGlowMaterials();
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

        // Re-apply after the presets were changed from code (biome atmosphere).
        public void Refresh() => Apply();

        // Editor/bake time: put the scene lights and ambience in the given time of day without play mode.
        public void ApplyEditor(float t)
        {
            if (usePresets) ApplyPresets(t);
        }

        public void SetTitleLighting(bool active)
        {
            title = active;
            Apply();
        }

        private void RebindGlowMaterials()
        {
            foreach (var renderer in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                var mats = renderer.sharedMaterials;
                bool changed = false;
                for (int m = 0; m < mats.Length; m++)
                for (int g = 0; g < glowMaterials.Length; g++)
                    if (mats[m] && glowMaterials[g] && mats[m].name == glowMaterials[g].name.Replace(" (Instance)", ""))
                    { mats[m] = glowMaterials[g]; changed = true; }
                if (changed) renderer.sharedMaterials = mats;
            }
        }

        private static Color Lin(Color c) => QualitySettings.activeColorSpace == ColorSpace.Gamma ? c.gamma : c;

        private void ApplyPresets(float t)
        {
            TimePreset a = dayPreset, b = nightPreset;
            key.color = Lin(Color.Lerp(a.sun, b.sun, t));
            key.intensity = Mathf.Lerp(a.sunEnergy, b.sunEnergy, t) / 3.8f;
            key.shadowStrength = Mathf.Lerp(.68f, .8f, t);
            key.transform.rotation = Quaternion.Slerp(Quaternion.Euler(a.sunElevation, -a.sunAzimuth, 0),
                Quaternion.Euler(b.sunElevation, -b.sunAzimuth, 0), t);
            bounce.color = Lin(Color.Lerp(a.fill, b.fill, t));
            bounce.intensity = Mathf.Lerp(a.fillEnergy, b.fillEnergy, t) * .4f;
            Color horizon = Lin(Color.Lerp(a.horizon, b.horizon, t));
            Color zenith = Lin(Color.Lerp(a.zenith, b.zenith, t));
            Color mist = Lin(Color.Lerp(a.mistColor, b.mistColor, t));
            // bright, coloured ambience: sky light from the zenith, warm bounce from the horizon, green-gold bounce from the ground
            // URP: brighter bounce so the undersides of canopies and overhangs read as warm shade, not black
            RenderSettings.ambientSkyColor = Color.Lerp(zenith, horizon, .35f) * Mathf.Lerp(1.15f, .85f, t);
            RenderSettings.ambientEquatorColor = Color.Lerp(horizon, key.color, .35f) * Mathf.Lerp(1.1f, .65f, t);
            RenderSettings.ambientGroundColor = Color.Lerp(new Color(.50f, .47f, .26f), mist * .55f, t) * Mathf.Lerp(1.05f, .5f, t);
            view.backgroundColor = horizon;
            // aerial perspective tinted by the sky (never grey): distant hills melt into the horizon colour
            RenderSettings.fogColor = Color.Lerp(horizon, mist, .35f) * Mathf.Lerp(1f, .7f, t);
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = Mathf.Lerp(a.mist, b.mist, t) * .9f;
            if (sky)
            {
                sky.SetColor("_Horizon", horizon);
                sky.SetColor("_Zenith", zenith);
                sky.SetColor("_SunTint", key.color * .5f);
                sky.SetVector("_SunDirection", -key.transform.forward);
            }
            float glow = Mathf.Lerp(a.glow, b.glow, t) / Mathf.Max(.01f, b.glow);
            for (int i = 0; glowBase != null && i < glowMaterials.Length; i++)
                if (glowMaterials[i]) glowMaterials[i].SetColor("_Glow", glowBase[i] * Mathf.Lerp(.2f, 1.1f, glow));
            foreach (Light light in trailLanterns) light.intensity = Mathf.Lerp(.1f, 2.6f, t);
        }

        private void Apply()
        {
            float t = title ? 1 : Mathf.SmoothStep(0, 1, blend);
            if (usePresets) { ApplyPresets(usePresets && title ? .35f : t); GDPostStack.Sync(key, usePresets && title ? .35f : t); return; }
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
            GDPostStack.Sync(key, t);
        }
    }
}
