using UnityEngine;

namespace EasyCraft
{
    public sealed class DayNightCycle : MonoBehaviour
    {
        public const float InitialPhase = .38f;
        static readonly int Darkening = Shader.PropertyToID("_EasyCraftDarkening");
        static readonly int Zenith = Shader.PropertyToID("_Zenith");
        static readonly int Horizon = Shader.PropertyToID("_Horizon");
        static readonly int SunDirection = Shader.PropertyToID("_SunDir");
        static readonly int Night = Shader.PropertyToID("_Night");
        static readonly int Twilight = Shader.PropertyToID("_Twilight");
        static readonly Color DayZenith = new Color(.28f, .56f, .80f);
        static readonly Color DayHorizon = new Color(.60f, .76f, .88f);
        static readonly Color NightZenith = new Color(.024f, .043f, .105f);
        static readonly Color NightHorizon = new Color(.095f, .145f, .255f);
        static readonly Color DuskHorizon = new Color(.80f, .40f, .235f);
        const int StarMapSize = 512;

        Material sky,
            previousSky;
        PlayerController player;
        Texture2D stars,
            moon;
        float duration,
            correction,
            weatherCover,
            lightning;
        internal Color WeatherColor { get; private set; }

        internal void SetWeather(float cover, Color color, float flash)
        {
            weatherCover = cover;
            WeatherColor = color;
            lightning = flash;
        }

        bool clockSynchronized;
        public float Phase { get; private set; }
        public bool IsNight => Phase >= .78f || Phase < .22f;

        public void Initialize(Camera view, float cycleSeconds, float savedPhase)
        {
            duration = cycleSeconds;
            player = view.GetComponentInParent<PlayerController>();
            Phase = ValidPhase(savedPhase) ? savedPhase : InitialPhase;
            previousSky = RenderSettings.skybox;
            sky = new Material(Resources.Load<Shader>("DayNightSky"));
            stars = CreateStars();
            moon = CreateMoon();
            sky.SetTexture("_Stars", stars);
            sky.SetTexture("_Moon", moon);
            RenderSettings.skybox = sky;
            view.clearFlags = CameraClearFlags.Skybox;
            ApplySky();
        }

        public void Synchronize(float phase)
        {
            if (!ValidPhase(phase))
                return;
            if (!clockSynchronized)
            {
                clockSynchronized = true;
                SetPhase(phase);
            }
            correction = Mathf.DeltaAngle(Phase * 360, phase * 360) / 360;
        }

        internal void SetPhase(float phase)
        {
            if (!ValidPhase(phase))
                return;
            Phase = phase;
            correction = 0;
            ApplySky();
        }

        static bool ValidPhase(float phase) => phase >= 0 && phase < 1;

        void Update()
        {
            float delta = Time.unscaledDeltaTime;
            float adjustment = correction * (1 - Mathf.Exp(-4 * delta));
            correction -= adjustment;
            Phase = Mathf.Repeat(Phase + delta / duration + adjustment, 1);
            ApplySky();
        }

        void ApplySky()
        {
            float angle = (Phase - .25f) * (2 * Mathf.PI);
            float elevation = Mathf.Sin(angle);
            var sun = new Vector3(Mathf.Cos(angle), elevation * .93969f, elevation * .34202f);
            float day = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.14f, .28f, sun.y));
            float starsVisible =
                1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.28f, -.075f, sun.y));
            float twilight =
                1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.02f, .27f, Mathf.Abs(sun.y)));
            var horizon = Color.Lerp(
                Color.Lerp(NightHorizon, DayHorizon, day),
                DuskHorizon,
                twilight * .76f
            );
            var zenith = Color.Lerp(NightZenith, DayZenith, day);
            var haze = WeatherColor * Mathf.Lerp(.28f, 1, day);
            zenith = Color.Lerp(zenith, haze * .71f, weatherCover);
            horizon = Color.Lerp(horizon, haze, weatherCover * .89f);
            var flash = new Color(.66f, .77f, .92f);
            sky.SetColor(Zenith, Color.Lerp(zenith, flash, lightning * .61f));
            horizon = Color.Lerp(horizon, flash, lightning * .55f);
            sky.SetFloat("_Cloudiness", weatherCover);
            sky.SetColor(Horizon, horizon);
            sky.SetVector(SunDirection, sun);
            sky.SetFloat(Night, starsVisible);
            sky.SetFloat(Twilight, twilight);
            float immersion = player ? player.WaterViewBlend : 0;
            var waterFog = Color.Lerp(
                new Color(.035f, .13f, .21f),
                new Color(.12f, .42f, .48f),
                day
            );
            RenderSettings.fogColor = Color.Lerp(horizon, waterFog, immersion);
            Shader.SetGlobalVector(
                Darkening,
                new Vector4(.81f, .73f, .56f, 0)
                    * (1 - Mathf.Clamp01(day * (1 - weatherCover * .33f) + lightning * .6f))
            );
        }

        static Texture2D CreateStars()
        {
            var pixels = new Color32[StarMapSize * StarMapSize];
            var random = new System.Random(18231);
            for (int i = 0; i < 600; i++)
            {
                int x = random.Next(StarMapSize),
                    y = random.Next(StarMapSize);
                byte brightness = (byte)random.Next(95, 246);
                pixels[x + y * StarMapSize] = new Color32(brightness, brightness, brightness, 255);
            }
            return CreateTexture(StarMapSize, pixels, "Star field", true);
        }

        static Texture2D CreateMoon()
        {
            string[] rows =
            {
                "..1111..",
                ".123321.",
                "12334321",
                "12323421",
                "12334221",
                "12233221",
                ".122221.",
                "..1111..",
            };
            Color32[] colors =
            {
                new Color32(0, 0, 0, 0),
                new Color32(139, 167, 210, 255),
                new Color32(191, 211, 240, 255),
                new Color32(230, 239, 255, 255),
                new Color32(159, 186, 226, 255),
            };
            var pixels = new Color32[64];
            for (int y = 0; y < 8; y++)
            for (int x = 0; x < 8; x++)
            {
                char pixel = rows[7 - y][x];
                pixels[x + y * 8] = colors[pixel == '.' ? 0 : pixel - '0'];
            }
            return CreateTexture(8, pixels, "Pixel moon", false);
        }

        static Texture2D CreateTexture(int size, Color32[] pixels, string label, bool linear)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false, linear)
            {
                name = label,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        void OnDestroy()
        {
            if (RenderSettings.skybox == sky)
                RenderSettings.skybox = previousSky;
            Shader.SetGlobalVector(Darkening, Vector4.zero);
            if (sky)
                Destroy(sky);
            if (stars)
                Destroy(stars);
            if (moon)
                Destroy(moon);
        }
    }
}
