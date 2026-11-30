using UnityEngine;

namespace EasyCraft
{
    /// <summary>Four horizontal neighbors, encoded as bits in east, west, north, south order.</summary>
    public static class BlockConnections
    {
        public const int SideCount = 4;
        static readonly Vector3Int[] directions =
        {
            Vector3Int.right,
            Vector3Int.left,
            new Vector3Int(0, 0, 1),
            new Vector3Int(0, 0, -1),
        };

        public static Vector3Int Direction(int side) => directions[side];

        public static int Bit(int side) => 1 << side;

        public static int Resolve(VoxelWorld world, Vector3Int cell, BlockDefinition block)
        {
            if (string.IsNullOrEmpty(block.connectionGroup))
                return 0;
            int mask = 0;
            for (int side = 0; side < SideCount; side++)
            {
                var neighbor = world.Content.Block(world.Sample(cell + Direction(side)));
                if (
                    neighbor.connectionGroup == block.connectionGroup
                    || block.connectToSolid
                        && neighbor.solid
                        && neighbor.opaque
                        && !neighbor.partial
                )
                    mask |= Bit(side);
            }
            return mask;
        }
    }
}
