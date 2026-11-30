using System.Collections.Generic;
using UnityEngine;

namespace EasyCraft
{
    internal static class FenceShape
    {
        internal const float Height = 1.5f;
        const float PostHalfWidth = .1875f;
        const float RailHalfWidth = .085f;
        const float TipBase = 1.18f;

        internal readonly struct Face
        {
            public readonly Vector3 A,
                B,
                C,
                D;
            public readonly int Side;
            public readonly bool Triangle;

            public Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int side, bool triangle)
            {
                A = a;
                B = b;
                C = c;
                D = d;
                Side = side;
                Triangle = triangle;
            }
        }

        const int ContinuesUp = 1 << BlockConnections.SideCount;
        internal const int VariantCount = ContinuesUp * 2;
        static readonly Face[][] visuals = new Face[VariantCount][];
        static readonly Bounds[][] colliders = new Bounds[visuals.Length][];

        internal static Face[] Visual(int mask) => visuals[mask];

        internal static Bounds[] Collision(int mask) => colliders[mask];

        internal static bool Joins(VoxelWorld world, Vector3Int cell, BlockDefinition fence)
        {
            var neighbor = world.Content.Block(world.Sample(cell));
            return neighbor.IsFence && neighbor.connectionGroup == fence.connectionGroup;
        }

        internal static float PlacementHeight(
            VoxelWorld world,
            Vector3Int cell,
            BlockDefinition block
        ) => block.IsFence && !Joins(world, cell + Vector3Int.up, block) ? Height : 1;

        internal static int Resolve(VoxelWorld world, Vector3Int cell, BlockDefinition block) =>
            BlockConnections.Resolve(world, cell, block)
            | (Joins(world, cell + Vector3Int.up, block) ? ContinuesUp : 0);

        static FenceShape()
        {
            for (int mask = 0; mask < visuals.Length; mask++)
            {
                var faces = new List<Face>();
                var boxes = new List<Bounds>();
                var post = new Vector3(.5f, 0, .5f);
                bool continued = (mask & ContinuesUp) != 0;
                float height = continued ? 1 : Height;
                AddBox(
                    faces,
                    Box(post, PostHalfWidth, PostHalfWidth, 0, continued ? height : TipBase),
                    2
                );
                if (!continued)
                    AddBox(
                        faces,
                        Box(post, PostHalfWidth, PostHalfWidth, TipBase, height),
                        2,
                        3,
                        true
                    );
                boxes.Add(Box(post, PostHalfWidth, PostHalfWidth, 0, height));
                for (int side = 0; side < BlockConnections.SideCount; side++)
                {
                    if ((mask & BlockConnections.Bit(side)) == 0)
                        continue;
                    const float halfLength = (.5f - PostHalfWidth) / 2;
                    Vector3 center =
                        post
                        + (Vector3)BlockConnections.Direction(side) * (PostHalfWidth + halfLength);
                    float x = side < 2 ? halfLength : RailHalfWidth;
                    float z = side < 2 ? RailHalfWidth : halfLength;
                    AddBox(faces, Box(center, x, z, .43f, .60f), side < 2 ? side : side + 2);
                    AddBox(faces, Box(center, x, z, .83f, 1), side < 2 ? side : side + 2);
                    boxes.Add(Box(center, x, z, 0, height));
                }
                visuals[mask] = faces.ToArray();
                colliders[mask] = boxes.ToArray();
            }
        }

        static Bounds Box(Vector3 center, float x, float z, float bottom, float top)
        {
            center.y = (bottom + top) * .5f;
            return new Bounds(center, new Vector3(x * 2, top - bottom, z * 2));
        }

        static void AddBox(List<Face> faces, Bounds box, int skip, int skip2 = -1, bool tip = false)
        {
            for (int side = 0; side < 6; side++)
            {
                if (side == skip || side == skip2)
                    continue;
                var corners = VoxelChunk.Faces[side];
                Vector3 Point(Vector3 p) => box.min + Vector3.Scale(p, box.size);
                var peak = new Vector3(box.center.x, box.max.y, box.center.z);
                faces.Add(
                    new Face(
                        Point(corners[0]),
                        Point(corners[1]),
                        tip ? peak : Point(corners[2]),
                        tip ? peak : Point(corners[3]),
                        side,
                        tip
                    )
                );
            }
        }
    }
}
