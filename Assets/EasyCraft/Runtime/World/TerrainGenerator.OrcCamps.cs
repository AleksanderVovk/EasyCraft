using System.Collections.Generic;
using UnityEngine;

namespace EasyCraft
{
    public sealed partial class TerrainGenerator
    {
        internal const string OrcGuardGround = "orc_guard_ground";
        internal const string OrcArcherGround = "orc_archer_ground";
        internal const string OrcChiefGround = "orc_chief_ground";
        static readonly RuinLayout[] OrcCampLayouts = { BuildCamp(0), BuildCamp(1), BuildCamp(2) };

        static RuinLayout BuildCamp(int variant)
        {
            const int width = 23,
                depth = 21,
                entrance = 11;
            var blocks = new char[5, depth, width];
            void Put(int y, int x, int z, char tile) => blocks[y, z, x] = tile;

            // Broad, worn paths with irregular edges. Unmarked cells keep their natural surface.
            void Path(int x, int z, int halfWidth, int halfDepth)
            {
                for (int dz = -halfDepth; dz <= halfDepth; dz++)
                for (int dx = -halfWidth; dx <= halfWidth; dx++)
                {
                    if (
                        (Mathf.Abs(dx) == halfWidth || Mathf.Abs(dz) == halfDepth)
                        && ((x + dx) * 13 + (z + dz) * 17) % 5 == 0
                    )
                        continue;
                    Put(0, x + dx, z + dz, 'D');
                }
            }

            void Tent(int x, int z, int depth, bool ragged)
            {
                Path(x + 2, z + depth / 2, 2, depth / 2);
                for (int row = 0; row < depth; row++)
                {
                    foreach (int side in new[] { 0, 4 })
                    {
                        bool post = row == 0 || row == depth - 1;
                        if (!ragged || row != 2 || side == 0)
                            Put(1, x + side, z + row, post ? 'L' : 'T');
                        Put(
                            2,
                            x + side,
                            z + row,
                            post ? 'L'
                                : row % 2 == 0 ? 'U'
                                : 'T'
                        );
                        if (row != depth - 1 || side == 0)
                            Put(3, x + (side == 0 ? 1 : 3), z + row, row % 3 == 1 ? 'U' : 'T');
                    }
                    if (!ragged || row != 2)
                        Put(4, x + 2, z + row, row % 3 == 0 ? 'U' : 'T');
                }
                Put(1, x + 1, z + depth - 1, 'U');
                Put(1, x + 2, z + depth - 1, 'T');
                Put(1, x + 3, z + depth - 1, 'T');
                Put(1, x + 2, z + depth - 2, 'Y');
                Put(1, x + 1, z + 1, 'R');
            }

            void FenceRow(int from, int to, int z)
            {
                for (int x = from; x <= to; x++)
                    Put(1, x, z, 'X');
            }
            void FenceSide(int x, int from, int to)
            {
                for (int z = from; z <= to; z++)
                    Put(1, x, z, 'X');
            }
            void Post(int x, int z, char banner)
            {
                Put(1, x, z, 'L');
                Put(2, x, z, 'L');
                Put(3, x, z, banner);
            }
            void Guards(params Vector2Int[] positions)
            {
                foreach (var p in positions)
                    Put(0, p.x, p.y, 'G');
            }

            Path(11, 10, 4, 4);
            Path(11, 4, 1, 4);
            Put(1, 11, 10, 'F');

            if (variant == 0)
            {
                Tent(1, 3, 5, false);
                Tent(1, 12, 5, true);
                Tent(17, 3, 5, true);
                Tent(17, 12, 5, false);
                Path(11, 15, 2, 4);
                Path(6, 10, 3, 1);
                Path(16, 10, 3, 1);
                FenceRow(1, 8, 0);
                FenceRow(14, 21, 0);
                FenceSide(0, 1, 15);
                FenceSide(22, 1, 15);
                FenceRow(2, 8, 20);
                FenceRow(14, 20, 20);
                Post(9, 0, 'T');
                Post(13, 0, 'U');
                Put(1, 9, 13, 'M');
                Put(1, 13, 13, 'Y');
                Put(0, 11, 14, 'K');
                Guards(
                    new(7, 4),
                    new(15, 4),
                    new(4, 9),
                    new(18, 9),
                    new(7, 14),
                    new(15, 14),
                    new(10, 18),
                    new(13, 18)
                );
                Put(0, 6, 2, 'J');
                Put(0, 16, 18, 'J');
            }
            else if (variant == 1)
            {
                Tent(1, 3, 5, false);
                Tent(17, 3, 5, false);
                Tent(1, 12, 6, true);
                Tent(17, 12, 6, true);
                Tent(9, 16, 4, false);
                Path(11, 14, 3, 1);
                Path(6, 11, 4, 2);
                Path(16, 11, 4, 2);
                FenceRow(0, 8, 0);
                FenceRow(14, 22, 0);
                FenceSide(0, 0, 20);
                FenceSide(22, 0, 20);
                FenceRow(0, 22, 20);
                Post(9, 0, 'T');
                Post(13, 0, 'T');
                Post(3, 1, 'U');
                Post(19, 1, 'U');
                Put(1, 7, 9, 'M');
                Put(1, 15, 9, 'Y');
                Put(1, 7, 16, 'S');
                Put(1, 15, 16, 'S');
                Put(0, 11, 13, 'K');
                Guards(
                    new(7, 3),
                    new(15, 3),
                    new(9, 5),
                    new(13, 5),
                    new(6, 11),
                    new(16, 11),
                    new(7, 15),
                    new(15, 15),
                    new(11, 3)
                );
                Put(0, 5, 9, 'J');
                Put(0, 17, 9, 'J');
            }
            else
            {
                Tent(2, 2, 4, true);
                Tent(15, 3, 5, true);
                Tent(1, 11, 5, false);
                Tent(16, 12, 5, false);
                Tent(8, 16, 5, true);
                Path(7, 9, 3, 2);
                Path(15, 13, 4, 1);
                FenceSide(0, 9, 19);
                FenceSide(22, 2, 9);
                FenceSide(22, 13, 19);
                FenceRow(1, 6, 19);
                FenceRow(16, 21, 19);
                FenceRow(16, 22, 1);
                Post(7, 2, 'U');
                Post(14, 15, 'T');
                Post(20, 9, 'U');
                Put(1, 7, 11, 'M');
                Put(1, 14, 7, 'Y');
                Put(1, 13, 16, 'Y');
                Put(1, 3, 8, 'S');
                Put(0, 12, 14, 'K');
                Guards(
                    new(4, 7),
                    new(9, 4),
                    new(13, 5),
                    new(19, 10),
                    new(7, 13),
                    new(9, 14),
                    new(15, 15),
                    new(14, 18)
                );
                Put(0, 10, 2, 'J');
                Put(0, 20, 18, 'J');
            }

            var layers = new string[blocks.GetLength(0)][];
            for (int y = 0; y < layers.Length; y++)
            {
                layers[y] = new string[depth];
                var row = new char[width];
                for (int z = 0; z < depth; z++)
                {
                    for (int x = 0; x < width; x++)
                        row[x] = blocks[y, z, x] == '\0' ? '.' : blocks[y, z, x];
                    layers[y][z] = new string(row);
                }
            }
            return new RuinLayout(entrance, true, layers);
        }

