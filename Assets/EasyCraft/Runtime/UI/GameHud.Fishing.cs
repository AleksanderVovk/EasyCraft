using TMPro;
using UnityEngine;

namespace EasyCraft
{
    public sealed partial class GameHud
    {
        GameObject fishingRoot;
        RectTransform fishMark,
            fishZone;
        UnityEngine.UI.Image fishProgress;
        RectTransform catchCard;
        CanvasGroup catchFade;
        TextMeshProUGUI catchName,
            catchWeight,
            catchRecord;
        UnityEngine.UI.RawImage catchIcon;

        void UpdateFishingHud()
        {
            var fishing = player.GetComponentInParent<EasyCraftGame>().Fishing;
            UpdateCatchCard(fishing);
            bool open = fishing && fishing.Minigame;
            if (!open)
            {
                if (fishingRoot)
                    fishingRoot.SetActive(false);
                return;
            }
            if (!fishingRoot)
            {
                var panel = Frame(transform, art.DarkPanel);
                fishingRoot = panel.gameObject;
                fishingRoot.name = "Fishing Minigame";
                Place(
                    panel.rectTransform,
                    new Vector2(.5f, .5f),
                    new Vector2(0, 0),
                    new Vector2(190, 416)
                );
                var title = Label(panel.transform, GameText.Get("Рыбалка"), 19, cream);
                title.alignment = TextAlignmentOptions.Center;
                Place(
                    title.rectTransform,
                    new Vector2(.5f, 1),
                    new Vector2(0, -12),
                    new Vector2(170, 30)
                );
                var rail = Flat(panel.transform, new Color32(26, 44, 49, 255));
                Place(
                    rail.rectTransform,
                    new Vector2(.5f, 0),
                    new Vector2(-12, 80),
                    new Vector2(66, 270)
                );
                var zone = Flat(rail.transform, new Color32(76, 160, 94, 220));
                fishZone = zone.rectTransform;
                Place(fishZone, new Vector2(.5f, 0), Vector2.zero, new Vector2(60, 81));
                var icon = Icon(rail.transform);
                icon.uvRect = ItemUV(fishing.FishItem);
                fishMark = icon.rectTransform;
                Place(fishMark, new Vector2(.5f, 0), Vector2.zero, new Vector2(38, 26));
                var track = Flat(panel.transform, new Color32(22, 27, 29, 255));
                Place(
                    track.rectTransform,
                    new Vector2(.5f, 0),
                    new Vector2(49, 80),
                    new Vector2(13, 270)
                );
                fishProgress = Flat(track.transform, gold);
                Stretch(fishProgress.rectTransform, 0);
                var hold = Button(panel.transform, GameText.Get("Тянуть"), () => { });
                Place(
                    (RectTransform)hold.transform,
                    new Vector2(.5f, 0),
                    new Vector2(0, 19),
                    new Vector2(146, 43)
                );
                hold.gameObject.AddComponent<FishingHoldButton>().Fishing = fishing;
            }
            fishingRoot.SetActive(true);
            fishMark.anchoredPosition = new Vector2(0, fishing.FishPosition * 270 - 13);
            fishZone.anchoredPosition = new Vector2(0, fishing.BarPosition * 270 - 40.5f);
            fishProgress.rectTransform.anchorMax = new Vector2(1, fishing.Progress);
            fishMark.GetComponent<UnityEngine.UI.RawImage>().uvRect = ItemUV(fishing.FishItem);
        }

        void UpdateCatchCard(FishingSystem fishing)
        {
            float age = Time.unscaledTime - fishing.LastCatchTime;
            if (age >= 4.5f || player.MenuOpen)
            {
                if (catchCard)
                    catchCard.gameObject.SetActive(false);
                return;
            }
            if (!catchCard)
            {
                var panel = Frame(transform, art.DarkPanel);
                catchCard = panel.rectTransform;
                catchCard.name = "Fishing catch result";
                Place(catchCard, new Vector2(.5f, 1), new Vector2(0, -82), new Vector2(290, 66));
                catchFade = panel.gameObject.AddComponent<CanvasGroup>();
                catchFade.blocksRaycasts = false;
                catchFade.interactable = false;
                catchIcon = Icon(panel.transform);
                Place(
                    catchIcon.rectTransform,
                    new Vector2(0, .5f),
                    new Vector2(12, 0),
                    new Vector2(36, 36)
                );
                catchName = Label(panel.transform, "", 15, cream);
                Place(
                    catchName.rectTransform,
                    new Vector2(0, 1),
                    new Vector2(58, -8),
                    new Vector2(220, 24)
                );
                catchWeight = Label(panel.transform, "", 14, gold);
                Place(
                    catchWeight.rectTransform,
                    new Vector2(0, 1),
                    new Vector2(58, -35),
                    new Vector2(100, 20)
                );
                catchRecord = Label(panel.transform, "", 11, new Color32(142, 213, 164, 255));
                Place(
                    catchRecord.rectTransform,
                    new Vector2(0, 1),
                    new Vector2(162, -35),
                    new Vector2(116, 20)
                );
                foreach (var label in new[] { catchName, catchWeight, catchRecord })
                {
                    label.textWrappingMode = TextWrappingModes.NoWrap;
                    label.overflowMode = TextOverflowModes.Ellipsis;
                    label.alignment = TextAlignmentOptions.MidlineLeft;
                    label.fontStyle = FontStyles.Normal;
                    label.margin = Vector4.zero;
                }
                catchName.fontSizeMin = 11;
                catchWeight.enableAutoSizing = false;
                catchRecord.enableAutoSizing = false;
                catchRecord.alignment = TextAlignmentOptions.MidlineRight;
            }
            catchCard.gameObject.SetActive(true);
            float enter = Mathf.SmoothStep(0, 1, Mathf.Clamp01(age / .22f));
            float leave = 1 - Mathf.Clamp01((age - 3.9f) / .6f);
            catchFade.alpha = enter * leave;
            catchCard.anchoredPosition = new Vector2(0, -82 + (1 - enter) * 12);
            float fit = Mathf.Min(1, (((RectTransform)canvas.transform).rect.width - 24) / 290);
            catchCard.localScale = Vector3.one * fit;
            catchIcon.uvRect = ItemUV(fishing.LastCatchItem);
            GameText.UserText(
                catchName,
                fishing.DisplayName(fishing.LastCatchItem, fishing.LastCatchGrams)
            );
            GameText.UserText(catchWeight, FishingSystem.WeightText(fishing.LastCatchGrams));
            catchName.color = fishing.LastCatchGrade == 2 ? new Color32(220, 161, 255, 255) : cream;
            GameText.Set(catchRecord, fishing.LastCatchRecord ? GameText.Get("Новый рекорд!") : "");
        }
    }
}
