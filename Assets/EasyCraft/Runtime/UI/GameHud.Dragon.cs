using TMPro;
using UnityEngine;

namespace EasyCraft
{
    public sealed partial class GameHud
    {
        GameObject dragonBar;
        UnityEngine.UI.Image dragonFill;
        TextMeshProUGUI dragonTitle;

        void UpdateDragonHud()
        {
            var boss = player.GetComponentInParent<EasyCraftGame>().Spawner?.Dragon;
            bool visible =
                boss
                && boss.Health > 0
                && !player.MenuOpen
                && (boss.transform.position - player.transform.position).sqrMagnitude < 60 * 60;
            if (!visible)
            {
                if (dragonBar)
                    dragonBar.SetActive(false);
                return;
            }
            if (!dragonBar)
            {
                var frame = Frame(transform, art.DarkPanel);
                dragonBar = frame.gameObject;
                dragonBar.name = "Dragon Health";
                Place(
                    frame.rectTransform,
                    new Vector2(.5f, 1),
                    new Vector2(0, -88),
                    new Vector2(420, 52)
                );
                dragonTitle = Label(frame.transform, "", 16, cream);
                dragonTitle.alignment = TextAlignmentOptions.Center;
                Place(
                    dragonTitle.rectTransform,
                    new Vector2(.5f, 1),
                    new Vector2(0, -5),
                    new Vector2(400, 24)
                );
                var rail = Flat(frame.transform, new Color32(31, 20, 34, 255));
                Place(
                    rail.rectTransform,
                    new Vector2(.5f, 0),
                    new Vector2(0, 9),
                    new Vector2(392, 9)
                );
                dragonFill = Flat(rail.transform, new Color32(167, 71, 173, 255));
                Stretch(dragonFill.rectTransform, 0);
            }
            dragonBar.SetActive(true);
            GameText.Set(
                dragonTitle,
                GameText.Get(boss.Definition.displayName)
                    + $"  {Mathf.CeilToInt(boss.Health)} / {boss.Definition.health:0}"
            );
            dragonFill.rectTransform.anchorMax = new Vector2(
                boss.Health / boss.Definition.health,
                1
            );
        }
    }
}