        RuinSite TryCampSite(Vector2Int origin, int facing, RuinLayout layout)
        {
            var site = new RuinSite(origin, facing, layout, 0);
            var entrance = site.At(layout.EntranceX, -1);
            int baseHeight = Height(entrance.x, entrance.y);
            if (
                baseHeight <= settings.seaLevel + 1
                || IsCave(entrance.x, baseHeight, entrance.y, baseHeight)
            )
                return null;

            int min = baseHeight,
                max = baseHeight;
            var heights = new int[layout.Width * layout.Depth];
            var markers = new List<Vector3Int>(12);
            for (int z = 0; z < layout.Depth; z++)
            for (int x = 0; x < layout.Width; x++)
            {
                var cell = site.At(x, z);
                int height = Height(cell.x, cell.y),
                    index = z * layout.Width + x;
                min = Mathf.Min(min, height);
                max = Mathf.Max(max, height);
                if (
                    max - min > 6
                    || height <= settings.seaLevel + 1
                    || height + layout.Layers.Length >= settings.worldHeight
                    || x > 0 && Mathf.Abs(heights[index - 1] - height) > 1
                    || z > 0 && Mathf.Abs(heights[index - layout.Width] - height) > 1
                    || x == layout.EntranceX && z == 0 && Mathf.Abs(height - baseHeight) > 1
                    || IsCave(cell.x, height, cell.y, height)
                )
                    return null;
                heights[index] = height;
                char tile = layout.Layers[0][z][x];
                if (tile == 'G' || tile == 'K' || tile == 'J')
                    markers.Add(new Vector3Int(cell.x, height, cell.y));
            }
            return new RuinSite(origin, facing, layout, baseHeight, markers.ToArray());
        }

        internal void CollectOrcMarkers(Vector3 position, int distance, List<Vector3Int> results)
        {
            int firstX =
                (
                    Mathf.Max(WorldBounds.Min, Mathf.FloorToInt(position.x) - distance)
                    - WorldBounds.Min
                ) / RuinRegionSize;
            int lastX =
                (
                    Mathf.Min(WorldBounds.Max - 1, Mathf.FloorToInt(position.x) + distance)
                    - WorldBounds.Min
                ) / RuinRegionSize;
            int firstZ =
                (
                    Mathf.Max(WorldBounds.Min, Mathf.FloorToInt(position.z) - distance)
                    - WorldBounds.Min
                ) / RuinRegionSize;
            int lastZ =
                (
                    Mathf.Min(WorldBounds.Max - 1, Mathf.FloorToInt(position.z) + distance)
                    - WorldBounds.Min
                ) / RuinRegionSize;
            for (int z = firstZ; z <= lastZ; z++)
            for (int x = firstX; x <= lastX; x++)
            {
                var site = RuinInRegion(new Vector2Int(x, z));
                if (site == null || !site.Layout.Camp || Mathf.Abs(site.FloorY - position.y) > 16)
                    continue;
                foreach (var cell in site.OrcMarkers)
                    if (((Vector3)cell - position).sqrMagnitude <= distance * distance)
                        results.Add(cell);
            }
        }
    }
}
