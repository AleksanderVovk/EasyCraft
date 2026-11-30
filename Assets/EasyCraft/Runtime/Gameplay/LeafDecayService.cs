using System;
using System.Collections.Generic;
using UnityEngine;

namespace EasyCraft
{
    /// <summary>Resumable connectivity flood, shared caches and a deadline queue. No per-leaf objects or ticks.</summary>
    public sealed class LeafDecayService : MonoBehaviour
    {
        static readonly Vector3Int[] directions =
        {
            Vector3Int.right,
            Vector3Int.left,
            Vector3Int.up,
            Vector3Int.down,
            new Vector3Int(0, 0, 1),
            new Vector3Int(0, 0, -1),
        };

        struct Deadline : IComparable<Deadline>
        {
            public Vector3Int cell;
            public float time;
            public long order;

            public int CompareTo(Deadline other)
            {
                int c = time.CompareTo(other.time);
                return c != 0 ? c : order.CompareTo(other.order);
            }
        }

        EasyCraftGame game;
        VoxelWorld world;
        LeafDecaySettings settings;
        bool[] leaves,
            logs;
        readonly Queue<Vector3Int> candidates = new Queue<Vector3Int>(),
            frontier = new Queue<Vector3Int>();
        readonly HashSet<Vector3Int> queued = new HashSet<Vector3Int>(),
            visited = new HashSet<Vector3Int>(),
            connected = new HashSet<Vector3Int>(),
            disconnected = new HashSet<Vector3Int>();
        readonly SortedSet<Deadline> deadlines = new SortedSet<Deadline>();
        readonly Dictionary<Vector3Int, Deadline> scheduled =
            new Dictionary<Vector3Int, Deadline>();
        HashSet<Vector3Int>.Enumerator finish;
        bool active,
            finishing,
            supported,
            hasCurrent,
            applyingDecay,
            wasAuthority;
        Vector3Int root,
            current;
        int direction;
        long sequence;
        float nextRemoval;
        public int PendingCount => scheduled.Count;
        public int LastSamples { get; private set; }
        public int LastRemovals { get; private set; }
        public int LastWork { get; private set; }
        bool Authority =>
            !game.Online
            || game.GetComponent<FusionSession>().Runner
                && game.GetComponent<FusionSession>().Runner.IsSharedModeMasterClient;

        public void Initialize(EasyCraftGame g)
        {
            game = g;
            world = g.World;
            settings = world.Content.LeafDecay;
            leaves = new bool[world.Content.Blocks.Count];
            logs = new bool[leaves.Length];
            foreach (var b in world.Content.Blocks.Values)
            {
                int id = world.Content.BlockId(b.id);
                leaves[id] = b.decayingLeaves;
                logs[id] = b.supportsLeaves;
            }
            if (!settings.enabled)
            {
                enabled = false;
                return;
            }
            world.BlockReplaced += Changed;
            world.ChunkLoaded += Loaded;
            wasAuthority = Authority;
            if (wasAuthority)
                foreach (var c in world.Loaded)
                    Loaded(c);
        }

        void Enqueue(Vector3Int p)
        {
            if (
                p.y > 0
                && p.y < world.Content.Settings.worldHeight
                && WorldBounds.Contains(p)
                && queued.Add(p)
            )
                candidates.Enqueue(p);
        }

        void Loaded(VoxelChunk chunk)
        {
            if (Authority)
                foreach (var p in chunk.LeafCells)
                    Enqueue(p);
        }

        void Changed(Vector3Int p, ushort before, ushort after)
        {
            if (
                applyingDecay
                || !Authority
                || !leaves[before] && !logs[before] && !leaves[after] && !logs[after]
            )
                return;
            connected.Clear();
            // Removing blocks cannot reconnect a detached component. New leaves/logs can.
            if (leaves[after] || logs[after])
                disconnected.Clear();
            if (scheduled.TryGetValue(p, out var deadline))
            {
                deadlines.Remove(deadline);
                scheduled.Remove(p);
            }
            disconnected.Remove(p);
            if (active)
            {
                Enqueue(root);
                ResetJob();
            }
            Enqueue(p);
            foreach (var d in directions)
                Enqueue(p + d);
        }

