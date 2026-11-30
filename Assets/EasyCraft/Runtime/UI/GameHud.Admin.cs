using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace EasyCraft
{
    public sealed partial class GameHud
    {
        const int AdminPageSize = 20;
        const int MinutesPerDay = 24 * 60;
        const int AdminBiomeColumns = 5;
        int adminCatalogOffset;

        sealed class AdminCard
        {
            public ItemDefinition Item;
            public UnityEngine.UI.Button Button;
            public UnityEngine.UI.RawImage Icon;
            public TextMeshProUGUI Label;
        }

        readonly List<ItemDefinition> adminItems = new List<ItemDefinition>();
        readonly List<ItemDefinition> adminResults = new List<ItemDefinition>();
        readonly List<AdminCard> adminCards = new List<AdminCard>();
        readonly UnityEngine.UI.Button[] quantityButtons = new UnityEngine.UI.Button[3];
        GameObject adminRoot;
        RectTransform adminPanel;
        TMP_InputField adminSearch;
        TextMeshProUGUI adminNoclip,
            adminBreak,
            adminStatus,
            adminPageText;
        UnityEngine.UI.Button adminPrevious,
            adminNext;
        UnityEngine.UI.Slider adminTimeSlider;
        TextMeshProUGUI adminTimeLabel;
        DayNightCycle adminClock;
        WeatherService adminWeather;
        TextMeshProUGUI adminWeatherLabel;
        WeatherMode displayedWeather = (WeatherMode)(-1);
        int displayedMinute = -1;
        int adminPage,
            adminQuantity = 1;

        void UpdateAdmin()
        {
            if (player.AdminMenuOpen)
            {
                if (!adminRoot)
                    BuildAdmin();
                if (!adminRoot.activeSelf)
                {
                    adminRoot.SetActive(true);
                    adminRoot.transform.SetAsLastSibling();
                    GameText.Set(adminStatus, "");
                    RefreshAdminModes();
                }
                var area = ((RectTransform)canvas.transform).rect;
                float fit = Mathf.Min(
                    1,
                    (area.width - 32) / adminPanel.sizeDelta.x,
                    (area.height - 32) / adminPanel.sizeDelta.y
                );
                adminPanel.localScale = Vector3.one * Mathf.Max(.1f, fit);
                UpdateAdminClock();
                if (adminWeather && displayedWeather != adminWeather.Mode)
                {
                    displayedWeather = adminWeather.Mode;
                    GameText.Set(
                        adminWeatherLabel,
                        GameText.Get("Погода · ") + WeatherService.Label(displayedWeather)
                    );
                }
            }
            else if (adminRoot && adminRoot.activeSelf)
                adminRoot.SetActive(false);
        }

        void BuildAdmin()
        {
            var shade = Flat(transform, new Color(.04f, .055f, .07f, .76f));
            Stretch(shade.rectTransform, 0);
            shade.raycastTarget = true;
            adminRoot = shade.gameObject;
            adminRoot.name = "Admin Panel";
            var frame = Frame(shade.transform, art.Panel);
            adminPanel = frame.rectTransform;
            var biomes = player.World.Content.Biomes;
            int biomeRows = (biomes.Length + AdminBiomeColumns - 1) / AdminBiomeColumns;
            adminCatalogOffset = 159 + biomeRows * 38;
            Place(
                adminPanel,
                new Vector2(.5f, .5f),
                Vector2.zero,
                new Vector2(882, 566 + adminCatalogOffset)
            );
            var title = AdminLabel(
                adminPanel,
                GameText.Get("АДМИН-ПАНЕЛЬ"),
                23,
                ink,
                20,
                15,
                450,
                31
            );
            title.fontStyle = FontStyles.Bold;
            AdminButton(
                GameText.Get("Закрыть  ·  F4"),
                () => player.SetAdminMenu(false),
                690,
                14,
                172,
                34
            );
            adminNoclip = AdminButton(
                    "",
                    () =>
                    {
                        player.SetNoclip(!player.Noclip);
                        RefreshAdminModes();
                    },
                    20,
                    55,
                    200,
                    36
                )
                .GetComponentInChildren<TextMeshProUGUI>();
            adminBreak = AdminButton(
                    "",
                    () =>
                    {
                        player.SetInstantBreak(!player.InstantBreak);
                        RefreshAdminModes();
                    },
                    230,
                    55,
                    265,
                    36
                )
                .GetComponentInChildren<TextMeshProUGUI>();
            AdminButton(
                GameText.Get("Восстановить здоровье"),
                () =>
                {
                    if (player.RestoreHealth())
                        GameText.Set(adminStatus, GameText.Get("Здоровье восстановлено"));
                },
                505,
                55,
                215,
                36
            );
            adminClock = player.GetComponentInParent<EasyCraftGame>().Sky;
            if (adminClock)
                BuildAdminClock();
            adminWeather = player.GetComponentInParent<EasyCraftGame>().Weather;
            if (adminWeather)
            {
                adminWeatherLabel = AdminButton("", adminWeather.Cycle, 730, 55, 132, 36)
                    .GetComponentInChildren<TextMeshProUGUI>();
                adminWeatherLabel.fontSize = 14;
            }
            AdminLabel(
                adminPanel,
                GameText.Get("Телепорт к ближайшей структуре"),
                15,
                ink,
                20,
                151,
                318,
                32
            );
            AdminButton(
                GameText.Get("Лагерь орков"),
                () => TeleportToAdminStructure(true),
                348,
                147,
                164,
                34
            );
            AdminButton(
                GameText.Get("Заброшенный дом"),
                () => TeleportToAdminStructure(false),
                522,
                147,
                164,
                34
            );
            if (player.World.Content.Dragon.generateDungeon)
                AdminButton(
                    GameText.Get("Логово дракона"),
                    player.TeleportToDragon,
                    696,
                    147,
                    166,
                    34
                );
            AdminLabel(
                adminPanel,
                GameText.Get("Странствующий торговец"),
                15,
                ink,
                20,
                187,
                318,
                34
            );
            AdminButton(GameText.Get("Позвать торговца"), player.CallMerchant, 348, 187, 514, 34);
            AdminLabel(adminPanel, GameText.Get("Телепорт по биомам"), 15, ink, 20, 226, 400, 24);
            for (int i = 0; i < biomes.Length; i++)
            {
                var biome = biomes[i];
                AdminButton(
                    GameText.Get(biome.displayName),
                    () =>
                    {
                        if (!player.TeleportToBiome(biome.id))
                            GameText.Set(
                                adminStatus,
                                GameText.Get("Нет безопасной точки в биоме «")
                                    + GameText.Get(biome.displayName)
                                    + "»"
                            );
                    },
                    20 + (i % AdminBiomeColumns) * 170,
                    253 + (i / AdminBiomeColumns) * 38,
                    162,
                    34
                );
            }
            BuildAdminSearch();
            int[] amounts = { 1, 16, ItemDefinition.DefaultMaxStack };
            for (int i = 0; i < amounts.Length; i++)
            {
                int amount = amounts[i];
                quantityButtons[i] = AdminButton(
                    "×" + amount,
                    () =>
                    {
                        adminQuantity = amount;
                        RefreshAdminModes();
                    },
                    658 + i * 69,
                    103 + adminCatalogOffset,
                    65,
                    34
                );
            }

            for (int i = 0; i < AdminPageSize; i++)
            {
                var card = new AdminCard();
                card.Button = AdminButton(
                    "",
                    () => GrantAdminCard(card),
                    20 + (i % 5) * 170,
                    150 + adminCatalogOffset + (i / 5) * 83,
                    162,
                    77
                );
                card.Label = card.Button.GetComponentInChildren<TextMeshProUGUI>();
                card.Label.fontSize = 13;
                Place(
                    card.Label.rectTransform,
                    new Vector2(.5f, 0),
                    new Vector2(0, 3),
                    new Vector2(149, 30)
                );
                card.Icon = Icon(card.Button.transform);
                Place(
                    card.Icon.rectTransform,
                    new Vector2(.5f, 1),
                    new Vector2(0, -6),
                    new Vector2(34, 34)
                );
                adminCards.Add(card);
            }
            adminStatus = AdminLabel(
                adminPanel,
                "",
                14,
                ink,
                20,
                489 + adminCatalogOffset,
                842,
                24
            );
            adminPrevious = AdminButton(
                GameText.Get("Назад"),
                () =>
                {
                    adminPage--;
                    BindAdminCards();
                },
                20,
                519 + adminCatalogOffset,
                100,
                32
            );
            adminNext = AdminButton(
                GameText.Get("Дальше"),
                () =>
                {
                    adminPage++;
                    BindAdminCards();
                },
                246,
                519 + adminCatalogOffset,
                100,
                32
            );
            adminPageText = AdminLabel(
                adminPanel,
                "",
                14,
                ink,
                125,
                519 + adminCatalogOffset,
                116,
                32
            );
            adminPageText.alignment = TextAlignmentOptions.Center;
            adminItems.AddRange(player.World.Content.Items.Values);
            adminItems.Sort(
                (a, b) =>
                    string.Compare(
                        GameText.Get(a.displayName),
                        GameText.Get(b.displayName),
                        StringComparison.CurrentCultureIgnoreCase
                    )
            );
            FilterAdminItems();
            RefreshAdminModes();
            adminRoot.SetActive(false);
        }

        void TeleportToAdminStructure(bool camp)
        {
            if (player.TeleportToStructure(camp))
                player.Notify(
                    camp
                        ? GameText.Get("Вы у входа в лагерь орков")
                        : GameText.Get("Вы у входа в заброшенный дом")
                );
            else
                GameText.Set(
                    adminStatus,
                    camp
                        ? GameText.Get("Не найден безопасный вход в лагерь")
                        : GameText.Get("Не найден безопасный вход к дому")
                );
        }

        void BuildAdminClock()
        {
            AdminLabel(adminPanel, GameText.Get("Время суток"), 16, ink, 20, 106, 130, 25);
            adminTimeSlider = CreateSlider(
                adminPanel,
                GameText.Get("Время суток"),
                155,
                106,
                622,
                0,
                MinutesPerDay - 1
            );
            adminTimeSlider.wholeNumbers = true;
            adminTimeLabel = AdminLabel(adminPanel, "", 16, ink, 789, 106, 73, 25);
            adminTimeLabel.alignment = TextAlignmentOptions.MidlineRight;
            adminTimeSlider.onValueChanged.AddListener(value =>
                player.SetWorldTime(value / MinutesPerDay)
            );
        }

        void UpdateAdminClock()
        {
            if (!adminClock)
                return;
            int minute = Mathf.Min(
                MinutesPerDay - 1,
                Mathf.FloorToInt(adminClock.Phase * MinutesPerDay + .0001f)
            );
            if (minute != displayedMinute)
            {
                displayedMinute = minute;
                GameText.Set(adminTimeLabel, $"{minute / 60:00}:{minute % 60:00}");
            }
            var pointer = Pointer.current;
            bool dragging =
                pointer != null
                && pointer.press.isPressed
                && EventSystem.current
                && EventSystem.current.currentSelectedGameObject == adminTimeSlider.gameObject;
            if (!dragging)
                adminTimeSlider.SetValueWithoutNotify(minute);
        }

        void BuildAdminSearch()
        {
            var search = Frame(adminPanel, art.Slot);
            search.raycastTarget = true;
            Place(
                search.rectTransform,
                new Vector2(0, 1),
                new Vector2(20, -103 - adminCatalogOffset),
                new Vector2(626, 34)
            );
            var viewport = new GameObject(
                "Search Viewport",
                typeof(RectTransform),
                typeof(UnityEngine.UI.RectMask2D)
            );
            viewport.transform.SetParent(search.transform, false);
            var rect = (RectTransform)viewport.transform;
            Stretch(rect, 6);
            var text = Label(rect, "", 16, cream);
            var placeholder = Label(
                rect,
                GameText.Get("Поиск предмета по названию или ID"),
                16,
                new Color32(212, 210, 188, 255)
            );
            foreach (var label in new[] { text, placeholder })
            {
                Stretch(label.rectTransform, 2);
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.alignment = TextAlignmentOptions.MidlineLeft;
            }
            adminSearch = search.gameObject.AddComponent<TMP_InputField>();
            adminSearch.textViewport = rect;
            adminSearch.textComponent = text;
            adminSearch.placeholder = placeholder;
            adminSearch.targetGraphic = search;
            adminSearch.characterLimit = 48;
            adminSearch.onValueChanged.AddListener(_ => FilterAdminItems());
        }

        void RefreshAdminModes()
        {
            GameText.Set(
                adminNoclip,
                player.Noclip ? GameText.Get("Ноуклип  ·  ВКЛ") : GameText.Get("Ноуклип  ·  ВЫКЛ")
            );
            GameText.Set(
                adminBreak,
                player.InstantBreak
                    ? GameText.Get("Быстрое ломание  ·  ВКЛ")
                    : GameText.Get("Быстрое ломание  ·  ВЫКЛ")
            );
            int selected =
                adminQuantity == ItemDefinition.DefaultMaxStack ? 2
                : adminQuantity == 16 ? 1
                : 0;
            for (int i = 0; i < quantityButtons.Length; i++)
                quantityButtons[i].image.color =
                    i == selected ? new Color32(230, 192, 115, 255) : Color.white;
        }

        static string AdminSearchKey(string text) => GameText.SearchKey(text);

        void FilterAdminItems()
        {
            adminResults.Clear();
            string query = AdminSearchKey(adminSearch.text.Trim());
            foreach (var item in adminItems)
                if (
                    AdminSearchKey(GameText.Get(item.displayName)).Contains(query)
                    || AdminSearchKey(item.id).Contains(query)
                )
                    adminResults.Add(item);
            adminPage = 0;
            BindAdminCards();
        }

        void BindAdminCards()
        {
            int pages = Mathf.Max(1, (adminResults.Count + AdminPageSize - 1) / AdminPageSize);
            adminPage = Mathf.Clamp(adminPage, 0, pages - 1);
            adminPrevious.interactable = adminPage > 0;
            adminNext.interactable = adminPage + 1 < pages;
            GameText.Set(
                adminPageText,
                adminResults.Count == 0
                    ? GameText.Get("Нет предметов")
                    : $"{adminPage + 1} / {pages}"
            );
            for (int i = 0; i < adminCards.Count; i++)
            {
                var card = adminCards[i];
                int index = adminPage * AdminPageSize + i;
                card.Item = index < adminResults.Count ? adminResults[index] : null;
                card.Button.gameObject.SetActive(card.Item != null);
                if (card.Item == null)
                    continue;
                GameText.Set(card.Label, GameText.Get(card.Item.displayName));
                card.Icon.uvRect = ItemUV(card.Item.id);
            }
        }

        void GrantAdminCard(AdminCard card)
        {
            if (!player.AdminMenuOpen || !player.CanUseAdmin || card.Item == null)
                return;
            int count = Mathf.Min(adminQuantity, card.Item.maxStack);
            GameText.Set(
                adminStatus,
                player.GrantItem(card.Item.id, count)
                    ? GameText.Format(
                        "Получено: {0} ×{1}",
                        GameText.Get(card.Item.displayName),
                        count
                    )
                    : GameText.Get("В рюкзаке недостаточно места")
            );
        }

        UnityEngine.UI.Button AdminButton(
            string text,
            UnityEngine.Events.UnityAction action,
            float x,
            float y,
            float width,
            float height
        )
        {
            var button = Button(adminPanel, text, action);
            Place(
                (RectTransform)button.transform,
                new Vector2(0, 1),
                new Vector2(x, -y),
                new Vector2(width, height)
            );
            return button;
        }

        TextMeshProUGUI AdminLabel(
            Transform parent,
            string text,
            float size,
            Color color,
            float x,
            float y,
            float width,
            float height
        )
        {
            var label = Label(parent, text, size, color);
            Place(
                label.rectTransform,
                new Vector2(0, 1),
                new Vector2(x, -y),
                new Vector2(width, height)
            );
            return label;
        }
    }
}
