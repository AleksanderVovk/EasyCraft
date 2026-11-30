using UnityEngine;
using UnityEngine.InputSystem;

namespace EasyCraft
{
    /// <summary>All platform input lives here. Replace this adapter for touch/controller bindings.</summary>
    public static class PlayerInput
    {
        public static bool Mobile => InputDeviceProfile.Mobile;

        public static bool Press(Key key) =>
            Mobile
                ? key == Key.Space && MobileInput.JumpPressed
                : Keyboard.current != null && Keyboard.current[key].wasPressedThisFrame;

        public static bool Held(Key key) =>
            Mobile ? TouchHeld(key) : Keyboard.current != null && Keyboard.current[key].isPressed;

        static bool TouchHeld(Key key) =>
            key switch
            {
                Key.Space => MobileInput.Jump,
                Key.LeftShift => MobileInput.Sprint,
                Key.LeftCtrl => MobileInput.Down,
                Key.W => MobileInput.Move.y > .2f,
                Key.S => MobileInput.Move.y < -.2f,
                _ => false,
            };

        public static Vector2 Move =>
            Mobile
                ? MobileInput.Move
                : new Vector2(
                    (Held(Key.D) ? 1 : 0) - (Held(Key.A) ? 1 : 0),
                    (Held(Key.W) ? 1 : 0) - (Held(Key.S) ? 1 : 0)
                ).normalized;
        public static Vector2 Look =>
            Mobile ? MobileInput.Look
            : Mouse.current != null ? Mouse.current.delta.ReadValue()
            : Vector2.zero;
        public static bool Mine =>
            Mobile ? MobileInput.Mine : Mouse.current != null && Mouse.current.leftButton.isPressed;
        public static bool Attack =>
            Mobile
                ? MobileInput.Attack
                : Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        public static bool Use =>
            Mobile
                ? MobileInput.Use
                : Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame;
        public static bool UseHeld =>
            Mobile
                ? MobileInput.UseHeld
                : Mouse.current != null && Mouse.current.rightButton.isPressed;
        public static bool LeaveSeat => Mobile ? MobileInput.Exit : Use;
        public static bool Dismount => Mobile ? MobileInput.Exit : Press(Key.LeftShift) || Use;
        public static float Scroll =>
            !Mobile && Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0;
    }
}
