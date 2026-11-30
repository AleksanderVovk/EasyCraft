using System;
using System.Reflection;
using UnityEngine;

namespace EasyCraft.Editor
{
    public static class LeafDecayChecks
    {
        static void Check(bool ok, string message)
        {
            if (!ok)
                throw new Exception("Leaf decay check: " + message);
        }

        static void Pump(LeafDecayService service, float now, int frames = 150, float step = 0)
        {
            for (int i = 0; i < frames; i++)
            {
                service.Process(now + i * step);
                Check(
                    service.LastSamples <= 128 && service.LastWork <= 128,
                    "per-frame work budget"
                );
                Check(service.LastRemovals <= 2, "removal budget");
            }
        }

        public static void Run()
        {
            var c = ContentRegistry.Load();
            var root = new GameObject("Leaf decay QA");
            try
            {
                var g = root.AddComponent<EasyCraftGame>();
                var w = new GameObject("QA World").AddComponent<VoxelWorld>();
                w.transform.SetParent(root.transform);
                w.Initialize(c, c.Settings.seed);
                typeof(EasyCraftGame)
                    .GetField(
                        "<World>k__BackingField",
                        BindingFlags.NonPublic | BindingFlags.Instance
                    )
                    .SetValue(g, w);
                var service = root.AddComponent<LeafDecayService>();
                service.Initialize(g);
                var p = new Vector3Int(15, c.Settings.worldHeight - 2, 15);
                w.SetNetworkBlock(p, "oak_log");
                for (int x = 1; x <= 15; x++)
                    w.SetNetworkBlock(
                        p + Vector3Int.right * x,
                        x == 15 ? "oak_apple_leaves" : "oak_leaves"
                    );
                Pump(service, 0);
                Check(
                    service.PendingCount == 0
                        && c.Block(w.Sample(p + Vector3Int.right * 15)).decayingLeaves,
                    "long leaf chain stays connected to trunk"
                );
                int objects =
                        UnityEngine
                            .Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)
                            .Length,
                    meshes = Resources.FindObjectsOfTypeAll<Mesh>().Length;
                var watch = System.Diagnostics.Stopwatch.StartNew();
                Pump(service, 100, 10000);
                watch.Stop();
                Check(
                    objects
                        == UnityEngine
                            .Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)
                            .Length
                        && meshes == Resources.FindObjectsOfTypeAll<Mesh>().Length,
                    "idle checks create no objects or meshes"
                );
                w.SetNetworkBlock(p, "air");
                Pump(service, 100);
                Check(service.PendingCount == 15, "all detached leaves scheduled");
                Pump(service, 107.9f);
                Check(w.Sample(p + Vector3Int.right) != 0, "decay waits at least 8 seconds");
                Pump(service, 116.1f, 150, .16f);
                for (int x = 1; x <= 15; x++)
                    Check(w.Sample(p + Vector3Int.right * x) == 0, "whole detached crown decays");
                w.SetNetworkBlock(p, "oak_log");
                for (int x = 1; x <= 4; x++)
                    w.SetNetworkBlock(p + Vector3Int.right * x, "oak_leaves");
                Pump(service, 120);
                w.SetNetworkBlock(p + Vector3Int.right * 2, "air");
                Pump(service, 120);
                Check(service.PendingCount == 2, "broken leaf bridge detaches far branch");
                w.SetNetworkBlock(p + Vector3Int.right * 2, "pine_leaves");
                Pump(service, 125);
                Pump(service, 140);
                for (int x = 1; x <= 4; x++)
                    Check(
                        w.Sample(p + Vector3Int.right * x) != 0,
                        "restoring bridge cancels decay"
                    );
                w.SetNetworkBlock(p + Vector3Int.right * 2, "air");
                Pump(service, 140);
                Pump(service, 157);
                Check(
                    w.Sample(p + Vector3Int.right) != 0 && w.Sample(p + Vector3Int.right * 3) == 0,
                    "supported branch survives detached one"
                );
                var isolated = new Vector3Int(45, p.y, 45);
                w.SetNetworkBlock(isolated, "pine_leaves");
                w.SetNetworkBlock(isolated + new Vector3Int(1, 0, 1), "pine_log");
                Pump(service, 160);
                Pump(service, 177);
                Check(w.Sample(isolated) == 0, "diagonal contact is not support");
                w.SetNetworkBlock(isolated, "pine_leaves");
                Pump(service, 180);
                w.SetNetworkBlock(isolated + Vector3Int.left, "oak_log");
                Pump(service, 197);
                Check(w.Sample(isolated) != 0, "new trunk rescues pending leaf");
                var edge = new Vector3Int(31, p.y, 8);
                w.SetNetworkBlock(edge + Vector3Int.left, "pine_log");
                w.SetNetworkBlock(edge, "pine_leaves");
                w.SetNetworkBlock(edge + Vector3Int.right, "pine_leaves");
                w.EnsureChunk(new Vector2Int(1, 0));
                Pump(service, 200, 1000);
                Check(
                    w.Sample(edge + Vector3Int.right) != 0,
                    "support across loaded/unloaded chunk border"
                );
                w.SetNetworkBlock(edge + Vector3Int.left, "air");
                Pump(service, 200, 1000);
                Pump(service, 217, 1000);
                Check(
                    w.Sample(edge) == 0 && w.Sample(edge + Vector3Int.right) == 0,
                    "decay spans loaded/unloaded chunks"
                );
                w.TryGetChunk(new Vector2Int(1, 0), out var chunk);
                Check(chunk.Get(15, p.y, 8) == 0, "loaded chunk data updated");
                foreach (var e in w.Edits)
                    if (e.Key == edge)
                        Check(
                            c.Block(e.Value).id == "air",
                            "removed leaf cannot remain in saved edits"
                        );
                Debug.Log(
                    "LEAF_DECAY_CHECKS_PASS: long chains, delayed removal, both species, cut/restore bridges, reconnection, chunk seams, saved edits, 128 work/2 removals limit; 10000 idle steps "
                        + watch.ElapsedMilliseconds
                        + " ms, no new scene objects or meshes."
                );
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
