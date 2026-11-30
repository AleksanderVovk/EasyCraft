using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace EasyCraft.Editor
{
    public static class InventoryChecks
    {
        static void Check(bool value, string message)
        {
            if (!value)
                throw new Exception("Inventory check: " + message);
        }

        static void Call(object target, string method) =>
            target
                .GetType()
                .GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(target, null);

        static void Set(object target, string property, object value) =>
            target.GetType().GetProperty(property).SetValue(target, value);

        [MenuItem("EasyCraft/Check Inventory")]
        public static void Run()
        {
            var c = ContentRegistry.Load();
            var i = new Inventory(c);
            i.Add("dirt", 11);
            i.Click(0, true);
            Check(i.Cursor.count == 6 && i.Slots[0].count == 5, "odd half rounds up");
            i.Click(1, true);
            Check(i.Cursor.count == 5 && i.Slots[1].count == 1, "place one");
            i.Click(1);
            Check(i.Cursor.Empty && i.Slots[1].count == 6, "merge stack");
            i.Add("apple", 3);
            i.Click(0);
            i.Click(2);
            Check(i.Cursor.item == "apple" && i.Slots[2].item == "dirt", "swap different items");
            i.ReturnCursor();
            Check(
                i.Cursor.Empty && i.Count("apple") == 3 && i.Count("dirt") == 11,
                "return cursor after swap"
            );
            i = new Inventory(c);
            i.Add("dirt", 64);
            i.Click(0);
            i.Distribute(new[] { 1, 2, 3, 3, -1 }, false);
            Check(
                i.Slots[1].count == 21
                    && i.Slots[2].count == 21
                    && i.Slots[3].count == 21
                    && i.Cursor.count == 1,
                "even spread, duplicate targets, remainder"
            );
            i.Distribute(new[] { 4, 5 }, true);
            Check(
                i.Slots[4].count == 1 && i.Slots[5].Empty && i.Cursor.Empty,
                "right spread cannot duplicate final item"
            );
            int limit = c.Items["dirt"].maxStack;
            i.Add("dirt", limit - 64);
            i.Click(1);
            i.Collect();
            Check(
                i.Cursor.count == limit && i.Slots.All(s => s.Empty),
                "double click collect up to max"
            );
            i.Click(9);
            i.QuickMove(9);
            Check(i.Slots[9].Empty && i.Slots[0].count == limit, "shift backpack to hotbar");
            i.QuickMove(0);
            Check(i.Slots[0].Empty && i.Slots[9].count == limit, "shift hotbar to backpack");
            i = new Inventory(c);
            i.Add("dirt", Inventory.SlotCount * limit);
            i.Click(0, true);
            i.Add("apple", 1);
            i.ReturnCursor();
            Check(
                i.Cursor.Empty && i.Count("dirt") == Inventory.SlotCount * limit,
                "close fills original partial stack"
            );
            i.Click(0);
            i.Add("apple", 1);
            i.ReturnCursor();
            Check(i.Cursor.count == limit, "full inventory retains cursor for safe drop");
            var roundtrip = JsonUtility.FromJson<SaveData>(
                JsonUtility.ToJson(
                    new SaveData
                    {
                        inventory = i.Slots,
                        cursor = i.Cursor.Copy(),
                        drops = new List<DroppedItemData>
                        {
                            new DroppedItemData
                            {
                                item = "dirt",
                                count = 5,
                                position = Vector3.one,
                            },
                        },
                    }
                )
            );
            var restored = new Inventory(c);
            restored.Restore(roundtrip.inventory);
            restored.RestoreCursor(roundtrip.cursor);
            Check(
                restored.Cursor.count == limit && roundtrip.drops[0].count == 5,
                "cursor and ground items serialize"
            );
            // Conservation across arbitrary input sequences, including maxStack=1 tools.
            i = new Inventory(c);
            i.Add("dirt", 171);
            i.Add("apple", 73);
            i.Add("wood_pickaxe", 1);
            var totals = new Dictionary<string, int>
            {
                { "dirt", 171 },
                { "apple", 73 },
                { "wood_pickaxe", 1 },
            };
            var random = new System.Random(8147);
            for (int n = 0; n < 10000; n++)
            {
                int slot = random.Next(Inventory.SlotCount);
                switch (random.Next(6))
                {
                    case 0:
                        i.Click(slot);
                        break;
                    case 1:
                        i.Click(slot, true);
                        break;
                    case 2:
                        i.QuickMove(slot);
                        break;
                    case 3:
                        i.Collect();
                        break;
                    case 4:
                        i.Distribute(
                            new[] { slot, random.Next(27), random.Next(27) },
                            random.Next(2) == 0
                        );
                        break;
                    case 5:
                        i.ReturnCursor();
                        break;
                }
                foreach (var pair in totals)
                    Check(
                        i.Count(pair.Key) + (i.Cursor.item == pair.Key ? i.Cursor.count : 0)
                            == pair.Value,
                        "item conservation at " + n
                    );
                foreach (var s in i.Slots.Concat(new[] { i.Cursor }))
                    Check(
                        s.Empty || s.count > 0 && s.count <= c.Items[s.item].maxStack,
                        "stack limit"
                    );
            }
            Debug.Log(
                "PASS: inventory split, merge, swap, distribution, quick move, collect, overflow, JSON and 10,000 conservation operations."
            );
        }

        [MenuItem("EasyCraft/Check Inventory In Play Mode")]
        public static void RunPlay()
        {
            Check(Application.isPlaying, "start Play mode first");
            var game = UnityEngine.Object.FindFirstObjectByType<EasyCraftGame>();
            var player = game.Player;
            var hud = UnityEngine.Object.FindFirstObjectByType<GameHud>();
            var originalInventory = player.Inventory;
            var originalDrops = game.Drops;
            bool menu = player.MenuOpen;
            var fixture = new GameObject("Inventory test drops").AddComponent<DroppedItemSystem>();
            fixture.enabled = false;
            var test = new Inventory(player.World.Content);
            test.Add("dirt", 11);
            string savePath = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                "EasyCraft-inventory-check-" + Guid.NewGuid() + ".json"
            );
            bool hudEnabled = hud.enabled;
            try
            {
                hud.enabled = false;
                Set(player, "Inventory", test);
                Set(game, "Drops", fixture);
                fixture.Initialize(player, null);
                player.SetMenu(true);
                Call(hud, "Update");
                Canvas.ForceUpdateCanvases();
                var panel = (RectTransform)
                    typeof(GameHud)
                        .GetField("inventoryPanel", BindingFlags.NonPublic | BindingFlags.Instance)
                        .GetValue(hud);
                var slot = panel
                    .GetComponentsInChildren<RectTransform>()
                    .First(t => t.name == "Slot 0");
                var slot1 = panel
                    .GetComponentsInChildren<RectTransform>()
                    .First(t => t.name == "Slot 1");
                Vector2 Center(RectTransform r) =>
                    RectTransformUtility.WorldToScreenPoint(null, r.TransformPoint(r.rect.center));
                bool previousLeft = false,
                    previousRight = false;
                void Pointer(Vector2 p, bool left = false, bool right = false)
                {
                    typeof(GameHud)
                        .GetMethod(
                            "ProcessInventoryPointer",
                            BindingFlags.Instance | BindingFlags.NonPublic
                        )
                        .Invoke(
                            hud,
                            new object[]
                            {
                                p,
                                left && !previousLeft,
                                right && !previousRight,
                                !left && previousLeft,
                                !right && previousRight,
                            }
                        );
                    previousLeft = left;
                    previousRight = right;
                }
                Pointer(Center(slot), right: true);
                Pointer(Center(slot));
                Check(test.Cursor.count == 6 && test.Slots[0].count == 5, "UI right pickup");
                Pointer(Center(slot1), right: true);
                Pointer(Center(slot1));
                Check(test.Slots[1].count == 1 && test.Cursor.count == 5, "UI right place");
                Pointer(Center(slot1), left: true);
                Pointer(Center(slot1));
                Check(test.Slots[1].count == 6 && test.Cursor.Empty, "UI left merge");
                Pointer(Center(slot), left: true);
                Pointer(new Vector2(2, Screen.height / 2), left: true);
                Pointer(new Vector2(2, Screen.height / 2));
                Check(
                    test.Cursor.Empty
                        && test.Slots[0].Empty
                        && fixture.Snapshot().Sum(d => d.count) == 5,
                    "UI drag outside creates ground stack"
                );
                test.Click(1, true);
                var service = new SaveService(savePath);
                service.Save(player.World, player);
                var saved = service.Load();
                Check(
                    saved.cursor.count == 3
                        && saved.drops.Sum(d => d.count) == 5
                        && saved.inventory[1].count == 3,
                    "actual save includes cursor and thrown stack"
                );
                // Partial pickup leaves the remainder in the world.
                int limit = player.World.Content.Items["dirt"].maxStack;
                var full = new Inventory(player.World.Content);
                full.Add("dirt", Inventory.SlotCount * limit - 2);
                Set(player, "Inventory", full);
                var data = fixture.Snapshot()[0];
                var field = typeof(DroppedItemSystem).GetField(
                    "drops",
                    BindingFlags.NonPublic | BindingFlags.Instance
                );
                var list = (System.Collections.IList)field.GetValue(fixture);
                var drop = list[0];
                var type = drop.GetType();
                var actual = (DroppedItemData)type.GetField("Data").GetValue(drop);
                actual.position = player.transform.position + Vector3.up * .9f;
                type.GetField("PickupAt").SetValue(drop, -1f);
                type.GetField("Velocity").SetValue(drop, Vector3.zero);
                player.SetMenu(false);
                Physics.SyncTransforms();
                Call(fixture, "Update");
                Check(
                    full.Count("dirt") == Inventory.SlotCount * limit
                        && fixture.Snapshot()[0].count == 3,
                    "partial ground pickup"
                );
                full.RemoveAt(0, 3);
                typeof(DroppedItemSystem)
                    .GetField("nextPickup", BindingFlags.NonPublic | BindingFlags.Instance)
                    .SetValue(fixture, -1f);
                Call(fixture, "Update");
                Check(
                    fixture.Count == 0 && full.Count("dirt") == Inventory.SlotCount * limit,
                    "pickup removes empty ground stack"
                );
                Debug.Log(
                    "PASS: UI mouse split/place/merge, drag outside, actual save roundtrip, partial/full ground pickup. Player inventory restored."
                );
            }
            finally
            {
                Set(player, "Inventory", originalInventory);
                Set(game, "Drops", originalDrops);
                player.SetMenu(menu);
                hud.enabled = hudEnabled;
                Call(hud, "Refresh");
                Call(hud, "Update");
                UnityEngine.Object.Destroy(fixture.gameObject);
                if (System.IO.File.Exists(savePath))
                    System.IO.File.Delete(savePath);
                if (System.IO.File.Exists(savePath + ".bak"))
                    System.IO.File.Delete(savePath + ".bak");
            }
        }
    }
}
