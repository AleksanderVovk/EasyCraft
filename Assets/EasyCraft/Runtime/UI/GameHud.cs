using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

namespace EasyCraft
{
    public sealed partial class GameHud : MonoBehaviour
    {
        sealed class SlotView
        {
            public int Index;
            public UnityEngine.UI.Image Selection,
                Meter;
            public UnityEngine.UI.RawImage Icon;
            public TextMeshProUGUI Count;
            public RectTransform Rect;
            public bool Backpack;
            public bool StorageView;
            public bool TradeView;
        }

        readonly Color ink = new Color32(43, 47, 42, 255),
            cream = new Color32(243, 230, 196, 255),
            gold = new Color32(235, 191, 91, 255);
        PlayerController player;
        SoundService audioService;
        Canvas canvas;
        TMP_FontAsset font;
        PixelUiArt art;
        GameObject inventoryRoot,
            tooltipRoot,
            targetRoot;
        TextMeshProUGUI status,
            target,
            tooltipText,
            heldName;
        OneBlockMode oneBlockMode;
        UnityEngine.UI.Image progress;
        readonly List<SlotView> slots = new List<SlotView>();
        bool wasOpen;
        CraftingPanel crafting;
        RectTransform inventoryPanel;
        GameObject cursorRoot;
        UnityEngine.UI.RawImage cursorIcon;
        UnityEngine.UI.Image cursorMeter;
        TextMeshProUGUI cursorCount;
        readonly List<int> dragTargets = new List<int>();
        int pressedSlot = -1,
            pressedButton = -1,
            lastClickSlot = -1;
        bool pickedOnPress,
            dragging,
            quickMoved;
        float lastClickTime = -1;
        Vector2 pressPosition;
        string lastHeld;
        float heldUntil;
        StorageService storage;
        Inventory storageView,
            linkedStorage;
        RectTransform storagePanel,
            storageGrid,
            storagePlayerGrid;
        TextMeshProUGUI storageTitle,
            storagePlayerTitle;
        GameObject furnaceDecor;
        UnityEngine.UI.Image smeltFill,
            burnFill;
        TextMeshProUGUI furnaceInfo;
        Inventory CurrentInventory => TradeOpen ? player.TradeInventory : storageView ?? armorView;
        bool TradeOpen => tradeRoot && tradeRoot.activeSelf;

        public void Initialize(PlayerController player)
        {
            this.player = player;
            oneBlockMode = player
                .GetComponentInParent<EasyCraftGame>()
                .GetComponent<OneBlockMode>();
            audioService = player.GetComponentInParent<EasyCraftGame>().Audio;
            storage = player.GetComponentInParent<EasyCraftGame>().Storage;
            art = new PixelUiArt();
            font = Resources.Load<TMP_FontAsset>("EasyCraftFont") ?? TMP_Settings.defaultFontAsset;
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = gameObject.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = .5f;
            gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            if (!FindFirstObjectByType<EventSystem>())
            {
                var es = new GameObject("EventSystem");
                es.transform.SetParent(transform);
                es.AddComponent<EventSystem>();
                es.AddComponent<InputSystemUIInputModule>();
            }
            armorView = player.Inventory.OpenWindow(player.Armor.Inventory);
            player.Armor.Inventory.Changed += RefreshArmor;
            BuildWaterHud();
            BuildFireHud();
            BuildHud();
            BuildInventory();
            BuildTooltip();
            BuildCursor();
            BuildSettings();
            BuildHorseHud();
            BuildNotifications();
            player.Inventory.Changed += Refresh;
            Refresh();
            RefreshArmor();
            GameText.Changed += RefreshLanguage;
            BuildMobile();
            BuildShop();
        }

        void BuildHud()
        {
            var banner = Frame(transform, art.DarkPanel);
            Place(
                banner.rectTransform,
                new Vector2(0, 1),
                new Vector2(18, -18),
                new Vector2(285, 60)
            );
            var brand = Label(banner.transform, "EASYCRAFT", 17, cream);
            Place(
                brand.rectTransform,
                new Vector2(0, 1),
                new Vector2(12, -8),
                new Vector2(260, 23)
            );
            brand.fontStyle = FontStyles.Bold;
            status = Label(banner.transform, "", 12, new Color32(174, 190, 164, 255));
            Place(
                status.rectTransform,
                new Vector2(0, 1),
                new Vector2(12, -32),
                new Vector2(260, 18)
            );
            var crosshair = Label(transform, "+", 25, Color.white);
            crosshair.alignment = TextAlignmentOptions.Center;
            Place(
                crosshair.rectTransform,
                new Vector2(.5f, .5f),
                Vector2.zero,
                new Vector2(25, 30)
            );
            var targetFrame = Frame(transform, art.DarkPanel);
            targetRoot = targetFrame.gameObject;
            Place(
                targetFrame.rectTransform,
                new Vector2(.5f, 1),
                new Vector2(0, -22),
                new Vector2(310, 52)
            );
            target = Label(targetFrame.transform, "", 16, cream);
            target.alignment = TextAlignmentOptions.Center;
            Place(
                target.rectTransform,
                new Vector2(.5f, 1),
                new Vector2(0, -8),
                new Vector2(288, 25)
            );
            var track = Flat(targetFrame.transform, new Color32(22, 28, 28, 255));
            Place(track.rectTransform, new Vector2(.5f, 0), new Vector2(0, 9), new Vector2(270, 4));
            progress = Flat(track.transform, gold);
            Stretch(progress.rectTransform, 0);
            var hotbar = Frame(transform, art.DarkPanel);
            Place(
                hotbar.rectTransform,
                new Vector2(.5f, 0),
                new Vector2(0, 18),
                new Vector2(592, 66)
            );
            hotbarRect = hotbar.rectTransform;
            var layout = hotbar.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            layout.padding = new RectOffset(7, 7, 7, 7);
            layout.spacing = 4;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            for (int i = 0; i < 9; i++)
                CreateSlot(hotbar.transform, i);
            BuildHealth();
            heldName = Label(transform, "", 16, cream);
            heldName.alignment = TextAlignmentOptions.Center;
            Place(
                heldName.rectTransform,
                new Vector2(.5f, 0),
                new Vector2(0, 124),
                new Vector2(600, 25)
            );
        }

