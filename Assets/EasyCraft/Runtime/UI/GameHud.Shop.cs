using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace EasyCraft
{
    public sealed partial class GameHud
    {
        RectTransform offerCard,
            shopPanel,
            shopArt;
        GameObject shopRoot;
        CanvasGroup offerGroup;
        ShopPointer offerPointer;
        TextMeshProUGUI offerTitle,
            offerBuyText,
            shopTitle,
            shopPrice,
            shopStatus,
            shopBuyText;
        Button shopBuy;
        readonly System.Collections.Generic.List<RawImage> offerItems =
            new System.Collections.Generic.List<RawImage>();
        readonly System.Collections.Generic.List<GameObject> shopRewardViews =
            new System.Collections.Generic.List<GameObject>();
        readonly System.Collections.Generic.List<Button> shopTabs =
            new System.Collections.Generic.List<Button>();
        ShopCatalog shopCatalog;
        ShopService shopService;
        int offerIndex,
            shopIndex;
        float offerElapsed,
            offerTransition = -1;
        bool offerHidden;
        Texture2D chestTexture;
        Sprite chestSprite;

        void BuildShop()
        {
            shopCatalog = player.World.Content.Shop;
            if (!shopCatalog.enabled || shopCatalog.packs.Length == 0)
                return;
            var border = Flat(transform, gold);
            border.name = "Pack Offer";
            border.raycastTarget = true;
            offerCard = border.rectTransform;
            Place(offerCard, Vector2.one, new Vector2(-18, -18), new Vector2(430, 110));
            offerGroup = border.gameObject.AddComponent<CanvasGroup>();
            offerPointer = border.gameObject.AddComponent<ShopPointer>();
            var background = Flat(offerCard, new Color32(36, 40, 65, 255));
            Stretch(background.rectTransform, 1);
            var edge = Flat(offerCard, new Color32(69, 76, 105, 255));
            Place(edge.rectTransform, new Vector2(0, 1), new Vector2(2, -2), new Vector2(426, 2));
            shopArt = new GameObject(
                "Pack Illustration",
                typeof(RectTransform)
            ).GetComponent<RectTransform>();
            shopArt.SetParent(offerCard, false);
            Place(shopArt, new Vector2(0, .5f), new Vector2(8, 0), new Vector2(96, 100));
            var glow = Flat(shopArt, new Color32(114, 77, 24, 255));
            Place(glow.rectTransform, new Vector2(.5f, 0), new Vector2(0, 7), new Vector2(74, 51));
            for (int i = 0; i < 3; i++)
            {
                var icon = Icon(shopArt);
                Place(
                    icon.rectTransform,
                    new Vector2(.5f, 1),
                    new Vector2((i - 1) * 21, -6 - Mathf.Abs(i - 1) * 9),
                    new Vector2(43, 43)
                );
                icon.rectTransform.localRotation = Quaternion.Euler(0, 0, (1 - i) * 24);
                offerItems.Add(icon);
            }
            var chest = Flat(shopArt, Color.white);
            chest.sprite = MakeShopChest();
            Place(chest.rectTransform, new Vector2(.5f, 0), new Vector2(0, 2), new Vector2(72, 63));
            offerTitle = Label(offerCard, "", 20, Color.white);
            offerTitle.fontStyle = FontStyles.Bold;
            Place(
                offerTitle.rectTransform,
                new Vector2(0, 1),
                new Vector2(110, -12),
                new Vector2(275, 39)
            );
            offerTitle.textWrappingMode = TextWrappingModes.NoWrap;
            offerTitle.overflowMode = TextOverflowModes.Ellipsis;
            var badge = Flat(offerCard, new Color32(58, 68, 96, 255));
            Place(badge.rectTransform, Vector2.one, new Vector2(-8, -8), new Vector2(22, 22));
            var key = Label(badge.transform, "B", 14, cream);
            key.alignment = TextAlignmentOptions.Center;
            Stretch(key.rectTransform, 0);
            var details = ShopButton(
                offerCard,
                "Подробнее",
                () => OpenShop(offerIndex),
                new Color32(237, 177, 48, 255)
            );
            Place(
                (RectTransform)details.transform,
                new Vector2(0, 0),
                new Vector2(110, 13),
                new Vector2(170, 39)
            );
            offerBuyText = details.GetComponentInChildren<TextMeshProUGUI>();
            var skip = ShopButton(offerCard, "Скрыть", HideOffer, new Color32(184, 64, 70, 255));
            Place(
                (RectTransform)skip.transform,
                new Vector2(1, 0),
                new Vector2(-12, 13),
                new Vector2(128, 39)
            );
            var shade = Flat(transform, new Color(.025f, .035f, .055f, .8f));
            shade.name = "Pack Shop Overlay";
            shade.raycastTarget = true;
            Stretch(shade.rectTransform, 0);
            shopRoot = shade.gameObject;
            shopPanel = Frame(shade.transform, art.DarkPanel).rectTransform;
            Place(shopPanel, Vector2.one * .5f, Vector2.zero, new Vector2(618, 426));
            shopTitle = Label(shopPanel, "", 25, cream);
            shopTitle.fontStyle = FontStyles.Bold;
            Place(
                shopTitle.rectTransform,
                new Vector2(0, 1),
                new Vector2(24, -19),
                new Vector2(530, 39)
            );
            for (int i = 0; i < shopCatalog.packs.Length; i++)
            {
                int index = i;
                var tab = Button(shopPanel, GameText.Get(shopCatalog.packs[i].name), () =>
                    SelectShopPack(index)
                );
                tab.GetComponent<Image>().sprite = null;
                shopTabs.Add(tab);
                float width = 570f / shopCatalog.packs.Length;
                Place(
                    (RectTransform)tab.transform,
                    new Vector2(0, 1),
                    new Vector2(24 + i * width, -72),
                    new Vector2(width - 5, 48)
                );
                var t = tab.GetComponentInChildren<TextMeshProUGUI>();
                t.fontSizeMax = 14;
                t.fontSizeMin = 10;
            }
            shopPrice = Label(shopPanel, "", 21, gold);
            Place(
                shopPrice.rectTransform,
                new Vector2(0, 1),
                new Vector2(24, -277),
                new Vector2(570, 31)
            );
            shopStatus = Label(shopPanel, "", 15, cream);
            Place(
                shopStatus.rectTransform,
                new Vector2(0, 1),
                new Vector2(24, -314),
                new Vector2(570, 45)
            );
            shopBuy = ShopButton(
                shopPanel,
                "",
                () => shopService?.Buy(shopCatalog.packs[shopIndex]),
                new Color32(213, 158, 44, 255)
            );
            Place(
                (RectTransform)shopBuy.transform,
                new Vector2(0, 0),
                new Vector2(24, 22),
                new Vector2(360, 43)
            );
            shopBuyText = shopBuy.GetComponentInChildren<TextMeshProUGUI>();
            var close = Button(shopPanel, GameText.Get("Закрыть"), CloseShop);
            Place(
                (RectTransform)close.transform,
                new Vector2(1, 0),
                new Vector2(-24, 22),
                new Vector2(190, 43)
            );
            shopRoot.SetActive(false);
            RefreshOffer();
        }

        Sprite MakeShopChest()
        {
            // Original pixel chest illustration, generated once and shared by the offer.
            string[] rows =
            {
                "................",
                "..000000000000..",
                ".01111111111110.",
                ".01222222222210.",
                ".01222222222210.",
                ".01111111111110.",
                "..000000000000..",
                "..033333333330..",
                "..034444444430..",
                "..034445544430..",
                "..034445544430..",
                "..034444444430..",
                "..033333333330..",
                "..011111111110..",
                "...00......00...",
                "................",
            };
            Color32[] palette =
            {
                new Color32(33, 24, 30, 255),
                new Color32(239, 176, 48, 255),
                new Color32(106, 69, 30, 255),
                new Color32(157, 92, 28, 255),
                new Color32(216, 143, 35, 255),
                new Color32(255, 226, 116, 255),
            };
            chestTexture = new Texture2D(16, 16, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            var pixels = new Color32[256];
            for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
                pixels[(15 - y) * 16 + x] =
                    rows[y][x] == '.' ? new Color32(0, 0, 0, 0) : palette[rows[y][x] - '0'];
            chestTexture.SetPixels32(pixels);
            chestTexture.Apply(false, true);
            chestSprite = Sprite.Create(
                chestTexture,
                new Rect(0, 0, 16, 16),
                Vector2.one * .5f,
                16
            );
            return chestSprite;
        }

        Button ShopButton(
            Transform parent,
            string title,
            UnityEngine.Events.UnityAction action,
            Color color
        )
        {
            var b = Button(parent, GameText.Get(title), action);
            var image = b.GetComponent<Image>();
            image.sprite = null;
            image.color = color;
            var top = Flat(b.transform, new Color(1, 1, 1, .22f));
            top.rectTransform.anchorMin = new Vector2(0, 1);
            top.rectTransform.anchorMax = Vector2.one;
            top.rectTransform.pivot = new Vector2(.5f, 1);
            top.rectTransform.offsetMin = new Vector2(1, -2);
            top.rectTransform.offsetMax = new Vector2(-1, -1);
            var bottom = Flat(b.transform, new Color(0, 0, 0, .3f));
            bottom.rectTransform.anchorMin = Vector2.zero;
            bottom.rectTransform.anchorMax = Vector2.right;
            bottom.rectTransform.pivot = new Vector2(.5f, 0);
            bottom.rectTransform.offsetMin = new Vector2(0, 0);
            bottom.rectTransform.offsetMax = new Vector2(0, 3);
            return b;
        }

        void RefreshOffer()
        {
            var pack = shopCatalog.packs[offerIndex];
            GameText.Set(offerTitle, pack.name);
            for (int i = 0; i < offerItems.Count; i++)
                offerItems[i].uvRect = ItemUV(
                    pack.rewards[Mathf.Min(i, pack.rewards.Length - 1)].item
                );
            string price = shopService?.Price(pack);
            GameText.UserText(
                offerBuyText,
                string.IsNullOrEmpty(price)
                    ? GameText.Get("Подробнее")
                    : GameText.Get("Набор") + " · " + price
            );
        }

        void HideOffer()
        {
            offerHidden = true;
            offerGroup.alpha = 0;
            offerGroup.blocksRaycasts = false;
        }

        void OpenShop(int index)
        {
            if (!shopRoot)
                return;
            player.SetMenu(false);
            storage?.Close();
            player.ShopOpen = true;
            player.SetMenu(true);
            shopRoot.SetActive(true);
            shopRoot.transform.SetAsLastSibling();
            SelectShopPack(index);
            ShowTooltip(null);
        }

        void CloseShop()
        {
            player.ShopOpen = false;
            player.SetMenu(false);
            if (shopRoot)
                shopRoot.SetActive(false);
        }

        void SelectShopPack(int index)
        {
            shopIndex = index;
            var pack = shopCatalog.packs[index];
            GameText.Set(shopTitle, pack.name);
            foreach (var view in shopRewardViews)
            {
                view.SetActive(false);
                Destroy(view);
            }
            shopRewardViews.Clear();
            for (int i = 0; i < shopTabs.Count; i++)
                shopTabs[i].GetComponent<Image>().color =
                    i == index ? new Color32(121, 91, 41, 255) : new Color32(59, 68, 79, 255);
            float width = 570f / pack.rewards.Length;
            for (int i = 0; i < pack.rewards.Length; i++)
            {
                var reward = pack.rewards[i];
                var root = new GameObject("Pack Reward", typeof(RectTransform));
                root.transform.SetParent(shopPanel, false);
                shopRewardViews.Add(root);
                Place(
                    (RectTransform)root.transform,
                    new Vector2(0, 1),
                    new Vector2(24 + i * width, -141),
                    new Vector2(width - 5, 118)
                );
                var slot = Frame(root.transform, art.Slot);
                Place(
                    slot.rectTransform,
                    new Vector2(.5f, 1),
                    new Vector2(0, 0),
                    new Vector2(66, 66)
                );
                slot.raycastTarget = true;
                var icon = Icon(slot.transform);
                icon.uvRect = ItemUV(reward.item);
                Stretch(icon.rectTransform, 8);
                slot.gameObject.AddComponent<ItemTooltipTrigger>()
                    .Bind(this, () => ItemTooltip(reward.item));
                var name = Label(
                    root.transform,
                    GameText.Get(player.World.Content.Items[reward.item].displayName),
                    13,
                    cream
                );
                name.alignment = TextAlignmentOptions.Top;
                Place(
                    name.rectTransform,
                    new Vector2(0, 1),
                    new Vector2(0, -73),
                    new Vector2(width - 5, 43)
                );
            }
            RefreshShopState();
        }

        void RefreshShopState()
        {
            if (!shopPanel)
                return;
            var pack = shopCatalog.packs[shopIndex];
            string price = shopService?.Price(pack);
            shopPrice.gameObject.SetActive(false);
            string state = shopService?.Status ?? "Подключение магазина…";
            if (
                shopService?.ProductsReady == true
                && !shopService.Busy
                && !player.Inventory.CanAddBundle(pack.rewards)
            )
                state = "Освободите место в инвентаре — набор ожидает выдачи";
            GameText.Set(shopStatus, state);
            shopBuy.interactable = shopService?.CanBuy(pack) == true;
            GameText.UserText(
                shopBuyText,
                shopService?.Busy == true
                    ? GameText.Get("Ожидаем подтверждение покупки…")
                    : GameText.Get("Купить") + (string.IsNullOrEmpty(price) ? "" : " · " + price)
            );
        }

        void UpdateShop()
        {
            if (!offerCard)
                return;
            var service = player.GetComponentInParent<EasyCraftGame>().Shop;
            if (service != shopService)
            {
                if (shopService)
                    shopService.Changed -= ShopChanged;
                shopService = service;
                if (shopService)
                    shopService.Changed += ShopChanged;
                RefreshOffer();
            }
            if (
                !PlayerInput.Mobile
                && Keyboard.current?.bKey.wasPressedThisFrame == true
                && (!player.MenuOpen || player.ShopOpen)
            )
            {
                if (player.ShopOpen)
                    CloseShop();
                else
                    OpenShop(offerIndex);
            }
            bool open = player.ShopOpen && player.MenuOpen;
            if (shopRoot.activeSelf != open)
                shopRoot.SetActive(open);
            bool visible = !player.MenuOpen;
            offerCard.gameObject.SetActive(visible);
            float width = Mathf.Min(430, ((RectTransform)canvas.transform).rect.width - 32);
            float fit = width / 430;
            offerCard.localScale = Vector3.one * fit;
            // Put utility buttons below the full banner including the small scale pulse.
            float top = 28 + 110 * fit;
            settingsButton.anchoredPosition = new Vector2(-18, -top);
            horseButton.anchoredPosition = new Vector2(-18, -top - 60);
            // A locked FPS pointer can leave stale hover state on the banner.
            // Keep the minute timer running in menus too; only a real hover or checkout pauses it.
            if (
                shopService?.Busy != true
                && !(visible && offerPointer.Hovered && Cursor.lockState != CursorLockMode.Locked)
            )
                AdvanceOffer(Mathf.Max(0, Time.unscaledDeltaTime), fit);
            if (open)
            {
                var area = ((RectTransform)canvas.transform).rect;
                shopPanel.localScale =
                    Vector3.one * Mathf.Min(1, (area.width - 24) / 618, (area.height - 24) / 426);
                RefreshShopState();
                return;
            }
        }

        void AdvanceOffer(float dt, float fit)
        {
            offerElapsed += dt;
            if (offerTransition < 0 && offerElapsed >= shopCatalog.rotationSeconds)
            {
                offerTransition = 0;
                offerElapsed = 0;
            }
            if (offerTransition >= 0)
            {
                float previous = offerTransition;
                offerTransition += dt;
                if (previous < .22f && offerTransition >= .22f)
                {
                    offerIndex = (offerIndex + 1) % shopCatalog.packs.Length;
                    offerHidden = false;
                    RefreshOffer();
                }
                offerGroup.alpha = offerHidden
                    ? 0
                    : Mathf.Clamp01(Mathf.Abs(offerTransition - .22f) / .22f);
                offerCard.localScale = Vector3.one * fit * (.96f + .04f * offerGroup.alpha);
                offerGroup.blocksRaycasts = offerGroup.alpha > .9f;
                if (offerTransition >= .44f)
                    offerTransition = -1;
            }
            else
            {
                offerGroup.alpha = offerHidden ? 0 : 1;
                offerGroup.blocksRaycasts = !offerHidden;
                // One short, gentle pulse when a new pack arrives; no continuous flashing.
                float pulse =
                    offerElapsed < 1.1f ? Mathf.Sin(offerElapsed / 1.1f * Mathf.PI) * .025f : 0;
                offerCard.localScale = Vector3.one * fit * (1 + pulse);
            }
        }

        void ShopChanged()
        {
            RefreshOffer();
            RefreshShopState();
        }

        void DisposeShop()
        {
            if (shopService)
                shopService.Changed -= ShopChanged;
            if (chestSprite)
                Destroy(chestSprite);
            if (chestTexture)
                Destroy(chestTexture);
        }
    }
}
