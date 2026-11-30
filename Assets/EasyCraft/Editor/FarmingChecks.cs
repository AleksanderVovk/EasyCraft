using System;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace EasyCraft.Editor
{
    public static class FarmingChecks
    {
        static void Check(bool ok, string name)
        {
            if (!ok)
                throw new Exception("Farming check: " + name);
        }

        static void Set(EasyCraftGame g, string name, object value) =>
            typeof(EasyCraftGame)
                .GetField(
                    "<" + name + ">k__BackingField",
                    BindingFlags.Instance | BindingFlags.NonPublic
                )
                .SetValue(g, value);

        public static void Run()
        {
            var c = ContentRegistry.Load();
            var s = c.Farming;
            foreach (string id in new[] { "short_grass", "wild_grass", "dry_grass" })
            {
                var grass = c.Blocks[id];
                Check(
                    FarmingService.Loot(grass, s, .14999f, 0).Single().item == "millet_seed",
                    "15 percent seed chance, no grass by hand"
                );
                Check(
                    FarmingService.Loot(grass, s, .15f, 0).Count == 0,
                    "15 percent miss boundary"
                );
                Check(
                    FarmingService.Loot(grass, s, .15f, 0, c.Items["wood_sword"]).Single().item
                        == id,
                    "swords collect grass for crafting"
                );
            }
            foreach (float roll in new[] { 0f, .5f, .9999f, 1f })
            {
                var loot = FarmingService.Loot(c.Blocks["millet_crop_7"], s, 1, roll);
                Check(loot.Single(x => x.item == "millet").count == 1, "mature grain");
                int n = loot.Single(x => x.item == "millet_seed").count;
                Check(n >= 2 && n <= 4, "seed range");
            }
            var early = FarmingService.Loot(c.Blocks["millet_crop_3"], s, 0, 0);
            Check(
                early.Count == 1 && early[0].item == "millet_seed" && early[0].count == 1,
                "early harvest"
            );
            var root = new GameObject("Farming QA");
            try
            {
                var g = root.AddComponent<EasyCraftGame>();
                var w = new GameObject("QA World").AddComponent<VoxelWorld>();
                w.transform.SetParent(root.transform);
                w.Initialize(c, c.Settings.seed);
                Set(g, "World", w);
                var p = new Vector3Int(2, c.Settings.worldHeight - 5, 2);
                w.RestoreEdit(p, "air");
                w.RestoreEdit(p + Vector3Int.down, "dirt");
                for (int y = p.y + 1; y < c.Settings.worldHeight; y++)
                    w.RestoreEdit(new Vector3Int(p.x, y, p.z), "air");
                w.EnsureChunk(Vector2Int.zero);
                var inv = new Inventory(c);
                inv.Add("millet_seed", 3);
                var player = new GameObject("QA Player").AddComponent<PlayerController>();
                player.transform.SetParent(root.transform);
                player.Initialize(w, inv, new Vector3(8, p.y, 8), null);
                Set(g, "Player", player);
                var drops = new GameObject("QA Drops").AddComponent<DroppedItemSystem>();
                drops.transform.SetParent(root.transform);
                drops.Initialize(player, null);
                Set(g, "Drops", drops);
                var farm = root.AddComponent<FarmingService>();
                Set(g, "Farming", farm);
                farm.Initialize(g, null);
                typeof(PlayerController)
                    .GetMethod("Use", BindingFlags.NonPublic | BindingFlags.Instance)
                    .Invoke(player, new object[] { p });
                Check(
                    w.Content.Block(w.Sample(p)).cropStage == 0 && inv.Slots[0].count == 2,
                    "actual planting consumes one seed"
                );
                var seedBlock = c.Blocks["millet_crop_0"];
                Check(!FarmingService.Plant(w, p, seedBlock), "cannot replace crop");
                farm.Tick(s.stageSeconds * .5f);
                Check(w.Content.Block(w.Sample(p)).cropStage == 0, "partial growth");
                string saved = JsonUtility.ToJson(new SaveData { crops = farm.Snapshot() });
                var restored = JsonUtility.FromJson<SaveData>(saved);
                Check(
                    Mathf.Abs(restored.crops[0].progress - s.stageSeconds * .5f) < .01,
                    "timer serialization"
                );
                farm.ApplyProgress(restored.crops);
                farm.Tick(s.stageSeconds * .51f);
                Check(w.Content.Block(w.Sample(p)).cropStage == 1, "resumes partial timer");
                w.SetNetworkBlock(p + Vector3Int.up, "stone");
                farm.Tick(s.stageSeconds * 2);
                Check(w.Content.Block(w.Sample(p)).cropStage == 1, "roof blocks growth");
                w.SetNetworkBlock(p + Vector3Int.up, "air");
                farm.Tick(s.stageSeconds * 7);
                Check(w.Content.Block(w.Sample(p)).cropStage == 7, "full growth");
                var mine = typeof(PlayerController).GetMethod(
                    "CompleteMining",
                    BindingFlags.NonPublic | BindingFlags.Instance
                );
                Check((bool)mine.Invoke(player, new object[] { p }), "actual crop harvest");
                var harvested = drops.Snapshot();
                Check(
                    inv.Count("millet") == 0 && inv.Count("millet_seed") == 2,
                    "harvest does not add directly to inventory"
                );
                Check(
                    harvested.Single(d => d.item == "millet").count == 1
                        && harvested.Single(d => d.item == "millet_seed").count >= 2
                        && harvested.All(d => d.position == (Vector3)p + Vector3.one * .5f),
                    "crop drops at mined cell"
                );
                Check(
                    !(bool)mine.Invoke(player, new object[] { p })
                        && drops.Count == harvested.Count,
                    "repeat mining does not duplicate loot"
                );
                var stone = p + Vector3Int.right;
                w.SetBlock(stone, "stone");
                Check(
                    (bool)mine.Invoke(player, new object[] { stone })
                        && inv.Count("cobblestone") == 0
                        && drops
                            .Snapshot()
                            .Any(d =>
                                d.item == "cobblestone"
                                && d.count == 1
                                && d.position == (Vector3)stone + Vector3.one * .5f
                            ),
                    "solid block drops at its cell"
                );
                Check(FarmingService.Plant(w, p, seedBlock), "replant");
                w.SetNetworkBlock(p + new Vector3Int(1, -1, 0), "water");
                farm.Tick(s.stageSeconds * .51f);
                Check(w.Content.Block(w.Sample(p)).cropStage == 1, "water doubles growth");
                int before = drops.Snapshot().Sum(x => x.count);
                w.SetNetworkBlock(p + Vector3Int.down, "air");
                Check(
                    w.Sample(p) == 0 && drops.Snapshot().Sum(x => x.count) == before + 1,
                    "lost soil drops one seed"
                );
                w.SetNetworkBlock(p + Vector3Int.down, "stone");
                Check(!FarmingService.Plant(w, p, seedBlock), "reject stone");
                var distant = new Vector3Int(1000, p.y, 1000);
                w.RestoreEdit(distant, "air");
                w.RestoreEdit(distant + Vector3Int.down, "grass");
                Check(FarmingService.Plant(w, distant, seedBlock), "unloaded planting");
                w.SetNetworkBlock(distant + Vector3Int.down, "air");
                Check(w.Sample(distant) == 0, "unloaded support cleanup");
                inv.Add("millet", 3);
                Check(inv.Craft(c.Recipes.Single(x => x.id == "millet_bread")), "bread recipe");
                Check(inv.Slots.Any(x => x.item == "millet_bread" && x.count == 1), "bread output");
                // The actual save path is isolated from the player's world.
                var path = System.IO.Path.Combine(
                    Application.dataPath,
                    "../Temp/farming-check-save.json"
                );
                new SaveService(path).Save(w, player);
                Check(new SaveService(path).Load().crops != null, "save service round trip");
                Debug.Log(
                    "FARMING_CHECKS_PASS: chance boundaries, seed range, planting, growth, water, roof, save timers, harvesting, soil loss, unloaded chunks, bread."
                );
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