        void BuildInventory()
        {
            var shade = Flat(transform, new Color(0.04f, .055f, .07f, .68f));
            Stretch(shade.rectTransform, 0);
            shade.raycastTarget = true;
            inventoryRoot = shade.gameObject;
            var panel = Frame(shade.transform, art.Panel);
            inventoryPanel = panel.rectTransform;
            Place(panel.rectTransform, new Vector2(.5f, .5f), Vector2.zero, new Vector2(1240, 672));
            var title = Label(panel.transform, GameText.Get("ИНВЕНТАРЬ"), 23, ink);
            title.fontStyle = FontStyles.Bold;
            Place(
                title.rectTransform,
                new Vector2(0, 1),
                new Vector2(26, -22),
                new Vector2(540, 34)
            );
            BuildArmorPanel(panel.transform);
            BuildTalismanSlots(panel.transform);
            var inventoryCaption = Label(
                panel.transform,
                GameText.Get("РЮКЗАК  /  27 СЛОТОВ"),
                13,
                ink
            );
            Place(
                inventoryCaption.rectTransform,
                new Vector2(0, 1),
                new Vector2(26, -244),
                new Vector2(540, 22)
            );
            var grid = new GameObject("Inventory Slots", typeof(RectTransform));
            grid.transform.SetParent(panel.transform, false);
            Place(
                (RectTransform)grid.transform,
                new Vector2(0, 1),
                new Vector2(26, -270),
                new Vector2(550, 180)
            );
            var gridLayout = grid.AddComponent<UnityEngine.UI.GridLayoutGroup>();
            gridLayout.cellSize = new Vector2(56, 56);
            gridLayout.spacing = new Vector2(5, 6);
            gridLayout.constraint = UnityEngine.UI.GridLayoutGroup.Constraint.FixedColumnCount;
            gridLayout.constraintCount = 9;
            for (int i = 0; i < 27; i++)
                CreateSlot(grid.transform, i < 18 ? i + 9 : i - 18, true);
            var craftRoot = new GameObject("Crafting Browser", typeof(RectTransform));
            craftRoot.transform.SetParent(panel.transform, false);
            Place(
                (RectTransform)craftRoot.transform,
                new Vector2(0, 1),
                new Vector2(610, -22),
                new Vector2(604, 622)
            );
            crafting = craftRoot.AddComponent<CraftingPanel>();
            crafting.Initialize(this, player, font, art, audioService);
            var save = Button(panel.transform, GameText.Get("Сохранить мир"), () =>
                player.GetComponentInParent<EasyCraftGame>().Save()
            );
            Place(
                save.GetComponent<RectTransform>(),
                new Vector2(0, 0),
                new Vector2(26, 24),
                new Vector2(240, 40)
            );
            if (player.GetComponentInParent<EasyCraftGame>().Online)
            {
                GameText.Set(
                    save.GetComponentInChildren<TextMeshProUGUI>(),
                    GameText.Get("Покинуть комнату")
                );
                save.onClick.RemoveAllListeners();
                save.onClick.AddListener(() =>
                    player
                        .GetComponentInParent<EasyCraftGame>()
                        .GetComponent<SessionMenu>()
                        .LeaveRoom()
                );
            }
            else
            {
                var mainMenu = Button(panel.transform, GameText.Get("Главное меню"), () =>
                {
                    player.GetComponentInParent<EasyCraftGame>().Save();
                    UnityEngine.SceneManagement.SceneManager.LoadScene(
                        UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex
                    );
                });
                Place(
                    mainMenu.GetComponent<RectTransform>(),
                    new Vector2(0, 0),
                    new Vector2(282, 24),
                    new Vector2(220, 40)
                );
            }
            var resume = Button(panel.transform, GameText.Get("Вернуться в мир"), () =>
                player.SetMenu(false)
            );
            Place(
                resume.GetComponent<RectTransform>(),
                new Vector2(0, 0),
                new Vector2(26, 76),
                new Vector2(540, 40)
            );
            inventoryRoot.SetActive(false);
        }

        void RefreshRecipes()
        {
            crafting?.Refresh();
        }

