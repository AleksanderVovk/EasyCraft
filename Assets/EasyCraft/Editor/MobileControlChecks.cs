using System;
using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace EasyCraft.Editor
{
    public static class MobileControlChecks
    {
        const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic;
        const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic;
        static Type State => typeof(PlayerInput).Assembly.GetType("EasyCraft.MobileInput");

        static void Check(bool pass, string message)
        {
            if (!pass)
                throw new Exception("Mobile controls: " + message);
        }

        static object Get(object o, string field) =>
            o.GetType().GetField(field, Instance).GetValue(o);

        static void Set(object o, string property, object value) =>
            o.GetType().GetField("<" + property + ">k__BackingField", Instance).SetValue(o, value);

        static void Call(object o, string method, params object[] args) =>
            o.GetType().GetMethod(method, Instance).Invoke(o, args);

        static void Frame() => State.GetMethod("BeginFrame", Static).Invoke(null, null);

        static bool Flag(string name) => (bool)State.GetField(name, Static).GetValue(null);

        static Vector2 Center(RectTransform rect) =>
            RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));

        static RectTransform Find(GameHud hud, string name)
        {
            foreach (var r in hud.GetComponentsInChildren<RectTransform>(true))
                if (r.name == name && (name != "Slot 0" || r.gameObject.activeInHierarchy))
                    return r;
            throw new Exception("Missing touch control: " + name);
        }

        static void Pointer(MobileControls controls, int id, Vector2 point, TouchPhase phase) =>
            Call(controls, "ProcessPointer", id, point, phase);

        static void HoldLong(MobileControls controls, int id)
        {
            var contact = ((IDictionary)Get(controls, "contacts"))[id];
            contact
                .GetType()
                .GetField("Started", Instance | BindingFlags.Public)
                .SetValue(contact, Time.unscaledTime - 1);
        }

        [MenuItem("EasyCraft/Check Mobile Controls In Play Mode")]
        public static void Run()
        {
            LastResult = "running";
            _ = RunAsync();
        }

        public static string LastResult { get; private set; }

        static async System.Threading.Tasks.Task RunAsync()
        {
            try
            {
                await RunFixture();
                LastResult = "passed";
            }
            catch (Exception error)
            {
                LastResult = error.ToString();
                Debug.LogError(LastResult);
            }
        }

        static async System.Threading.Tasks.Task RunFixture()
        {
            Check(Application.isPlaying, "start Play mode before running isolated checks");
            InputDeviceProfile.Initialize();
            var profile = typeof(InputDeviceProfile);
            var mode = profile.GetField("mobile", Static);
            bool original = (bool)mode.GetValue(null);
            var oldLock = Cursor.lockState;
            bool oldCursor = Cursor.visible;
            var resolve = profile.GetMethod("Resolve", Static);
            foreach (bool detected in new[] { false, true })
            {
                Check(
                    (bool)resolve.Invoke(null, new object[] { "auto", detected }) == detected,
                    "automatic device mode"
                );
                Check(
                    (bool)resolve.Invoke(null, new object[] { "phone", detected }),
                    "forced phone mode"
                );
                Check(
                    (bool)resolve.Invoke(null, new object[] { "tablet", detected }),
                    "forced tablet mode"
                );
                Check(
                    !(bool)resolve.Invoke(null, new object[] { "desktop", detected }),
                    "forced desktop mode"
                );
            }
            var root = new GameObject("Mobile controls QA");
            var otherRaycasters =
                UnityEngine.Object.FindObjectsByType<UnityEngine.UI.GraphicRaycaster>(
                    FindObjectsSortMode.None
                );
            var raycasterStates = Array.ConvertAll(otherRaycasters, r => r.enabled);
            foreach (var r in otherRaycasters)
                r.enabled = false;
            var otherCanvases = UnityEngine.Object.FindObjectsByType<Canvas>(
                FindObjectsSortMode.None
            );
            var canvasStates = Array.ConvertAll(otherCanvases, c => c.enabled);
            foreach (var c in otherCanvases)
                c.enabled = false;
            UnityEngine.EventSystems.EventSystem manualEvents = null;
            UnityEngine.UI.GraphicRaycaster manualRaycaster = null;
            try
            {
                mode.SetValue(null, true);
                var c = ContentRegistry.Load();
                var game = root.AddComponent<EasyCraftGame>();
                game.enabled = false;
                var world = new GameObject("QA World").AddComponent<VoxelWorld>();
                world.transform.SetParent(root.transform);
                world.Initialize(c, 123, TerrainGenerator.CurrentVersion);
                Set(game, "World", world);
                var p = new GameObject("QA Player").AddComponent<PlayerController>();
                p.transform.SetParent(root.transform);
                var inv = new Inventory(c);
                inv.Add("stick", 11);
                p.Initialize(world, inv, new Vector3(8.5f, 150, 8.5f), null);
                Set(game, "Player", p);
                var audio = root.AddComponent<SoundService>();
                audio.Initialize(p);
                Set(game, "Audio", audio);
                var storage = root.AddComponent<StorageService>();
                storage.Initialize(game, null);
                Set(game, "Storage", storage);
                var drops = root.AddComponent<DroppedItemSystem>();
                drops.Initialize(p, null);
                Set(game, "Drops", drops);
                var hud = new GameObject("QA HUD", typeof(RectTransform)).AddComponent<GameHud>();
                hud.transform.SetParent(root.transform);
                hud.Initialize(p);
                hud.GetComponent<Canvas>().sortingOrder = 100;
                p.enabled =
                    hud.enabled =
                    world.enabled =
                    audio.enabled =
                    storage.enabled =
                    drops.enabled =
                        false;
                hud.GetComponent<MobileControls>().enabled = false;
                // Native canvas depths become valid only after an actual rendered frame.
                await System.Threading.Tasks.Task.Delay(250);
                var preview = ScreenCapture.CaptureScreenshotAsTexture();
                System.IO.File.WriteAllBytes(
                    System.IO.Path.Combine(
                        System.IO.Path.GetTempPath(),
                        "easycraft-mobile-controls.png"
                    ),
                    preview.EncodeToPNG()
                );
                UnityEngine.Object.DestroyImmediate(preview);
                if (!UnityEngine.EventSystems.EventSystem.current)
                {
                    manualEvents =
                        root.GetComponentInChildren<UnityEngine.EventSystems.EventSystem>();
                    typeof(UnityEngine.EventSystems.EventSystem)
                        .GetMethod("OnEnable", Instance)
                        .Invoke(manualEvents, null);
                }
                manualRaycaster = hud.GetComponent<UnityEngine.UI.GraphicRaycaster>();
                typeof(UnityEngine.EventSystems.BaseRaycaster)
                    .GetMethod("OnEnable", Instance)
                    .Invoke(manualRaycaster, null);
                Canvas.ForceUpdateCanvases();
                var controls = hud.GetComponent<MobileControls>();
                Check(controls, "touch controller created");
                Check(
                    Cursor.lockState == CursorLockMode.None,
                    "mobile does not require pointer lock"
                );
                var joystick = Find(hud, "Movement Joystick");
                var stickCenter = Center(joystick);
                var stickForward = RectTransformUtility.WorldToScreenPoint(
                    null,
                    joystick.TransformPoint(joystick.rect.center + Vector2.up * 60)
                );
                var jump = Center(Find(hud, "Jump"));
                var use = Center(Find(hud, "Interact and Use"));
                var attack = Center(Find(hud, "Attack and Mine"));
                var run = Center(Find(hud, "Sprint"));
                Frame();
                Pointer(controls, 1, stickCenter, TouchPhase.Began);
                Pointer(controls, 1, stickForward, TouchPhase.Moved);
                Pointer(controls, 2, jump, TouchPhase.Began);
                Check(
                    PlayerInput.Move.y > .9f
                        && PlayerInput.Press(Key.Space)
                        && PlayerInput.Held(Key.Space),
                    "simultaneous movement and jump: move="
                        + PlayerInput.Move
                        + ", jump="
                        + PlayerInput.Press(Key.Space)
                        + ", stick="
                        + stickCenter
                        + ", jumpPoint="
                        + jump
                        + ", screen="
                        + Screen.width
                        + "x"
                        + Screen.height
                        + ", roles="
                        + Get(((IDictionary)Get(controls, "contacts"))[1], "Action")
                        + "/"
                        + Get(((IDictionary)Get(controls, "contacts"))[2], "Action")
                        + ", events="
                        + UnityEngine.EventSystems.EventSystem.current
                        + ", hits="
                        + (
                            (System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>)Get(
                                controls,
                                "hits"
                            )
                        )[0]
                            .gameObject
                            .name
                        + ", depth="
                        + joystick.GetComponent<UnityEngine.UI.Image>().depth
                );
                Pointer(controls, 3, use, TouchPhase.Began);
                Check(PlayerInput.Use && PlayerInput.UseHeld, "interaction edge and hold");
                Check(!PlayerInput.Dismount, "using an item does not dismount");
                Frame();
                Pointer(controls, 1, stickForward, TouchPhase.Moved);
                Pointer(controls, 2, jump, TouchPhase.Stationary);
                Pointer(controls, 3, use, TouchPhase.Stationary);
                Check(
                    !PlayerInput.Use
                        && !PlayerInput.Press(Key.Space)
                        && PlayerInput.UseHeld
                        && PlayerInput.Held(Key.Space),
                    "press happens once, hold persists"
                );
                Pointer(controls, 1, stickForward, TouchPhase.Ended);
                Pointer(controls, 2, jump, TouchPhase.Ended);
                Pointer(controls, 3, use, TouchPhase.Ended);
                Frame();
                Check(
                    PlayerInput.Move == Vector2.zero
                        && !PlayerInput.UseHeld
                        && !PlayerInput.Held(Key.Space),
                    "release clears input"
                );
                Pointer(controls, 4, attack, TouchPhase.Began);
                Check(PlayerInput.Mine && PlayerInput.Attack, "attack/mining button");
                Pointer(controls, 4, attack, TouchPhase.Canceled);
                Frame();
                Pointer(controls, 5, run, TouchPhase.Began);
                Check(
                    PlayerInput.Held(Key.LeftShift) && !PlayerInput.Dismount,
                    "sprint is separate from dismount"
                );
                Pointer(controls, 5, run, TouchPhase.Ended);
                Frame();
                var look = new Vector2(Screen.width * .55f, Screen.height * .56f);
                Pointer(controls, 6, look, TouchPhase.Began);
                HoldLong(controls, 6);
                Pointer(controls, 6, look, TouchPhase.Stationary);
                Check(
                    PlayerInput.Mine
                        && Flag("Aim")
                        && (Vector2)State.GetField("AimPoint", Static).GetValue(null) == look,
                    "hold mines under the finger"
                );
                Frame();
                Pointer(controls, 6, look + Vector2.right * 70, TouchPhase.Moved);
                Check(
                    !PlayerInput.Mine && PlayerInput.Look.x > 0,
                    "drag changes camera instead of mining"
                );
                Check(
                    PlayerInput.Look == PlayerInput.Look,
                    "look is a nonconsuming frame snapshot"
                );
                Call(controls, "OnApplicationFocus", false);
                Check(
                    PlayerInput.Look == Vector2.zero
                        && PlayerInput.Move == Vector2.zero
                        && !PlayerInput.Mine,
                    "focus loss cancels contacts"
                );
                Pointer(controls, 99, stickCenter, TouchPhase.Began);
                var stunField = typeof(PlayerController).GetField("stun", Instance);
                var stun = Activator.CreateInstance(stunField.FieldType);
                stunField.FieldType.GetMethod("Extend").Invoke(stun, new object[] { 1f });
                stunField.SetValue(p, stun);
                Call(controls, "Update");
                Check(
                    ((IDictionary)Get(controls, "contacts")).Count == 0,
                    "stun releases captured fingers"
                );
                stunField.SetValue(p, Activator.CreateInstance(stunField.FieldType));
                Frame();
                Pointer(controls, 100, stickCenter, TouchPhase.Began);
                Check(
                    Get(((IDictionary)Get(controls, "contacts"))[100], "Action").ToString()
                        == "Move",
                    "joystick accepts a new finger after stun"
                );
                Call(controls, "OnApplicationFocus", false);
                Frame();
                Pointer(controls, 7, look, TouchPhase.Began);
                Pointer(controls, 7, look, TouchPhase.Ended);
                Check(
                    PlayerInput.Attack && !PlayerInput.Mine,
                    "short world tap attacks without mining"
                );
                Frame();
                Pointer(controls, 8, Center(Find(hud, "Settings Button")), TouchPhase.Began);
                HoldLong(controls, 8);
                Pointer(controls, 8, Center(Find(hud, "Settings Button")), TouchPhase.Stationary);
                Check(
                    !PlayerInput.Mine && PlayerInput.Look == Vector2.zero,
                    "UI touches do not leak into the world"
                );
                Call(controls, "OnApplicationFocus", false);
                var slot0 = Find(hud, "Slot 0");
                p.Select(3);
                Frame();
                Pointer(controls, 9, Center(slot0), TouchPhase.Began);
                Check(p.SelectedSlot == 0, "touch hotbar selection");
                Call(controls, "OnApplicationFocus", false);
                p.SetMenu(true);
                Call(controls, "Update");
                Call(hud, "Update");
                Canvas.ForceUpdateCanvases();
                // Tap to pick a stack, tap to put it down; long hold splits it.
                var slots = (IEnumerable)Get(hud, "slots");
                RectTransform first = null,
                    second = null;
                foreach (var s in slots)
                {
                    var t = s.GetType();
                    bool backpack = (bool)t.GetField("Backpack").GetValue(s);
                    if (!backpack)
                        continue;
                    int index = (int)t.GetField("Index").GetValue(s);
                    if (index == 0)
                        first = (RectTransform)t.GetField("Rect").GetValue(s);
                    if (index == 1)
                        second = (RectTransform)t.GetField("Rect").GetValue(s);
                }
                var a = Center(first);
                var b = Center(second);
                Call(hud, "BeginInventoryTouch", 20, a);
                Call(hud, "AdvanceInventoryTouch", a, true, false);
                Check(inv.Cursor.count == 11 && inv.Slots[0].Empty, "touch picks stack");
                Call(hud, "BeginInventoryTouch", 21, b);
                Call(hud, "AdvanceInventoryTouch", b, true, false);
                Check(inv.Cursor.Empty && inv.Slots[1].count == 11, "touch places stack");
                Call(hud, "BeginInventoryTouch", 22, b);
                typeof(GameHud)
                    .GetField("inventoryTouchTime", Instance)
                    .SetValue(hud, Time.unscaledTime - 1);
                Call(hud, "AdvanceInventoryTouch", b, false, false);
                Call(hud, "AdvanceInventoryTouch", b, true, false);
                Check(
                    inv.Cursor.count == 6 && inv.Slots[1].count == 5,
                    "long press splits an odd stack"
                );
                inv.ReturnCursor();
                p.SetMenu(false);
                Call(hud, "Update");
                Call(controls, "Update");
                // Exercise the real right-click path through a generated chunk collider.
                world.EnsureChunk(Vector2Int.zero);
                for (int x = 7; x <= 10; x++)
                for (int z = 7; z <= 12; z++)
                for (int y = 150; y <= 153; y++)
                    world.SetNetworkBlock(new Vector3Int(x, y, z), "air");
                var chest = new Vector3Int(8, 150, 11);
                world.SetNetworkBlock(chest, "wooden_crate");
                Call(world, "LateUpdate");
                Physics.SyncTransforms();
                p.View.transform.localRotation = Quaternion.Euler(25, 0, 0);
                await System.Threading.Tasks.Task.Delay(100);
                Frame();
                Pointer(controls, 30, use, TouchPhase.Began);
                Call(p, "Interact");
                Check(
                    p.MenuOpen && storage.OpenInventory != null && storage.OpenCell == chest,
                    "touch interaction opens the actual crate: use="
                        + PlayerInput.Use
                        + ", target="
                        + p.TargetName
                        + ", menu="
                        + p.MenuOpen
                );
                Call(controls, "Update");
                Check(
                    !PlayerInput.UseHeld && !PlayerInput.Mine,
                    "opening a menu releases gameplay input"
                );
                Find(hud, "Touch Close Menu")
                    .GetComponent<UnityEngine.UI.Button>()
                    .onClick.Invoke();
                Check(
                    !p.MenuOpen && storage.OpenInventory == null,
                    "touch close returns from the crate"
                );
                Frame();
                State.GetField("Mine", Static).SetValue(null, true);
                Call(p, "Interact");
                Check(
                    p.HasBlockTarget && p.TargetBlock == chest && p.MiningProgress > 0,
                    "touch mining advances actual block progress"
                );
                var arrows = root.AddComponent<ArrowService>();
                arrows.Initialize(game);
                arrows.enabled = false;
                Set(game, "Arrows", arrows);
                inv.Slots[0] = new ItemStack { item = "grapple_hook", count = 1 };
                p.Select(0);
                Frame();
                State.GetField("Use", Static).SetValue(null, true);
                Call(p, "Interact");
                Check((int)Get(p, "grapplePhase") == 1, "mobile use launches the equipped hook");
                Call(p, "MoveGrapple", .016f);
                Check((int)Get(p, "grapplePhase") == 0, "a second mobile use cancels the hook");
                Debug.Log(
                    "MOBILE_PASS: device overrides; multitouch movement/jump/use; camera/mining; UI isolation; hotbar; focus/stun reset; inventory splitting; actual crate, mining and hook interactions."
                );
            }
            finally
            {
                if (manualEvents)
                    typeof(UnityEngine.EventSystems.EventSystem)
                        .GetMethod("OnDisable", Instance)
                        .Invoke(manualEvents, null);
                if (manualRaycaster)
                    typeof(UnityEngine.EventSystems.BaseRaycaster)
                        .GetMethod("OnDisable", Instance)
                        .Invoke(manualRaycaster, null);
                UnityEngine.Object.DestroyImmediate(root);
                for (int i = 0; i < otherRaycasters.Length; i++)
                    if (otherRaycasters[i])
                        otherRaycasters[i].enabled = raycasterStates[i];
                for (int i = 0; i < otherCanvases.Length; i++)
                    if (otherCanvases[i])
                        otherCanvases[i].enabled = canvasStates[i];
                mode.SetValue(null, original);
                Frame();
                Cursor.lockState = oldLock;
                Cursor.visible = oldCursor;
            }
        }
    }
}
