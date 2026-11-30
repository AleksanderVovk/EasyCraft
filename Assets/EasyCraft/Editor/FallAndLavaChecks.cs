using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace EasyCraft.Editor
{
    public static class FallAndLavaChecks
    {
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        static void Check(bool ok, string message)
        {
            if (!ok)
                throw new Exception("Fall/lava: " + message);
        }

        static void Set(object target, string property, object value) =>
            target
                .GetType()
                .GetField("<" + property + ">k__BackingField", Private)
                .SetValue(target, value);

        static void Call(object target, string method, params object[] args) =>
            target.GetType().GetMethod(method, Private).Invoke(target, args);

        [MenuItem("EasyCraft/Check Fall Damage And Lava")]
        public static void Run()
        {
            Check(
                FallTracker.Damage(4.05f, 4, 1) == 0
                    && FallTracker.Damage(5, 4, 1) == 1
                    && FallTracker.Damage(10, 4, 1) == 6,
                "damage curve"
            );
            var tracker = new FallTracker();
            tracker.Step(20, 14, false, false);
            Check(
                tracker.Step(14, 2, true, true) == 0,
                "water/ladder/wall support resets distance"
            );
            Check(
                tracker.Step(2, 1, true, false) == 1 && tracker.Step(1, 1, true, false) == 0,
                "one landing cannot deal damage twice"
            );
            var c = ContentRegistry.Load();
            var root = new GameObject("Fall and lava QA");
            InputDeviceProfile.Initialize();
            var mobileField = typeof(InputDeviceProfile).GetField(
                "mobile",
                BindingFlags.Static | BindingFlags.NonPublic
            );
            bool originalMobile = (bool)mobileField.GetValue(null);
            var touch = typeof(PlayerInput).Assembly.GetType("EasyCraft.MobileInput");
            var jump = touch.GetField("Jump", BindingFlags.Static | BindingFlags.NonPublic);
            try
            {
                var game = root.AddComponent<EasyCraftGame>();
                game.enabled = false;
                var world = new GameObject("QA world").AddComponent<VoxelWorld>();
                world.transform.SetParent(root.transform);
                world.Initialize(c, 1729, 3);
                world.enabled = false;
                Set(game, "World", world);
                world.EnsureChunk(Vector2Int.zero);
                for (int x = 4; x <= 11; x++)
                for (int z = 4; z <= 11; z++)
                for (int y = 99; y <= 125; y++)
                    world.SetNetworkBlock(new Vector3Int(x, y, z), y == 99 ? "stone" : "air");
                Call(world, "LateUpdate");
                Physics.SyncTransforms();
                PlayerController Player(float y)
                {
                    var p = new GameObject("QA player").AddComponent<PlayerController>();
                    p.transform.SetParent(root.transform);
                    p.Initialize(world, new Inventory(c), new Vector3(8.5f, y, 8.5f), null);
                    p.enabled = false;
                    Set(game, "Player", p);
                    return p;
                }
                foreach (float dt in new[] { .01f, .02f, .05f })
                {
                    var p = Player(110);
                    float health = p.Health;
                    for (int i = 0; i < 500; i++)
                        Call(p, "MovePhysical", Vector3.zero, false, dt);
                    Check(
                        Mathf.Abs((health - p.Health) - 6) < .01f,
                        "10 block fall at dt=" + dt + " HP=" + p.Health
                    );
                    UnityEngine.Object.DestroyImmediate(p.gameObject);
                }
                foreach (float height in new[] { 2.5f, 3.75f, 4f })
                foreach (float dt in new[] { .01f, .02f, .05f })
                {
                    var low = Player(100 + height);
                    for (int i = 0; i < 220; i++)
                        Call(low, "MovePhysical", Vector3.zero, false, dt);
                    Check(
                        low.Health == c.Settings.playerHealth,
                        "safe fall " + height + " at dt=" + dt
                    );
                    UnityEngine.Object.DestroyImmediate(low.gameObject);
                }
                foreach (string liquid in new[] { "water", "lava" })
                {
                    for (int x = 5; x <= 10; x++)
                    for (int z = 5; z <= 10; z++)
                    for (int y = 100; y <= 103; y++)
                        world.SetNetworkBlock(new Vector3Int(x, y, z), liquid);
                    Call(world, "LateUpdate");
                    Physics.SyncTransforms();
                    var p = Player(110);
                    for (int i = 0; i < 180; i++)
                        Call(p, "MovePhysical", Vector3.zero, false, .02f);
                    Check(
                        p.Health == c.Settings.playerHealth,
                        "liquid prevents impact damage: " + liquid
                    );
                    var controller = p.GetComponent<CharacterController>();
                    controller.enabled = false;
                    p.transform.position = new Vector3(8.5f, 100.5f, 8.5f);
                    controller.enabled = true;
                    mobileField.SetValue(null, true);
                    jump.SetValue(null, true);
                    for (int i = 0; i < 30; i++)
                        Call(p, "MovePhysical", Vector3.zero, true, .02f);
                    Check(p.transform.position.y > 101.1f, "can swim upward in " + liquid);
                    jump.SetValue(null, false);
                    if (liquid == "lava")
                    {
                        float before = p.Health;
                        Call(p, "TickFire", .02f);
                        Check(p.Health < before, "lava still burns");
                        var method = typeof(FluidService).GetMethod(
                            "ContainsLava",
                            BindingFlags.Static | BindingFlags.NonPublic
                        );
                        var args = new object[]
                        {
                            world,
                            new Vector3(8.5f, 102, 8.5f),
                            default(Vector3Int),
                            0f,
                        };
                        Check((bool)method.Invoke(null, args), "camera immersion in lava");
                    }
                    UnityEngine.Object.DestroyImmediate(p.gameObject);
                }
                Check(
                    !ShaderUtil.ShaderHasError(Resources.Load<Shader>("UnderwaterOverlay")),
                    "liquid overlay shader"
                );
            }
            finally
            {
                jump.SetValue(null, false);
                mobileField.SetValue(null, originalMobile);
                UnityEngine.Object.DestroyImmediate(root);
            }
            WebContentPreparation.Prepare();
            Debug.Log(
                "FALL_LAVA_PASS: real controller landings at 3 frame rates, short falls, water/lava protection, upward swimming, lava burn, immersion and shader."
            );
        }
    }
}