        RectTransform CreateSlot(
            Transform parent,
            int index,
            bool backpack = false,
            bool storageSlot = false,
            bool tradeSlot = false
        )
        {
            var frame = Frame(parent, art.Slot);
            frame.raycastTarget = true;
            frame.gameObject.name = "Slot " + index;
            var selection = Flat(frame.transform, gold);
            Stretch(selection.rectTransform, 2);
            selection.gameObject.SetActive(false);
            var inner = Frame(selection.transform, art.Slot);
            Stretch(inner.rectTransform, 2);
            var icon = Icon(frame.transform);
            Place(icon.rectTransform, new Vector2(.5f, .5f), Vector2.zero, new Vector2(40, 40));
            var count = CountLabel(frame.transform);
            var view = new SlotView
            {
                Index = index,
                Selection = selection,
                Icon = icon,
                Count = count,
                Rect = frame.rectTransform,
                Backpack = backpack,
                StorageView = storageSlot,
                TradeView = tradeSlot,
            };
            frame
                .gameObject.AddComponent<ItemTooltipTrigger>()
                .Bind(this, () =>
                {
                    var stack = SlotStack(view);
                    return stack.Empty
                        ? tradeSlot
                            ? TradeSlotTooltip(index)
                            : EmptyArmorTip(index, storageSlot)
                        : ItemTooltip(stack.item, stack.meter, stack.fishWeightGrams);
                });
            slots.Add(view);
            return frame.rectTransform;
        }

        ItemStack SlotStack(SlotView view) =>
            view.TradeView ? player.TradeInventory.Slots[view.Index]
            : view.StorageView ? storageView.Slots[view.Index]
            : armorView.Slots[view.Index];

        internal string ItemTooltip(string id, int meter = 0, int fishWeightGrams = 0)
        {
            var content = player.World.Content;
            var item = content.Items[id];
            string description =
                item.weightedFish && fishWeightGrams > 0
                    ? player
                        .GetComponentInParent<EasyCraftGame>()
                        .Fishing.DisplayName(id, fishWeightGrams)
                    : GameText.Get(item.displayName);
            if (!string.IsNullOrEmpty(GameText.Get(item.talismanHint)))
                description += "\n" + GameText.Get(item.talismanHint);
            if (item.meterCapacity > 0)
                description +=
                    $"\n{(string.IsNullOrEmpty(GameText.Get(item.meterLabel)) ? GameText.Get("Состояние") : GameText.Get(item.meterLabel))}  {item.MeterValue(meter)} / {item.meterCapacity}";
            if (item.weightedFish && fishWeightGrams > 0)
                description +=
                    "\n<color=#F4CD7B>"
                    + GameText.Get("Вес")
                    + ": "
                    + FishingSystem.WeightText(fishWeightGrams)
                    + "</color>";
            if (item.weightedFish && fishWeightGrams > 0)
            {
                var fishing = player.GetComponentInParent<EasyCraftGame>().Fishing;
                if (fishing.Record(id) > 0)
                    description +=
                        "\n"
                        + GameText.Format(
                            "Рекорд: {0}",
                            FishingSystem.WeightText(fishing.Record(id))
                        );
            }
            if (item.armorProtection > 0)
                description += GameText.Format(
                    "\nСнижение урона: {0:0.#}%",
                    item.armorProtection * 100
                );
            float fuel = FurnaceState.Fuel(content.Furnaces, id);
            if (fuel > 0)
                description += GameText.Format(
                    "\nТопливо: {0:0.#} с · {1:0.#} плавок по 10 с",
                    fuel,
                    fuel / 10
                );
            foreach (string key in item.enchantments)
            {
                var enchantment = content.Enchantments[key];
                description += GameText.Format(
                    "\n<color={0}>{1}</color> · {2:P0} · {3:0.##}–{4:0.##} с",
                    enchantment.color,
                    GameText.Get(enchantment.displayName),
                    enchantment.chance,
                    enchantment.minSeconds,
                    enchantment.maxSeconds
                );
            }
            return description;
        }

        RectTransform StorageGrid(Transform parent, string name, Vector2 position)
        {
            var grid = new GameObject(name, typeof(RectTransform));
            grid.transform.SetParent(parent, false);
            var rect = (RectTransform)grid.transform;
            Place(rect, new Vector2(0, 1), position, new Vector2(480, 162));
            var layout = grid.AddComponent<UnityEngine.UI.GridLayoutGroup>();
            layout.cellSize = new Vector2(48, 48);
            layout.spacing = new Vector2(6, 6);
            layout.constraint = UnityEngine.UI.GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = 9;
            return rect;
        }

        void BuildStorage()
        {
            var frame = Frame(inventoryRoot.transform, art.Panel);
            frame.gameObject.name = "Storage Window";
            storagePanel = frame.rectTransform;
            Place(storagePanel, new Vector2(.5f, .5f), Vector2.zero, new Vector2(536, 474));
            storageTitle = Label(frame.transform, "", 21, ink);
            storageTitle.fontStyle = FontStyles.Bold;
            Place(
                storageTitle.rectTransform,
                new Vector2(0, 1),
                new Vector2(28, -20),
                new Vector2(480, 30)
            );
            storageGrid = StorageGrid(frame.transform, "Crate Slots", new Vector2(28, -60));
            for (int i = 0; i < 54; i++)
                CreateSlot(storageGrid, Inventory.SlotCount + i, true, true);
            storagePlayerTitle = Label(frame.transform, GameText.Get("ИНВЕНТАРЬ"), 15, ink);
            storagePlayerGrid = StorageGrid(frame.transform, "Player Slots", new Vector2(28, -260));
            for (int i = 0; i < 27; i++)
                CreateSlot(storagePlayerGrid, i < 18 ? i + 9 : i - 18, true, true);
            BuildFurnaceDecor();
            frame.gameObject.SetActive(false);
        }

