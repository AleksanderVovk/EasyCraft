using System.Collections.Generic;
using UnityEngine;

namespace EasyCraft
{
    /// <summary>Deduplicated active-cell simulation. Stable oceans have no per-cell update or object.</summary>
    public sealed partial class FluidService : MonoBehaviour
    {
        static readonly Vector3Int[] horizontal =
        {
            Vector3Int.right,
            Vector3Int.left,
            new Vector3Int(0, 0, 1),
            new Vector3Int(0, 0, -1),
        };
        EasyCraftGame game;
        VoxelWorld world;
        FluidSettings settings;
        readonly Queue<Vector3Int> queue = new Queue<Vector3Int>();
        readonly HashSet<Vector3Int> queued = new HashSet<Vector3Int>();
        bool authoritative;
        float nextTick;
        public int LastUpdates { get; private set; }
        public int LastChanges { get; private set; }
        public int Pending => queue.Count;
        bool Authority =>
            !game.Online
            || game.GetComponent<FusionSession>().Runner
                && game.GetComponent<FusionSession>().Runner.IsSharedModeMasterClient;

        public static bool IsWater(BlockDefinition b) => b.waterLevel >= 0;

        internal static bool IsFluid(BlockDefinition b) => IsWater(b) || b.lava;

        public static float Height(VoxelWorld w, Vector3Int p, BlockDefinition b) =>
            IsFluid(w.Content.Block(w.Sample(p + Vector3Int.up))) ? 1 : b.shapeMax.y;

        internal static bool ContainsWater(
            VoxelWorld world,
            Vector3 point,
            out Vector3Int cell,
            out float surface
        ) => ContainsLiquid(world, point, false, out cell, out surface);

        internal static bool ContainsLava(
            VoxelWorld world,
            Vector3 point,
            out Vector3Int cell,
            out float surface
        ) => ContainsLiquid(world, point, true, out cell, out surface);

        static bool ContainsLiquid(
            VoxelWorld world,
            Vector3 point,
            bool lava,
            out Vector3Int cell,
            out float surface
        )
        {
            cell = Vector3Int.FloorToInt(point);
            var block = world.Content.Block(world.Sample(cell));
            if (lava ? !block.lava : !IsWater(block))
            {
                surface = cell.y;
                return false;
            }
            surface = cell.y + Height(world, cell, block);
            return point.y < surface - .002f;
        }

        public static bool Bucket(string item) => item == "bucket" || FilledBucket(item);

        internal static bool FilledBucket(string item) =>
            item == "water_bucket" || item == "lava_bucket";

        public static bool Replaceable(BlockDefinition b) =>
            b.id == "air" || b.vegetation || IsWater(b);

        public void Initialize(EasyCraftGame g)
        {
            game = g;
            world = g.World;
            settings = world.Content.Fluids;
            world.BlockReplaced += Changed;
            world.ChunkLoaded += Loaded;
            authoritative = Authority;
            if (authoritative)
                foreach (var c in world.Loaded)
                    Loaded(c);
        }

        void Enqueue(Vector3Int p)
        {
            if (
                p.y > 0
                && p.y < world.Content.Settings.worldHeight
                && WorldBounds.Contains(p)
                && world.IsLoaded(p)
                && queued.Add(p)
            )
                queue.Enqueue(p);
        }

        void Around(Vector3Int p)
        {
            Enqueue(p);
            Enqueue(p + Vector3Int.up);
            Enqueue(p + Vector3Int.down);
            foreach (var d in horizontal)
                Enqueue(p + d);
        }

        void Changed(Vector3Int p, ushort before, ushort after)
        {
            if (!Authority)
                return;
            Around(p);
            if (
                world.Content.Block(before).lava
                || world.Content.Block(after).lava
                || LavaNearChunkEdge(p)
            )
                LavaChanged(p);
        }

        void Loaded(VoxelChunk c)
        {
            if (!Authority)
                return;
            foreach (var p in c.FluidSeeds)
                Around(p);
            WakeLava(c);
        }

        bool Supported(Vector3Int p)
        {
            var below = world.Content.Block(world.Sample(p + Vector3Int.down));
            return below.solid || below.waterLevel == 0;
        }

        public string Desired(Vector3Int p)
        {
            var here = world.Content.Block(world.Sample(p));
            if (here.waterLevel == 0)
                return here.id;
            if (!Replaceable(here))
                return here.id;
            var above = world.Content.Block(world.Sample(p + Vector3Int.up));
            if (IsWater(above))
                return "water_falling";
            int best = 8,
                sources = 0;
            foreach (var d in horizontal)
            {
                var cell = p + d;
                var b = world.Content.Block(world.Sample(cell));
                if (!IsWater(b))
                    continue;
                if (b.waterLevel == 0)
                    sources++;
                if (!Supported(cell))
                    continue;
                int level = b.waterLevel == 8 ? 1 : b.waterLevel + 1;
                if (level < best)
                    best = level;
            }
            if (settings.renewableSources && sources >= 2 && Supported(p))
                return world.Content.Settings.water;
            return best <= 7 ? "water_flow_" + best
                : IsWater(here) ? "air"
                : here.id;
        }

