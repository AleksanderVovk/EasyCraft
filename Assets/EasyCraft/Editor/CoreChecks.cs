using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace EasyCraft.Editor
{
    /// <summary>Dependency-free checks executable from the menu and in batch mode.</summary>
    public static class CoreChecks
    {
        static void Check(bool condition, string message)
        {
            if (!condition)
                throw new Exception("EasyCraft check failed: " + message);
        }

        public static void Run()
        {
            var c = ContentRegistry.Load();
            var a = new TerrainGenerator(c, c.Settings.seed);
            var b = new TerrainGenerator(c, c.Settings.seed);
            foreach (int x in new[] { -33, -16, -1, 0, 15, 16, 39 })
            foreach (int z in new[] { -17, 0, 16 })
                for (int y = 0; y < c.Settings.worldHeight; y += 3)
                    Check(
                        a.Sample(x, y, z) == b.Sample(x, y, z),
                        "deterministic terrain at negative coordinates"
                    );
            var inventory = new Inventory(c);
            Check(inventory.Add("oak_log", 1), "add log");
            Check(inventory.Craft(c.Recipes.First(r => r.id == "planks")), "craft planks");
            Check(
                inventory.Slots.Sum(s => s.item == "oak_planks" ? s.count : 0) == 4,
                "recipe output"
            );
            string before = JsonUtility.ToJson(new StackWrapper { slots = inventory.Slots });
            Check(
                !inventory.Craft(c.Recipes.First(r => r.id == "iron_pickaxe")),
                "reject missing ingredients"
            );
            Check(
                before == JsonUtility.ToJson(new StackWrapper { slots = inventory.Slots }),
                "failed craft must not mutate inventory"
            );
            var full = new Inventory(c);
            Check(
                full.Add("dirt", Inventory.SlotCount * c.Items["dirt"].maxStack),
                "fill inventory"
            );
            Check(
                !full.Add("apple", 1)
                    && full.Slots.Sum(s => s.count)
                        == Inventory.SlotCount * c.Items["dirt"].maxStack,
                "overflow must be atomic"
            );
            var blocked = new Inventory(c);
            blocked.Add("oak_log", 2);
            blocked.Add("dirt", (Inventory.SlotCount - 1) * c.Items["dirt"].maxStack);
            before = JsonUtility.ToJson(new StackWrapper { slots = blocked.Slots });
            Check(
                !blocked.Craft(c.Recipes.First(r => r.id == "planks")),
                "reject craft with no output space"
            );
            Check(
                before == JsonUtility.ToJson(new StackWrapper { slots = blocked.Slots }),
                "craft rollback after consuming inputs"
            );
            var texture = AtlasBuilder.Build(c.Atlas);
            Check(
                texture.width == c.Atlas.columns * 8
                    && texture.height == c.Atlas.rows * 8
                    && texture.mipmapCount == 1,
                "atlas dimensions"
            );
            UnityEngine.Object.DestroyImmediate(texture);
            var go = new GameObject("Core check world");
            var world = go.AddComponent<VoxelWorld>();
            world.Initialize(c, c.Settings.seed);
            var p = new Vector3Int(-1, 12, -17);
            world.RestoreEdit(p, "glass");
            Check(
                world.Content.Block(world.Sample(p)).id == "glass"
                    && world.ChunkAt(p) == new Vector2Int(-1, -2),
                "negative chunk edits"
            );
            world.RestoreEdit(p, "air");
            Check(world.Sample(p) == 0, "removed blocks remain air");
            UnityEngine.Object.DestroyImmediate(go);
            Debug.Log(
                "EasyCraft core checks PASSED: JSON links, terrain determinism, inventory, crafting rollback, atlas, negative chunks, edits."
            );
        }

        [Serializable]
        sealed class StackWrapper
        {
            public ItemStack[] slots;
        }
    }
}
