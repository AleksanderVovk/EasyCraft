using System;
using System.IO;
using UnityEngine;

namespace EasyCraft.Editor
{
    public static class WorldLibraryChecks
    {
        static void Check(bool value, string name)
        {
            if (!value)
                throw new Exception("World library check: " + name);
        }

        public static void Run()
        {
            string root = Path.Combine(
                Application.dataPath,
                "../Temp/WorldLibraryQA-" + Guid.NewGuid().ToString("N")
            );
            Directory.CreateDirectory(root);
            string legacy = Path.Combine(root, "default.json");
            var data = new SaveData
            {
                seed = 981,
                inventory = new ItemStack[0],
                health = 20,
                playerPosition = new Vector3(3, 34, 4),
            };
            data.edits.Add(
                new BlockEdit
                {
                    x = 7,
                    y = 24,
                    z = -9,
                    block = "oak_planks",
                }
            );
            File.WriteAllText(legacy, JsonUtility.ToJson(data));
            string original = File.ReadAllText(legacy);
            var lib = new WorldLibrary(Path.Combine(root, "Slots"), legacy);
            Check(lib.Worlds.Count == 1 && lib.Get(1).seed == 981, "legacy migration");
            Check(File.ReadAllText(legacy) == original, "legacy untouched");
            Check(
                new SaveService(lib.SavePath(1)).Load().edits[0].block == "oak_planks",
                "migration preserves edits"
            );
            var second = lib.Create("  Лесная долина  ");
            Check(second.id == 2 && second.name == "Лесная долина", "named second slot");
            Check(lib.SavePath(1) != lib.SavePath(2), "isolated save paths");
            bool rejected = false;
            try
            {
                lib.Create("Третий");
            }
            catch (InvalidOperationException)
            {
                rejected = true;
            }
            Check(rejected, "two world cap");
            string first = File.ReadAllText(lib.SavePath(1));
            File.WriteAllText(lib.SavePath(2), "SECOND WORLD");
            lib.Delete(2);
            Check(
                File.ReadAllText(lib.SavePath(1)) == first && !File.Exists(lib.SavePath(2)),
                "delete only requested slot"
            );
            var replacement = lib.Create("Новый мир");
            Check(
                replacement.id == 2 && !File.Exists(lib.SavePath(2)),
                "new slot never reuses old save"
            );
            var again = new WorldLibrary(Path.Combine(root, "Slots"), legacy);
            Check(again.Worlds.Count == 2 && again.Get(2).name == "Новый мир", "list persists");
            again.Delete(1);
            again.Delete(2);
            Check(
                new WorldLibrary(Path.Combine(root, "Slots"), legacy).Worlds.Count == 0,
                "deleted legacy does not reappear"
            );
            rejected = false;
            try
            {
                again.Create("   ");
            }
            catch (ArgumentException)
            {
                rejected = true;
            }
            Check(rejected, "empty name rejected");
            var content = ContentRegistry.Load();
            var go = new GameObject("Bounded World QA");
            try
            {
                var w = go.AddComponent<VoxelWorld>();
                w.Initialize(content, content.Settings.seed);
                foreach (int edge in new[] { WorldBounds.Min, WorldBounds.Max - 1 })
                    Check(WorldBounds.Contains(edge, edge), "inclusive inner edge");
                foreach (
                    var p in new[]
                    {
                        new Vector3Int(-1025, 12, 0),
                        new Vector3Int(1024, 12, 0),
                        new Vector3Int(0, 12, -1025),
                        new Vector3Int(0, 12, 1024),
                    }
                )
                {
                    Check(
                        w.Sample(p) == 0 && w.Generator.Sample(p.x, p.y, p.z) == 0,
                        "no terrain outside"
                    );
                    Check(
                        !w.SetNetworkBlock(p, "dirt") && !w.SetBlock(p, "dirt"),
                        "no edits outside"
                    );
                    w.RestoreEdit(p, "stone");
                    Check(w.Sample(p) == 0, "old edits cannot bypass border");
                }
                Check(WorldBounds.Max - WorldBounds.Min == 2048, "exact size");
                Check(
                    !WorldBounds.Chunk(new Vector2Int(64, 0), 16)
                        && WorldBounds.Chunk(new Vector2Int(63, 0), 16),
                    "chunk border"
                );
                w.EnsureChunk(new Vector2Int(64, 0));
                Check(w.LoadedChunks == 0, "outside chunks rejected");
                var p0 = new Vector3Int(1023, 50, 0);
                w.RestoreEdit(p0, "air");
                Check(w.SetNetworkBlock(p0, "dirt"), "last inside block editable");
                Check(
                    WorldBounds.Fits(WorldBounds.Clamp(new Vector3(2000, 32, -2000))),
                    "clamp respects player radius"
                );
                Physics.SyncTransforms();
                Check(
                    Physics.Raycast(new Vector3(1023, 40, 0), Vector3.right, out var hit, 3)
                        && hit.collider.name.StartsWith("World Boundary"),
                    "physical border collider"
                );
                Check(Resources.Load<Shader>("WorldBorder").isSupported, "border shader supported");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
            Debug.Log(
                "WORLD_LIBRARY_CHECKS_PASS: two slots, names, migration, independent deletion, recreation, exact 2048 bounds, chunks, edits, physical walls."
            );
        }
    }
}
