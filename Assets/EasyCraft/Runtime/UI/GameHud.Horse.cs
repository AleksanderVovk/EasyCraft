using TMPro;
using UnityEngine;

namespace EasyCraft
{
    public sealed partial class GameHud
    {
        const float HorseArrivalDistance = 3,
            HorseSmileNear = 4,
            HorseSmileFar = 18;
        RectTransform horseButton,
            horseMarker,
            horsePointer,
            horseSmile;
        int shownHorseCall;
        bool reachedHorse;

        void BuildHorseHud()
        {
            var open = Button(transform, "", player.CallPersonalHorse);
            open.gameObject.name = "Call Horse Button";
            horseButton = (RectTransform)open.transform;
            Place(horseButton, Vector2.one, new Vector2(-18, -78), new Vector2(54, 54));
            var icon = Flat(horseButton, Color.white);
            icon.sprite = art.HorseHead;
            Place(icon.rectTransform, new Vector2(.5f, 1), new Vector2(0, -5), new Vector2(26, 26));
            var key = Frame(horseButton, art.DarkPanel);
            Place(key.rectTransform, new Vector2(.5f, 0), new Vector2(0, 5), new Vector2(19, 16));
            var keyLabel = Label(key.transform, "H", 12, cream);
            keyLabel.alignment = TextAlignmentOptions.Center;
            Stretch(keyLabel.rectTransform, 0);
            open.gameObject.AddComponent<ItemTooltipTrigger>()
                .Bind(this, () => GameText.Get("Позвать лошадь · H"));

            var plate = Frame(transform, art.DarkPanel);
            plate.gameObject.name = "Personal Horse Marker";
            horseMarker = plate.rectTransform;
            Place(horseMarker, Vector2.one * .5f, Vector2.zero, new Vector2(134, 24));
            var title = Label(horseMarker, GameText.Get("Ваша Лошадь"), 14, cream);
            title.fontStyle = FontStyles.Bold;
            title.alignment = TextAlignmentOptions.Center;
            Stretch(title.rectTransform, 2);
            var pointer = Flat(horseMarker, Color.white);
            pointer.sprite = art.DirectionArrow;
            horsePointer = pointer.rectTransform;
            Place(horsePointer, Vector2.one * .5f, Vector2.down * 19, new Vector2(16, 16));
            horseMarker.gameObject.SetActive(false);

            var smile = Flat(transform, Color.white);
            smile.sprite = art.HorseSmile;
            smile.gameObject.name = "Personal Horse Smile";
            horseSmile = smile.rectTransform;
            Place(horseSmile, Vector2.one * .5f, Vector2.zero, new Vector2(24, 24));
            horseSmile.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            if (!player || !horseButton)
                return;
            bool buttonVisible = !player.SettingsOpen && !player.AdminMenuOpen && !player.IsRiding;
            if (horseButton.gameObject.activeSelf != buttonVisible)
                horseButton.gameObject.SetActive(buttonVisible);

            if (shownHorseCall != player.PersonalHorseCallVersion)
            {
                shownHorseCall = player.PersonalHorseCallVersion;
                reachedHorse = false;
            }

            var horse = player.PersonalHorse;
            float distanceSquared = horse
                ? (horse.transform.position - player.transform.position).sqrMagnitude
                : 0;
            bool riding = horse && player.RidingHorse == horse;
            if (horse && (riding || distanceSquared <= HorseArrivalDistance * HorseArrivalDistance))
                reachedHorse = true;

            bool canShow = horse && !player.MenuOpen && !riding;
            bool showGuide = canShow && !reachedHorse;
            bool showSmile =
                canShow
                && reachedHorse
                && distanceSquared >= HorseSmileNear * HorseSmileNear
                && distanceSquared <= HorseSmileFar * HorseSmileFar;

            Vector3 viewport = default;
            Vector2 half = default,
                position = default;
            if (showGuide || showSmile)
            {
                viewport = player.View.WorldToViewportPoint(
                    horse.transform.position + Vector3.up * (horse.Definition.height + .33f)
                );
                half = ((RectTransform)canvas.transform).rect.size * .5f;
                position = new Vector2(
                    (viewport.x - .5f) * 2 * half.x,
                    (viewport.y - .5f) * 2 * half.y
                );
                showSmile =
                    showSmile
                    && viewport.z > 0
                    && Mathf.Abs(position.x) <= half.x - 12
                    && Mathf.Abs(position.y) <= half.y - 12;
            }
            if (horseMarker.gameObject.activeSelf != showGuide)
                horseMarker.gameObject.SetActive(showGuide);
            if (horseSmile.gameObject.activeSelf != showSmile)
                horseSmile.gameObject.SetActive(showSmile);
            if (showSmile)
                horseSmile.anchoredPosition = position;
            if (!showGuide)
                return;

            var limits = new Vector2(Mathf.Max(8, half.x - 82), Mathf.Max(8, half.y - 52));
            bool offscreen =
                viewport.z <= 0
                || Mathf.Abs(position.x) > limits.x
                || Mathf.Abs(position.y) > limits.y;
            if (offscreen)
            {
                if (viewport.z <= 0)
                    position = -position;
                if (position.sqrMagnitude < .01f)
                    position = Vector2.down;
                position /= Mathf.Max(
                    Mathf.Abs(position.x) / limits.x,
                    Mathf.Abs(position.y) / limits.y
                );
                horseMarker.anchoredPosition = position;
                horsePointer.anchoredPosition = new Vector2(0, 19);
                horsePointer.localRotation = Quaternion.Euler(
                    0,
                    0,
                    Mathf.Atan2(-position.x, position.y) * Mathf.Rad2Deg
                );
            }
            else
            {
                horseMarker.anchoredPosition = position + Vector2.up * 19;
                horsePointer.anchoredPosition = new Vector2(0, -19);
                horsePointer.localRotation = Quaternion.Euler(0, 0, 180);
            }
        }
    }
}