        void SyncStorage()
        {
            var next = player.MenuOpen ? storage?.OpenInventory : null;
            if (next == linkedStorage)
                return;
            if (linkedStorage != null)
                linkedStorage.Changed -= Refresh;
            storageView?.CloseWindow();
            storageView = null;
            linkedStorage = next;
            pressedButton = -1;
            lastClickSlot = -1;
            dragTargets.Clear();
            ShowTooltip(null);
            if (next != null)
            {
                storageView = player.Inventory.OpenWindow(next);
                next.Changed += Refresh;
                if (!storagePanel)
                    BuildStorage();
                bool furnace = storage.IsFurnace(storage.OpenCell);
                bool trap = player
                    .World.Content.Block(player.World.Sample(storage.OpenCell))
                    .IsFishTrap;
                int rows = Mathf.CeilToInt(next.Slots.Length / 9f);
                float h = furnace ? 220 : rows * 54;
                storagePanel.sizeDelta = new Vector2(536, h + 338);
                Place(
                    storageGrid,
                    new Vector2(0, 1),
                    new Vector2(trap ? 109 : 28, -60),
                    new Vector2(trap ? 318 : 480, h)
                );
                storageGrid.GetComponent<UnityEngine.UI.GridLayoutGroup>().constraintCount = trap
                    ? 6
                    : 9;
                Place(
                    storagePlayerTitle.rectTransform,
                    new Vector2(0, 1),
                    new Vector2(28, -h - 76),
                    new Vector2(480, 24)
                );
                Place(
                    storagePlayerGrid,
                    new Vector2(0, 1),
                    new Vector2(28, -h - 108),
                    new Vector2(480, 162)
                );
                GameText.Set(
                    storageTitle,
                    furnace ? storage.OpenName.ToUpperInvariant() : storage.OpenName
                );
                storageGrid.GetComponent<UnityEngine.UI.GridLayoutGroup>().enabled = !furnace;
                furnaceDecor.SetActive(furnace);
                foreach (var slot in slots)
                    if (slot.StorageView)
                        slot.Rect.gameObject.SetActive(
                            slot.Index < Inventory.SlotCount + next.Slots.Length
                        );
                if (furnace)
                    foreach (var slot in slots)
                        if (
                            slot.StorageView
                            && slot.Index >= Inventory.SlotCount
                            && slot.Index < Inventory.SlotCount + 3
                        )
                        {
                            int i = slot.Index - Inventory.SlotCount;
                            Place(
                                slot.Rect,
                                new Vector2(0, 1),
                                i == 0 ? new Vector2(102, -22)
                                    : i == 1 ? new Vector2(102, -132)
                                    : new Vector2(310, -77),
                                new Vector2(58, 58)
                            );
                        }
            }
            inventoryPanel.gameObject.SetActive(next == null);
            if (storagePanel)
                storagePanel.gameObject.SetActive(next != null);
            Refresh();
        }

        void BuildFurnaceDecor()
        {
            furnaceDecor = new GameObject("Smelting indicators", typeof(RectTransform));
            furnaceDecor.transform.SetParent(storageGrid, false);
            Stretch((RectTransform)furnaceDecor.transform, 0);
            string[] names =
            {
                GameText.Get("СЫРЬЁ"),
                GameText.Get("ТОПЛИВО"),
                GameText.Get("РЕЗУЛЬТАТ"),
            };
            Vector2[] p = { new Vector2(84, 1), new Vector2(82, -195), new Vector2(284, -51) };
            for (int i = 0; i < 3; i++)
            {
                var t = Label(furnaceDecor.transform, names[i], 13, ink);
                Place(t.rectTransform, new Vector2(0, 1), p[i], new Vector2(120, 22));
                t.alignment = TextAlignmentOptions.Center;
            }
            var arrow = Flat(furnaceDecor.transform, new Color32(75, 79, 68, 255));
            Place(
                arrow.rectTransform,
                new Vector2(0, 1),
                new Vector2(194, -94),
                new Vector2(90, 20)
            );
            smeltFill = Flat(arrow.transform, gold);
            smeltFill.rectTransform.anchorMin = Vector2.zero;
            smeltFill.rectTransform.anchorMax = Vector2.zero;
            smeltFill.rectTransform.offsetMin = smeltFill.rectTransform.offsetMax = Vector2.zero;
            var flame = Flat(furnaceDecor.transform, new Color32(75, 54, 43, 255));
            Place(
                flame.rectTransform,
                new Vector2(0, 1),
                new Vector2(119, -87),
                new Vector2(24, 34)
            );
            flame.sprite = art.Flame;
            burnFill = Flat(flame.transform, Color.white);
            Stretch(burnFill.rectTransform, 0);
            burnFill.sprite = art.Flame;
            burnFill.type = UnityEngine.UI.Image.Type.Filled;
            burnFill.fillMethod = UnityEngine.UI.Image.FillMethod.Vertical;
            burnFill.fillOrigin = 0;
            furnaceInfo = Label(furnaceDecor.transform, "", 13, ink);
            Place(
                furnaceInfo.rectTransform,
                new Vector2(0, 1),
                new Vector2(190, -142),
                new Vector2(265, 70)
            );
            furnaceDecor.SetActive(false);
        }

