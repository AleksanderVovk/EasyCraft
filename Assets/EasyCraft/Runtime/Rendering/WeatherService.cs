using UnityEngine;
using UnityEngine.Rendering;

namespace EasyCraft
{
    public enum WeatherMode
    {
        Auto,
        Clear,
        Storm,
    }

    internal enum WeatherEffect
    {
        None,
        Rain,
        Sandstorm,
        Snowstorm,
    }

    /// <summary>Shared weather state, with one local particle emitter and no physical drops.</summary>
    public sealed class WeatherService : MonoBehaviour
    {
        static readonly string[] ClipNames = { null, "rain", "sand", "snow" };
        static readonly Color32[] Haze =
        {
            default,
            new Color32(87, 106, 125, 255),
            new Color32(187, 147, 91, 255),
            new Color32(163, 183, 202, 255),
        };
        static readonly Color32[] Flakes =
        {
            default,
            new Color32(145, 177, 204, 255),
            new Color32(212, 174, 111, 255),
            new Color32(230, 242, 253, 255),
        };
        static readonly Vector3[] Drift =
        {
            default,
            new Vector3(1.7f, -12, 1.1f),
            new Vector3(11, -.45f, 2.2f),
            new Vector3(5.6f, -2.6f, 1.4f),
        };
        static readonly float[] Rates = { 0, 128, 95, 82 };
        readonly AudioClip[] clips = new AudioClip[ClipNames.Length];
        EasyCraftGame game;
        FusionSession session;
        ParticleSystem particles;
        ParticleSystemRenderer particleRenderer;
        LineRenderer bolt;
        Material material;
        AudioSource ambience;
        float cover,
            fade,
            nextSurvey,
            thunderAt,
            boltUntil,
            nextStrike,
            emission,
            transition;
        float defaultFogStart,
            defaultFogEnd;
        bool sheltered;
        string biome;
        WeatherEffect displayed = WeatherEffect.None;
        WeatherEffect audible = WeatherEffect.None;
        WeatherEffect lastStorm = WeatherEffect.Rain;
        public WeatherMode Mode { get; private set; }
        public bool Precipitation { get; private set; }
        public float Remaining => Mathf.Max(0, transition - Time.time);

        public void Initialize(EasyCraftGame owner, SaveData save)
        {
            game = owner;
            session = game.GetComponent<FusionSession>();
            Mode = Valid(save?.weatherMode ?? 0);
            Precipitation = save?.precipitation ?? false;
            float remaining = save?.weatherRemaining ?? 0;
            transition =
                Time.time
                + (remaining > 0 && remaining <= 900 ? remaining : Random.Range(130, 280));
            defaultFogStart = RenderSettings.fogStartDistance;
            defaultFogEnd = RenderSettings.fogEndDistance;

            material = new Material(Resources.Load<Shader>("HeldItem"));
            var effect = new GameObject("Local Weather");
            effect.SetActive(false);
            effect.transform.SetParent(transform, false);
            particles = effect.AddComponent<ParticleSystem>();
            var main = particles.main;
            main.playOnAwake = false;
            main.loop = true;
            main.maxParticles = 256;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emitter = particles.emission;
            emitter.enabled = false;
            var shape = particles.shape;
            shape.enabled = false;
            particleRenderer = particles.GetComponent<ParticleSystemRenderer>();
            particleRenderer.sharedMaterial = material;
            particleRenderer.shadowCastingMode = ShadowCastingMode.Off;
            particleRenderer.receiveShadows = false;
            effect.SetActive(true);

            var line = new GameObject("Lightning");
            line.transform.SetParent(transform, false);
            bolt = line.AddComponent<LineRenderer>();
            bolt.sharedMaterial = material;
            bolt.positionCount = 9;
            bolt.widthMultiplier = .13f;
            bolt.startColor = Color.white;
            bolt.endColor = new Color(.79f, .87f, 1);
            bolt.shadowCastingMode = ShadowCastingMode.Off;
            bolt.enabled = false;

            ambience = effect.AddComponent<AudioSource>();
            ambience.playOnAwake = false;
            ambience.loop = true;
            for (int i = (int)WeatherEffect.Rain; i < clips.Length; i++)
                clips[i] = Resources.Load<AudioClip>("Audio/Wildlife/" + ClipNames[i]);
        }

