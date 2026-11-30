using UnityEngine;

namespace EasyCraft
{
    internal static class LavaHazard
    {
        internal static bool Touches(VoxelWorld world, Vector3 feet, float radius, float height)
        {
            int size = world.Content.Settings.chunkSize;
            int minY = Mathf.Max(1, Mathf.FloorToInt(feet.y + .025f));
            int maxY = Mathf.Min(
                world.Content.Settings.worldHeight - 1,
                Mathf.FloorToInt(feet.y + height)
            );
            if (minY > maxY)
                return false;
            int minX = Mathf.FloorToInt(feet.x - radius),
                maxX = Mathf.FloorToInt(feet.x + radius);
            int minZ = Mathf.FloorToInt(feet.z - radius),
                maxZ = Mathf.FloorToInt(feet.z + radius);
            for (int x = minX; x <= maxX; x++)
            for (int z = minZ; z <= maxZ; z++)
            {
                var key = world.ChunkAt(new Vector3(x, 0, z));
                if (!world.TryGetChunk(key, out var chunk) || chunk.LavaCells == 0)
                    continue;
                int localX = x - key.x * size,
                    localZ = z - key.y * size;
                for (int y = minY; y <= maxY; y++)
                {
                    var block = world.Content.Block(chunk.Get(localX, y, localZ));
                    if (!block.lava)
                        continue;
                    if (feet.y + .025f < y + block.shapeMax.y)
                        return true;
                    if (
                        y + 1 < world.Content.Settings.worldHeight
                        && FluidService.IsFluid(
                            world.Content.Block(chunk.Get(localX, y + 1, localZ))
                        )
                    )
                        return true;
                }
            }
            return false;
        }
    }

    internal struct BurnState
    {
        internal const float Duration = 4;
        internal const float MaximumDuration = 5;
        const float LavaInterval = .65f,
            BurnInterval = 1;
        float remaining,
            nextDamage;
        bool inLava;
        internal bool Active => remaining > 0;
        internal float Remaining => remaining;

        internal void Restore(float seconds)
        {
            if (!(seconds > 0))
                return;
            remaining = Mathf.Min(seconds, MaximumDuration);
            nextDamage = BurnInterval;
        }

        internal void Ignite(float seconds)
        {
            if (seconds <= 0)
                return;
            if (!Active)
                nextDamage = BurnInterval;
            remaining = Mathf.Max(remaining, Mathf.Min(MaximumDuration, seconds));
        }

        internal float Tick(float dt, bool lava, bool water)
        {
            if (water)
            {
                this = default;
                return 0;
            }
            if (lava)
            {
                bool entering = !inLava;
                inLava = true;
                remaining = Duration;
                nextDamage -= dt;
                if (!entering && nextDamage > 0)
                    return 0;
                nextDamage = LavaInterval;
                return 4;
            }

            if (!Active)
                return 0;
            if (inLava)
            {
                inLava = false;
                nextDamage = BurnInterval;
            }
            nextDamage -= Mathf.Min(dt, remaining);
            remaining = Mathf.Max(0, remaining - dt);
            if (nextDamage > .0001f)
                return 0;
            nextDamage += BurnInterval;
            return 1;
        }
    }
}