        void RefreshFurnace()
        {
            if (storageView == null || !storage.IsFurnace(storage.OpenCell))
                return;
            var state = storage.Furnace(storage.OpenCell);
            var input = linkedStorage.Slots[0];
            var fuel = linkedStorage.Slots[1];
            var recipe = input.Empty
                ? null
                : FurnaceState.Recipe(player.World.Content.Furnaces, input.item);
            smeltFill.rectTransform.anchorMax = new Vector2(
                recipe == null ? 0 : Mathf.Clamp01(state.progress / recipe.seconds),
                1
            );
            burnFill.fillAmount =
                state.totalBurn > 0 ? Mathf.Clamp01(state.burn / state.totalBurn) : 0;
            float duration = fuel.Empty
                ? 0
                : FurnaceState.Fuel(player.World.Content.Furnaces, fuel.item);
            GameText.Set(
                furnaceInfo,
                GameText.Format("Жар: {0:0.#} с", state.burn)
                    + (
                        recipe == null
                            ? GameText.Get("\nНет сырья")
                            : GameText.Format(
                                "\n{0:0.#} / {1:0.#} с",
                                state.progress,
                                recipe.seconds
                            )
                    )
                    + (duration > 0 ? GameText.Format("\n{0:0.#} с на топливо", duration) : "")
            );
        }

        void BuildCursor()
        {
            var root = new GameObject("Cursor Stack", typeof(RectTransform));
            root.transform.SetParent(transform, false);
            cursorRoot = root;
            Place(
                (RectTransform)root.transform,
                new Vector2(.5f, .5f),
                Vector2.zero,
                new Vector2(48, 48)
            );
            cursorIcon = Icon(root.transform);
            Stretch(cursorIcon.rectTransform, 4);
            cursorCount = CountLabel(root.transform);
            root.AddComponent<CanvasGroup>().blocksRaycasts = false;
            root.SetActive(false);
        }

        int SlotAt(Vector2 position)
        {
            foreach (var slot in slots)
                if (
                    slot.Backpack
                    && slot.Rect.gameObject.activeInHierarchy
                    && slot.TradeView == TradeOpen
                    && slot.StorageView == (!TradeOpen && storageView != null)
                    && RectTransformUtility.RectangleContainsScreenPoint(slot.Rect, position, null)
                )
                    return slot.Index;
            return -1;
        }

        bool InsideInventory(Vector2 position) =>
            offerCard
                && offerCard.gameObject.activeInHierarchy
                && RectTransformUtility.RectangleContainsScreenPoint(offerCard, position, null)
            || shopRoot
                && shopRoot.activeSelf
                && RectTransformUtility.RectangleContainsScreenPoint(shopPanel, position, null)
            || RectTransformUtility.RectangleContainsScreenPoint(
                TradeOpen ? tradePanel
                    : storageView != null ? storagePanel
                    : inventoryPanel,
                position,
                null
            )
            || settingsButton
                && settingsButton.gameObject.activeInHierarchy
                && RectTransformUtility.RectangleContainsScreenPoint(settingsButton, position, null)
            || horseButton
                && horseButton.gameObject.activeInHierarchy
                && RectTransformUtility.RectangleContainsScreenPoint(horseButton, position, null);

        bool DropCursor(bool one)
        {
            var stack = player.Inventory.Cursor;
            if (stack.Empty)
                return true;
            int count = one ? 1 : stack.count;
            if (
                !player
                    .GetComponentInParent<EasyCraftGame>()
                    .Drops.Throw(stack.item, count, stack.meter, stack.fishWeightGrams)
            )
                return false;
            string name = ItemName(stack.item);
            player.Inventory.RemoveCursor(count);
            player.Notify(GameText.Get("Выброшено: ") + name + " ×" + count);
            return true;
        }

        void InventoryInput()
        {
            if (PlayerInput.Mobile)
            {
                TouchInventoryInput();
                return;
            }
            var mouse = Mouse.current;
            if (mouse == null)
                return;
            ProcessInventoryPointer(
                mouse.position.ReadValue(),
                mouse.leftButton.wasPressedThisFrame,
                mouse.rightButton.wasPressedThisFrame,
                mouse.leftButton.wasReleasedThisFrame,
                mouse.rightButton.wasReleasedThisFrame
            );
        }

