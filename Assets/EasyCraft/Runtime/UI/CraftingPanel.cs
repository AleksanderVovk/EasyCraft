using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace EasyCraft
{
    /// <summary>Event-driven recipe browser. Cards and ingredient cells are pooled and reused.</summary>
    public sealed class CraftingPanel : MonoBehaviour
    {
        sealed class IngredientView
        {
            public GameObject Root;
            public UnityEngine.UI.RawImage Icon;
            public TextMeshProUGUI Count;
            public Ingredient Ingredient;
        }

        sealed class Card
        {
            public GameObject Root;
            public UnityEngine.UI.Button Button;
            public UnityEngine.UI.Image Accent;
            public UnityEngine.UI.RawImage Icon;
            public TextMeshProUGUI Name,
                Count,
                State;
            public RecipeDefinition Recipe;
            public readonly List<IngredientView> Ingredients = new List<IngredientView>();
        }

        const int PageSize = 6;
        readonly Color ink = new Color32(43, 47, 42, 255),
            cream = new Color32(243, 230, 196, 255),
            gold = new Color32(235, 191, 91, 255),
            green = new Color32(171, 218, 147, 255),
            red = new Color32(244, 157, 128, 255);
        PlayerController player;
        GameHud hud;
        TMP_FontAsset font;
        PixelUiArt art;
        SoundService audioService;
        RecipeBrowser browser;
        readonly List<Card> cards = new List<Card>();
        readonly List<RecipeDefinition> filtered = new List<RecipeDefinition>();
        readonly List<UnityEngine.UI.Image> categoryImages = new List<UnityEngine.UI.Image>();
        TMP_InputField search;
        TextMeshProUGUI pageText,
            resultText,
            availableText,
            emptyText;
        UnityEngine.UI.Button previous,
            next;
        GameObject clearSearch;
        UnityEngine.UI.Image availableImage;
        GameObject availableMark;
        string category = "all";
        bool onlyAvailable;
        int page;
        public int ResultCount => filtered.Count;
        public string Category => category;
        public string Query => search.text;

        public void Initialize(
            GameHud hud,
            PlayerController player,
            TMP_FontAsset font,
            PixelUiArt art,
            SoundService audioService
        )
        {
            this.hud = hud;
            this.player = player;
            this.font = font;
            this.art = art;
            this.audioService = audioService;
            browser = new RecipeBrowser(player.World.Content);
            var title = Label(transform, GameText.Get("КРАФТ"), 23, ink);
            title.fontStyle = FontStyles.Bold;
            Place(title.rectTransform, 0, 0, 604, 34);
            BuildSearch();
            BuildCategories();
            var toggle = Button(
                transform,
                "",
                () =>
                {
                    onlyAvailable = !onlyAvailable;
                    page = 0;
                    Filter();
                },
                0,
                178,
                266,
                32
            );
            toggle.gameObject.name = "Available Recipes";
            availableImage = toggle.GetComponent<UnityEngine.UI.Image>();
            availableText = toggle.GetComponentInChildren<TextMeshProUGUI>();
            availableText.fontSize = 15;
            Place(availableText.rectTransform, 30, 0, 228, 32);
            var box = Frame(toggle.transform, art.Slot);
            Place(box.rectTransform, 9, 6, 20, 20);
            var mark = Flat(box.transform, cream);
            Place(mark.rectTransform, 6, 6, 8, 8);
            availableMark = mark.gameObject;
            resultText = Label(transform, "", 14, ink);
            resultText.alignment = TextAlignmentOptions.MidlineRight;
            Place(resultText.rectTransform, 282, 178, 322, 32);
            int maxIngredients = 1;
            foreach (var r in player.World.Content.Recipes)
                maxIngredients = Mathf.Max(maxIngredients, r.ingredients.Length);
            for (int i = 0; i < PageSize; i++)
                BuildCard(i, maxIngredients);
            emptyText = Label(transform, GameText.Get("Ничего не найдено"), 22, ink);
            emptyText.alignment = TextAlignmentOptions.Center;
            Place(emptyText.rectTransform, 0, 300, 604, 160);
            previous = Button(transform, "‹", () => ChangePage(-1), 0, 590, 48, 32);
            next = Button(transform, "›", () => ChangePage(1), 556, 590, 48, 32);
            pageText = Label(transform, "", 15, ink);
            pageText.alignment = TextAlignmentOptions.Center;
            Place(pageText.rectTransform, 60, 590, 484, 32);
            Refresh();
        }

        void BuildSearch()
        {
            var bg = Frame(transform, art.Slot);
            bg.gameObject.name = "Craft Search";
            Place(bg.rectTransform, 0, 48, 604, 44);
            bg.raycastTarget = true;
            // Draw a magnifier from UI geometry, avoiding missing font glyphs.
            var ring = Frame(bg.transform, art.DarkPanel);
            Place(ring.rectTransform, 14, 12, 16, 16);
            var hole = Frame(ring.transform, art.Slot);
            Place(hole.rectTransform, 4, 4, 8, 8);
            var handle = Flat(bg.transform, ink);
            Place(handle.rectTransform, 27, 25, 9, 4);
            handle.rectTransform.localRotation = Quaternion.Euler(0, 0, -45);
            var viewport = new GameObject(
                "Text Viewport",
                typeof(RectTransform),
                typeof(UnityEngine.UI.RectMask2D)
            );
            viewport.transform.SetParent(bg.transform, false);
            Place((RectTransform)viewport.transform, 44, 6, 502, 32);
            var text = Label(viewport.transform, "", 17, cream);
            Stretch(text.rectTransform, 0);
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            var placeholder = Label(
                viewport.transform,
                GameText.Get("Поиск рецептов"),
                17,
                new Color32(212, 210, 188, 255)
            );
            Stretch(placeholder.rectTransform, 0);
            placeholder.alignment = TextAlignmentOptions.MidlineLeft;
            search = bg.gameObject.AddComponent<TMP_InputField>();
            search.textViewport = (RectTransform)viewport.transform;
            search.textComponent = text;
            search.placeholder = placeholder;
            search.targetGraphic = bg;
            search.characterLimit = 48;
            search.lineType = TMP_InputField.LineType.SingleLine;
            var clear = Button(bg.transform, "×", () => SetSearch(""), 558, 5, 38, 34);
            clear.gameObject.name = "Clear Craft Search";
            clearSearch = clear.gameObject;
            search.onValueChanged.AddListener(_ =>
            {
                page = 0;
                Filter();
            });
        }

        void BuildCategories()
        {
            for (int i = 0; i < RecipeBrowser.Categories.Length; i++)
            {
                var c = RecipeBrowser.Categories[i];
                var b = Button(transform, "", () => SelectCategory(c.Id), i * 67, 102, 63, 64);
                b.gameObject.name = "Craft Category " + c.Id;
                var background = b.GetComponent<UnityEngine.UI.Image>();
                background.sprite = art.Panel;
                categoryImages.Add(background);
                var caption = b.GetComponentInChildren<TextMeshProUGUI>();
                GameText.Set(caption, c.Name);
                caption.color = ink;
                caption.fontStyle = FontStyles.Bold;
                caption.enableAutoSizing = true;
                caption.fontSizeMin = 8;
                caption.fontSizeMax = 12;
                Place(caption.rectTransform, 3, 43, 57, 18);
                caption.textWrappingMode = TextWrappingModes.NoWrap;
                if (c.Icons.Length == 0)
                    for (int q = 0; q < 4; q++)
                    {
                        var tile = Flat(b.transform, ink);
                        Place(tile.rectTransform, 17 + q % 2 * 17, 10 + q / 2 * 15, 12, 11);
                    }
                for (int n = 0; n < c.Icons.Length; n++)
                {
                    var icon = Icon(b.transform);
                    icon.uvRect = UV(c.Icons[n]);
                    icon.color =
                        c.Id == "tools" || c.Id == "weapons"
                            ? new Color(0, 0, 0, .8f)
                            : Color.white;
                    Place(
                        icon.rectTransform,
                        c.Icons.Length == 1 ? 15 : 5 + n * 23,
                        8,
                        c.Icons.Length == 1 ? 32 : 30,
                        32
                    );
                }
            }
        }

        void BuildCard(int index, int ingredientCount)
        {
            var frame = Frame(transform, art.DarkPanel);
            frame.gameObject.name = "Craft Recipe " + index;
            frame.raycastTarget = true;
            Place(frame.rectTransform, index % 2 * 308, 224 + index / 2 * 122, 296, 110);
            var card = new Card { Root = frame.gameObject };
            card.Button = frame.gameObject.AddComponent<UnityEngine.UI.Button>();
            card.Button.targetGraphic = frame;
            card.Button.onClick.AddListener(() => Craft(card));
            card.Accent = Flat(frame.transform, green);
            Place(card.Accent.rectTransform, 3, 6, 3, 98);
            var result = Frame(frame.transform, art.Slot);
            Place(result.rectTransform, 12, 10, 48, 48);
            card.Icon = Icon(result.transform);
            Stretch(card.Icon.rectTransform, 5);
            card.Count = Label(result.transform, "", 14, Color.white);
            card.Count.fontStyle = FontStyles.Bold;
            card.Count.alignment = TextAlignmentOptions.BottomRight;
            Stretch(card.Count.rectTransform, 2);
            card.Name = Label(frame.transform, "", 16, cream);
            card.Name.fontStyle = FontStyles.Bold;
            Place(card.Name.rectTransform, 70, 9, 216, 42);
            card.Name.overflowMode = TextOverflowModes.Ellipsis;
            card.State = Label(frame.transform, "", 13, green);
            Place(card.State.rectTransform, 70, 50, 216, 19);
            var row = new GameObject("Recipe Ingredients", typeof(RectTransform));
            row.transform.SetParent(frame.transform, false);
            Place((RectTransform)row.transform, 12, 74, 272, 28);
            var layout = row.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            layout.spacing = 5;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            for (int i = 0; i < ingredientCount; i++)
            {
                var cell = Frame(row.transform, art.Slot);
                cell.raycastTarget = true;
                var size = cell.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
                size.minWidth = 0;
                size.preferredWidth = 72;
                size.preferredHeight = 28;
                size.flexibleWidth = 0;
                var v = new IngredientView { Root = cell.gameObject, Icon = Icon(cell.transform) };
                Place(v.Icon.rectTransform, 3, 4, 20, 20);
                v.Count = Label(cell.transform, "", 13, cream);
                v.Count.fontStyle = FontStyles.Bold;
                v.Count.alignment = TextAlignmentOptions.MidlineRight;
                v.Count.textWrappingMode = TextWrappingModes.NoWrap;
                v.Count.overflowMode = TextOverflowModes.Ellipsis;
                v.Count.enableAutoSizing = true;
                v.Count.fontSizeMin = 9;
                v.Count.fontSizeMax = 13;
                Stretch(v.Count.rectTransform, 3);
                v.Count.rectTransform.offsetMin = new Vector2(25, 3);
                cell.gameObject.AddComponent<ItemTooltipTrigger>()
                    .Bind(hud, () => IngredientTooltip(v.Ingredient));
                card.Ingredients.Add(v);
            }
            frame
                .gameObject.AddComponent<ItemTooltipTrigger>()
                .Bind(hud, () =>
                    card.Recipe == null
                        ? null
                        : hud.ItemTooltip(card.Recipe.result) + "\n" + card.State.text
                );
            cards.Add(card);
        }

        void Craft(Card card)
        {
            var recipe = card.Recipe;
            if (recipe == null)
                return;
            audioService.Play(player.Inventory.Craft(recipe) ? "craft" : "error");
            hud.ShowTooltip(null);
        }

        public void SetSearch(string value)
        {
            search.text = value ?? "";
        }

        public void SelectCategory(string id)
        {
            category = id;
            page = 0;
            Filter();
        }

        public void SetAvailableOnly(bool value)
        {
            onlyAvailable = value;
            page = 0;
            Filter();
        }

        void OnEnable()
        {
            GameText.Changed += RefreshLanguage;
            RefreshLanguage();
        }

        void OnDisable() => GameText.Changed -= RefreshLanguage;

        void RefreshLanguage()
        {
            if (!player)
                return;
            browser = new RecipeBrowser(player.World.Content);
            Refresh();
        }

        public void Refresh()
        {
            if (browser == null)
                return;
            browser.UpdateAvailability(player.Inventory);
            Filter();
        }

        void ChangePage(int delta)
        {
            int pages = Mathf.Max(1, Mathf.CeilToInt(filtered.Count / (float)PageSize));
            page = Mathf.Clamp(page + delta, 0, pages - 1);
            BindCards();
            hud.ShowTooltip(null);
        }

        void Filter()
        {
            if (browser == null || !pageText)
                return;
            browser.Filter(category, search.text, onlyAvailable, filtered);
            page = Mathf.Clamp(page, 0, Mathf.Max(0, (filtered.Count - 1) / PageSize));
            for (int i = 0; i < categoryImages.Count; i++)
                categoryImages[i].color =
                    RecipeBrowser.Categories[i].Id == category
                        ? new Color32(244, 213, 145, 255)
                        : new Color32(201, 207, 175, 255);
            GameText.Set(availableText, GameText.Get("Можно создать"));
            availableMark.SetActive(onlyAvailable);
            availableImage.color = onlyAvailable ? new Color32(195, 221, 160, 255) : Color.white;
            clearSearch.SetActive(search.text.Length > 0);
            GameText.Set(resultText, GameText.Get("Рецептов: ") + filtered.Count);
            emptyText.gameObject.SetActive(filtered.Count == 0);
            BindCards();
            hud.ShowTooltip(null);
        }

        void BindCards()
        {
            int pages = Mathf.Max(1, Mathf.CeilToInt(filtered.Count / (float)PageSize));
            previous.interactable = page > 0;
            next.interactable = page + 1 < pages;
            GameText.Set(pageText, filtered.Count == 0 ? "" : $"{page + 1} / {pages}");
            for (int n = 0; n < cards.Count; n++)
            {
                var card = cards[n];
                int i = page * PageSize + n;
                card.Root.SetActive(i < filtered.Count);
                if (i >= filtered.Count)
                {
                    card.Recipe = null;
                    continue;
                }
                var recipe = filtered[i];
                card.Recipe = recipe;
                GameText.Set(
                    card.Name,
                    string.IsNullOrEmpty(GameText.Get(recipe.displayName))
                        ? Name(recipe.result)
                        : GameText.Get(recipe.displayName)
                );
                card.Icon.uvRect = UV(recipe.result);
                GameText.Set(card.Count, recipe.count > 1 ? "×" + recipe.count : "");
                bool can = browser.CanCraft(recipe);
                card.Button.interactable = can;
                card.Accent.color = can ? green : new Color32(123, 132, 132, 255);
                card.Name.color = can ? gold : cream;
                GameText.Set(
                    card.State,
                    can ? GameText.Get("Создать")
                        : browser.HasMaterials(recipe) ? GameText.Get("Нет места")
                        : GameText.Get("Нужны материалы")
                );
                card.State.color = can ? green : red;
                for (int j = 0; j < card.Ingredients.Count; j++)
                {
                    var v = card.Ingredients[j];
                    v.Root.SetActive(j < recipe.ingredients.Length);
                    if (j >= recipe.ingredients.Length)
                    {
                        v.Ingredient = null;
                        continue;
                    }
                    var ing = recipe.ingredients[j];
                    v.Ingredient = ing;
                    v.Icon.uvRect = UV(ing.item);
                    int have = player.Inventory.CountMatching(ing);
                    GameText.Set(v.Count, Mathf.Min(have, 999) + "/" + ing.count);
                    v.Count.color = have >= ing.count ? green : red;
                }
            }
        }

        string IngredientTooltip(Ingredient ingredient)
        {
            if (ingredient == null)
                return null;
            string names = Name(ingredient.item);
            foreach (var alternative in ingredient.alternatives)
                names += " / " + Name(alternative);
            return names
                + GameText.Format(
                    "\nЕсть: {0} · Нужно: {1}",
                    player.Inventory.CountMatching(ingredient),
                    ingredient.count
                );
        }

        string Name(string id) => GameText.Get(player.World.Content.Items[id].displayName);

        Rect UV(string id) =>
            AtlasBuilder.UV(player.World.Content.Atlas, player.World.Content.Items[id].tile);

        TextMeshProUGUI Label(Transform p, string text, float size, Color color)
        {
            var o = new GameObject("Label", typeof(RectTransform));
            o.transform.SetParent(p, false);
            var t = o.AddComponent<TextMeshProUGUI>();
            t.font = font;
            t.fontSize = size;
            t.enableAutoSizing = true;
            t.fontSizeMin = Mathf.Max(8, size * .68f);
            t.fontSizeMax = size;
            t.color = color;
            GameText.Set(t, text);
            t.raycastTarget = false;
            return t;
        }

        UnityEngine.UI.Image Flat(Transform p, Color color)
        {
            var o = new GameObject("Panel", typeof(RectTransform));
            o.transform.SetParent(p, false);
            var image = o.AddComponent<UnityEngine.UI.Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        UnityEngine.UI.Image Frame(Transform p, Sprite sprite)
        {
            var image = Flat(p, Color.white);
            image.sprite = sprite;
            image.type = UnityEngine.UI.Image.Type.Sliced;
            return image;
        }

        UnityEngine.UI.RawImage Icon(Transform p)
        {
            var o = new GameObject("Item Icon", typeof(RectTransform));
            o.transform.SetParent(p, false);
            var image = o.AddComponent<UnityEngine.UI.RawImage>();
            image.texture = player.World.AtlasTexture;
            image.raycastTarget = false;
            return image;
        }

        UnityEngine.UI.Button Button(
            Transform p,
            string text,
            UnityEngine.Events.UnityAction action,
            float x,
            float y,
            float w,
            float h
        )
        {
            var bg = Frame(p, art.Button);
            bg.raycastTarget = true;
            Place(bg.rectTransform, x, y, w, h);
            var b = bg.gameObject.AddComponent<UnityEngine.UI.Button>();
            b.targetGraphic = bg;
            b.onClick.AddListener(action);
            var label = Label(bg.transform, text, 20, cream);
            label.alignment = TextAlignmentOptions.Center;
            Stretch(label.rectTransform, 2);
            return b;
        }

        static void Place(RectTransform r, float x, float y, float w, float h)
        {
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(w, h);
        }

        static void Stretch(RectTransform r, float inset)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.one * inset;
            r.offsetMax = -Vector2.one * inset;
        }
    }
}
