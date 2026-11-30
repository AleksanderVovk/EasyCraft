using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace EasyCraft.Editor
{
    public static class StorageChecks
    {
        static void Check(bool value, string text)
        {
            if (!value)
                throw new Exception("Storage check: " + text);
        }

        static void Call(object target, string name) =>
            target
                .GetType()
                .GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(target, null);

        static void Set(object target, string name, object value) =>
            target.GetType().GetProperty(name).SetValue(target, value);

        static EasyCraftGame previewGame;
        static Inventory previewInventory;
        static DroppedItemSystem previewDrops,
            temporaryDrops;
        static Vector3Int previewCell;
        static string previewBlock;
        static bool previewMenu,
            previewEnabled;
        static double previewUntil;

        public static void ShowPreview()
        {
            EndPreview();
            previewGame = UnityEngine.Object.FindFirstObjectByType<EasyCraftGame>();
            Check(
                previewGame && previewGame.Player && previewGame.Storage.OpenInventory == null,
                "play without another open crate"
            );
            var player = previewGame.Player;
            previewInventory = player.Inventory;
            previewDrops = previewGame.Drops;
            previewMenu = player.MenuOpen;
            previewEnabled = previewGame.enabled;
            previewCell = Vector3Int.FloorToInt(player.transform.position) + Vector3Int.up * 3;
            previewBlock = previewGame
                .World.Content.Block(previewGame.World.Sample(previewCell))
                .id;
            Check(
                previewGame.World.Content.Blocks[previewBlock].storageSlots == 0,
                "preview cell does not replace storage"
            );
            previewGame.enabled = false;
            temporaryDrops = new GameObject("Preview Only Drops").AddComponent<DroppedItemSystem>();
            temporaryDrops.enabled = false;
            temporaryDrops.Initialize(player, null);
            Set(previewGame, "Drops", temporaryDrops);
            var inventory = new Inventory(previewGame.World.Content);
            inventory.Add("stone_sword", 1);
            inventory.Add("stone_pickaxe", 1);
            inventory.Add("apple", 12);
            inventory.Add("oak_planks", 24);
            inventory.Add("wooden_crate", 2);
            inventory.Add("dirt", 32);
            Set(player, "Inventory", inventory);
            previewGame.World.SetBlock(previewCell, "wooden_crate");
            previewGame.Storage.Open(previewCell);
            var chest = previewGame.Storage.OpenInventory;
            chest.Add("oak_log", 32);
            chest.Add("iron_ingot", 12);
            chest.Add("coal", 48);
            chest.Add("apple", 16);
            chest.Add("oak_planks", 64);
            chest.Add("short_grass", 20);
            Call(UnityEngine.Object.FindFirstObjectByType<GameHud>(), "Update");
            Canvas.ForceUpdateCanvases();
            previewUntil = EditorApplication.timeSinceStartup + 45;
            EditorApplication.update += PreviewTimeout;
            EditorApplication.playModeStateChanged += PreviewState;
        }

        static void PreviewTimeout()
        {
            if (EditorApplication.timeSinceStartup > previewUntil)
                EndPreview();
        }

        static void PreviewState(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingPlayMode)
                EndPreview();
        }

        public static void EndPreview()
        {
            EditorApplication.update -= PreviewTimeout;
            EditorApplication.playModeStateChanged -= PreviewState;
            if (!previewGame || previewInventory == null)
            {
                previewGame = null;
                return;
            }
            var player = previewGame.Player;
            var hud = UnityEngine.Object.FindFirstObjectByType<GameHud>();
            previewGame.Storage.Close();
            player.SetMenu(false);
            Call(hud, "Update");
            previewGame.World.SetBlock(previewCell, previewBlock);
            Set(player, "Inventory", previewInventory);
            Set(previewGame, "Drops", previewDrops);
            player.SetMenu(previewMenu);
            Call(hud, "Refresh");
            Call(hud, "Update");
            previewGame.enabled = previewEnabled;
            if (temporaryDrops)
                UnityEngine.Object.Destroy(temporaryDrops.gameObject);
            previewGame = null;
            previewInventory = null;
        }

        [MenuItem("EasyCraft/Check Storage")]
        public static void Run()
        {
            var content = ContentRegistry.Load();
            var player = new Inventory(content);
            var chest = new Inventory(content, 27);
            player.Add("dirt", 11);
            chest.Add("apple", 3);
            var view = player.OpenWindow(chest);
            try
            {
                view.Click(0, true);
                view.Click(28);
                Check(
                    player.Slots[0].count == 5 && chest.Slots[1].count == 6 && player.Cursor.Empty,
                    "half stack crosses container boundary"
                );
                view.Click(27);
                view.Click(0);
                Check(
                    player.Slots[0].item == "apple"
                        && chest.Slots[0].Empty
                        && player.Cursor.item == "dirt",
                    "swap updates both source inventories and shared cursor"
                );
                view.Click(29);
                view.QuickMove(28);
                Check(chest.Slots[1].Empty && player.Count("dirt") == 6, "shift chest to player");
                view.QuickMove(0);
                Check(player.Slots[0].Empty && chest.Count("apple") == 3, "shift player to chest");
                chest.Add("iron_ingot", 2);
                view.SyncWindow();
                Check(view.Count("iron_ingot") == 2, "external source changes resynchronize");
                var random = new System.Random(4771);
                for (int n = 0; n < 10000; n++)
                {
                    int slot = random.Next(54);
                    switch (random.Next(5))
                    {
                        case 0:
                            view.Click(slot);
                            break;
                        case 1:
                            view.Click(slot, true);
                            break;
                        case 2:
                            view.QuickMove(slot);
                            break;
                        case 3:
                            view.Distribute(
                                new[] { slot, random.Next(54), random.Next(54) },
                                random.Next(2) == 0
                            );
                            break;
                        case 4:
                            view.Collect();
                            break;
                    }
                    foreach (var pair in new[] { ("dirt", 11), ("apple", 3), ("iron_ingot", 2) })
                        Check(
                            player.Count(pair.Item1)
                                + chest.Count(pair.Item1)
                                + (player.Cursor.item == pair.Item1 ? player.Cursor.count : 0)
                                == pair.Item2,
                            "cross-inventory conservation at " + n
                        );
                }
            }
            finally
            {
                view.CloseWindow();
            }
            player.ReturnCursor();
            var full = new Inventory(content);
            full.Add("dirt", 27 * content.Items["dirt"].maxStack);
            var filled = new Inventory(content);
            filled.Add("apple", 27 * 16);
            view = full.OpenWindow(filled);
            try
            {
                view.QuickMove(0);
                Check(
                    full.Count("dirt") == 27 * content.Items["dirt"].maxStack
                        && filled.Count("dirt") == 0,
                    "full destination rejects transfer without loss"
                );
            }
            finally
            {
                view.CloseWindow();
            }
            Check(
                content.Blocks["wooden_crate"].storageSlots == 27
                    && content.Items["wooden_crate"].placeBlock == "wooden_crate",
                "crate JSON links"
            );
            foreach (var id in new[] { "crate_open", "crate_close" })
                Check(
                    Resources.Load<AudioClip>("Audio/Storage/" + id),
                    "downloaded audio imported: " + id
                );
            Debug.Log(
                "PASS: crate metadata/audio; bidirectional split, swap, quick move, external sync, full storage; 10,000 item conservation operations."
            );
        }

        [MenuItem("EasyCraft/Check Storage In Play Mode")]
        public static void RunPlay()
        {
            var game = UnityEngine.Object.FindFirstObjectByType<EasyCraftGame>();
            Check(game && game.Player, "start Play first");
            var player = game.Player;
            var hud = UnityEngine.Object.FindFirstObjectByType<GameHud>();
            var inventory = player.Inventory;
            var originalDrops = game.Drops;
            bool menu = player.MenuOpen;
            Check(game.Storage.OpenInventory == null, "close existing storage before test");
            var cell = Vector3Int.FloorToInt(player.transform.position) + Vector3Int.up * 3;
            string original = game.World.Content.Block(game.World.Sample(cell)).id;
            Check(
                game.World.Content.Blocks[original].storageSlots == 0
                    && cell.y < game.World.Content.Settings.worldHeight,
                "safe test cell"
            );
            var drops = new GameObject("Storage Test Drops").AddComponent<DroppedItemSystem>();
            drops.enabled = false;
            drops.Initialize(player, null);
            var test = new Inventory(game.World.Content);
            test.Add("dirt", 11);
            test.Add("apple", 3);
            string path = Path.Combine(
                Application.temporaryCachePath,
                "crate-check-" + Guid.NewGuid() + ".json"
            );
            try
            {
                Set(player, "Inventory", test);
                Set(game, "Drops", drops);
                Check(game.World.SetBlock(cell, "wooden_crate"), "place crate");
                Check(game.Storage.Open(cell), "open near crate");
                Call(hud, "Update");
                Canvas.ForceUpdateCanvases();
                var panel = (RectTransform)
                    typeof(GameHud)
                        .GetField("storagePanel", BindingFlags.NonPublic | BindingFlags.Instance)
                        .GetValue(hud);
                var playerSlot = panel
                    .GetComponentsInChildren<RectTransform>()
                    .First(r => r.name == "Slot 0");
                var chestSlot = panel
                    .GetComponentsInChildren<RectTransform>()
                    .First(r => r.name == "Slot 27");
                Vector2 Center(RectTransform r) =>
                    RectTransformUtility.WorldToScreenPoint(null, r.TransformPoint(r.rect.center));
                bool leftBefore = false,
                    rightBefore = false;
                void Pointer(Vector2 p, bool left = false, bool right = false)
                {
                    typeof(GameHud)
                        .GetMethod(
                            "ProcessInventoryPointer",
                            BindingFlags.NonPublic | BindingFlags.Instance
                        )
                        .Invoke(
                            hud,
                            new object[]
                            {
                                p,
                                left && !leftBefore,
                                right && !rightBefore,
                                !left && leftBefore,
                                !right && rightBefore,
                            }
                        );
                    leftBefore = left;
                    rightBefore = right;
                }
                Pointer(Center(playerSlot), right: true);
                Pointer(Center(playerSlot));
                Pointer(Center(chestSlot), left: true);
                Pointer(Center(chestSlot));
                Check(
                    test.Count("dirt") == 5 && game.Storage.OpenInventory.Count("dirt") == 6,
                    "real UI transfer into crate"
                );
                Pointer(Center(chestSlot), right: true);
                Pointer(Center(chestSlot));
                Pointer(Center(playerSlot), right: true);
                Pointer(Center(playerSlot));
                Check(
                    test.Cursor.count == 2
                        && test.Count("dirt") == 6
                        && game.Storage.OpenInventory.Count("dirt") == 3,
                    "real UI half pickup and single item return"
                );
                var service = new SaveService(path);
                service.Save(game.World, player);
                var saved = service.Load();
                var entry = saved.storage.Single(s =>
                    s.x == cell.x && s.y == cell.y && s.z == cell.z
                );
                Check(
                    entry.items.Sum(s => s.item == "dirt" ? s.count : 0) == 3
                        && saved.cursor.count == 2,
                    "save while dragging keeps chest and shared cursor"
                );
                var restored = new Inventory(game.World.Content, 27);
                restored.Restore(entry.items);
                Check(restored.Count("dirt") == 3, "storage contents restore");
                player.SetMenu(false);
                Call(hud, "Update");
                Check(
                    test.Cursor.Empty && test.Count("dirt") == 8,
                    "close returns cursor to player"
                );
                Check(
                    game.Storage.Open(cell) && game.Storage.OpenInventory.Count("dirt") == 3,
                    "reopening retains contents"
                );
                player.SetMenu(false);
                Call(hud, "Update");
                Check(game.World.SetBlock(cell, "air"), "break crate");
                Check(
                    drops.Snapshot().Sum(d => d.item == "dirt" ? d.count : 0) == 3
                        && game.Storage.Snapshot()
                            .All(s => s.x != cell.x || s.y != cell.y || s.z != cell.z),
                    "break spills contents once and removes storage record"
                );
                game.World.SetBlock(cell, "wooden_crate");
                game.Storage.Open(cell);
                Check(
                    game.Storage.OpenInventory.Slots.All(s => s.Empty),
                    "replaced crate starts empty"
                );
                Debug.Log(
                    "PASS: crate world interaction, two-way HUD gestures, save while carrying, restore/reopen, cursor close, content drops and empty replacement."
                );
            }
            finally
            {
                game.Storage.Close();
                player.SetMenu(false);
                Call(hud, "Update");
                game.World.SetBlock(cell, original);
                Set(player, "Inventory", inventory);
                Set(game, "Drops", originalDrops);
                player.SetMenu(menu);
                Call(hud, "Refresh");
                Call(hud, "Update");
                UnityEngine.Object.Destroy(drops.gameObject);
                if (File.Exists(path))
                    File.Delete(path);
                if (File.Exists(path + ".bak"))
                    File.Delete(path + ".bak");
            }
        }
    }
}
