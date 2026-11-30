using TMPro;
using UnityEngine;

namespace EasyCraft
{
    public sealed class LanguageSelector : MonoBehaviour
    {
        static readonly string[] Codes = { "ru", "en", "tr" };
        static readonly string[] Names = { "Русский", "English", "Türkçe" };
        readonly UnityEngine.UI.Button[] buttons = new UnityEngine.UI.Button[3];
        readonly Texture2D[] flags = new Texture2D[3];

        public static RectTransform Create(Transform parent, TMP_FontAsset font, PixelUiArt art)
        {
            var root = new GameObject("Language selector", typeof(RectTransform));
            root.transform.SetParent(parent, false);
            var selector = root.AddComponent<LanguageSelector>();
            var layout = root.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            layout.spacing = 6;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = true;
            for (int i = 0; i < Codes.Length; i++)
            {
                string code = Codes[i];
                var go = new GameObject(
                    "Language " + code,
                    typeof(RectTransform),
                    typeof(UnityEngine.UI.Image),
                    typeof(UnityEngine.UI.Button)
                );
                go.transform.SetParent(root.transform, false);
                var image = go.GetComponent<UnityEngine.UI.Image>();
                image.sprite = art.Button;
                image.type = UnityEngine.UI.Image.Type.Sliced;
                var button = go.GetComponent<UnityEngine.UI.Button>();
                button.targetGraphic = image;
                button.onClick.AddListener(() => GameText.Select(code));
                selector.buttons[i] = button;
                var flag = new GameObject(
                    "Flag " + code,
                    typeof(RectTransform)
                ).AddComponent<UnityEngine.UI.RawImage>();
                flag.transform.SetParent(go.transform, false);
                selector.flags[i] = LanguageFlags.Build(code);
                flag.texture = selector.flags[i];
                flag.raycastTarget = false;
                flag.rectTransform.anchorMin =
                    flag.rectTransform.anchorMax =
                    flag.rectTransform.pivot =
                        new Vector2(0, .5f);
                flag.rectTransform.anchoredPosition = new Vector2(5, 0);
                flag.rectTransform.sizeDelta = new Vector2(26, 18);
                var textObject = new GameObject("Language name", typeof(RectTransform));
                textObject.transform.SetParent(go.transform, false);
                var label = textObject.AddComponent<TextMeshProUGUI>();
                label.font = font;
                label.text = Names[i];
                label.fontSize = 17;
                label.enableAutoSizing = true;
                label.fontSizeMin = 12;
                label.fontSizeMax = 17;
                label.alignment = TextAlignmentOptions.Center;
                label.color = new Color32(250, 233, 194, 255);
                label.raycastTarget = false;
                var rect = label.rectTransform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = new Vector2(35, 2);
                rect.offsetMax = new Vector2(-5, -2);
            }
            GameText.Changed += selector.Refresh;
            selector.Refresh();
            return (RectTransform)root.transform;
        }

        void Refresh()
        {
            for (int i = 0; i < buttons.Length; i++)
                if (buttons[i])
                    buttons[i].targetGraphic.color =
                        Codes[i] == GameText.Code
                            ? new Color32(130, 151, 91, 255)
                            : new Color32(63, 86, 81, 255);
        }

        void OnDestroy()
        {
            GameText.Changed -= Refresh;
            foreach (var texture in flags)
                if (texture)
                {
                    if (Application.isPlaying)
                        Destroy(texture);
                    else
                        DestroyImmediate(texture);
                }
        }
    }
}