        void ProcessInventoryPointer(
            Vector2 position,
            bool leftDown,
            bool rightDown,
            bool leftUp,
            bool rightUp
        )
        {
            int slot = SlotAt(position);
            var inventory = CurrentInventory;
            if (pressedButton < 0 && (leftDown || rightDown))
            {
                if (slot < 0 && InsideInventory(position))
                    return;
                pressedButton = leftDown ? 0 : 1;
                pressedSlot = slot;
                pressPosition = position;
                dragging = false;
                pickedOnPress = false;
                quickMoved = false;
                dragTargets.Clear();
                ShowTooltip(null);
                bool shift = PlayerInput.Held(Key.LeftShift) || PlayerInput.Held(Key.RightShift);
                if (slot >= 0 && shift)
                {
                    QuickMoveSlot(inventory, slot);
                    quickMoved = true;
                }
                else if (slot >= 0 && inventory.Cursor.Empty)
                {
                    inventory.Click(slot, pressedButton == 1);
                    pickedOnPress = !inventory.Cursor.Empty;
                }
                else if (
                    slot >= 0
                    && pressedButton == 0
                    && slot == lastClickSlot
                    && Time.unscaledTime - lastClickTime < .28f
                )
                {
                    inventory.Collect();
                    quickMoved = true;
                    lastClickSlot = -1;
                }
                if (slot >= 0)
                    audioService.Play("click");
            }
            if (pressedButton >= 0)
            {
                if (
                    (position - pressPosition).sqrMagnitude
                    > 36 * canvas.scaleFactor * canvas.scaleFactor
                )
                    dragging = true;
                if (dragging && !quickMoved && !inventory.Cursor.Empty)
                {
                    if (
                        !pickedOnPress
                        && inventory.CanDistribute(pressedSlot)
                        && !dragTargets.Contains(pressedSlot)
                    )
                        dragTargets.Add(pressedSlot);
                    if (
                        slot >= 0
                        && (slot != pressedSlot || !pickedOnPress)
                        && inventory.CanDistribute(slot)
                        && !dragTargets.Contains(slot)
                    )
                        dragTargets.Add(slot);
                }
                bool released = pressedButton == 0 ? leftUp : rightUp;
                if (released)
                {
                    if (!quickMoved)
                    {
                        if (!InsideInventory(position))
                        {
                            if (!TradeOpen)
                                DropCursor(pressedButton == 1);
                        }
                        else if (dragging && dragTargets.Count > 0)
                        {
                            if (pickedOnPress && pressedButton == 0 && dragTargets.Count == 1)
                                inventory.Click(dragTargets[0]);
                            else
                                inventory.Distribute(dragTargets, pressedButton == 1);
                        }
                        else if (slot >= 0 && (!pickedOnPress || slot != pressedSlot))
                            inventory.Click(slot, pressedButton == 1);
                        if (slot >= 0 && !dragging && pressedButton == 0)
                        {
                            lastClickSlot = slot;
                            lastClickTime = Time.unscaledTime;
                        }
                    }
                    pressedButton = -1;
                    dragTargets.Clear();
                    Refresh();
                }
            }
            bool carrying = !inventory.Cursor.Empty;
            cursorRoot.SetActive(carrying);
            if (carrying)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    (RectTransform)canvas.transform,
                    position,
                    null,
                    out var local
                );
                ((RectTransform)cursorRoot.transform).anchoredPosition = local;
                cursorRoot.transform.SetAsLastSibling();
            }
        }

        void RefreshItemMeter(ref UnityEngine.UI.Image fill, RectTransform slot, ItemStack stack)
        {
            if (
                stack.Empty
                || !player.World.Content.Items.TryGetValue(stack.item, out var item)
                || item.meterCapacity <= 0
            )
            {
                if (fill)
                    fill.transform.parent.gameObject.SetActive(false);
                return;
            }
            if (!fill)
            {
                var track = Flat(slot, new Color32(19, 25, 27, 245));
                track.gameObject.name = "Item Meter";
                track.rectTransform.anchorMin = Vector2.zero;
                track.rectTransform.anchorMax = Vector2.right;
                track.rectTransform.offsetMin = new Vector2(6, 4);
                track.rectTransform.offsetMax = new Vector2(-6, 9);
                fill = Flat(track.transform, Color.white);
                fill.rectTransform.offsetMin = Vector2.zero;
                fill.rectTransform.offsetMax = Vector2.zero;
            }
            fill.transform.parent.gameObject.SetActive(true);
            int current = item.MeterValue(stack.meter);
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = new Vector2((float)current / item.meterCapacity, 1);
            fill.rectTransform.offsetMin = new Vector2(1, 1);
            fill.rectTransform.offsetMax = new Vector2(-1, -1);
            fill.enabled = current > 0;
            float color =
                current == item.meterCapacity
                    ? 1
                    : Mathf.InverseLerp(1, item.meterCapacity, current);
            var low = new Color32(232, 69, 55, 255);
            var middle = new Color32(247, 191, 62, 255);
            var high = new Color32(87, 217, 110, 255);
            fill.color =
                color < .5f
                    ? Color.Lerp(low, middle, color * 2)
                    : Color.Lerp(middle, high, (color - .5f) * 2);
        }

        void Refresh()
        {
            if (!player)
                return;
            storageView?.SyncWindow();
            armorView.SyncWindow();
            foreach (var slot in slots)
            {
                if (
                    slot.TradeView && !TradeOpen
                    || slot.StorageView
                        && (storageView == null || slot.Index >= storageView.Slots.Length)
                )
                    continue;
                var stack = SlotStack(slot);
                if (slot.TradeView)
                {
                    slot.Icon.enabled = !stack.Empty;
                    if (!stack.Empty)
                    {
                        slot.Icon.uvRect = ItemUV(stack.item);
                        slot.Icon.color = Color.white;
                    }
                }
                else
                    RefreshSlotIcon(slot, stack);
                RefreshItemMeter(ref slot.Meter, slot.Rect, stack);
                GameText.Set(
                    slot.Count,
                    stack.Empty || stack.count == 1 ? "" : stack.count.ToString()
                );
            }
            RefreshRecipes();
            RefreshTrade();
            if (cursorIcon)
            {
                var carried = player.Inventory.Cursor;
                cursorRoot.SetActive(
                    player.MenuOpen
                        && !player.AdminMenuOpen
                        && !player.SettingsOpen
                        && !carried.Empty
                );
                if (!carried.Empty)
                    cursorIcon.uvRect = ItemUV(carried.item);
                RefreshItemMeter(ref cursorMeter, (RectTransform)cursorRoot.transform, carried);
                GameText.Set(
                    cursorCount,
                    carried.Empty || carried.count == 1 ? "" : carried.count.ToString()
                );
            }
        }

        void BuildTooltip()
        {
            var frame = Frame(transform, art.DarkPanel);
            tooltipRoot = frame.gameObject;
            Place(frame.rectTransform, new Vector2(.5f, .5f), Vector2.zero, new Vector2(310, 78));
            frame.rectTransform.pivot = new Vector2(0, 1);
            tooltipText = Label(frame.transform, "", 16, cream);
            Stretch(tooltipText.rectTransform, 12);
            tooltipRoot.SetActive(false);
        }

        public void ShowTooltip(string text)
        {
            if (!tooltipRoot || !player || player.Inventory == null)
                return;
            bool show =
                player.MenuOpen && player.Inventory.Cursor.Empty && !string.IsNullOrEmpty(text);
            tooltipRoot.SetActive(show);
            if (show)
            {
                GameText.Set(tooltipText, text);
                var panel = (RectTransform)tooltipRoot.transform;
                var size = panel.sizeDelta;
                size.y = Mathf.Max(78, tooltipText.GetPreferredValues(text, size.x - 24, 0).y + 24);
                panel.sizeDelta = size;
                tooltipRoot.transform.SetAsLastSibling();
            }
        }

        string ItemName(string id) => GameText.Get(player.World.Content.Items[id].displayName);

        Rect ItemUV(string id) =>
            AtlasBuilder.UV(player.World.Content.Atlas, player.World.Content.Items[id].tile);

        void Update()
        {
            if (!player)
                return;
            UpdateMobileLayout();
            SyncStorage();
            RefreshFurnace();
            bool inventoryOpen =
                player.MenuOpen
                && !player.AdminMenuOpen
                && !player.SettingsOpen
                && !player.TradingMerchant
                && !player.ShopOpen;
            if (wasOpen != inventoryOpen)
            {
                wasOpen = inventoryOpen;
                inventoryRoot.SetActive(wasOpen);
                pressedButton = -1;
                inventoryTouchActive = false;
                dragTargets.Clear();
                ShowTooltip(null);
                if (!wasOpen)
                {
                    armorView.ReturnCursor(ArmorStart);
                    if (!DropCursor(false))
                        player.SetMenu(true);
                    cursorRoot.SetActive(false);
                }
                if (wasOpen)
                    Refresh();
            }
            if (inventoryOpen)
            {
                var area = ((RectTransform)canvas.transform).rect;
                float fit = Mathf.Min(
                    1,
                    (area.width - 48) / inventoryPanel.sizeDelta.x,
                    (area.height - 48) / inventoryPanel.sizeDelta.y
                );
                inventoryPanel.localScale = Vector3.one * Mathf.Max(.1f, fit);
                if (storageView != null)
                    storagePanel.localScale =
                        Vector3.one
                        * Mathf.Max(
                            .1f,
                            Mathf.Min(
                                1,
                                (area.width - 48) / storagePanel.sizeDelta.x,
                                (area.height - 48) / storagePanel.sizeDelta.y
                            )
                        );
                InventoryInput();
            }
            UpdateArmorPreview(inventoryOpen && storageView == null);
            UpdateAdmin();
            UpdateSettings();
            UpdateShop();
            UpdateTrade();
            Vector3 p = player.transform.position;
            if (!oneBlockMode && player.World.Generator.IsOneBlock)
                oneBlockMode = player.GetComponentInParent<OneBlockMode>();
            GameText.Set(
                status,
                (
                    oneBlockMode
                        ? GameText.Get(oneBlockMode.PhaseName) + " · " + oneBlockMode.Mined
                        : GameText.Get(
                            player
                                .World.Generator.Biome(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.z))
                                .displayName
                        )
                )
                    + $"  ·  {Mathf.FloorToInt(p.x)}, {Mathf.FloorToInt(p.y)}, {Mathf.FloorToInt(p.z)}"
            );
            targetRoot.SetActive(!player.MenuOpen && !string.IsNullOrEmpty(player.TargetName));
            GameText.UserText(target, player.TargetName);
            progress.rectTransform.anchorMax = new Vector2(player.MiningProgress, 1);
            UpdateNotifications(Time.unscaledTime);
            UpdateHealth();
            UpdateWaterHud();
            UpdateFireHud();
            UpdateDragonHud();
            UpdateFishingHud();
            string current = player.HeldItem?.id ?? "";
            if (current != lastHeld)
            {
                lastHeld = current;
                heldUntil = Time.unscaledTime + 2;
            }
            GameText.Set(
                heldName,
                Time.unscaledTime < heldUntil ? player.HeldItem?.displayName ?? "" : ""
            );
            foreach (var slot in slots)
            {
                bool distributing =
                    slot.Backpack
                    && slot.TradeView == TradeOpen
                    && slot.StorageView == (!TradeOpen && storageView != null)
                    && dragTargets.Contains(slot.Index);
                slot.Selection.gameObject.SetActive(
                    distributing || slot.Index == player.SelectedSlot
                );
                slot.Selection.color = distributing ? new Color32(139, 196, 149, 255) : gold;
            }
            if (tooltipRoot.activeSelf && Mouse.current != null)
            {
                var rect = (RectTransform)canvas.transform;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    rect,
                    Mouse.current.position.ReadValue(),
                    null,
                    out var local
                );
                local += new Vector2(18, -18);
                local.x = Mathf.Clamp(
                    local.x,
                    -rect.rect.width * .5f + 8,
                    rect.rect.width * .5f - 318
                );
                var tooltipRect = (RectTransform)tooltipRoot.transform;
                local.y = Mathf.Clamp(
                    local.y,
                    -rect.rect.height * .5f + tooltipRect.sizeDelta.y + 8,
                    rect.rect.height * .5f - 8
                );
                ((RectTransform)tooltipRoot.transform).anchoredPosition = local;
            }
        }

        TextMeshProUGUI Label(Transform parent, string text, float size, Color color)
        {
            var obj = new GameObject("Label", typeof(RectTransform));
            obj.transform.SetParent(parent, false);
            var label = obj.AddComponent<TextMeshProUGUI>();
            label.font = font;
            GameText.Set(label, text);
            label.fontSize = size;
            label.enableAutoSizing = true;
            label.fontSizeMin = Mathf.Max(8, size * .68f);
            label.fontSizeMax = size;
            label.color = color;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.Normal;
            return label;
        }

        TextMeshProUGUI CountLabel(Transform parent)
        {
            var count = Label(parent, "", 15, Color.white);
            count.fontStyle = FontStyles.Bold;
            count.alignment = TextAlignmentOptions.BottomRight;
            Stretch(count.rectTransform, 3);
            return count;
        }

        UnityEngine.UI.RawImage Icon(Transform parent)
        {
            var obj = new GameObject("Item Icon", typeof(RectTransform));
            obj.transform.SetParent(parent, false);
            var image = obj.AddComponent<UnityEngine.UI.RawImage>();
            image.texture = player.World.AtlasTexture;
            image.raycastTarget = false;
            return image;
        }

        UnityEngine.UI.Image Flat(Transform parent, Color color)
        {
            var obj = new GameObject("Panel", typeof(RectTransform));
            obj.transform.SetParent(parent, false);
            var image = obj.AddComponent<UnityEngine.UI.Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        UnityEngine.UI.Image Frame(Transform parent, Sprite sprite)
        {
            var image = Flat(parent, Color.white);
            image.sprite = sprite;
            image.type = UnityEngine.UI.Image.Type.Sliced;
            return image;
        }

        UnityEngine.UI.Button Button(
            Transform parent,
            string caption,
            UnityEngine.Events.UnityAction action
        )
        {
            var image = Frame(parent, art.Button);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() =>
            {
                audioService.Play("click");
                action();
            });
            var label = Label(image.transform, caption, 16, cream);
            label.alignment = TextAlignmentOptions.Center;
            label.fontStyle = FontStyles.Bold;
            Stretch(label.rectTransform, 6);
            return button;
        }

        static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        static void Stretch(RectTransform rect, float padding)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.one * padding;
            rect.offsetMax = Vector2.one * -padding;
        }

        void OnApplicationFocus(bool focus)
        {
            if (focus || !player)
                return;
            pressedButton = -1;
            inventoryTouchActive = false;
            dragTargets.Clear();
            ShowTooltip(null);
        }

        void RefreshLanguage()
        {
            Refresh();
            RefreshArmor();
            ShowTooltip(null);
            if (offerCard)
            {
                RefreshOffer();
                if (player.ShopOpen)
                    SelectShopPack(shopIndex);
            }
            if (adminRoot)
            {
                FilterAdminItems();
                RefreshAdminModes();
                displayedWeather = (WeatherMode)(-1);
            }
            if (storageView != null)
                GameText.Set(storageTitle, storage.OpenName);
        }

        void OnDestroy()
        {
            DisposeShop();
            GameText.Changed -= RefreshLanguage;
            SaveSettings();
            if (linkedStorage != null)
                linkedStorage.Changed -= Refresh;
            storageView?.CloseWindow();
            armorView?.CloseWindow();
            DisposeArmorPreview();
            if (waterMaterial)
                Destroy(waterMaterial);
            if (player)
            {
                player.NotificationRaised -= ShowNotification;
                player.HealthChanged -= OnHealthChanged;
                if (player.Inventory != null)
                    player.Inventory.Changed -= Refresh;
                if (player.Armor != null)
                    player.Armor.Inventory.Changed -= RefreshArmor;
            }
            art?.Dispose();
        }
    }
}
