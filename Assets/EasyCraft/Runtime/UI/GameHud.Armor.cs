using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace EasyCraft
{
    public sealed partial class GameHud
    {
        const int ArmorPreviewLayer = 28;
        static readonly string[] ArmorLabels = { "Шлем", "Нагрудник", "Поножи", "Ботинки" };
        static readonly string[] ArmorIcons =
        {
            "wood_helmet",
            "wood_chestplate",
            "wood_leggings",
            "wood_boots",
        };
        readonly UnityEngine.UI.RawImage[] armorHudIcons = new UnityEngine.UI.RawImage[
            ArmorEquipment.Count
        ];
        Inventory armorView;
        TextMeshProUGUI armorHudValue,
            armorPanelValue;
        UnityEngine.UI.RawImage previewImage;
        GameObject armorPreviewRoot;
        Camera armorCamera;
        RenderTexture armorTexture;
        ExplorerAvatar armorAvatar;
        UniversalRenderPipeline.SingleCameraRequest armorRender;
        bool armorPreviewDirty;
        int ArmorStart => player.Inventory.Slots.Length;

        void BuildArmorHud()
        {
            var panel = Frame(transform, art.DarkPanel);
            panel.name = "Armor status";
            Place(
                panel.rectTransform,
                new Vector2(.5f, 0),
                new Vector2(155, 89),
                new Vector2(158, 28)
            );
            for (int slot = 0; slot < ArmorEquipment.Count; slot++)
            {
                var icon = Icon(panel.transform);
                Place(
                    icon.rectTransform,
                    new Vector2(0, .5f),
                    new Vector2(9 + slot * 24, 0),
                    new Vector2(21, 21)
                );
                armorHudIcons[slot] = icon;
            }
            armorHudValue = Label(panel.transform, "", 13, cream);
            armorHudValue.fontStyle = FontStyles.Bold;
            armorHudValue.alignment = TextAlignmentOptions.Center;
            Place(
                armorHudValue.rectTransform,
                new Vector2(1, .5f),
                new Vector2(-6, 0),
                new Vector2(43, 24)
            );
        }

        void BuildArmorPanel(Transform parent)
        {
            var portrait = Frame(parent, art.DarkPanel);
            portrait.name = "Equipped player preview";
            Place(
                portrait.rectTransform,
                new Vector2(0, 1),
                new Vector2(26, -62),
                new Vector2(206, 175)
            );
            var portraitObject = new GameObject("Armor portrait", typeof(RectTransform));
            portraitObject.transform.SetParent(portrait.transform, false);
            previewImage = portraitObject.AddComponent<UnityEngine.UI.RawImage>();
            previewImage.raycastTarget = false;
            previewImage.color = new Color32(43, 61, 62, 255);
            Stretch(previewImage.rectTransform, 5);

            var heading = Label(parent, GameText.Get("СНАРЯЖЕНИЕ"), 14, ink);
            heading.fontStyle = FontStyles.Bold;
            Place(
                heading.rectTransform,
                new Vector2(0, 1),
                new Vector2(246, -60),
                new Vector2(172, 21)
            );
            armorPanelValue = Label(parent, "", 13, ink);
            armorPanelValue.alignment = TextAlignmentOptions.MidlineRight;
            Place(
                armorPanelValue.rectTransform,
                new Vector2(0, 1),
                new Vector2(416, -60),
                new Vector2(161, 21)
            );

            for (int i = 0; i < ArmorEquipment.Count; i++)
            {
                int x = 246 + (i % 2) * 166,
                    y = 92 + (i / 2) * 68;
                var cell = CreateSlot(parent, ArmorStart + i, true);
                cell.name = "Armor slot " + ArmorLabels[i];
                Place(cell, new Vector2(0, 1), new Vector2(x, -y), new Vector2(53, 53));
                var caption = Label(parent, ArmorLabels[i], 14, ink);
                caption.alignment = TextAlignmentOptions.MidlineLeft;
                Place(
                    caption.rectTransform,
                    new Vector2(0, 1),
                    new Vector2(x + 60, -y - 6),
                    new Vector2(105, 41)
                );
            }
        }

        int TalismanStart => ArmorStart + ArmorEquipment.Count;

        void BuildTalismanSlots(Transform parent)
        {
            var title = Label(parent, GameText.Get("ТАЛИСМАНЫ"), 14, ink);
            title.fontStyle = FontStyles.Bold;
            Place(
                title.rectTransform,
                new Vector2(0, 1),
                new Vector2(26, -467),
                new Vector2(133, 22)
            );
            for (int i = 0; i < ArmorEquipment.TalismanCount; i++)
            {
                var slot = CreateSlot(parent, TalismanStart + i, true);
                slot.name = "Talisman slot " + (i + 1);
                Place(
                    slot,
                    new Vector2(0, 1),
                    new Vector2(165 + 58 * i, -454),
                    new Vector2(51, 51)
                );
            }
        }

        bool IsArmorSlot(int index, bool storageSlot) =>
            !storageSlot && index >= ArmorStart && index < TalismanStart;

        string EmptyArmorTip(int index, bool storageSlot) =>
            IsArmorSlot(index, storageSlot) ? GameText.Get(ArmorLabels[index - ArmorStart])
            : !storageSlot && index >= TalismanStart ? GameText.Get("Слот талисмана")
            : null;

        void SetArmorIcon(UnityEngine.UI.RawImage icon, int slot, string id, float emptyAlpha)
        {
            bool empty = string.IsNullOrEmpty(id);
            if (empty)
                id = ArmorIcons[slot];
            icon.enabled = player.World.Content.Items.ContainsKey(id);
            if (!icon.enabled)
                return;
            icon.uvRect = ItemUV(id);
            icon.color = empty ? new Color(.68f, .72f, .67f, emptyAlpha) : Color.white;
        }

        void RefreshSlotIcon(SlotView view, ItemStack stack)
        {
            if (IsArmorSlot(view.Index, view.StorageView))
                SetArmorIcon(view.Icon, view.Index - ArmorStart, stack.item, .48f);
            else
            {
                view.Icon.enabled = !stack.Empty;
                if (!stack.Empty)
                    view.Icon.uvRect = ItemUV(stack.item);
            }
        }

        void RefreshArmor()
        {
            var armor = player.Armor;
            for (int i = 0; i < ArmorEquipment.Count; i++)
                SetArmorIcon(armorHudIcons[i], i, armor.Items[i], .44f);
            string value = (armor.Protection * 100).ToString("0.#") + "%";
            GameText.Set(armorHudValue, value);
            GameText.Set(armorPanelValue, GameText.Get("Защита  ") + value);
            foreach (var view in slots)
                if (!view.TradeView && IsArmorSlot(view.Index, view.StorageView))
                    RefreshSlotIcon(view, armor.Inventory.Slots[view.Index - ArmorStart]);
            if (
                armorAvatar
                && (armorAvatar.SetArmor(armor.Items) | armorAvatar.SetTalismans(armor.Talismans))
            )
                armorPreviewDirty = true;
        }

        void QuickMoveSlot(Inventory view, int slot)
        {
            if (view != armorView || slot >= ArmorStart)
            {
                view.QuickMove(slot);
                return;
            }
            var stack = view.Slots[slot];
            if (stack.Empty)
                return;
            var item = player.World.Content.Items[stack.item];
            if (!string.IsNullOrEmpty(item.talisman))
            {
                for (int i = TalismanStart; i < view.Slots.Length; i++)
                    if (view.Slots[i].Empty)
                    {
                        view.QuickMove(slot);
                        return;
                    }
                player.Inventory.QuickMove(slot);
                return;
            }
            int target = ArmorEquipment.Slot(item.armorSlot);
            if (target >= 0 && player.Armor.Inventory.Slots[target].Empty)
                view.QuickMove(slot);
            else
                player.Inventory.QuickMove(slot);
        }

        void UpdateArmorPreview(bool visible)
        {
            if (visible && !armorPreviewRoot)
                CreateArmorPreview();
            if (armorPreviewRoot && armorPreviewRoot.activeSelf != visible)
                armorPreviewRoot.SetActive(visible);
            if (!visible || armorRender == null || (!armorPreviewDirty && armorTexture.IsCreated()))
                return;
            RenderPipeline.SubmitRenderRequest(armorCamera, armorRender);
            armorPreviewDirty = false;
        }

        void CreateArmorPreview()
        {
            armorPreviewRoot = new GameObject("Inventory Armor Preview");
            armorPreviewRoot.transform.SetParent(
                player.GetComponentInParent<EasyCraftGame>().transform,
                false
            );
            // Keep the portrait in a small render target, isolated from the world and hand cameras.
            armorPreviewRoot.transform.localPosition = Vector3.up * 256;
            player.View.cullingMask &= ~(1 << ArmorPreviewLayer);
            armorTexture = new RenderTexture(196, 165, 16, RenderTextureFormat.ARGB32)
            {
                name = "Equipped player portrait",
                filterMode = FilterMode.Bilinear,
                antiAliasing = 1,
                useMipMap = false,
            };
            previewImage.texture = armorTexture;
            previewImage.color = Color.white;
            var model = new GameObject("Portrait Explorer");
            model.layer = ArmorPreviewLayer;
            model.transform.SetParent(armorPreviewRoot.transform, false);
            model.transform.localRotation = Quaternion.Euler(0, 24, 0);
            armorAvatar = model.AddComponent<ExplorerAvatar>();
            armorAvatar.Initialize(player.World, previewLighting: true);
            armorAvatar.SetArmor(player.Armor.Items);
            armorAvatar.SetTalismans(player.Armor.Talismans);

            var cameraObject = new GameObject("Portrait Camera");
            cameraObject.transform.SetParent(armorPreviewRoot.transform, false);
            cameraObject.transform.localPosition = new Vector3(0, 1.19f, 3.75f);
            cameraObject.transform.localRotation = Quaternion.LookRotation(
                new Vector3(0, 1.075f, 0) - cameraObject.transform.localPosition
            );
            armorCamera = cameraObject.AddComponent<Camera>();
            armorCamera.cullingMask = 1 << ArmorPreviewLayer;
            armorCamera.clearFlags = CameraClearFlags.SolidColor;
            armorCamera.backgroundColor = new Color32(43, 61, 62, 255);
            armorCamera.orthographic = true;
            armorCamera.orthographicSize = 1.20f;
            armorCamera.nearClipPlane = .1f;
            armorCamera.farClipPlane = 9;
            armorCamera.depth = -20;
            armorCamera.allowHDR = false;
            armorCamera.allowMSAA = false;
            var request = new UniversalRenderPipeline.SingleCameraRequest
            {
                destination = armorTexture,
            };
            if (RenderPipeline.SupportsRenderRequest(armorCamera, request))
            {
                armorRender = request;
                armorCamera.enabled = false;
                armorPreviewDirty = true;
            }
            else
                armorCamera.targetTexture = armorTexture;
            var data = armorCamera.GetUniversalAdditionalCameraData();
            data.renderShadows = false;
            data.renderPostProcessing = false;
            data.requiresColorOption = CameraOverrideOption.Off;
            data.requiresDepthOption = CameraOverrideOption.Off;
        }

        void DisposeArmorPreview()
        {
            if (armorCamera)
                armorCamera.targetTexture = null;
            if (armorPreviewRoot)
                Destroy(armorPreviewRoot);
            if (armorTexture)
            {
                armorTexture.Release();
                Destroy(armorTexture);
            }
        }
    }
}
