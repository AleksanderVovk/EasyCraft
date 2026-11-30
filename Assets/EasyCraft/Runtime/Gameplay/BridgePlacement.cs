using UnityEngine;

namespace EasyCraft
{
    /// <summary>One plane intersection and voxel lookups; no scanning or per-frame allocations.</summary>
    public static class BridgePlacement
    {
        public static bool TryTarget(
            VoxelWorld world,
            Vector3 feet,
            Ray aim,
            float reach,
            float obstruction,
            out Vector3Int cell,
            out Vector3Int face
        )
        {
            cell = face = default;
            if (aim.direction.y > -.2f)
                return false;
            var support = Vector3Int.FloorToInt(feet - Vector3.up * .08f);
            float top = support.y + 1;
            if (Mathf.Abs(feet.y - top) > .12f)
                return false;
            var block = world.Content.Block(world.Sample(support));
            if (!block.solid || block.partial || block.IsDecor || block.IsFence)
                return false;
            float distance = (top - aim.origin.y) / aim.direction.y;
            if (distance < 0 || distance > reach || obstruction + .03f < distance)
                return false;
            var point = aim.GetPoint(distance);
            var projected = Vector3Int.FloorToInt(new Vector3(point.x, support.y, point.z));
            var direction = projected - support;
            if (direction == Vector3Int.zero)
            {
                if (Mathf.Abs(aim.direction.x) > Mathf.Abs(aim.direction.z))
                {
                    face = aim.direction.x > 0 ? Vector3Int.right : Vector3Int.left;
                }
                else
                    face = aim.direction.z > 0 ? Vector3Int.forward : Vector3Int.back;
                // Only extend from the aimed edge, not from the middle of the floor.
                var local = point - ((Vector3)support + new Vector3(.5f, 1, .5f));
                if (Vector3.Dot(local, face) < .18f)
                    return false;
            }
            else
            {
                if (Mathf.Abs(direction.x) + Mathf.Abs(direction.z) != 1)
                    return false;
                face = direction;
            }
            cell = support + face;
            if (!WorldBounds.Contains(cell))
                return false;
            var destination = world.Content.Block(world.Sample(cell));
            return destination.id == "air";
        }
    }
}