        bool Apply(Vector3Int p, string id)
        {
            var before = world.Content.Block(world.Sample(p));
            if (!world.SetNetworkBlock(p, id))
                return false;
            if (before.cropStage >= 0 && IsWater(world.Content.Blocks[id]))
                foreach (var drop in FarmingService.RollLoot(before, world.Content.Farming))
                    game.Drops.Spawn(
                        drop.item,
                        drop.count,
                        (Vector3)p + Vector3.one * .5f,
                        Vector3.up
                    );
            return true;
        }

        public void Tick()
        {
            LastUpdates = LastChanges = 0;
            if (!Authority)
                return;
            var session = game.Online ? game.GetComponent<FusionSession>() : null;
            session?.BeginWorldBatch();
            try
            {
                int count = Mathf.Min(queue.Count, settings.updatesPerTick);
                while (count-- > 0 && LastChanges < settings.changesPerTick)
                {
                    var p = queue.Dequeue();
                    queued.Remove(p);
                    LastUpdates++;
                    if (!world.IsLoaded(p))
                        continue;
                    string wanted = Desired(p);
                    if (wanted != world.Content.Block(world.Sample(p)).id && Apply(p, wanted))
                        LastChanges++;
                }
            }
            finally
            {
                session?.EndWorldBatch();
            }
        }

        void Update()
        {
            if (!Authority)
            {
                authoritative = false;
                return;
            }
            if (!authoritative)
            {
                authoritative = true;
                foreach (var c in world.Loaded)
                    Loaded(c);
            }
            float now = Time.unscaledTime;
            if (now >= nextTick)
            {
                nextTick = now + settings.tickSeconds;
                Tick();
            }
            if (now >= nextLavaTick)
            {
                nextLavaTick = now + settings.lavaTickSeconds;
                TickLava();
            }
        }

        public bool UseBucket(Vector3Int cell, string item) => UseBucket(cell, item, out _, out _);

        internal bool UseBucket(
            Vector3Int cell,
            string item,
            out string replacement,
            out string liquid
        )
        {
            replacement = item;
            liquid = null;
            if (
                !Authority
                || !Bucket(item)
                || !WorldBounds.Contains(cell)
                || cell.y <= 0
                || cell.y >= world.Content.Settings.worldHeight
            )
                return false;
            var block = world.Content.Block(world.Sample(cell));
            if (item == "bucket")
            {
                if (block.waterLevel != 0 && block.lavaLevel != 0)
                    return false;
                string filled = block.lava ? "lava_bucket" : "water_bucket";
                if (!world.Content.Items.ContainsKey(filled) || !Apply(cell, "air"))
                    return false;
                replacement = filled;
                liquid = block.id;
                return true;
            }

            bool pouringLava = item == "lava_bucket";
            bool canPour = pouringLava
                ? LavaReplaceable(block) && block.lavaLevel != 0
                : Replaceable(block) && block.waterLevel != 0;
            string source = pouringLava ? "lava" : world.Content.Settings.water;
            if (!canPour || !Apply(cell, source))
                return false;
            replacement = "bucket";
            liquid = source;
            return true;
        }

        public static Vector3 Current(VoxelWorld world, Vector3Int p)
        {
            var b = world.Content.Block(world.Sample(p));
            if (!IsWater(b))
                return Vector3.zero;
            Vector3 force = Vector3.zero;
            foreach (var d in horizontal)
            {
                var n = world.Content.Block(world.Sample(p + d));
                if (
                    n.waterLevel > b.waterLevel && n.waterLevel < 8
                    || n.id == "air"
                        && world.Content.Block(world.Sample(p + d + Vector3Int.down)).waterLevel
                            >= 0
                )
                    force += (Vector3)d;
            }
            return Vector3.ClampMagnitude(force, 1) * .65f;
        }

        public static bool Raycast(VoxelWorld world, Ray ray, float reach, out Vector3Int cell)
        {
            // Short, allocation-free voxel stepping; test actual fluid bounds rather than a full cube.
            cell = Vector3Int.FloorToInt(ray.origin);
            Vector3 d = ray.direction.normalized;
            float distance = 0;
            for (int i = 0; i < 160 && distance <= reach; i++)
            {
                var b = world.Content.Block(world.Sample(cell));
                if (IsFluid(b))
                {
                    float height = Height(world, cell, b);
                    var bounds = new Bounds(
                        (Vector3)cell + new Vector3(.5f, height * .5f, .5f),
                        new Vector3(1, height, 1)
                    );
                    if (bounds.IntersectRay(ray, out var hit) && hit <= reach)
                        return true;
                }
                float step = reach + 1;
                for (int axis = 0; axis < 3; axis++)
                    if (Mathf.Abs(d[axis]) > .00001f)
                    {
                        float edge = d[axis] > 0 ? cell[axis] + 1 : cell[axis];
                        float t = (edge - ray.origin[axis]) / d[axis];
                        if (t >= distance - .0001f)
                            step = Mathf.Min(step, t);
                    }
                distance = step + .001f;
                cell = Vector3Int.FloorToInt(ray.origin + d * distance);
            }
            return false;
        }

        void OnDestroy()
        {
            if (world)
            {
                world.BlockReplaced -= Changed;
                world.ChunkLoaded -= Loaded;
            }
        }
    }
}
