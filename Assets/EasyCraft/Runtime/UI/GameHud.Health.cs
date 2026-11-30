using UnityEngine;

namespace EasyCraft
{
    public sealed partial class GameHud
    {
        const int HeartCount = 10;
        const float HeartPulseSeconds = .38f;
        const float FlashSeconds = .43f;

        struct HeartPulse
        {
            public float Time;
            public Sprite Before;
            public bool Healing;
        }

        readonly UnityEngine.UI.Image[] hearts = new UnityEngine.UI.Image[HeartCount];
        readonly HeartPulse[] heartPulses = new HeartPulse[HeartCount];
        UnityEngine.UI.Image healthFlash;
        float lastHealth = -1,
            flashStart,
            heartsUntil = -1;
        bool healingFlash;

        void BuildHealth()
        {
            var hp = new GameObject("Health", typeof(RectTransform));
            hp.transform.SetParent(transform, false);
            Place(
                (RectTransform)hp.transform,
                new Vector2(.5f, 0),
                new Vector2(-166, 91),
                new Vector2(260, 24)
            );
            var layout = hp.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            layout.spacing = 3;
            layout.childControlWidth = true;
            layout.childForceExpandWidth = true;
            for (int i = 0; i < HeartCount; i++)
            {
                var cell = new GameObject("Heart slot", typeof(RectTransform));
                cell.transform.SetParent(hp.transform, false);
                var heart = Frame(cell.transform, art.Heart);
                heart.type = UnityEngine.UI.Image.Type.Simple;
                Stretch(heart.rectTransform, 0);
                hearts[i] = heart;
            }
            BuildArmorHud();
            healthFlash = Flat(transform, Color.clear);
            healthFlash.gameObject.name = "Health flash";
            healthFlash.sprite = art.HealthVignette;
            Stretch(healthFlash.rectTransform, 0);
            healthFlash.gameObject.SetActive(false);
            player.HealthChanged += OnHealthChanged;
        }

        Sprite HeartSprite(float health, int index)
        {
            float fill =
                health / player.World.Content.Settings.playerHealth * (HeartCount * 2) - index * 2;
            return fill >= 2 ? art.Heart
                : fill > 0 ? art.HalfHeart
                : art.EmptyHeart;
        }

        void OnHealthChanged(float before, float after)
        {
            flashStart = Time.unscaledTime;
            healingFlash = after > before;
            healthFlash.transform.SetAsLastSibling();
            healthFlash.gameObject.SetActive(true);
            heartsUntil = flashStart + HeartPulseSeconds;
            for (int i = 0; i < HeartCount; i++)
            {
                var sprite = HeartSprite(before, i);
                if (sprite != HeartSprite(after, i))
                    heartPulses[i] = new HeartPulse
                    {
                        Time = flashStart,
                        Before = sprite,
                        Healing = healingFlash,
                    };
            }
            UpdateHealth();
        }

        void UpdateHealth()
        {
            float now = Time.unscaledTime;
            if (healthFlash.gameObject.activeSelf)
            {
                float time = Mathf.Clamp01((now - flashStart) / FlashSeconds);
                float alpha = (1 - time) * (1 - time);
                if (healingFlash)
                    alpha *= .68f + .32f * Mathf.Cos(time * Mathf.PI * 3);
                healthFlash.color = healingFlash
                    ? new Color(.16f, .90f, .36f, alpha * .36f)
                    : new Color(.88f, .075f, .10f, alpha * .40f);
                if (time >= 1)
                    healthFlash.gameObject.SetActive(false);
            }
            if (lastHealth == player.Health && heartsUntil < 0)
                return;
            lastHealth = player.Health;
            for (int i = 0; i < HeartCount; i++)
            {
                var heart = hearts[i];
                var pulse = heartPulses[i];
                float t = pulse.Before ? Mathf.Clamp01((now - pulse.Time) / HeartPulseSeconds) : 1;
                bool animated = t < 1;
                heart.sprite =
                    animated && !pulse.Healing && t < .27f
                        ? pulse.Before
                        : HeartSprite(lastHealth, i);
                float bounce = animated ? Mathf.Sin(t * Mathf.PI) : 0;
                heart.rectTransform.localScale =
                    Vector3.one * (1 + bounce * (pulse.Healing ? .30f : .19f));
                heart.rectTransform.anchoredPosition = animated
                    ? pulse.Healing
                        ? Vector2.up * (bounce * 7)
                        : Vector2.right * (Mathf.Sin(t * Mathf.PI * 5) * (1 - t) * 4)
                    : Vector2.zero;
                Color tint = pulse.Healing ? new Color(.60f, 1, .68f) : new Color(1, .49f, .46f);
                heart.color = Color.Lerp(Color.white, tint, animated ? 1 - t : 0);
            }
            if (now >= heartsUntil)
                heartsUntil = -1;
        }
    }
}
