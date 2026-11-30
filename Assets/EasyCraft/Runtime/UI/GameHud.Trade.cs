using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace EasyCraft
{
    public sealed partial class GameHud
    {
        sealed class TradeCard
        {
            public RecipeDefinition Offer;
            public UnityEngine.UI.Button Button;
            public TextMeshProUGUI Name;
        }

        readonly List<TradeCard> tradeCards = new List<TradeCard>();
        readonly UnityEngine.UI.RawImage[] paymentGhosts = new UnityEngine.UI.RawImage[
            PlayerController.TradePaymentSlots
        ];
        readonly TextMeshProUGUI[] paymentLabels = new TextMeshProUGUI[
            PlayerController.TradePaymentSlots
        ];
        GameObject tradeRoot;
        RectTransform tradePanel;
        UnityEngine.UI.ScrollRect tradeScroll;
        TextMeshProUGUI tradeTitle,
            tradeWallet,
            tradeStatus,
            tradeResultCount;
        UnityEngine.UI.Button tradeOutput;
        UnityEngine.UI.RawImage tradeResultIcon;

        void UpdateTrade()
        {
            bool show =
                player.MenuOpen
                && player.TradingMerchant
                && !player.AdminMenuOpen
                && !player.SettingsOpen;
            if (!show)
            {
                if (TradeOpen)
                {
                    tradeRoot.SetActive(false);
                    notificationStack.GetComponent<Canvas>().enabled = true;
                    ResetTradePointer();
                    Refresh();
                }
                return;
            }
            if (!tradeRoot)
                BuildTrade();
            if (!TradeOpen)
            {
                tradeRoot.SetActive(true);
                notificationStack.GetComponent<Canvas>().enabled = false;
                tradeRoot.transform.SetAsLastSibling();
                ResetTradePointer();
                UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(tradeScroll.content);
                tradeScroll.verticalNormalizedPosition = 1;
                Refresh();
            }
            var bounds = ((RectTransform)canvas.transform).rect;
            float scale = Mathf.Min(
                1,
                (bounds.width - 36) / tradePanel.sizeDelta.x,
                (bounds.height - 36) / tradePanel.sizeDelta.y
            );
            tradePanel.localScale = Vector3.one * Mathf.Max(.1f, scale);
            InventoryInput();
        }

        void ResetTradePointer()
        {
            pressedButton = lastClickSlot = -1;
            dragTargets.Clear();
            ShowTooltip(null);
        }

        void BuildTrade()
        {
            var shade = Flat(transform, new Color(.035f, .05f, .06f, .74f));
            Stretch(shade.rectTransform, 0);
            shade.raycastTarget = true;
            tradeRoot = shade.gameObject;
            tradeRoot.name = "Merchant Trade";
            tradePanel = Frame(shade.transform, art.Panel).rectTransform;
            Place(tradePanel, new Vector2(.5f, .5f), Vector2.zero, new Vector2(864, 544));

            var header = Frame(tradePanel, art.DarkPanel);
            Place(
                header.rectTransform,
                new Vector2(0, 1),
                new Vector2(16, -15),
                new Vector2(832, 58)
            );
            TradeLabel(
                header.transform,
                GameText.Get("СТРАНСТВУЮЩИЙ ТОРГОВЕЦ"),
                22,
                cream,
                15,
                0,
                600,
                58
            ).fontStyle = FontStyles.Bold;
            var close = Button(header.transform, GameText.Get("Закрыть"), () =>
                player.SetMenu(false)
            );
            Place(
                (RectTransform)close.transform,
                new Vector2(0, 1),
                new Vector2(696, -11),
                new Vector2(121, 36)
            );

            TradeLabel(
                tradePanel,
                GameText.Get("ПРЕДЛОЖЕНИЯ"),
                15,
                ink,
                24,
                79,
                292,
                29
            ).fontStyle = FontStyles.Bold;
            BuildTradeOffers();

            var deal = Frame(tradePanel, art.DarkPanel);
            Place(
                deal.rectTransform,
                new Vector2(0, 1),
                new Vector2(336, -93),
                new Vector2(504, 188)
            );
            tradeTitle = TradeLabel(deal.transform, "", 20, cream, 16, 9, 472, 28);
            tradeTitle.fontStyle = FontStyles.Bold;
            TradeLabel(deal.transform, GameText.Get("ВАША ОПЛАТА"), 13, gold, 20, 42, 188, 22);
            TradeLabel(deal.transform, GameText.Get("ВЫ ПОЛУЧАЕТЕ"), 13, gold, 308, 42, 176, 22);
            for (int i = 0; i < PlayerController.TradePaymentSlots; i++)
            {
                var slot = CreateSlot(
                    deal.transform,
                    Inventory.SlotCount + i,
                    true,
                    tradeSlot: true
                );
                Place(slot, new Vector2(0, 1), new Vector2(20 + i * 77, -69), new Vector2(61, 61));
                var ghost = paymentGhosts[i] = Icon(slot);
                Place(
                    ghost.rectTransform,
                    new Vector2(.5f, .5f),
                    Vector2.zero,
                    new Vector2(40, 40)
                );
                ghost.color = new Color(1, 1, 1, .30f);
                paymentLabels[i] = TradeLabel(
                    deal.transform,
                    "",
                    13,
                    cream,
                    20 + i * 77,
                    132,
                    61,
                    21
                );
                paymentLabels[i].alignment = TextAlignmentOptions.Center;
            }
            TradeLabel(deal.transform, "→", 32, gold, 206, 69, 61, 61).alignment =
                TextAlignmentOptions.Center;
            tradeOutput = Button(deal.transform, "", TakeTradeOutput);
            var outputRect = (RectTransform)tradeOutput.transform;
            Place(outputRect, new Vector2(0, 1), new Vector2(308, -67), new Vector2(68, 65));
            tradeResultIcon = Icon(outputRect);
            Place(
                tradeResultIcon.rectTransform,
                new Vector2(.5f, .5f),
                Vector2.zero,
                new Vector2(45, 45)
            );
            tradeResultCount = CountLabel(outputRect);
            outputRect
                .gameObject.AddComponent<ItemTooltipTrigger>()
                .Bind(this, () =>
                    player.TradeOffer == null ? null : ItemTooltip(player.TradeOffer.result)
                );
            tradeStatus = TradeLabel(deal.transform, "", 14, cream, 20, 154, 464, 25);

            TradeLabel(
                tradePanel,
                GameText.Get("ВАШ РЮКЗАК"),
                15,
                ink,
                342,
                290,
                205,
                25
            ).fontStyle = FontStyles.Bold;
            tradeWallet = TradeLabel(tradePanel, "", 14, ink, 556, 290, 278, 25);
            tradeWallet.alignment = TextAlignmentOptions.MidlineRight;
            var grid = StorageGrid(tradePanel, "Trade Backpack", new Vector2(347, -321));
            for (int i = 0; i < Inventory.SlotCount; i++)
                CreateSlot(grid, i < 18 ? i + 9 : i - 18, true, tradeSlot: true);
            tradeRoot.SetActive(false);
        }

        void BuildTradeOffers()
        {
            var list = Frame(tradePanel, art.DarkPanel);
            Place(
                list.rectTransform,
                new Vector2(0, 1),
                new Vector2(24, -112),
                new Vector2(294, 397)
            );
            tradeScroll = list.gameObject.AddComponent<UnityEngine.UI.ScrollRect>();
            tradeScroll.horizontal = false;
            tradeScroll.movementType = UnityEngine.UI.ScrollRect.MovementType.Clamped;
            tradeScroll.scrollSensitivity = 35;
            var viewport = Flat(list.transform, new Color32(38, 47, 42, 255));
            Stretch(viewport.rectTransform, 7);
            viewport.rectTransform.offsetMax = new Vector2(-22, -7);
            viewport.raycastTarget = true;
            viewport.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            tradeScroll.viewport = viewport.rectTransform;
            var content = new GameObject(
                "Offers",
                typeof(RectTransform)
            ).GetComponent<RectTransform>();
            content.SetParent(viewport.transform, false);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(.5f, 1);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;
            var layout = content.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            layout.padding = new RectOffset(3, 3, 3, 3);
            layout.spacing = 5;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            var fitter = content.gameObject.AddComponent<UnityEngine.UI.ContentSizeFitter>();
            fitter.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;
            tradeScroll.content = content;
            tradeScroll.verticalScrollbar = BuildTradeScrollbar(list.transform);
            foreach (var offer in player.World.Content.Trades)
                BuildTradeCard(content, offer);
        }

        UnityEngine.UI.Scrollbar BuildTradeScrollbar(Transform parent)
        {
            var rail = Flat(parent, new Color32(75, 86, 74, 255));
            Place(rail.rectTransform, new Vector2(1, 1), new Vector2(-7, -7), new Vector2(11, 383));
            rail.raycastTarget = true;
            var area = new GameObject(
                "Scrollbar area",
                typeof(RectTransform)
            ).GetComponent<RectTransform>();
            area.SetParent(rail.transform, false);
            Stretch(area, 1);
            var handle = Flat(area, new Color32(208, 175, 104, 255));
            Stretch(handle.rectTransform, 0);
            handle.raycastTarget = true;
            var scrollbar = rail.gameObject.AddComponent<UnityEngine.UI.Scrollbar>();
            scrollbar.targetGraphic = handle;
            scrollbar.handleRect = handle.rectTransform;
            scrollbar.direction = UnityEngine.UI.Scrollbar.Direction.BottomToTop;
            return scrollbar;
        }

        void BuildTradeCard(Transform content, RecipeDefinition offer)
        {
            var button = Button(content, "", () => SelectTradeOffer(offer));
            button.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().preferredHeight = 69;
            var row = button.transform;
            string title =
                offer.result == "trade_coin"
                    ? ItemName(offer.ingredients[0].item)
                    : ItemName(offer.result);
            var name = TradeLabel(row, title, 14, cream, 11, 3, 230, 24);
            name.fontStyle = FontStyles.Bold;
            for (int i = 0; i < offer.ingredients.Length; i++)
            {
                var input = offer.ingredients[i];
                TradeCardItem(row, input.item, input.count, 11 + i * 57, () =>
                    TradeInputTooltip(input)
                );
            }
            TradeLabel(row, "→", 20, gold, 128, 28, 30, 32).alignment = TextAlignmentOptions.Center;
            TradeCardItem(row, offer.result, offer.count, 178, () => ItemTooltip(offer.result));
            tradeCards.Add(
                new TradeCard
                {
                    Offer = offer,
                    Button = button,
                    Name = name,
                }
            );
        }

        void TradeCardItem(
            Transform row,
            string id,
            int count,
            float x,
            System.Func<string> tooltip
        )
        {
            var icon = Icon(row);
            Place(icon.rectTransform, new Vector2(0, 1), new Vector2(x, -29), new Vector2(28, 28));
            icon.uvRect = ItemUV(id);
            icon.raycastTarget = true;
            icon.gameObject.AddComponent<ItemTooltipTrigger>().Bind(this, tooltip);
            TradeLabel(row, "×" + count, 12, cream, x + 30, 29, 31, 28);
        }

        string TradeSlotTooltip(int slot)
        {
            int i = slot - Inventory.SlotCount;
            var offer = player.TradeOffer;
            return offer != null && i >= 0 && i < offer.ingredients.Length
                ? TradeInputTooltip(offer.ingredients[i])
                : null;
        }

        string TradeInputTooltip(Ingredient input)
        {
            string name = ItemName(input.item);
            foreach (var alternative in input.alternatives)
                name += " / " + ItemName(alternative);
            return GameText.Format("{0}\nНужно: {1}", name, input.count);
        }

        TextMeshProUGUI TradeLabel(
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
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            Place(
                label.rectTransform,
                new Vector2(0, 1),
                new Vector2(x, -y),
                new Vector2(width, height)
            );
            return label;
        }

        void RefreshTrade()
        {
            if (!TradeOpen)
                return;
            var offer = player.TradeOffer;
            GameText.Set(
                tradeWallet,
                GameText.Get("Монеты в рюкзаке  ·  ") + player.Inventory.Count("trade_coin")
            );
            foreach (var card in tradeCards)
            {
                bool selected = card.Offer == offer;
                card.Button.targetGraphic.color = selected
                    ? new Color32(211, 186, 120, 255)
                    : Color.white;
                card.Name.color = selected ? gold : cream;
            }
            for (int i = 0; i < paymentGhosts.Length; i++)
            {
                var input =
                    offer != null && i < offer.ingredients.Length ? offer.ingredients[i] : null;
                var stack = player.TradeInventory.Slots[Inventory.SlotCount + i];
                paymentGhosts[i].enabled = input != null && stack.Empty;
                if (input != null)
                    paymentGhosts[i].uvRect = ItemUV(input.item);
                GameText.Set(
                    paymentLabels[i],
                    input == null ? "—" : $"{stack.count} / {input.count}"
                );
                bool filled =
                    input != null && input.Accepts(stack.item) && stack.count >= input.count;
                paymentLabels[i].color = filled ? gold : cream;
            }
            GameText.Set(
                tradeTitle,
                offer == null ? GameText.Get("Обмен") : ItemName(offer.result)
            );
            bool ready =
                player.CanTradeWith(player.TradingMerchant)
                && player.TradeInventory.CanTakeTrade(offer);
            tradeOutput.interactable = ready;
            tradeResultIcon.enabled = offer != null;
            tradeResultIcon.color = ready ? Color.white : new Color(1, 1, 1, .43f);
            if (offer != null)
                tradeResultIcon.uvRect = ItemUV(offer.result);
            GameText.Set(tradeResultCount, offer == null ? "" : offer.count.ToString());
            GameText.Set(tradeStatus, "");
        }

        void SelectTradeOffer(RecipeDefinition offer)
        {
            ResetTradePointer();
            bool selected = player.SelectTrade(offer);
            Refresh();
            if (!selected)
                GameText.Set(tradeStatus, GameText.Get("Рюкзак заполнен"));
        }

        void TakeTradeOutput()
        {
            if (!player.Trade())
                return;
            audioService.Play("craft");
            GameText.Set(
                tradeStatus,
                GameText.Get("Получено: ") + ItemName(player.TradeOffer.result)
            );
        }
    }
}
