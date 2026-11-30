using UnityEngine;

namespace EasyCraft
{
    public sealed partial class GameHud
    {
        const int BubbleCount = 10;
        readonly UnityEngine.UI.Image[] airBubbles = new UnityEngine.UI.Image[BubbleCount];
        UnityEngine.UI.Image underwaterOverlay;
        GameObject airHud;
        Material waterMaterial;
        int shownBubbles = -1;

        void BuildWaterHud()
        {
            var shader = Resources.Load<Shader>("UnderwaterOverlay");
            if (shader)
            {
                waterMaterial = new Material(shader);
                underwaterOverlay = Flat(transform, Color.white);
                underwaterOverlay.gameObject.name = "Underwater overlay";
                underwaterOverlay.material = waterMaterial;
                Stretch(underwaterOverlay.rectTransform, 0);
                underwaterOverlay.gameObject.SetActive(false);
            }

            var panel = Frame(transform, art.DarkPanel);
            panel.gameObject.name = "Air supply";
            Place(
                panel.rectTransform,
                new Vector2(.5f, 0),
                new Vector2(155, 121),
                new Vector2(158, 23)
            );
            airHud = panel.gameObject;
            for (int i = 0; i < airBubbles.Length; i++)
            {
                var bubble = Frame(panel.transform, art.AirBubble);
                bubble.type = UnityEngine.UI.Image.Type.Simple;
                Place(
                    bubble.rectTransform,
                    new Vector2(0, .5f),
                    new Vector2(5 + i * 15, 0),
                    new Vector2(14, 14)
                );
                airBubbles[i] = bubble;
            }
            airHud.SetActive(false);
        }

        void UpdateWaterHud()
        {
            if (underwaterOverlay)
            {
                float immersion = Mathf.Max(player.WaterViewBlend, player.LavaViewBlend);
                waterMaterial.SetFloat("_Lava", player.LavaViewBlend / Mathf.Max(.001f, immersion));
                underwaterOverlay.gameObject.SetActive(immersion > 0);
                if (immersion > 0)
                    underwaterOverlay.color = new Color(1, 1, 1, immersion);
            }
            bool show =
                !player.Noclip && (player.HeadUnderwater || player.Air < PlayerController.MaxAir);
            airHud.SetActive(show);
            if (!show)
                return;

            int bubbles = Mathf.CeilToInt(player.Air / PlayerController.MaxAir * BubbleCount);
            if (bubbles == shownBubbles)
                return;
            shownBubbles = bubbles;
            for (int i = 0; i < airBubbles.Length; i++)
                airBubbles[i].sprite = i < bubbles ? art.AirBubble : art.EmptyAirBubble;
        }
    }
}
