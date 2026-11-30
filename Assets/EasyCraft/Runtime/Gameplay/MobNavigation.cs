using System.Collections.Generic;
using UnityEngine;

namespace EasyCraft
{
    /// <summary>Shared, incremental A* over loaded voxel terrain. No baked navigation or per-frame path allocation.</summary>
    public sealed class MobNavigation : MonoBehaviour
    {
        struct Node
        {
            public Vector3Int Cell;
            public int Parent;
            public float Cost;
            public bool Closed;
        }

        struct Entry
        {
            public int Index;
            public float Cost,
                Score;
        }

        static readonly Vector3Int[] directions =
        {
            Vector3Int.right,
            Vector3Int.left,
            new Vector3Int(0, 0, 1),
            new Vector3Int(0, 0, -1),
        };
        readonly Queue<MobActor> waiting = new Queue<MobActor>();
        readonly HashSet<MobActor> queued = new HashSet<MobActor>();
        readonly List<Node> nodes = new List<Node>(512);
        readonly Dictionary<Vector3Int, int> indices = new Dictionary<Vector3Int, int>(512);
        readonly List<Entry> heap = new List<Entry>(1024);
        readonly List<Vector3Int> route = new List<Vector3Int>(64);
        VoxelWorld world;
        MobActor actor;
        Vector3Int start,
            goal;
        float height,
            width;
        int searchRadius;
        public int LastExpanded { get; private set; }
        public const int NodesPerFrame = 64,
            MaxNodes = 512;

        public void Initialize(VoxelWorld w)
        {
            world = w;
        }

        public bool Fits(Vector3Int p, float h, float size)
        {
            if (
                p.y < 1
                || p.y + h >= world.Content.Settings.worldHeight
                || !WorldBounds.Fits((Vector3)p + new Vector3(.5f, 0, .5f), size * .5f)
                || !world.IsLoaded(p)
            )
                return false;
            for (int y = 0; y < Mathf.CeilToInt(h); y++)
            {
                var b = world.Content.Block(world.Sample(p + Vector3Int.up * y));
                if ((b.solid && b.decor != "rug") || FluidService.IsFluid(b))
                    return false;
            }
            return true;
        }

        public bool Stand(Vector3Int p, float h, float size)
        {
            var floor = world.Content.Block(world.Sample(p + Vector3Int.down));
            return floor.solid && !floor.partial && !floor.decayingLeaves && Fits(p, h, size);
        }

        public bool FindStand(int x, int z, int aroundY, MobDefinition def, out Vector3Int cell)
        {
            cell = new Vector3Int(x, aroundY, z);
            for (int step = 0; step < 7; step++)
            {
                int dy = step == 0 ? 0 : (step + 1) / 2 * (step % 2 == 1 ? 1 : -1);
                var p = new Vector3Int(x, aroundY + dy, z);
                if (Stand(p, def.height, def.width))
                {
                    cell = p;
                    return true;
                }
            }
            return false;
        }

        public void Request(MobActor mob)
        {
            if (queued.Add(mob))
                waiting.Enqueue(mob);
        }

        internal void Cancel(MobActor mob)
        {
            queued.Remove(mob);
            if (actor == mob)
                actor = null;
        }

        static float Heuristic(Vector3Int a, Vector3Int b) =>
            Mathf.Abs(a.x - b.x) + Mathf.Abs(a.z - b.z) + Mathf.Abs(a.y - b.y) * 1.25f;

        void Push(Entry e)
        {
            heap.Add(e);
            int i = heap.Count - 1;
            while (i > 0)
            {
                int p = (i - 1) / 2;
                if (heap[p].Score <= e.Score)
                    break;
                heap[i] = heap[p];
                i = p;
            }
            heap[i] = e;
        }

        Entry Pop()
        {
            var first = heap[0];
            var last = heap[heap.Count - 1];
            heap.RemoveAt(heap.Count - 1);
            if (heap.Count == 0)
                return first;
            int i = 0;
            while (i * 2 + 1 < heap.Count)
            {
                int c = i * 2 + 1;
                if (c + 1 < heap.Count && heap[c + 1].Score < heap[c].Score)
                    c++;
                if (heap[c].Score >= last.Score)
                    break;
                heap[i] = heap[c];
                i = c;
            }
            heap[i] = last;
            return first;
        }

