using System.Collections.Generic;
using UnityEngine;

namespace EasyCraft
{
    public sealed partial class FluidService
    {
        const int LavaFalling = 4;
        static readonly string[] LavaFlow = { null, "lava_flow_1", "lava_flow_2", "lava_flow_3" };
        readonly Queue<Vector3Int> lavaQueue = new Queue<Vector3Int>();
        readonly HashSet<Vector3Int> lavaQueued = new HashSet<Vector3Int>();
        float nextLavaTick;

        static bool LavaReplaceable(BlockDefinition b) => b.lava || b.id == "air" || b.vegetation;

        void EnqueueLava(Vector3Int p)
        {
            if (
                p.y > 0
                && p.y < world.Content.Settings.worldHeight
                && WorldBounds.Contains(p)
                && world.IsLoaded(p)
                && lavaQueued.Add(p)
            )
                lavaQueue.Enqueue(p);
        }

        void AroundLava(Vector3Int p)
        {
            EnqueueLava(p);
            EnqueueLava(p + Vector3Int.up);
            EnqueueLava(p + Vector3Int.down);
            foreach (var d in horizontal)
                EnqueueLava(p + d);
        }

        bool LavaNearChunkEdge(Vector3Int p)
        {
            var key = world.ChunkAt(p);
            if (HasLava(key))
                return true;
            int size = world.Content.Settings.chunkSize;
            int x = p.x - key.x * size,
                z = p.z - key.y * size;
            return x == 0 && HasLava(key + Vector2Int.left)
                || x == size - 1 && HasLava(key + Vector2Int.right)
                || z == 0 && HasLava(key + Vector2Int.down)
                || z == size - 1 && HasLava(key + Vector2Int.up);

            bool HasLava(Vector2Int coordinate) =>
                world.TryGetChunk(coordinate, out var chunk) && chunk.LavaCells > 0;
        }

        void LavaChanged(Vector3Int p)
        {
            AroundLava(p);
            // The block beneath a flow also controls whether it can spread sideways.
            var above = p + Vector3Int.up;
            if (world.Content.Block(world.Sample(above)).lava)
                foreach (var d in horizontal)
                    EnqueueLava(above + d);
        }

        void WakeLava(VoxelChunk chunk)
        {
            foreach (var p in chunk.LavaSeeds)
                AroundLava(p);
            foreach (var d in horizontal)
            {
                var key = chunk.Coordinate - new Vector2Int(d.x, d.z);
                if (!world.TryGetChunk(key, out var neighbor))
                    continue;
                foreach (var p in neighbor.LavaSeeds)
                {
                    var incoming = p + d;
                    if (world.ChunkAt(incoming) == chunk.Coordinate)
                        EnqueueLava(incoming);
                }
            }
        }

        string DesiredLava(Vector3Int p)
        {
            var here = world.Content.Block(world.Sample(p));
            if (here.lavaLevel == 0 || !LavaReplaceable(here))
                return here.id;
            if (world.Content.Block(world.Sample(p + Vector3Int.up)).lava)
                return "lava_falling";

            int best = LavaFalling;
            foreach (var d in horizontal)
            {
                var from = p + d;
                var liquid = world.Content.Block(world.Sample(from));
                if (!liquid.lava)
                    continue;
                var below = world.Content.Block(world.Sample(from + Vector3Int.down));
                if (LavaReplaceable(below) && below.lavaLevel != 0)
                    continue;
                int level = liquid.lavaLevel == LavaFalling ? 1 : liquid.lavaLevel + 1;
                if (level < best)
                    best = level;
            }
            return best < LavaFalling ? LavaFlow[best]
                : here.lava ? "air"
                : here.id;
        }

        internal void TickLava()
        {
            if (!Authority || lavaQueue.Count == 0)
                return;
            var session = game.Online ? game.GetComponent<FusionSession>() : null;
            session?.BeginWorldBatch();
            try
            {
                int count = Mathf.Min(lavaQueue.Count, settings.lavaUpdatesPerTick);
                int changes = 0;
                while (count-- > 0 && changes < settings.lavaChangesPerTick)
                {
                    var cell = lavaQueue.Dequeue();
                    lavaQueued.Remove(cell);
                    if (!world.IsLoaded(cell))
                        continue;
                    string wanted = DesiredLava(cell);
                    if (wanted != world.Content.Block(world.Sample(cell)).id && Apply(cell, wanted))
                        changes++;
                }
            }
            finally
            {
                session?.EndWorldBatch();
            }
        }
    }
}
