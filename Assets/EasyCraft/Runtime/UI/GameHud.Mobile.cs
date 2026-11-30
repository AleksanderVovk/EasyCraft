using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace EasyCraft
{
    public sealed partial class GameHud
    {
        RectTransform mobileRoot,
            mobileWorld,
            mobileClose,
            hotbarRect;
        int inventoryFinger = int.MinValue;
        Vector2 inventoryTouchStart,
            inventoryTouchPosition;
        float inventoryTouchTime;
        bool inventoryTouchActive,
            inventoryTouchStarted,
            inventoryTouchRight;

        void BuildMobile()
        {
            if (!PlayerInput.Mobile)
                return;
            var root = new GameObject("Mobile Safe Area", typeof(RectTransform));
            root.transform.SetParent(transform, false);
            mobileRoot = (RectTransform)root.transform;
            Stretch(mobileRoot, 0);
            var world = new GameObject("Touch Actions", typeof(RectTransform));
            world.transform.SetParent(root.transform, false);
            mobileWorld = (RectTransform)world.transform;
            Stretch(mobileWorld, 0);
            var stick = Frame(world.transform, art.DarkPanel);
            stick.name = "Movement Joystick";
            stick.raycastTarget = true;
            stick.color = new Color(1, 1, 1, .7f);
            Place(stick.rectTransform, Vector2.zero, new Vector2(26, 124), new Vector2(158, 158));
            stick.gameObject.AddComponent<MobileTouchRegion>().Action = MobileAction.Move;
            var knob = Frame(stick.transform, art.Button);
            Place(knob.rectTransform, Vector2.one * .5f, Vector2.zero, new Vector2(64, 64));
            MobileIcon(knob.transform, "move", 30);
            var jump = TouchAction("Jump", "up", MobileAction.Jump, new Vector2(-22, 106), 76);
            TouchAction("Attack and Mine", "sword", MobileAction.Attack, new Vector2(-22, 286), 76);
            TouchAction("Interact and Use", "hand", MobileAction.Use, new Vector2(-110, 198), 82);
            TouchAction("Dive", "down", MobileAction.Down, new Vector2(-22, 198), 76);
            var run = TouchAction("Sprint", "run", MobileAction.Sprint, new Vector2(68, 294), 70);
            Place(
                (RectTransform)run.transform,
                Vector2.zero,
                new Vector2(68, 294),
                new Vector2(70, 60)
            );
            var exit = TouchAction(
                "Leave Seat",
                "exit",
                MobileAction.Exit,
                new Vector2(-110, 106),
                76
            );
            var inventory = Button(world.transform, "", () => player.SetMenu(true));
            inventory.name = "Touch Inventory";
            Place(
                (RectTransform)inventory.transform,
                new Vector2(.5f, 0),
                new Vector2(0, 94),
                new Vector2(58, 48)
            );
            MobileIcon(inventory.transform, "bag", 30);
            var camera = Button(world.transform, "", player.TogglePerspective);
            camera.name = "Touch Camera";
            Place(
                (RectTransform)camera.transform,
                Vector2.one,
                new Vector2(-84, player.World.Content.Shop.enabled ? -138 : -18),
                new Vector2(54, 54)
            );
            MobileIcon(camera.transform, "camera", 28);
            var close = Button(root.transform, "", () => player.SetMenu(false));
            close.name = "Touch Close Menu";
            mobileClose = (RectTransform)close.transform;
            Place(mobileClose, Vector2.one, new Vector2(-18, -18), new Vector2(60, 54));
            MobileIcon(close.transform, "exit", 30);
            close.gameObject.SetActive(false);
            foreach (var slot in slots)
                if (!slot.Backpack)
                {
                    var region = slot.Rect.gameObject.AddComponent<MobileTouchRegion>();
                    region.Action = MobileAction.Slot;
                    region.Slot = slot.Index;
                }
            gameObject
                .AddComponent<MobileControls>()
                .Initialize(
                    player,
                    mobileRoot,
                    stick.rectTransform,
                    knob.rectTransform,
                    world,
                    close.gameObject,
                    exit.gameObject
                );
            settingsButton.SetParent(mobileRoot, false);
            horseButton.SetParent(mobileRoot, false);
            hotbarRect.SetParent(mobileWorld, false);
            // Remove keyboard badges on touch screens, keeping the original pixel icons.
            foreach (var badge in new[] { settingsButton, horseButton })
                if (badge && badge.childCount >= 3)
                    badge.GetChild(2).gameObject.SetActive(false);
        }

        UnityEngine.UI.Image TouchAction(
            string name,
            string icon,
            MobileAction action,
            Vector2 position,
            float size
        )
        {
            var frame = Frame(mobileWorld, art.Button);
            frame.name = name;
            frame.raycastTarget = true;
            frame.color = new Color(1, 1, 1, .86f);
            Place(frame.rectTransform, Vector2.right, position, new Vector2(size, size));
            frame.gameObject.AddComponent<MobileTouchRegion>().Action = action;
            MobileIcon(frame.transform, icon, size * .48f);
            return frame;
        }

        // Pixel silhouettes use UI quads and the shared white texture: no downloaded art or per-frame textures.
        void MobileIcon(Transform parent, string type, float size)
        {
            string pattern = type switch
            {
                "up" => "0001000/0011100/0111110/1101011/0001000/0001000/0001000",
                "down" => "0001000/0001000/0001000/1101011/0111110/0011100/0001000",
                "move" => "0001000/0011100/0001000/1101011/0001000/0011100/0001000",
                "sword" => "0000011/0000111/0001110/1011100/0111000/0110100/1000000",
                "hand" => "0010100/0010100/1010110/1110110/1111110/0111110/0011100",
                "run" => "0001100/0001100/0010001/0111110/1011000/0010100/0110010",
                "bag" => "0011100/0110110/1100011/1111111/1100011/1100011/1111111",
                "camera" => "0011100/0111110/1100011/1101011/1100011/1111111/0000000",
                _ => "0001000/0011000/0111111/1111111/0111111/0011000/0001000",
            };
            var root = new GameObject("Pixel Icon", typeof(RectTransform));
            root.transform.SetParent(parent, false);
            var rect = (RectTransform)root.transform;
            Place(rect, Vector2.one * .5f, Vector2.zero, new Vector2(size, size));
            var rows = pattern.Split('/');
            float pixel = size / 7;
            for (int y = 0; y < 7; y++)
            for (int x = 0; x < 7; x++)
                if (rows[y][x] == '1')
                {
                    var p = Flat(rect, cream);
                    Place(
                        p.rectTransform,
                        new Vector2(0, 1),
                        new Vector2(x * pixel, -y * pixel),
                        Vector2.one * pixel
                    );
                }
        }

        void UpdateMobileLayout()
        {
            if (!mobileRoot)
                return;
            if (player.MenuOpen)
            {
                if (mobileRoot.GetSiblingIndex() != transform.childCount - 1)
                    mobileRoot.SetAsLastSibling();
                if (mobileClose.GetSiblingIndex() != mobileRoot.childCount - 1)
                    mobileClose.SetAsLastSibling();
            }
            if (hotbarRect)
                hotbarRect.localScale =
                    Vector3.one
                    * Mathf.Min(1, (mobileRoot.rect.width - 32) / hotbarRect.sizeDelta.x);
        }

        void TouchInventoryInput()
        {
            var touches = Touch.activeTouches;
            for (int i = 0; i < touches.Count; i++)
            {
                var t = touches[i];
                if (t.phase == TouchPhase.Began && !inventoryTouchActive)
                    BeginInventoryTouch(t.touchId, t.screenPosition);
                if (inventoryTouchActive && t.touchId == inventoryFinger)
                    AdvanceInventoryTouch(
                        t.screenPosition,
                        t.phase == TouchPhase.Ended,
                        t.phase == TouchPhase.Canceled
                    );
            }
            if (touches.Count == 0 && Mouse.current != null)
            {
                var m = Mouse.current;
                var p = m.position.ReadValue();
                if (m.leftButton.wasPressedThisFrame)
                    BeginInventoryTouch(-1, p);
                if (inventoryTouchActive && inventoryFinger == -1)
                    AdvanceInventoryTouch(p, m.leftButton.wasReleasedThisFrame, false);
            }
        }

        void BeginInventoryTouch(int finger, Vector2 position)
        {
            if (SlotAt(position) < 0 && InsideInventory(position))
                return;
            inventoryFinger = finger;
            inventoryTouchActive = true;
            inventoryTouchStarted = inventoryTouchRight = false;
            inventoryTouchStart = inventoryTouchPosition = position;
            inventoryTouchTime = Time.unscaledTime;
        }

        void AdvanceInventoryTouch(Vector2 position, bool ended, bool canceled)
        {
            inventoryTouchPosition = position;
            if (canceled)
            {
                inventoryTouchActive = false;
                pressedButton = -1;
                dragTargets.Clear();
                return;
            }
            bool moved =
                (position - inventoryTouchStart).sqrMagnitude
                > 64 * canvas.scaleFactor * canvas.scaleFactor;
            bool longPress = Time.unscaledTime - inventoryTouchTime >= .4f;
            if (!inventoryTouchStarted && (ended || moved || longPress))
            {
                inventoryTouchRight = longPress && !moved;
                ProcessInventoryPointer(
                    inventoryTouchStart,
                    !inventoryTouchRight,
                    inventoryTouchRight,
                    false,
                    false
                );
                inventoryTouchStarted = true;
            }
            if (inventoryTouchStarted)
                ProcessInventoryPointer(
                    position,
                    false,
                    false,
                    ended && !inventoryTouchRight,
                    ended && inventoryTouchRight
                );
            if (ended)
                inventoryTouchActive = false;
        }
    }
}