        float Priority(float cost, Vector3Int cell)
        {
            float distance = Heuristic(cell, goal);
            // On a long call route, prefer cells closer to the goal when costs tie.
            return cost + distance + (searchRadius > 16 ? distance * .0001f : 0);
        }

        void Begin(MobActor mob)
        {
            actor = mob;
            start = Vector3Int.FloorToInt(mob.transform.position + Vector3.up * .05f);
            goal = mob.RequestedGoal;
            height = mob.Definition.height;
            width = mob.Definition.width;
            nodes.Clear();
            indices.Clear();
            heap.Clear();
            searchRadius =
                mob.IsAnsweringHorseCall ? 36
                : mob.Definition.IsMerchant ? 32
                : 16;
            nodes.Add(new Node { Cell = start, Parent = -1 });
            indices[start] = 0;
            Push(new Entry { Index = 0, Score = Priority(0, start) });
        }

        void Complete(int index)
        {
            route.Clear();
            while (index >= 0)
            {
                route.Add(nodes[index].Cell);
                index = nodes[index].Parent;
            }
            route.Reverse();
            if (actor)
                actor.AcceptPath(route);
            actor = null;
        }

        public void Process()
        {
            LastExpanded = 0;
            while (LastExpanded < NodesPerFrame)
            {
                if (!actor)
                {
                    if (waiting.Count == 0)
                        return;
                    var next = waiting.Dequeue();
                    if (!queued.Remove(next) || !next || next.RemoteControlled)
                        continue;
                    Begin(next);
                }
                if (heap.Count == 0)
                {
                    Complete(-1);
                    continue;
                }
                var open = Pop();
                var node = nodes[open.Index];
                if (node.Closed || open.Cost != node.Cost)
                    continue;
                node.Closed = true;
                nodes[open.Index] = node;
                LastExpanded++;
                if (node.Cell == goal)
                {
                    Complete(open.Index);
                    continue;
                }
                foreach (var d in directions)
                {
                    Vector3Int cell = node.Cell + d;
                    bool found = false;
                    for (int step = 0; step < 4; step++)
                    {
                        int dy =
                            step == 0 ? 0
                            : step == 1 ? 1
                            : step == 2 ? -1
                            : -2;
                        cell = node.Cell + d + Vector3Int.up * dy;
                        if (dy == 1 && !Fits(node.Cell + Vector3Int.up, height, width))
                            continue;
                        if (Stand(cell, height, width))
                        {
                            found = true;
                            break;
                        }
                    }
                    if (
                        !found
                        || Mathf.Abs(cell.x - start.x) > searchRadius
                        || Mathf.Abs(cell.z - start.z) > searchRadius
                    )
                        continue;
                    float cost = node.Cost + 1 + Mathf.Abs(cell.y - node.Cell.y) * .4f;
                    if (indices.TryGetValue(cell, out int old))
                    {
                        var existing = nodes[old];
                        if (existing.Closed || existing.Cost <= cost)
                            continue;
                        existing.Cost = cost;
                        existing.Parent = open.Index;
                        nodes[old] = existing;
                        Push(
                            new Entry
                            {
                                Index = old,
                                Cost = cost,
                                Score = Priority(cost, cell),
                            }
                        );
                    }
                    else if (nodes.Count < MaxNodes)
                    {
                        int id = nodes.Count;
                        nodes.Add(
                            new Node
                            {
                                Cell = cell,
                                Parent = open.Index,
                                Cost = cost,
                            }
                        );
                        indices.Add(cell, id);
                        Push(
                            new Entry
                            {
                                Index = id,
                                Cost = cost,
                                Score = Priority(cost, cell),
                            }
                        );
                    }
                }
                if (nodes.Count >= MaxNodes)
                {
                    Complete(-1);
                }
            }
        }

        void Update()
        {
            Process();
        }
    }
}
