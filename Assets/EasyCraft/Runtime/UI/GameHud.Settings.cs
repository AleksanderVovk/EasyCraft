using System;
using TMPro;
using UnityEngine;

namespace EasyCraft
{
    public sealed partial class GameHud
    {
        RectTransform settingsButton,
            settingsPanel;
        GameObject settingsRoot;
        LocalGameSettings settingsPreferences;
        float settingsSaveAt = -1;

        void BuildSettings()
        {
            settingsPreferences = player.Preferences;
            var open = Button(transform, "", () => player.SetSettingsMenu(true));
            open.gameObject.name = "Settings Button";
            settingsButton = (RectTransform)open.transform;
            Place(settingsButton, Vector2.one, new Vector2(-18, -18), new Vector2(54, 54));
            var gear = Flat(settingsButton, Color.white);
            gear.sprite = art.Gear;
            Place(gear.rectTransform, new Vector2(.5f, 1), new Vector2(0, -6), new Vector2(24, 24));
            var key = Frame(settingsButton, art.DarkPanel);
            Place(key.rectTransform, new Vector2(.5f, 0), new Vector2(0, 5), new Vector2(19, 16));
            var keyLabel = Label(key.transform, "P", 12, cream);
            keyLabel.alignment = TextAlignmentOptions.Center;
            Stretch(keyLabel.rectTransform, 0);
            open.gameObject.AddComponent<ItemTooltipTrigger>()
                .Bind(this, () => GameText.Get("Настройки · P"));

            var shade = Flat(transform, new Color(.04f, .055f, .07f, .73f));
            shade.raycastTarget = true;
            Stretch(shade.rectTransform, 0);
            settingsRoot = shade.gameObject;
            settingsRoot.name = "Settings Overlay";
            settingsPanel = Frame(shade.transform, art.Panel).rectTransform;
            Place(settingsPanel, new Vector2(.5f, .5f), Vector2.zero, new Vector2(510, 444));
            var title = SettingsLabel(GameText.Get("НАСТРОЙКИ"), 24, 22, 17, 300, 34);
            title.fontStyle = FontStyles.Bold;

            AddSettingsSlider(
                GameText.Get("Громкость звуков"),
                66,
                0,
                1,
                settingsPreferences.EffectsVolume,
                value =>
                {
                    settingsPreferences.EffectsVolume = value;
                    audioService.ApplyVolumes();
                }
            );
            AddSettingsSlider(
                GameText.Get("Громкость музыки"),
                139,
                0,
                1,
                settingsPreferences.MusicVolume,
                value =>
                {
                    settingsPreferences.MusicVolume = value;
                    audioService.ApplyVolumes();
                }
            );
            AddSettingsSlider(
                GameText.Get("Чувствительность камеры"),
                212,
                LocalGameSettings.MinSensitivity,
                LocalGameSettings.MaxSensitivity,
                settingsPreferences.CameraSensitivity,
                value => settingsPreferences.CameraSensitivity = value
            );

            SettingsLabel(GameText.Get("Язык"), 17, 23, 285, 355, 27);
            var languages = LanguageSelector.Create(settingsPanel, font, art);
            Place(languages, new Vector2(0, 1), new Vector2(23, -316), new Vector2(464, 35));

            var close = Button(settingsPanel, GameText.Get("Вернуться в игру  ·  P"), () =>
                player.SetSettingsMenu(false)
            );
            Place(
                (RectTransform)close.transform,
                new Vector2(.5f, 0),
                new Vector2(0, 21),
                new Vector2(276, 38)
            );
            settingsRoot.SetActive(false);
        }

        void AddSettingsSlider(
            string caption,
            int top,
            float min,
            float max,
            float current,
            Action<float> apply
        )
        {
            SettingsLabel(caption, 17, 23, top, 355, 27);
            var valueLabel = SettingsLabel("", 16, 388, top, 99, 27);
            valueLabel.alignment = TextAlignmentOptions.MidlineRight;
            var slider = CreateSlider(settingsPanel, caption, 23, top + 31, 464, min, max);
            slider.SetValueWithoutNotify(current);
            GameText.Set(valueLabel, $"{Mathf.RoundToInt(current * 100)}%");
            slider.onValueChanged.AddListener(value =>
            {
                GameText.Set(valueLabel, $"{Mathf.RoundToInt(value * 100)}%");
                apply(value);
                settingsSaveAt = Time.unscaledTime + .4f;
            });
        }

        UnityEngine.UI.Slider CreateSlider(
            Transform parent,
            string name,
            float x,
            float top,
            float width,
            float min,
            float max
        )
        {
            var track = Frame(parent, art.Slot);
            track.gameObject.name = name;
            Place(
                track.rectTransform,
                new Vector2(0, 1),
                new Vector2(x, -top),
                new Vector2(width, 25)
            );
            track.raycastTarget = true;
            var fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(track.transform, false);
            Stretch((RectTransform)fillArea.transform, 8);
            var fill = Flat(fillArea.transform, new Color32(227, 189, 109, 255));
            Stretch(fill.rectTransform, 0);
            var handleArea = new GameObject("Handle Area", typeof(RectTransform));
            handleArea.transform.SetParent(track.transform, false);
            Stretch((RectTransform)handleArea.transform, 9);
            var handle = Frame(handleArea.transform, art.Button);
            handle.raycastTarget = true;
            handle.rectTransform.sizeDelta = new Vector2(25, 23);
            var slider = track.gameObject.AddComponent<UnityEngine.UI.Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.minValue = min;
            slider.maxValue = max;
            return slider;
        }

        TextMeshProUGUI SettingsLabel(
            string text,
            float size,
            float x,
            float y,
            float width,
            float height
        )
        {
            var label = Label(settingsPanel, text, size, ink);
            Place(
                label.rectTransform,
                new Vector2(0, 1),
                new Vector2(x, -y),
                new Vector2(width, height)
            );
            return label;
        }

        void UpdateSettings()
        {
            bool open = player.SettingsOpen;
            settingsButton.gameObject.SetActive(!open && !player.AdminMenuOpen);
            if (settingsRoot.activeSelf != open)
            {
                settingsRoot.SetActive(open);
                if (open)
                {
                    ShowTooltip(null);
                    settingsRoot.transform.SetAsLastSibling();
                }
                else
                    SaveSettings();
            }
            if (open)
            {
                var area = ((RectTransform)canvas.transform).rect;
                float fit = Mathf.Min(
                    1,
                    (area.width - 32) / settingsPanel.sizeDelta.x,
                    (area.height - 32) / settingsPanel.sizeDelta.y
                );
                settingsPanel.localScale = Vector3.one * Mathf.Max(.1f, fit);
            }
            if (settingsSaveAt >= 0 && Time.unscaledTime >= settingsSaveAt)
                SaveSettings();
        }

        void SaveSettings()
        {
            if (settingsSaveAt < 0)
                return;
            settingsSaveAt = -1;
            settingsPreferences.Save();
        }
    }
}
