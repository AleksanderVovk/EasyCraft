using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace EasyCraft
{
    [Serializable]
    public sealed class ControlSettings
    {
        public string device = "auto";
        public float lookSensitivity = 1.25f,
            holdToMineSeconds = .3f,
            joystickDeadZone = .12f;
    }

    public static class InputDeviceProfile
    {
        static bool initialized,
            mobile;
        static ControlSettings settings;
        public static bool Mobile
        {
            get
            {
                Initialize();
                return mobile;
            }
        }
        public static ControlSettings Settings
        {
            get
            {
                Initialize();
                return settings;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            initialized = false;
            settings = null;
            MobileInput.Clear();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void Initialize()
        {
            if (initialized)
                return;
            initialized = true;
            settings = ContentRegistry.ReadControls();
            bool detected = Application.isMobilePlatform;
#if UNITY_WEBGL && !UNITY_EDITOR
            detected = EasyCraft_IsMobileDevice() != 0;
#endif
            mobile = Resolve(settings.device, detected);
#if UNITY_WEBGL && !UNITY_EDITOR
            if (mobile)
                EasyCraft_ConfigureTouchCanvas();
#elif !UNITY_EDITOR && (UNITY_ANDROID || UNITY_IOS)
            if (mobile)
                Screen.orientation = ScreenOrientation.LandscapeLeft;
#endif
            settings.lookSensitivity = Mathf.Clamp(settings.lookSensitivity, .1f, 5);
            settings.holdToMineSeconds = Mathf.Clamp(settings.holdToMineSeconds, .15f, 1);
            settings.joystickDeadZone = Mathf.Clamp(settings.joystickDeadZone, 0, .5f);
        }

        internal static bool Resolve(string device, bool detected)
        {
            switch (device?.Trim().ToLowerInvariant())
            {
                case "phone":
                case "tablet":
                case "mobile":
                    return true;
                case "desktop":
                case "computer":
                    return false;
                case "auto":
                case null:
                case "":
                    return detected;
                default:
                    Debug.LogWarning("Unknown controls.device; using automatic detection.");
                    return detected;
            }
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        static extern int EasyCraft_IsMobileDevice();

        [DllImport("__Internal")]
        static extern void EasyCraft_ConfigureTouchCanvas();
#endif
    }

    // One snapshot per frame: every consumer sees the same press and look delta.
    internal static class MobileInput
    {
        internal static Vector2 Move,
            Look,
            AimPoint;
        internal static bool Mine,
            Attack,
            Use,
            UseHeld,
            Jump,
            JumpPressed,
            Sprint,
            Down,
            Exit,
            Aim;

        internal static void BeginFrame()
        {
            Move = Look = Vector2.zero;
            Mine = Attack = Use = UseHeld = Jump = JumpPressed = Sprint = Down = Exit = Aim = false;
        }

        internal static void Clear()
        {
            BeginFrame();
            AimPoint = Vector2.zero;
        }
    }
}
