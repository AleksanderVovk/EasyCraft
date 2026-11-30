using System;
using System.Collections.Generic;
using UnityEngine;

namespace EasyCraft
{
    /// <summary>Paired furniture stays in chunk meshes and ordinary string-ID world edits.</summary>
    public static class FurnitureRules
    {
        public static readonly Vector3Int[] Directions =
        {
            new Vector3Int(0, 0, 1),
            Vector3Int.right,
            new Vector3Int(0, 0, -1),
            Vector3Int.left,
        };

        public static string Id(string type, int part, int facing, bool opened = false) =>
            type == "bed"
                ? $"bed_{part}_{facing}"
                : $"door_{part}_{facing}_{(opened ? "open" : "closed")}";

        public static Vector3Int Base(Vector3Int cell, BlockDefinition b) =>
            b.part == 0
                ? cell
                : cell - (b.furniture == "bed" ? Directions[b.facing] : Vector3Int.up);

        public static Vector3Int Other(Vector3Int cell, BlockDefinition b) =>
            cell
            + (b.part == 0 ? 1 : -1)
                * (b.furniture == "bed" ? Directions[b.facing] : Vector3Int.up);

        public static bool Pair(VoxelWorld world, Vector3Int cell, BlockDefinition b)
        {
            if (string.IsNullOrEmpty(b.furniture))
                return false;
            var other = world.Content.Block(world.Sample(Other(cell, b)));
            return other.furniture == b.furniture
                && other.part != b.part
                && other.facing == b.facing;
        }

        public static void AfterChange(
            VoxelWorld world,
            Vector3Int cell,
            BlockDefinition before,
            BlockDefinition after
        )
        {
            if (
                string.IsNullOrEmpty(before.furniture)
                || before.furniture == after.furniture
                    && before.part == after.part
                    && before.facing == after.facing
            )
                return;
            var other = Other(cell, before);
            var b = world.Content.Block(world.Sample(other));
            if (
                b.furniture == before.furniture
                && b.part != before.part
                && b.facing == before.facing
            )
                world.SetNetworkBlock(other, "air");
        }

        public static bool Occupied(
            Vector3Int cell,
            BlockDefinition b,
            IEnumerable<Vector3> peers = null
        )
        {
            Vector3 min = (Vector3)cell + b.shapeMin,
                max = (Vector3)cell + b.shapeMax;
            var bounds = new Bounds((min + max) * .5f, max - min);
            foreach (
                var c in Physics.OverlapBox(
                    bounds.center,
                    Vector3.Max(bounds.extents - Vector3.one * .006f, Vector3.one * .002f),
                    Quaternion.identity,
                    ~0,
                    QueryTriggerInteraction.Ignore
                )
            )
                if (c is CharacterController)
                    return true;
            if (peers != null)
                foreach (var p in peers)
                    if (
                        bounds.Intersects(
                            new Bounds(
                                p + Vector3.up * (PlayerController.CollisionHeight * .5f),
                                new Vector3(.6f, PlayerController.CollisionHeight, .6f)
                            )
                        )
                    )
                        return true;
            return false;
        }

        public static bool Support(VoxelWorld w, Vector3Int cell)
        {
            var b = w.Content.Block(w.Sample(cell + Vector3Int.down));
            return b.solid && !b.partial;
        }

        public static bool Place(
            VoxelWorld w,
            Vector3Int cell,
            string type,
            float yaw,
            IEnumerable<Vector3> peers = null
        )
        {
            int facing = ((Mathf.RoundToInt(yaw / 90) % 4) + 4) % 4;
            var second = cell + (type == "bed" ? Directions[facing] : Vector3Int.up);
            if (
                cell.y <= 0
                || second.y >= w.Content.Settings.worldHeight
                || !Support(w, cell)
                || type == "bed" && !Support(w, second)
            )
                return false;
            foreach (var p in new[] { cell, second })
            {
                var old = w.Content.Block(w.Sample(p));
                if (old.solid || old.opaque)
                    return false;
            }
            var firstId = Id(type, 0, facing);
            var secondId = Id(type, 1, facing);
            if (
                Occupied(cell, w.Content.Blocks[firstId], peers)
                || Occupied(second, w.Content.Blocks[secondId], peers)
            )
                return false;
            w.SetNetworkBlock(cell, firstId);
            w.SetNetworkBlock(second, secondId);
            return true;
        }

