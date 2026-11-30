using System;
using System.Collections.Generic;
using UnityEngine;

namespace EasyCraft
{
    [Serializable]
    public sealed class EggData
    {
        public Vector3Int cell;
        public float remaining;
    }

    public sealed class EggIncubation : MonoBehaviour
    {
        internal const string BlockId = "placed_egg";
        const float MinimumSeconds = 120,
            MaximumSeconds = 300;
        const int HatchesPerTick = 4;
        readonly Dictionary<Vector3Int, float> deadlines = new Dictionary<Vector3Int, float>();
        readonly List<Vector3Int> due = new List<Vector3Int>(HatchesPerTick);
        EasyCraftGame game;
        VoxelWorld world;
        MobSpawner spawner;
        BlockEffects effects;
        FusionSession session;
        float nextTick;
        bool Authority =>
            !game.Online || session.Connected && session.Runner.IsSharedModeMasterClient;

        internal void Initialize(
            EasyCraftGame owner,
            MobSpawner spawner,
            BlockEffects effects,
            List<EggData> saved
        )
        {
            game = owner;
            world = owner.World;
            this.spawner = spawner;
            this.effects = effects;
            session = owner.GetComponent<FusionSession>();
            ushort id = world.Content.BlockId(BlockId);
            foreach (var edit in world.Edits)
                if (edit.Value == id)
                    Schedule(edit.Key);
            ApplyProgress(saved);
            world.BlockChanged += Changed;
        }

        internal static bool Place(
            VoxelWorld world,
            Vector3Int cell,
            IEnumerable<Vector3> peers = null
        )
        {
            if (!FurnitureRules.Support(world, cell))
                return false;
            var old = world.Content.Block(world.Sample(cell));
            if (old.id != "air" && (!old.vegetation || old.cropStage >= 0))
                return false;
            if (FurnitureRules.Occupied(cell, world.Content.Blocks[BlockId], peers))
                return false;
            return world.SetNetworkBlock(cell, BlockId);
        }

        void Schedule(Vector3Int cell) =>
            deadlines[cell] = Time.time + UnityEngine.Random.Range(MinimumSeconds, MaximumSeconds);

        void Changed(Vector3Int cell, string id)
        {
            if (id == BlockId)
                Schedule(cell);
            else
                deadlines.Remove(cell);
            if (!Authority)
                return;
            var above = cell + Vector3Int.up;
            if (deadlines.ContainsKey(above) && !FurnitureRules.Support(world, above))
                DropUnsupported(above);
        }

        void DropUnsupported(Vector3Int cell)
        {
            var egg = world.Content.Blocks[BlockId];
            if (world.SetNetworkBlock(cell, "air"))
                FarmingService.DropLoot(game, cell, egg);
        }

        internal List<EggData> Snapshot()
        {
            var result = new List<EggData>(deadlines.Count);
            foreach (var entry in deadlines)
                result.Add(
                    new EggData
                    {
                        cell = entry.Key,
                        remaining = Mathf.Max(0, entry.Value - Time.time),
                    }
                );
            return result;
        }

        internal void ApplyProgress(List<EggData> saved)
        {
            if (saved == null)
                return;
            foreach (var egg in saved)
                if (
                    egg != null
                    && deadlines.ContainsKey(egg.cell)
                    && egg.remaining >= 0
                    && egg.remaining <= MaximumSeconds
                )
                    deadlines[egg.cell] = Time.time + egg.remaining;
        }

        void Update()
        {
            if (!Authority || Time.time < nextTick)
                return;
            nextTick = Time.time + 1;
            due.Clear();
            foreach (var egg in deadlines)
            {
                if (egg.Value > Time.time || !world.IsLoaded(egg.Key))
                    continue;
                due.Add(egg.Key);
                if (due.Count >= HatchesPerTick)
                    break;
            }
            foreach (var cell in due)
            {
                if (world.Content.Block(world.Sample(cell)).id != BlockId)
                {
                    deadlines.Remove(cell);
                    continue;
                }
                if (!FurnitureRules.Support(world, cell))
                {
                    DropUnsupported(cell);
                    continue;
                }
                if (!world.SetNetworkBlock(cell, "air"))
                    continue;
                spawner.Spawn(
                    world.Content.Mobs["chicken"],
                    (Vector3)cell + new Vector3(.5f, .04f, .5f)
                );
                PlayHatch(cell);
                if (game.Online)
                    session.BroadcastHatch(cell);
            }
        }

        internal void PlayHatch(Vector3Int cell)
        {
            var position = (Vector3)cell + new Vector3(.5f, .18f, .5f);
            if ((game.Player.transform.position - position).sqrMagnitude > 28 * 28)
                return;
            effects.Burst(cell, BlockId);
            game.Audio.Play("egg_hatch", position);
        }

        void OnDestroy()
        {
            if (world)
                world.BlockChanged -= Changed;
        }
    }
}
