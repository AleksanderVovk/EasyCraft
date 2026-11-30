using System.Collections.Generic;
using UnityEngine;

namespace EasyCraft
{
    /// <summary>Shared cage geometry, appended to the chunk mesh without per-trap objects.</summary>
    internal static class FishTrapShape
    {
        internal readonly struct Face
        {
            internal readonly Vector3 A,
                B,
                C,
                D;
            internal readonly int Tile,
                Side;

            internal Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int tile, int side)
            {
                A = a;
                B = b;
                C = c;
                D = d;
                Tile = tile;
                Side = side;
            }
        }

        static readonly Dictionary<(int, int), Face[]> cache = new Dictionary<(int, int), Face[]>();

        internal static Face[] Visual(BlockDefinition block)
        {
            var key = (block.sideTile, block.decorTile);
            if (cache.TryGetValue(key, out var result))
                return result;
            var faces = new List<Face>(132);
            void Box(Vector3 min, Vector3 max, int tile)
            {
                for (int f = 0; f < 6; f++)
                {
                    Vector3 V(int n) => min + Vector3.Scale(VoxelChunk.Faces[f][n], max - min);
                    faces.Add(new Face(V(0), V(1), V(2), V(3), tile, f));
                }
            }
            int wood = block.sideTile,
                rope = block.decorTile;
            for (int x = 0; x < 2; x++)
            for (int z = 0; z < 2; z++)
            {
                float left = .04f + x * .80f,
                    front = .04f + z * .80f;
                Box(
                    new Vector3(left, 0, front),
                    new Vector3(left + .12f, .86f, front + .12f),
                    wood
                );
                for (int tie = 0; tie < 2; tie++)
                    Box(
                        new Vector3(left - .006f, .14f + tie * .48f, front - .006f),
                        new Vector3(left + .126f, .19f + tie * .48f, front + .126f),
                        rope
                    );
            }
            for (int level = 0; level < 2; level++)
            {
                float y = level * .74f;
                for (int side = 0; side < 2; side++)
                {
                    float edge = .04f + side * .80f;
                    Box(new Vector3(.16f, y, edge), new Vector3(.84f, y + .12f, edge + .12f), wood);
                    Box(new Vector3(edge, y, .16f), new Vector3(edge + .12f, y + .12f, .84f), wood);
                }
            }
            var low = new Vector3(.125f, .10f, .125f);
            var high = new Vector3(.875f, .76f, .875f);
            for (int f = 0; f < 6; f++)
            {
                Vector3 V(int n) => low + Vector3.Scale(VoxelChunk.Faces[f][n], high - low);
                faces.Add(new Face(V(0), V(1), V(2), V(3), rope, f));
                faces.Add(new Face(V(3), V(2), V(1), V(0), rope, f));
            }
            result = faces.ToArray();
            cache[key] = result;
            return result;
        }
    }
}
