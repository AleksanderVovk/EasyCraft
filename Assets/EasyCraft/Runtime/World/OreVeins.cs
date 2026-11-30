using System;
using System.Collections.Generic;
using UnityEngine;

namespace EasyCraft
{
    /// <summary>Deterministic, face-connected deposits independent of chunk loading.</summary>
    internal sealed class OreVeins
    {
        static readonly Vector3Int[] shape =
        {
            Vector3Int.zero,
            Vector3Int.right,
            new Vector3Int(1, 0, 1),
            new Vector3Int(0, 0, 1),
            Vector3Int.up,
            new Vector3Int(1, 1, 0),
        };
        static readonly Vector3Int[] caveFaces =
        {
            Vector3Int.right,
            Vector3Int.left,
            Vector3Int.up,
            Vector3Int.down,
            new Vector3Int(0, 0, 1),
            new Vector3Int(0, 0, -1),
        };
        readonly Dictionary<Vector2Int, Vector3Int[]> regions =
            new Dictionary<Vector2Int, Vector3Int[]>();
        readonly TerrainGenerator terrain;
        readonly OreDefinition rule;
        readonly int salt;
        internal readonly ushort Block;

        internal OreVeins(TerrainGenerator terrain, OreDefinition rule, ushort block)
        {
            this.terrain = terrain;
            this.rule = rule;
            Block = block;
            salt = 0;
            foreach (char c in rule.block)
                salt = unchecked(salt * 31 + c);
        }

        internal bool Contains(int x, int y, int z)
        {
            int ceiling = rule.caveVeinChance > 0 ? rule.caveVeinMaxY : rule.maxY;
            if (y < rule.minY || y > ceiling)
                return false;
            int size = rule.veinCellSize;
            var region = new Vector2Int(
                Mathf.FloorToInt(x / (float)size),
                Mathf.FloorToInt(z / (float)size)
            );
            if (!regions.TryGetValue(region, out var vein))
            {
                if (regions.Count >= 8192)
                    regions.Clear();
                vein = Generate(region);
                regions.Add(region, vein);
            }
            var cell = new Vector3Int(x, y, z);
            foreach (var ore in vein)
                if (ore == cell)
                    return true;
            return false;
        }

        Vector3Int[] Generate(Vector2Int region)
        {
            uint roll = terrain.Hash(region.x + salt, region.y - salt);
            if (roll % 10000 >= rule.chance * 10000)
                return GenerateCaveVein(region);
            int count =
                rule.veinMin + (int)((roll >> 16) % (uint)(rule.veinMax - rule.veinMin + 1));
            int size = rule.veinCellSize;
            var cells = new Vector3Int[count];
            for (int attempt = 0; attempt < 5; attempt++)
            {
                uint position = terrain.Hash(
                    unchecked(region.x * 71 + salt + attempt * 997),
                    unchecked(region.y * 53 - salt)
                );
                int x = region.x * size + 2 + (int)(position % (uint)(size - 4));
                int z = region.y * size + 2 + (int)((position >> 8) % (uint)(size - 4));
                int y = rule.minY + (int)((position >> 16) % (uint)(rule.maxY - rule.minY));
                int signX = (position & (1u << 30)) == 0 ? 1 : -1;
                int signZ = (position & (1u << 31)) == 0 ? 1 : -1;
                if (TryShape(cells, new Vector3Int(x, y, z), signX, signZ))
                    return cells;
            }
            return GenerateCaveVein(region);
        }

        Vector3Int[] GenerateCaveVein(Vector2Int region)
        {
            // Leave previously generated veins in place. Only otherwise empty regions get a second roll.
            if (rule.caveVeinChance <= 0)
                return Array.Empty<Vector3Int>();
            uint roll = terrain.Hash(
                unchecked(region.x - salt + 4109),
                unchecked(region.y + salt - 8317)
            );
            if (roll % 10000 >= rule.caveVeinChance * 10000)
                return Array.Empty<Vector3Int>();

            int size = rule.veinCellSize;
            int minY = Mathf.Max(rule.minY, 4);
            Vector3Int[] cells = null;
            for (int attempt = 0; attempt < 32; attempt++)
            {
                uint position = terrain.Hash(
                    unchecked(region.x * 71 + salt + 2971 + attempt * 1061),
                    unchecked(region.y * 53 - salt - 6151 + attempt * 433)
                );
                var origin = new Vector3Int(
                    region.x * size + 2 + (int)(position % (uint)(size - 4)),
                    minY + (int)((position >> 16) % (uint)(rule.caveVeinMaxY - minY)),
                    region.y * size + 2 + (int)((position >> 8) % (uint)(size - 4))
                );
                if (
                    !WorldBounds.Contains(origin)
                    || !terrain.IsOreHost(origin)
                    || !BordersCave(origin)
                )
                    continue;
                cells ??= new Vector3Int[
                    rule.veinMin + (int)((roll >> 16) % (uint)(rule.veinMax - rule.veinMin + 1))
                ];
                int signX = (position & (1u << 30)) == 0 ? 1 : -1;
                int signZ = (position & (1u << 31)) == 0 ? 1 : -1;
                if (
                    TryShape(cells, origin, signX, signZ)
                    || TryShape(cells, origin, -signX, -signZ)
                    || TryShape(cells, origin, signX, -signZ)
                    || TryShape(cells, origin, -signX, signZ)
                )
                    return cells;
            }
            return Array.Empty<Vector3Int>();
        }

        bool BordersCave(Vector3Int origin)
        {
            foreach (var face in caveFaces)
                if (terrain.IsDryCave(origin + face))
                    return true;
            return false;
        }

        bool TryShape(Vector3Int[] cells, Vector3Int origin, int signX, int signZ)
        {
            for (int i = 0; i < cells.Length; i++)
            {
                var d = shape[i];
                var cell = origin + new Vector3Int(d.x * signX, d.y, d.z * signZ);
                if (!WorldBounds.Contains(cell) || !terrain.IsOreHost(cell))
                    return false;
                cells[i] = cell;
            }
            return true;
        }
    }
}
