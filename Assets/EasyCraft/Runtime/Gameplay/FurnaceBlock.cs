using UnityEngine;

namespace EasyCraft
{
    internal static class FurnaceBlock
    {
        // Facing follows the same +Z, +X, -Z, -X order as furniture.
        internal static int FrontFace(int facing) =>
            facing switch
            {
                1 => 0,
                2 => 5,
                3 => 1,
                _ => 4,
            };

        internal static string Id(string baseId, int facing) =>
            facing == 0 ? baseId : baseId + "_" + facing;

        internal static string PlacementId(Vector3Int cell, Vector3 playerPosition, float yaw)
        {
            Vector3 offset = playerPosition - ((Vector3)cell + Vector3.one * .5f);
            int facing;
            if (offset.x * offset.x + offset.z * offset.z < .0025f)
                facing = (Mathf.RoundToInt(yaw / 90f) + 2) & 3;
            else if (Mathf.Abs(offset.x) > Mathf.Abs(offset.z))
                facing = offset.x > 0 ? 1 : 3;
            else
                facing = offset.z > 0 ? 0 : 2;
            return Id("furnace", facing);
        }
    }
}