        static WeatherMode Valid(int value)
        {
            // Earlier forced rain, sand and snow values all represent the same storm.
            if (value >= 2 && value <= 4)
                return WeatherMode.Storm;
            return value == 1 ? WeatherMode.Clear : WeatherMode.Auto;
        }

        internal static WeatherEffect EffectFor(WeatherMode mode, bool precipitation, string biome)
        {
            if (mode == WeatherMode.Clear || mode == WeatherMode.Auto && !precipitation)
                return WeatherEffect.None;
            return biome == "desert" ? WeatherEffect.Sandstorm
                : biome == "taiga" ? WeatherEffect.Snowstorm
                : WeatherEffect.Rain;
        }

        public static string Label(WeatherMode mode)
        {
            switch (mode)
            {
                case WeatherMode.Clear:
                    return GameText.Get("Ясно");
                case WeatherMode.Storm:
                    return GameText.Get("Вкл.");
                default:
                    return GameText.Get("Авто");
            }
        }

        public void Cycle()
        {
            if (!game.Player.CanUseAdmin || !game.Player.AdminMenuOpen)
                return;
            Mode = (WeatherMode)(((int)Mode + 1) % 3);
            if (game.Online)
                session.BroadcastWeather();
        }

        internal void Synchronize(int mode, bool precipitation, float remaining)
        {
            Mode = Valid(mode);
            Precipitation = precipitation;
            transition = Time.time + Mathf.Clamp(remaining, 0, 900);
        }

        void Update()
        {
            if (!game || !game.IsReady)
                return;
            float now = Time.time;
            Vector3 position = game.Player.View.transform.position;
            if (now >= nextSurvey)
            {
                nextSurvey = now + .3f;
                var cell = Vector3Int.FloorToInt(game.Player.transform.position);
                biome = game.World.Generator.Biome(cell.x, cell.z).id;
                sheltered = Physics.Raycast(
                    position,
                    Vector3.up,
                    game.World.Content.Settings.worldHeight,
                    ~((1 << 31) | AnimalModel.HitboxMask),
                    QueryTriggerInteraction.Ignore
                );
            }
            if (
                Mode == WeatherMode.Auto
                && now >= transition
                && (!game.Online || session.Connected && session.Runner.IsSharedModeMasterClient)
            )
            {
                Precipitation = !Precipitation;
                transition =
                    now + (Precipitation ? Random.Range(55f, 145f) : Random.Range(145f, 405f));
                if (game.Online)
                    session.BroadcastWeather();
            }
            var current = EffectFor(Mode, Precipitation, biome);
            if (current != displayed)
            {
                displayed = current;
                particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                particleRenderer.renderMode =
                    displayed == WeatherEffect.Rain
                        ? ParticleSystemRenderMode.Stretch
                        : ParticleSystemRenderMode.Billboard;
                particleRenderer.lengthScale = 2.1f;
                particleRenderer.velocityScale = .045f;
                emission = 0;
                nextStrike = now + Random.Range(10f, 26f);
                if (current != WeatherEffect.Rain)
                {
                    bolt.enabled = false;
                    boltUntil = 0;
                    thunderAt = 0;
                }
            }
            bool storm = current >= WeatherEffect.Rain;
            float dt = Time.deltaTime;
            cover = Mathf.MoveTowards(cover, storm ? 1 : 0, dt * .47f);
            if (storm)
            {
                lastStorm = current;
                var color = Haze[(int)current];
                game.Sky.SetWeather(cover, color, Mathf.Clamp01((boltUntil - now) * 5));
                if (!sheltered && game.Player.WaterViewBlend < .5f)
                    Emit(current, position, dt);
                if (current == WeatherEffect.Rain && now >= nextStrike)
                    Strike(position, now);
            }
            else
                game.Sky.SetWeather(cover, game.Sky.WeatherColor, 0);
            if (bolt.enabled && now >= boltUntil)
                bolt.enabled = false;
            if (thunderAt > 0 && now >= thunderAt)
            {
                thunderAt = 0;
                game.Audio.Play("thunder");
            }
            float immersion = game.Player.WaterViewBlend;
            float weatherStart = Mathf.Lerp(
                defaultFogStart,
                lastStorm == WeatherEffect.Rain ? 13 : 5,
                cover * .78f
            );
            float weatherEnd = Mathf.Lerp(
                defaultFogEnd,
                lastStorm == WeatherEffect.Rain ? 35 : 22,
                cover * .80f
            );
            RenderSettings.fogStartDistance = Mathf.Lerp(weatherStart, .4f, immersion);
            RenderSettings.fogEndDistance = Mathf.Lerp(weatherEnd, 15, immersion);
            UpdateAudio(current, dt);
        }