        public static bool Toggle(VoxelWorld w, Vector3Int cell, IEnumerable<Vector3> peers = null)
        {
            var b = w.Content.Block(w.Sample(cell));
            if (b.furniture != "door" || !Pair(w, cell, b))
                return false;
            var bottom = Base(cell, b);
            var a = w.Content.Blocks[Id("door", 0, b.facing, !b.opened)];
            var top = w.Content.Blocks[Id("door", 1, b.facing, !b.opened)];
            if (Occupied(bottom, a, peers) || Occupied(bottom + Vector3Int.up, top, peers))
                return false;
            w.SetNetworkBlock(bottom, a.id);
            w.SetNetworkBlock(bottom + Vector3Int.up, top.id);
            return true;
        }

        public static bool FitsPlayer(VoxelWorld w, Vector3 feet)
        {
            Vector3 min = feet + new Vector3(-.3f, .005f, -.3f),
                max = feet + new Vector3(.3f, PlayerController.CollisionHeight, .3f);
            if (!WorldBounds.Fits(feet) || min.y < 1 || max.y >= w.Content.Settings.worldHeight)
                return false;
            var body = new Bounds((min + max) * .5f, max - min);
            var lo = Vector3Int.FloorToInt(min);
            var hi = Vector3Int.FloorToInt(max);
            for (int x = lo.x; x <= hi.x; x++)
            for (int y = lo.y - 1; y <= hi.y; y++)
            for (int z = lo.z; z <= hi.z; z++)
            {
                var p = new Vector3Int(x, y, z);
                var b = w.Content.Block(w.Sample(p));
                if (!b.solid)
                    continue;
                if (b.IsFence)
                {
                    foreach (var box in FenceShape.Collision(FenceShape.Resolve(w, p, b)))
                        if (body.Intersects(new Bounds((Vector3)p + box.center, box.size)))
                            return false;
                    continue;
                }
                if (b.IsDecor)
                {
                    if (y >= lo.y && b.decor != "rug")
                        foreach (var part in DecorShape.Parts(b))
                            if (
                                body.Intersects(
                                    new Bounds((Vector3)p + part.Bounds.center, part.Bounds.size)
                                )
                            )
                                return false;
                    continue;
                }
                if (y < lo.y)
                    continue;
                Vector3 a = (Vector3)p + (b.partial ? b.shapeMin : Vector3.zero),
                    c = (Vector3)p + (b.partial ? b.shapeMax : Vector3.one);
                if (body.Intersects(new Bounds((a + c) * .5f, c - a)))
                    return false;
            }
            return true;
        }

        public static bool BedSpawn(VoxelWorld w, Vector3Int cell, out Vector3 spawn)
        {
            spawn = default;
            var b = w.Content.Block(w.Sample(cell));
            if (b.furniture != "bed" || !Pair(w, cell, b))
                return false;
            var foot = Base(cell, b);
            var head = foot + Directions[b.facing];
            foreach (var p in new[] { foot, head })
            {
                var point = (Vector3)p + new Vector3(.5f, .52f, .5f);
                if (FitsPlayer(w, point))
                {
                    spawn = point;
                    return true;
                }
            }
            foreach (var p in new[] { foot, head })
            foreach (var d in Directions)
            {
                var ground = p + d;
                if (!Support(w, ground))
                    continue;
                var point = (Vector3)ground + new Vector3(.5f, .02f, .5f);
                if (FitsPlayer(w, point))
                {
                    spawn = point;
                    return true;
                }
            }
            return false;
        }
    }

    public sealed class FurnitureService : MonoBehaviour
    {
        EasyCraftGame game;

        public void Initialize(EasyCraftGame g)
        {
            game = g;
            g.World.BlockChanged += Changed;
        }

        void Changed(Vector3Int cell, string id)
        {
            if (game.Online && !game.GetComponent<FusionSession>().Runner.IsSharedModeMasterClient)
                return;
            var above = cell + Vector3Int.up;
            var b = game.World.Content.Block(game.World.Sample(above));
            bool needsFloor =
                b.DecorNeedsFloor || b.furniture == "bed" || b.furniture == "door" && b.part == 0;
            if (!needsFloor || FurnitureRules.Support(game.World, above))
                return;
            var session = game.Online && b.IsDecor ? game.GetComponent<FusionSession>() : null;
            if (session)
                session.BeginWorldBatch();
            try
            {
                if (game.World.SetNetworkBlock(above, "air"))
                    game.Drops.Spawn(b.dropItem, 1, (Vector3)above + Vector3.one * .5f, Vector3.up);
            }
            finally
            {
                if (session)
                    session.EndWorldBatch();
            }
        }

        void OnDestroy()
        {
            if (game && game.World)
                game.World.BlockChanged -= Changed;
        }
    }
}
