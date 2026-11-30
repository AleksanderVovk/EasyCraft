using System;
using System.IO;
using UnityEngine;

namespace EasyCraft.Editor
{
    public static class RuntimeChecks
    {
        static void Check(bool condition, string message)
        {
            if (!condition)
                throw new Exception("Runtime check: " + message);
        }

        public static string Run()
        {
            var game = UnityEngine.Object.FindFirstObjectByType<EasyCraftGame>();
            Check(game && game.Player, "running game");
            var world = game.World;
            var player = game.Player;
            player.SetMenu(true);
            var center = world.ChunkAt(player.transform.position);
            int size = world.Content.Settings.chunkSize;
            var p = new Vector3Int(
                center.x * size + size - 1,
                world.Content.Settings.worldHeight - 4,
                center.y * size + size - 1
            );
            string original = world.Content.Block(world.Sample(p)).id;
            string path = Path.Combine(
                Application.temporaryCachePath,
                "EasyCraftChecks",
                Guid.NewGuid() + ".json"
            );
            GameObject clone = null;
            try
            {
                Check(world.SetBlock(p, "glass"), "place block");
                foreach (var chunk in world.GetComponentsInChildren<VoxelChunk>())
                    if (chunk.Coordinate == world.ChunkAt(p))
                        chunk.Rebuild();
                Physics.SyncTransforms();
                Check(
                    Physics.Raycast(
                        (Vector3)p + new Vector3(.5f, 2, .5f),
                        Vector3.down,
                        out var hit,
                        3
                    ) && hit.collider.GetComponent<VoxelChunk>(),
                    "placed block has collider"
                );
                Check(Mathf.Abs(hit.point.y - (p.y + 1)) < .01f, "collider at correct height");
                var service = new SaveService(path);
                service.Save(world, player);
                var save = service.Load();
                Check(
                    save.seed == world.Generator.Seed
                        && save.edits.Exists(e =>
                            e.x == p.x && e.y == p.y && e.z == p.z && e.block == "glass"
                        ),
                    "save stable block ID"
                );
                clone = new GameObject("Save restoration check");
                var restored = clone.AddComponent<VoxelWorld>();
                restored.Initialize(world.Content, save.seed);
                foreach (var e in save.edits)
                    restored.RestoreEdit(new Vector3Int(e.x, e.y, e.z), e.block);
                Check(
                    restored.Content.Block(restored.Sample(p)).id == "glass",
                    "restore edited terrain"
                );
                var inventory = new Inventory(world.Content);
                inventory.Restore(save.inventory);
                for (int i = 0; i < Inventory.SlotCount; i++)
                    Check(
                        inventory.Slots[i].item == player.Inventory.Slots[i].item
                            && inventory.Slots[i].count == player.Inventory.Slots[i].count,
                        "inventory round trip"
                    );
                service.Save(world, player);
                File.WriteAllText(path, "{broken");
                Check(service.Load().seed == save.seed, "recover backup after corrupt primary");
                Check(world.SetBlock(p, "air"), "remove block");
                foreach (var chunk in world.GetComponentsInChildren<VoxelChunk>())
                    if (chunk.Coordinate == world.ChunkAt(p))
                        chunk.Rebuild();
                Check(
                    !Physics.Raycast((Vector3)p + new Vector3(.5f, 2, .5f), Vector3.down, 3),
                    "remove collider"
                );
                var definition = world.Content.Mobs["pig"];
                var mob = new GameObject("Mob check").AddComponent<MobActor>();
                mob.transform.position = player.transform.position + Vector3.right * 3;
                mob.Initialize(world, player, definition);
                mob.Damage(1, player.transform.position);
                Check(mob.Health == definition.health - 1, "JSON mob health and damage");
                UnityEngine.Object.Destroy(mob.gameObject);
                return "PASSED: placement/removal colliders, save/load IDs, inventory round trip, backup recovery, mob health.";
            }
            finally
            {
                world.SetBlock(p, original);
                if (clone)
                    UnityEngine.Object.Destroy(clone);
                // Only unique, explicitly created test files in temporaryCachePath are removed.
                foreach (
                    string file in Directory.GetFiles(
                        Path.GetDirectoryName(path),
                        Path.GetFileName(path) + "*"
                    )
                )
                    File.Delete(file);
            }
        }
    }
}
