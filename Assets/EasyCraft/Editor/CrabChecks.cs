using System;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace EasyCraft.Editor
{
    public static class CrabChecks
    {
        static void Check(bool ok, string message)
        {
            if (!ok)
                throw new Exception("Crab check: " + message);
        }

        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        static void Set(object target, string property, object value) =>
            target
                .GetType()
                .GetField("<" + property + ">k__BackingField", Private)
                .SetValue(target, value);

        public static void Run()
        {
            EasyCraftSetup.RebuildAtlas();
            LocalizationSetup.Prepare();
            LocalizationChecks.Run();
            var c = ContentRegistry.Load();
            Check(c.Mobs["crab_king"].health == 60, "king health");
            Check(!c.Dragon.spawnEnabled && !c.Dragon.generateDungeon, "dragon remains disabled");
            var furnace = new Inventory(c, 3);
            furnace.Slots[0] = new ItemStack { item = "raw_crab", count = 2 };
            furnace.Slots[1] = new ItemStack { item = "coal", count = 1 };
            var state = new FurnaceState();
            for (int i = 0; i < 161; i++)
                state.Tick(furnace, c.Furnaces, c, .1f);
            Check(
                furnace.Slots[0].Empty
                    && furnace.Slots[2].item == "cooked_crab"
                    && furnace.Slots[2].count == 2,
                "cooking and conservation"
            );
            var inventory = new Inventory(c);
            inventory.Add("crab_shell", 18);
            foreach (string part in new[] { "helmet", "chestplate", "leggings", "boots" })
                Check(
                    inventory.Craft(c.Recipes.First(r => r.id == "crab_" + part)),
                    "armor recipe " + part
                );
            Check(inventory.Count("crab_shell") == 0, "armor material cost");
            Check(
                Mathf.Abs(
                    c.Items.Values.Where(i => i.armorStyle == "crab_shell")
                        .Sum(i => i.armorProtection) - .35f
                ) < .0001f,
                "armor protection"
            );
            var root = new GameObject("Crab QA");
            try
            {
                var game = root.AddComponent<EasyCraftGame>();
                game.enabled = false;
                var world = new GameObject("QA world").AddComponent<VoxelWorld>();
                world.transform.SetParent(root.transform);
                world.Initialize(c, 1729, 2);
                world.enabled = false;
                Set(game, "World", world);
                var player = new GameObject("QA player").AddComponent<PlayerController>();
                player.transform.SetParent(root.transform);
                player.Initialize(world, new Inventory(c), new Vector3(0, 120, -8), null);
                player.enabled = false;
                Set(game, "Player", player);
                var drops = root.AddComponent<DroppedItemSystem>();
                drops.Initialize(player, null);
                drops.enabled = false;
                Set(game, "Drops", drops);
                var spawner = root.AddComponent<MobSpawner>();
                spawner.World = world;
                spawner.Player = player;
                spawner.enabled = false;
                Set(game, "Spawner", spawner);
                var actors = new MobActor[2];
                for (int i = 0; i < 2; i++)
                {
                    var actor = new GameObject(
                        i == 0 ? "Crab" : "King Crab"
                    ).AddComponent<MobActor>();
                    actor.transform.SetParent(root.transform);
                    actor.transform.position = new Vector3(i == 0 ? -2 : 1.5f, 0, 0);
                    actor.Initialize(world, player, c.Mobs[i == 0 ? "crab" : "crab_king"]);
                    actor.enabled = false;
                    actors[i] = actor;
                    var skin = actor.GetComponentInChildren<SkinnedMeshRenderer>();
                    Check(
                        skin && skin.bones.Length == 9 && skin.sharedMesh.vertexCount > 500,
                        "crab mesh and claw bones"
                    );
                    Check(
                        actor.GetComponentsInChildren<BoxCollider>().Length >= 2,
                        "body and head hitboxes"
                    );
                }
                float small = actors[0]
                    .GetComponentInChildren<SkinnedMeshRenderer>()
                    .sharedMesh.bounds.size.x;
                float large = actors[1]
                    .GetComponentInChildren<SkinnedMeshRenderer>()
                    .sharedMesh.bounds.size.x;
                Check(Mathf.Abs(large / small - 2.6f) < .01f, "king proportions");
                actors[0].Damage(999, Vector3.back);
                var first = drops.Snapshot();
                Check(
                    first.Any(d => d.item == "raw_crab" && d.count >= 1 && d.count <= 2)
                        && !first.Any(d => d.item == "crab_shell"),
                    "small crab actual drop"
                );
                actors[1].Damage(999, Vector3.back);
                Check(
                    drops
                        .Snapshot()
                        .Any(d => d.item == "crab_shell" && d.count >= 1 && d.count <= 3),
                    "king actual shell drop"
                );
                // Check natural sandy coastline, rather than accepting any desert sand.
                bool shore = false;
                var perch = typeof(MobSpawner).GetMethod(
                    "TryShorePerch",
                    BindingFlags.Static | BindingFlags.NonPublic
                );
                for (int x = -160; x <= 160 && !shore; x += 4)
                for (int z = -160; z <= 160 && !shore; z += 4)
                {
                    int y = world.Generator.Height(x, z);
                    if (
                        y < world.Content.Settings.seaLevel
                        || y > world.Content.Settings.seaLevel + 3
                    )
                        continue;
                    if (world.Generator.Sample(x, y, z) != c.BlockId("sand"))
                        continue;
                    var key = world.ChunkAt(new Vector3(x, 0, z));
                    world.EnsureChunk(key);
                    var args = new object[] { world, x, z, Vector3.zero };
                    shore = (bool)perch.Invoke(null, args);
                }
                Check(shore, "natural sandy shore found for crab spawning");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
            WebContentPreparation.Prepare();
            Debug.Log(
                "CRAB_CHECKS_PASS: models, hitboxes, 60 HP, actual meat/shell drops, cooking, all armor recipes, 35% protection, natural sandy shoreline, translations and Web content."
            );
        }
    }
}