        void Emit(WeatherEffect mode, Vector3 position, float dt)
        {
            int index = (int)mode;
            bool rain = mode == WeatherEffect.Rain;
            emission += Rates[index] * Mathf.Min(dt, .075f);
            int count = (int)emission;
            emission -= count;
            if (count == 0)
                return;
            if (!particles.isPlaying)
                particles.Play();
            for (int i = 0; i < count; i++)
            {
                Vector2 offset = Random.insideUnitCircle * 8;
                var drop =
                    position
                    + new Vector3(offset.x, rain ? 5 : Random.Range(-1.2f, 5.5f), offset.y);
                var spawn = new ParticleSystem.EmitParams
                {
                    position = drop,
                    velocity = Drift[index] + Random.insideUnitSphere * .9f,
                    startColor = Flakes[index],
                    startLifetime = rain ? Random.Range(.49f, .81f) : Random.Range(1.25f, 2.15f),
                    startSize = rain ? Random.Range(.022f, .033f) : Random.Range(.032f, .076f),
                    rotation = Random.Range(0f, 360f),
                };
                particles.Emit(spawn, 1);
            }
        }

        void Strike(Vector3 position, float now)
        {
            nextStrike = now + Random.Range(16f, 42f);
            var direction = Random.insideUnitCircle.normalized * Random.Range(17f, 35f);
            int x = Mathf.FloorToInt(position.x + direction.x),
                z = Mathf.FloorToInt(position.z + direction.y);
            if (!WorldBounds.Contains(x, z))
                return;
            Vector3 ground = new Vector3(x + .5f, game.World.Generator.Height(x, z) + 1, z + .5f);
            for (int i = 0; i < bolt.positionCount; i++)
            {
                float fraction = i / (float)(bolt.positionCount - 1);
                var point = ground + Vector3.up * (fraction * 31);
                if (i > 0)
                    point += new Vector3(Random.Range(-1.8f, 1.8f), 0, Random.Range(-1.8f, 1.8f));
                bolt.SetPosition(i, point);
            }
            bolt.enabled = !sheltered;
            boltUntil = now + .20f;
            thunderAt = now + Random.Range(.45f, 1.2f);
        }

        void UpdateAudio(WeatherEffect current, float dt)
        {
            float target =
                current == audible && current >= WeatherEffect.Rain ? (sheltered ? .16f : .50f) : 0;
            fade = Mathf.MoveTowards(fade, target, dt * .52f);
            if (fade <= 0 && current != audible)
            {
                audible = current;
                ambience.Stop();
                ambience.clip = clips[(int)current];
                if (ambience.clip)
                    ambience.Play();
            }
            ambience.volume =
                fade
                * game.World.Content.Sounds.masterVolume
                * game.Player.Preferences.EffectsVolume;
        }

        void OnDestroy()
        {
            if (material)
                Destroy(material);
        }
    }
}
