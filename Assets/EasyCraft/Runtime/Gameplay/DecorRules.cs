using System.Collections.Generic;
using UnityEngine;

namespace EasyCraft
{
    /// <summary>Decor uses ordinary voxel IDs. Every cell resolves back to a single placed object.</summary>
    public static class DecorRules
    {
        internal static bool Valid(BlockDefinition b)
        {
            if (!b.partial || !b.solid || b.opaque || !string.IsNullOrEmpty(b.furniture))
                return false;
            return b.decor == "rug"
                ? b.decorSize == 1 || b.decorSize == 2 || b.decorSize == 4 || b.decorSize == 6
                : b.decorSize == 1
                    && (
                        b.IsSeat
                        || b.decor == "window"
                        || b.decor == "curtain"
                        || b.IsLadder
                        || b.IsEgg
                        || b.decor == "campfire"
                    );
        }

        internal static int Width(BlockDefinition b) => b.decor == "sofa" ? 3 : b.decorSize;

        internal static int PartCount(BlockDefinition b) => Width(b) * b.decorSize;

        internal static string Id(string root, int facing, int part) =>
            facing == 0 && part == 0 ? root : $"{root}_d{facing}_{part}";

        internal static Vector3Int Offset(BlockDefinition b, int facing, int part)
        {
            var forward = FurnitureRules.Directions[facing];
            var right = new Vector3Int(forward.z, 0, -forward.x);
            return right * (part % Width(b)) + forward * (part / Width(b));
        }

        static Vector3Int Origin(Vector3Int cell, BlockDefinition b) =>
            cell - Offset(b, b.facing, b.part);

        public static bool Place(
            VoxelWorld world,
            Vector3Int origin,
            BlockDefinition b,
            float yaw,
            IEnumerable<Vector3> peers = null,
            Vector3Int face = default
        )
        {
            int facing = (Mathf.RoundToInt(yaw / 90f) + (b.decor == "rug" ? 0 : 2)) & 3;
            if (b.decor == "curtain")
            {
                // The clicked wall face determines the attachment, never the camera yaw.
                if (face == Vector3Int.zero || face.y != 0)
                    return false;
                facing = System.Array.IndexOf(FurnitureRules.Directions, face);
                if (facing < 0)
                    return false;
                var support = world.Content.Block(world.Sample(origin - face));
                if (!support.solid || support.decor == "curtain")
                    return false;
            }
            if (b.IsLadder)
            {
                // A ladder's model faces outwards, so its wall is behind it.
                for (int side = 0; side < 4; side++)
                    if (face == FurnitureRules.Directions[side])
                    {
                        facing = side;
                        break;
                    }
                int preferred = facing;
                for (int offset = 0; offset < 4; offset++)
                {
                    facing = (preferred + offset) & 3;
                    if (LadderSupport(world, origin, facing))
                        break;
                    if (face.y == 0 && face != Vector3Int.zero)
                        return false;
                }
                if (!LadderSupport(world, origin, facing))
                    return false;
            }
            int count = PartCount(b);
            if (origin.y <= 0 || origin.y >= world.Content.Settings.worldHeight)
                return false;
            for (int i = 0; i < count; i++)
            {
                var cell = origin + Offset(b, facing, i);
                if (
                    !WorldBounds.Contains(cell)
                    || b.DecorNeedsFloor && !FurnitureRules.Support(world, cell)
                )
                    return false;
                var old = world.Content.Block(world.Sample(cell));
                if (old.id != "air" && (!old.vegetation || old.cropStage >= 0))
                    return false;
                if (
                    b.decor != "rug"
                    && b.decor != "curtain"
                    && !b.IsLadder
                    && FurnitureRules.Occupied(cell, b, peers)
                )
                    return false;
            }
            for (int i = 0; i < count; i++)
                world.SetNetworkBlock(origin + Offset(b, facing, i), Id(b.DecorRoot, facing, i));
            return true;
        }

        static bool LadderSupport(VoxelWorld world, Vector3Int cell, int facing)
        {
            var wall = world.Content.Block(world.Sample(cell - FurnitureRules.Directions[facing]));
            return wall.solid && !wall.partial && !wall.IsFence;
        }

        internal static bool OnLadder(VoxelWorld world, Vector3 position)
        {
            var cell = Vector3Int.FloorToInt(position);
            var ladder = world.Content.Block(world.Sample(cell));
            if (!ladder.IsLadder)
                return false;
            var wall = FurnitureRules.Directions[ladder.facing];
            var center = (Vector3)cell + Vector3.one * .5f;
            return Vector3.Dot(position - center, (Vector3)wall) < .16f;
        }

        internal static void AfterChange(
            VoxelWorld world,
            Vector3Int cell,
            BlockDefinition before,
            BlockDefinition after
        )
        {
            if (
                before.solid
                && !before.partial
                && !before.IsFence
                && (!after.solid || after.partial || after.IsFence)
            )
            {
                for (int facing = 0; facing < 4; facing++)
                {
                    var neighbor = cell + FurnitureRules.Directions[facing];
                    var ladder = world.Content.Block(world.Sample(neighbor));
                    if (ladder.IsLadder && ladder.facing == facing)
                        world.SetNetworkBlock(neighbor, "air");
                }
            }
            if (!before.IsDecor || before.id == after.id || world.RemovingDecor)
                return;
            world.RemovingDecor = true;
            try
            {
                var origin = Origin(cell, before);
                for (int i = 0; i < PartCount(before); i++)
                {
                    var part = origin + Offset(before, before.facing, i);
                    if (
                        world.Sample(part)
                        == world.Content.BlockId(Id(before.DecorRoot, before.facing, i))
                    )
                        world.SetNetworkBlock(part, "air");
                }
            }
            finally
            {
                world.RemovingDecor = false;
            }
        }

        public static bool FindSeat(
            VoxelWorld world,
            Vector3Int hit,
            Vector3 playerPosition,
            IEnumerable<Vector3Int> occupied,
            out Vector3Int seat
        )
        {
            seat = default;
            var b = world.Content.Block(world.Sample(hit));
            if (!b.IsSeat)
                return false;
            var origin = Origin(hit, b);
            float nearest = Mathf.Pow(world.Content.Settings.reach + 1, 2);
            bool found = false;
            for (int i = 0; i < PartCount(b); i++)
            {
                var cell = origin + Offset(b, b.facing, i);
                if (world.Sample(cell) != world.Content.BlockId(Id(b.DecorRoot, b.facing, i)))
                    continue;
                float distance = (SeatPosition(cell) - playerPosition).sqrMagnitude;
                if (distance >= nearest)
                    continue;
                bool taken = false;
                if (occupied != null)
                    foreach (var other in occupied)
                        if (other == cell)
                        {
                            taken = true;
                            break;
                        }
                if (taken || world.Content.Block(world.Sample(cell + Vector3Int.up)).solid)
                    continue;
                seat = cell;
                nearest = distance;
                found = true;
            }
            return found;
        }

        internal static Vector3 SeatPosition(Vector3Int cell) =>
            (Vector3)cell + new Vector3(.5f, .02f, .5f);
    }
}
