using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace EasyCraft.Editor
{
    public static class GrassChecks
    {
        static void Check(bool ok, string message)
        {
            if (!ok)
                throw new Exception("Grass check: " + message);
        }

        [MenuItem("EasyCraft/Check Grass")]
        public static void Run()
        {
            var content = ContentRegistry.Load();
            foreach (var biome in content.Biomes.Skip(1))
            {
                var left = GrassMeshBuilder.Style(content, biome.minClimate - .00001f);
                var right = GrassMeshBuilder.Style(content, biome.minClimate + .00001f);
                Check(
                    Vector4.Distance(left.Base, right.Base) < .002f
                        && Mathf.Abs(left.Density - right.Density) < .002f,
                    "continuous biome transition: " + biome.id
                );
            }
            var obj = new GameObject("Grass checks");
            var world = obj.AddComponent<VoxelWorld>();
            world.Initialize(content, content.Settings.seed);
            Mesh first = null,
                second = null,
                after = null,
                uploaded = null;
            try
            {
                var key = new Vector2Int(0, 0);
                first = GrassMeshBuilder.Build(world, key, out int count, false);
                second = GrassMeshBuilder.Build(world, key, out int repeat, false);
                Check(
                    count > 0 && count <= content.Grass.maxClumpsPerChunk && count == repeat,
                    "bounded deterministic count"
                );
                Check(
                    first.vertices.SequenceEqual(second.vertices)
                        && first.colors32.SequenceEqual(second.colors32),
                    "deterministic mesh and color"
                );
                Check(
                    first.vertexCount == count * 8 && first.triangles.Length == count * 12,
                    "two crossed cards per tuft"
                );
                var anchors = first.uv2;
                var root = anchors[0];
                int x = Mathf.FloorToInt(root.x),
                    z = Mathf.FloorToInt(root.y),
                    h = world.Generator.Height(x, z);
                world.RestoreEdit(new Vector3Int(x, h + 1, z), "stone");
                after = GrassMeshBuilder.Build(world, key, out int blocked, false);
                Check(blocked < count, "grass removed under a placed block");
                uploaded = GrassMeshBuilder.Build(world, key, out _);
                Check(!uploaded.isReadable, "CPU copy released after upload");
                var packed = ContentRegistry.Load("resources://EasyCraftContent");
                Check(packed.Grass.distance == content.Grass.distance, "web JSON content snapshot");
                var shader = Resources.Load<Shader>("Grass");
                Check(shader && !ShaderUtil.ShaderHasError(shader), "grass shader compiled");
                Debug.Log(
                    $"Grass checks PASSED: {count} tufts, {first.vertexCount} vertices, deterministic positions/colors, biome continuity, block placement invalidation, no retained CPU mesh copy."
                );
            }
            finally
            {
                if (first)
                    UnityEngine.Object.DestroyImmediate(first);
                if (second)
                    UnityEngine.Object.DestroyImmediate(second);
                if (after)
                    UnityEngine.Object.DestroyImmediate(after);
                if (uploaded)
                    UnityEngine.Object.DestroyImmediate(uploaded);
                UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        public static string Gameplay()
        {
            var game = UnityEngine.Object.FindFirstObjectByType<EasyCraftGame>();
            var player = game.Player;
            var world = game.World;
            player.SetMenu(true);
            var p = Vector3Int.FloorToInt(player.transform.position + new Vector3(2, 0, 2));
            p.y = world.Content.Settings.worldHeight - 4;
            var below = p + Vector3Int.down;
            world.EnsureChunk(world.ChunkAt(p));
            string oldPlant = world.Content.Block(world.Sample(p)).id,
                oldGround = world.Content.Block(world.Sample(below)).id;
            int before = player.Inventory.Count("wild_grass");
            int selected = player.SelectedSlot;
            var held = player.Inventory.Slots[selected];
            player.Inventory.Slots[selected] = new ItemStack();
            var originalDrops = game.Drops;
            var drops = new GameObject("Grass check drops").AddComponent<DroppedItemSystem>();
            drops.enabled = false;
            drops.Initialize(player, null);
            var dropsField = typeof(EasyCraftGame).GetField(
                "<Drops>k__BackingField",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
            );
            dropsField.SetValue(game, drops);
            Vector3 cameraPos = player.View.transform.localPosition;
            Quaternion cameraRot = player.View.transform.localRotation;
            try
            {
                world.SetBlock(below, "stone");
                Check(world.SetBlock(p, "wild_grass"), "place grass as a logical block");
                var ray = new Ray((Vector3)p + new Vector3(.5f, .5f, -2), (Vector3)Vector3.forward);
                Check(
                    world.RaycastVegetation(ray, 5, out var picked, out _) && picked == p,
                    "select grass without a collider"
                );
                var complete = typeof(PlayerController).GetMethod(
                    "CompleteMining",
                    System.Reflection.BindingFlags.Instance
                        | System.Reflection.BindingFlags.NonPublic
                );
                Check(
                    (bool)complete.Invoke(player, new object[] { p }),
                    "normal player mining completion"
                );
                Check(
                    world.Sample(p) == 0
                        && player.Inventory.Count("wild_grass") == before
                        && drops.Snapshot().All(d => d.item != "wild_grass"),
                    "grass breaks by hand without dropping the block"
                );
                Check(
                    !world.Edits.Any(e => e.Key == p && e.Value != 0),
                    "placed-and-broken grass does not resurrect"
                );
                Vector3Int natural = default;
                string naturalId = null;
                var key = world.ChunkAt(player.transform.position);
                int size = world.Content.Settings.chunkSize;
                for (int x = key.x * size; x < (key.x + 1) * size && naturalId == null; x++)
                for (int z = key.y * size; z < (key.y + 1) * size; z++)
                {
                    var candidate = new Vector3Int(x, world.Generator.Height(x, z) + 1, z);
                    var block = world.Content.Block(world.Sample(candidate));
                    if (
                        block.vegetation
                        && world.Generator.Sample(candidate.x, candidate.y, candidate.z)
                            == world.Sample(candidate)
                    )
                    {
                        natural = candidate;
                        naturalId = block.id;
                        break;
                    }
                }
                Check(naturalId != null, "natural grass present in biome");
                try
                {
                    world.SetBlock(natural, "air");
                    Check(
                        world.Edits.Any(e => e.Key == natural && e.Value == 0),
                        "natural grass removal persists as air"
                    );
                }
                finally
                {
                    world.SetBlock(natural, naturalId);
                }
                world.SetBlock(p, "wild_grass");
                world.SetBlock(below, "air");
                Check(world.Sample(p) == 0, "grass loses support");
                return "PASS: grass block placement, collider-free targeting, normal mining/drop, saved removal, support removal.";
            }
            finally
            {
                world.SetBlock(p, "air");
                world.SetBlock(below, oldGround);
                if (oldPlant != "air")
                    world.SetBlock(p, oldPlant);
                dropsField.SetValue(game, originalDrops);
                player.Inventory.Slots[selected] = held;
                player.Inventory.SignalChanged();
                UnityEngine.Object.Destroy(drops.gameObject);
                player.View.transform.localPosition = cameraPos;
                player.View.transform.localRotation = cameraRot;
                player.SetMenu(true);
            }
        }
    }
}
