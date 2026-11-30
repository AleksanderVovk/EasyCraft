using System;
using UnityEngine;

namespace EasyCraft.Editor
{
    public static class FurnitureChecks
    {
        static void Check(bool value, string message)
        {
            if (!value)
                throw new Exception("Furniture check: " + message);
        }

        public static void Run()
        {
            var c = ContentRegistry.Load();
            var root = new GameObject("Temporary furniture checks");
            var w = root.AddComponent<VoxelWorld>();
            w.Initialize(c, c.Settings.seed);
            var cell = new Vector3Int(799, 50, 799);
            try
            {
                for (int x = -4; x <= 4; x++)
                for (int z = -4; z <= 4; z++)
                {
                    w.RestoreEdit(cell + new Vector3Int(x, -1, z), "stone");
                    for (int y = 0; y <= 4; y++)
                        w.RestoreEdit(cell + new Vector3Int(x, y, z), "air");
                }
                for (int x = 49; x <= 50; x++)
                for (int z = 49; z <= 50; z++)
                    w.EnsureChunk(new Vector2Int(x, z));
                foreach (string type in new[] { "bed", "door" })
                    for (int d = 0; d < 4; d++)
                    {
                        Check(FurnitureRules.Place(w, cell, type, d * 90), "place " + type + d);
                        var b = c.Block(w.Sample(cell));
                        var other = FurnitureRules.Other(cell, b);
                        Check(FurnitureRules.Pair(w, cell, b), "paired cells");
                        if (type == "door")
                        {
                            Check(FurnitureRules.Toggle(w, other), "toggle upper half");
                            Check(
                                c.Block(w.Sample(cell)).opened && c.Block(w.Sample(other)).opened,
                                "both door halves open"
                            );
                        }
                        w.SetNetworkBlock(other, "air");
                        Check(
                            w.Sample(cell) == 0 && w.Sample(other) == 0,
                            "breaking other half removes pair"
                        );
                    }
                w.SetNetworkBlock(cell + Vector3Int.up, "stone");
                Check(
                    !FurnitureRules.Place(w, cell, "door", 0) && w.Sample(cell) == 0,
                    "blocked second half rejects atomic placement"
                );
                w.SetNetworkBlock(cell + Vector3Int.up, "air");
                Check(FurnitureRules.Place(w, cell, "bed", 0), "bed place");
                Check(
                    FurnitureRules.BedSpawn(w, cell, out var bedPoint)
                        && Mathf.Abs(bedPoint.y - cell.y - .52f) < .001f,
                    "respawn on mattress"
                );
                foreach (var p in new[] { cell, cell + new Vector3Int(0, 0, 1) })
                    w.SetNetworkBlock(p + Vector3Int.up, "stone");
                Check(
                    FurnitureRules.BedSpawn(w, cell, out var side)
                        && side.y < cell.y + .1f
                        && FurnitureRules.FitsPlayer(w, side),
                    "low ceiling selects safe neighbor"
                );
                w.SetNetworkBlock(cell, "air");
                Check(!FurnitureRules.BedSpawn(w, cell, out _), "destroyed bed rejected");
                w.SetNetworkBlock(cell + Vector3Int.up, "air");
                w.SetNetworkBlock(cell + new Vector3Int(0, 1, 1), "air");
                var save = new SaveData { hasBedSpawn = true, bedSpawn = cell };
                var restored = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(save));
                Check(restored.hasBedSpawn && restored.bedSpawn == cell, "spawn save fields");
                Check(FurnitureRules.Place(w, cell, "door", 0), "door passage setup");
                Rebuild(w);
                var actor = new GameObject("Door passage capsule");
                actor.transform.SetParent(root.transform);
                actor.transform.position = (Vector3)cell + new Vector3(.5f, .03f, -1.5f);
                var cc = actor.AddComponent<CharacterController>();
                PlayerController.ConfigureCollider(cc);
                Physics.SyncTransforms();
                for (int i = 0; i < 30; i++)
                    cc.Move(new Vector3(0, -.04f, .1f));
                Check(actor.transform.position.z < cell.z, "closed door blocks passage");
                Check(FurnitureRules.Toggle(w, cell), "open beside player");
                Rebuild(w);
                for (int i = 0; i < 40; i++)
                    cc.Move(new Vector3(0, -.04f, .1f));
                Check(actor.transform.position.z > cell.z + 1, "open door permits passage");
                cc.enabled = false;
                actor.transform.position = (Vector3)cell + new Vector3(.5f, .03f, .05f);
                cc.enabled = true;
                Physics.SyncTransforms();
                Check(!FurnitureRules.Toggle(w, cell), "cannot close into player");
                Debug.Log(
                    "FURNITURE_CHECKS_PASS 4 orientations, paired removal, placement rejection, bed spawn, save fields, real chunk door collisions"
                );
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        static void Rebuild(VoxelWorld w)
        {
            foreach (var chunk in w.Loaded)
                chunk.Rebuild();
            Physics.SyncTransforms();
        }
    }
}
