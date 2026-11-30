using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace EasyCraft
{
    /// <summary>Ten independent fingers, cached UI hit testing on touch-down, no world raycasts here.</summary>
    [DefaultExecutionOrder(-200)]
    public sealed class MobileControls : MonoBehaviour
    {
        sealed class Contact
        {
            internal MobileAction Action;
            internal Vector2 Origin,
                Previous;
            internal float Started;
            internal bool Dragged;
        }

        readonly Dictionary<int, Contact> contacts = new Dictionary<int, Contact>(12);
        readonly List<RaycastResult> hits = new List<RaycastResult>(24);
        PointerEventData pointer;
        EventSystem pointerSystem;
        PlayerController player;
        RectTransform safeArea,
            joystick,
            knob;
        GameObject worldButtons,
            closeButton,
            exitButton;
        bool enabledTouches,
            wasMenu;
        Rect lastSafe;
        int lastWidth,
            lastHeight;

        internal void Initialize(
            PlayerController player,
            RectTransform safeArea,
            RectTransform joystick,
            RectTransform knob,
            GameObject worldButtons,
            GameObject closeButton,
            GameObject exitButton
        )
        {
            this.player = player;
            this.safeArea = safeArea;
            this.joystick = joystick;
            this.knob = knob;
            this.worldButtons = worldButtons;
            this.closeButton = closeButton;
            this.exitButton = exitButton;
            exitButton.SetActive(player.IsRiding || player.IsSeated);
            EnhancedTouchSupport.Enable();
            enabledTouches = true;
            UpdateSafeArea();
        }

        void UpdateSafeArea()
        {
            var area = Screen.safeArea;
            if (Screen.width == 0 || Screen.height == 0)
                return;
            if (area == lastSafe && lastWidth == Screen.width && lastHeight == Screen.height)
                return;
            lastSafe = area;
            lastWidth = Screen.width;
            lastHeight = Screen.height;
            safeArea.anchorMin = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
            safeArea.anchorMax = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
            safeArea.offsetMin = safeArea.offsetMax = Vector2.zero;
        }

        void Update()
        {
            MobileInput.BeginFrame();
            if (!player)
                return;
            UpdateSafeArea();
            bool menu = player.MenuOpen;
            worldButtons.SetActive(!menu);
            closeButton.SetActive(menu);
            if (menu && closeButton.transform.GetSiblingIndex() != safeArea.childCount - 1)
                closeButton.transform.SetAsLastSibling();
            exitButton.SetActive(!menu && (player.IsRiding || player.IsSeated));
            if (menu != wasMenu)
            {
                contacts.Clear();
                wasMenu = menu;
            }
            knob.anchoredPosition = Vector2.zero;
            if (menu || player.Stunned)
            {
                contacts.Clear();
                return;
            }
            var touches = Touch.activeTouches;
            for (int i = 0; i < touches.Count; i++)
            {
                var touch = touches[i];
                ProcessPointer(touch.touchId, touch.screenPosition, touch.phase);
            }
            // Test phone mode with a mouse in the Editor, without synthetic touch devices.
            if (touches.Count == 0 && Mouse.current != null)
            {
                var mouse = Mouse.current;
                var phase =
                    mouse.leftButton.wasPressedThisFrame ? TouchPhase.Began
                    : mouse.leftButton.wasReleasedThisFrame ? TouchPhase.Ended
                    : TouchPhase.Moved;
                if (mouse.leftButton.isPressed || mouse.leftButton.wasReleasedThisFrame)
                    ProcessPointer(-1, mouse.position.ReadValue(), phase);
            }
            if (MobileInput.UseHeld)
            {
                MobileInput.Aim = false;
                MobileInput.Mine = false;
                MobileInput.Attack = false;
            }
        }

        internal void ProcessPointer(int id, Vector2 position, TouchPhase phase)
        {
            bool began = phase == TouchPhase.Began;
            bool ended = phase == TouchPhase.Ended || phase == TouchPhase.Canceled;
            if (began)
            {
                var region = RegionAt(position, out bool ui);
                var action =
                    region ? region.Action
                    : ui ? MobileAction.Ignore
                    : MobileAction.Look;
                if (action == MobileAction.Move)
                    foreach (var existing in contacts.Values)
                        if (existing.Action == MobileAction.Move)
                        {
                            action = MobileAction.Ignore;
                            break;
                        }
                if (action == MobileAction.Look)
                    foreach (var existing in contacts.Values)
                        if (existing.Action == MobileAction.Look)
                        {
                            action = MobileAction.Ignore;
                            break;
                        }
                contacts[id] = new Contact
                {
                    Action = action,
                    Origin = position,
                    Previous = position,
                    Started = Time.unscaledTime,
                };
                if (action == MobileAction.Slot)
                    player.Select(region.Slot);
            }
            if (!contacts.TryGetValue(id, out var contact))
                return;
            var delta = position - contact.Previous;
            contact.Previous = position;
            float scale = 720f / Mathf.Max(1, Screen.height);
            if ((position - contact.Origin).sqrMagnitude * scale * scale > 144)
                contact.Dragged = true;
            bool held = !ended;
            switch (contact.Action)
            {
                case MobileAction.Move:
                    if (held)
                    {
                        RectTransformUtility.ScreenPointToLocalPointInRectangle(
                            joystick,
                            position,
                            null,
                            out var local
                        );
                        var raw = Vector2.ClampMagnitude(
                            (local - joystick.rect.center) / (joystick.rect.width * .38f),
                            1
                        );
                        float dead = InputDeviceProfile.Settings.joystickDeadZone;
                        MobileInput.Move =
                            raw.magnitude <= dead
                                ? Vector2.zero
                                : raw.normalized * Mathf.InverseLerp(dead, 1, raw.magnitude);
                        knob.anchoredPosition = raw * joystick.rect.width * .28f;
                    }
                    break;
                case MobileAction.Look:
                    if (contact.Dragged && held)
                        MobileInput.Look +=
                            delta * scale * InputDeviceProfile.Settings.lookSensitivity;
                    if (
                        held
                        && !contact.Dragged
                        && Time.unscaledTime - contact.Started
                            >= InputDeviceProfile.Settings.holdToMineSeconds
                    )
                    {
                        MobileInput.Mine = MobileInput.Attack = MobileInput.Aim = true;
                        MobileInput.AimPoint = position;
                    }
                    if (
                        phase == TouchPhase.Ended
                        && !contact.Dragged
                        && Time.unscaledTime - contact.Started
                            < InputDeviceProfile.Settings.holdToMineSeconds
                    )
                    {
                        MobileInput.Attack = MobileInput.Aim = true;
                        MobileInput.AimPoint = position;
                    }
                    break;
                case MobileAction.Jump:
                    MobileInput.Jump |= held;
                    MobileInput.JumpPressed |= began;
                    break;
                case MobileAction.Attack:
                    MobileInput.Mine |= held;
                    MobileInput.Attack |= held;
                    break;
                case MobileAction.Use:
                    MobileInput.Use |= began;
                    MobileInput.UseHeld |= held;
                    break;
                case MobileAction.Sprint:
                    MobileInput.Sprint |= held;
                    break;
                case MobileAction.Down:
                    MobileInput.Down |= held;
                    break;
                case MobileAction.Exit:
                    MobileInput.Exit |= began;
                    break;
            }
            if (ended)
                contacts.Remove(id);
        }

        MobileTouchRegion RegionAt(Vector2 position, out bool overUi)
        {
            overUi = false;
            var system = EventSystem.current;
            if (!system)
                return null;
            if (pointer == null || pointerSystem != system)
            {
                pointer = new PointerEventData(system);
                pointerSystem = system;
            }
            pointer.Reset();
            pointer.position = position;
            hits.Clear();
            system.RaycastAll(pointer, hits);
            if (hits.Count == 0)
                return null;
            overUi = true;
            return hits[0].gameObject.GetComponentInParent<MobileTouchRegion>();
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused)
                Release();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused)
                Release();
        }

        void Release()
        {
            contacts.Clear();
            MobileInput.Clear();
            if (knob)
                knob.anchoredPosition = Vector2.zero;
        }

        void OnDisable()
        {
            Release();
        }

        void OnDestroy()
        {
            Release();
            if (enabledTouches)
                EnhancedTouchSupport.Disable();
        }
    }
}
