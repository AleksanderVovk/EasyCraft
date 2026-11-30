using UnityEngine;

namespace EasyCraft
{
    public sealed partial class TerrainGenerator
    {
        ushort AquaticAt(int x, int y, int z, Column column)
        {
            var a = content.Fluids.aquaticPlants;
            int depth = settings.seaLevel - column.Height;
            if (
                !a.enabled
                || depth < a.minDepth
                || depth > a.maxDepth
                || (x & 1) != 0
                || (z & 1) != 0
            )
                return water;
            int size = settings.chunkSize,
                half = size / 2,
                slots = half * half;
            int cx = Mathf.FloorToInt(x / (float)size),
                cz = Mathf.FloorToInt(z / (float)size);
            int index = (x - cx * size) / 2 + (z - cz * size) / 2 * half;
            int rank =
                (index * (slots - 1) + (int)(Hash(cx + 6383, cz - 4127) % (uint)slots)) % slots;
            if (rank >= a.maxPerChunk)
                return water;
            uint hash = Hash(x + 8371, z - 1949);
            float density =
                a.density
                * (
                    column.Biome.id == "desert" ? .45f
                    : column.Biome.id == "jungle" ? 1
                    : .82f
                );
            if (hash % 10000 >= density * 10000)
                return water;
            uint type = (hash >> 16) % 100;
            return content.BlockId(
                type < 62 ? "water_fan_green"
                : type < 85 ? "water_rosette_teal"
                : "water_branches_violet"
            );
        }
    }
}
