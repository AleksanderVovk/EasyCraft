using UnityEngine;

namespace EasyCraft
{
    public sealed partial class GameHud
    {
        readonly UnityEngine.UI.RawImage[] fireTongues = new UnityEngine.UI.RawImage[4];
        static readonly float[] firePhases = { 0, 2.1f, 1.2f, 3.4f };
        int fireTile,
            fireFrameCount;

        void BuildFireHud()
        {
            fireTile = FlameVisual.EntityTile(player.World.Content.Atlas);
            fireFrameCount = fireTile == FlameVisual.EntityStart ? FlameVisual.Frames : 1;
            fireTongues[0] = BuildEdgeFire(.035f, 13, 236, 203);
            fireTongues[1] = BuildEdgeFire(.155f, -8, 185, 146);
            fireTongues[2] = BuildEdgeFire(.845f, 9, 178, 151);
            fireTongues[3] = BuildEdgeFire(.975f, -12, 224, 193);
        }

        UnityEngine.UI.RawImage BuildEdgeFire(
            float horizontal,
            float angle,
            float width,
            float height
        )
        {
            var fire = Icon(transform);
            fire.gameObject.name = "Burning edge";
            Place(
                fire.rectTransform,
                new Vector2(horizontal, 0),
                new Vector2(0, -44),
                new Vector2(width, height)
            );
            fire.rectTransform.pivot = new Vector2(.5f, 0);
            fire.rectTransform.localRotation = Quaternion.Euler(0, 0, angle);
            fire.gameObject.SetActive(false);
            return fire;
        }

        void UpdateFireHud()
        {
            bool show = player.IsBurning && !player.MenuOpen;
            if (fireTongues[0].gameObject.activeSelf != show)
                foreach (var fire in fireTongues)
                    fire.gameObject.SetActive(show);
            if (!show)
                return;

            var world = player.World;
            float time = Time.unscaledTime;
            for (int i = 0; i < fireTongues.Length; i++)
            {
                var fire = fireTongues[i];
                float phase = firePhases[i];
                int frame = Mathf.FloorToInt(time * 8 + phase) % fireFrameCount;
                fire.uvRect = FlameVisual.UV(
                    world.Content.Atlas,
                    fireTile + frame,
                    world.AtlasTexture.width,
                    world.AtlasTexture.height
                );
                float wave = Mathf.Sin(time * 5.2f + phase);
                fire.color = new Color(1, 1, 1, (i == 0 || i == 3 ? .70f : .55f) + wave * .06f);
                fire.rectTransform.anchoredPosition = new Vector2(0, -44 + wave * 5);
            }
        }
    }
}