        void ResetJob()
        {
            active = finishing = hasCurrent = false;
            frontier.Clear();
            visited.Clear();
            finish.Dispose();
        }

        ushort Read(Vector3Int p)
        {
            LastSamples++;
            return world.Sample(p);
        }

        void Schedule(Vector3Int p, float now)
        {
            if (scheduled.ContainsKey(p))
                return;
            float t = (world.Generator.Hash(p.x + p.y * 31, p.z - p.y * 17) & 65535) / 65535f;
            var d = new Deadline
            {
                cell = p,
                time = now + Mathf.Lerp(settings.minDelay, settings.maxDelay, t),
                order = ++sequence,
            };
            scheduled.Add(p, d);
            deadlines.Add(d);
        }

        void FinishJob(bool foundSupport)
        {
            supported = foundSupport;
            finishing = true;
            hasCurrent = false;
            finish = visited.GetEnumerator();
            frontier.Clear();
        }

        void Update()
        {
            Process(Time.unscaledTime);
        }

        public void Process(float now)
        {
            LastSamples = LastRemovals = LastWork = 0;
            if (!settings.enabled)
                return;
            if (!Authority)
            {
                wasAuthority = false;
                return;
            }
            if (!wasAuthority)
            {
                wasAuthority = true;
                connected.Clear();
                disconnected.Clear();
                foreach (var chunk in world.Loaded)
                    Loaded(chunk);
            }
            int budget = settings.samplesPerFrame;
            // Deadlines are ordered: no full scan of all waiting leaves each frame.
            while (
                now >= nextRemoval
                && deadlines.Count > 0
                && LastRemovals < settings.removalsPerFrame
                && LastWork < budget
            )
            {
                var d = deadlines.Min;
                if (d.time > now)
                    break;
                deadlines.Remove(d);
                scheduled.Remove(d.cell);
                LastWork++;
                if (!leaves[Read(d.cell)])
                {
                    disconnected.Remove(d.cell);
                    continue;
                }
                if (!disconnected.Contains(d.cell))
                {
                    Enqueue(d.cell);
                    continue;
                }
                applyingDecay = true;
                try
                {
                    if (world.SetNetworkBlock(d.cell, "air"))
                        LastRemovals++;
                }
                finally
                {
                    applyingDecay = false;
                }
                disconnected.Remove(d.cell);
            }
            if (LastRemovals > 0)
                nextRemoval = now + settings.removalInterval;
            while (LastWork < budget)
            {
                LastWork++;
                if (finishing)
                {
                    if (!finish.MoveNext())
                    {
                        ResetJob();
                        continue;
                    }
                    var p = finish.Current;
                    if (supported)
                    {
                        if (connected.Count >= 8192)
                            connected.Clear();
                        connected.Add(p);
                    }
                    else
                    {
                        disconnected.Add(p);
                        Schedule(p, now);
                    }
                    continue;
                }
                if (!active)
                {
                    if (candidates.Count == 0)
                        break;
                    root = candidates.Dequeue();
                    queued.Remove(root);
                    if (connected.Contains(root) || !leaves[Read(root)])
                        continue;
                    if (disconnected.Contains(root))
                    {
                        Schedule(root, now);
                        continue;
                    }
                    active = true;
                    visited.Add(root);
                    frontier.Enqueue(root);
                    continue;
                }
                if (!hasCurrent)
                {
                    if (frontier.Count == 0)
                    {
                        FinishJob(false);
                        continue;
                    }
                    current = frontier.Dequeue();
                    direction = 0;
                    hasCurrent = true;
                }
                var neighbor = current + directions[direction++];
                if (direction == 6)
                    hasCurrent = false;
                ushort id = Read(neighbor);
                if (logs[id] || leaves[id] && connected.Contains(neighbor))
                {
                    FinishJob(true);
                    continue;
                }
                if (leaves[id] && visited.Add(neighbor))
                    frontier.Enqueue(neighbor);
            }
        }

        void OnDestroy()
        {
            if (world)
            {
                world.BlockReplaced -= Changed;
                world.ChunkLoaded -= Loaded;
            }
            finish.Dispose();
        }
    }
}
