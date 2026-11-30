using System;
using System.Collections.Generic;
using UnityEngine;

namespace EasyCraft
{
    [Serializable]
    public sealed class CropData
    {
        public Vector3Int cell;
        public float progress;
        public int stage;
    }

    /// <summary>Only growing cells are tracked. One low-frequency tick; master owns growth and loot rolls.</summary>
    public sealed class FarmingService : MonoBehaviour
    {
        internal const string EmptyCan = "watering_can",
            FilledCan = "watering_can_water";
        EasyCraftGame game;
        readonly Dictionary<Vector3Int, float> progress = new Dictionary<Vector3Int, float>();
        readonly List<Vector3Int> cells = new List<Vector3Int>();
        float elapsed;

        public void Initialize(EasyCraftGame g, List<CropData> saved)
        {
            game = g;
            foreach (var e in g.World.Edits)
                if (!string.IsNullOrEmpty(g.World.Content.Block(e.Value).nextCropStage))
                    progress[e.Key] = 0;
            ApplyProgress(saved);
            g.World.BlockReplaced += Changed;
        }

        void Changed(Vector3Int p, ushort before, ushort after)
        {
            var w = game.World;
            var block = w.Content.Block(after);
            if (!string.IsNullOrEmpty(block.nextCropStage))
                progress[p] = 0;
            else
                progress.Remove(p);
            if (!IsSoil(w.Content.Block(before).id) || IsSoil(block.id))
                return;
            if (game.Online && !game.GetComponent<FusionSession>().Runner.IsSharedModeMasterClient)
                return;

            var above = p + Vector3Int.up;
            var crop = w.Content.Block(w.SampleRaw(above, out _));
            if (crop.cropStage >= 0 && w.SetNetworkBlock(above, "air"))
                DropLoot(game, above, crop);
        }

        internal static bool IsSoil(string id) =>
            id == "dirt" || id == "grass" || id == "snow_grass" || id == "jungle_grass";

        public static bool Plant(VoxelWorld w, Vector3Int p, BlockDefinition crop)
        {
            if (
                crop.cropStage != 0
                || p.y <= 0
                || p.y >= w.Content.Settings.worldHeight
                || !IsSoil(w.Content.Block(w.Sample(p + Vector3Int.down)).id)
            )
                return false;
            var old = w.Content.Block(w.Sample(p));
            if (old.id != "air" && (!old.vegetation || old.cropStage >= 0))
                return false;
            return w.SetNetworkBlock(p, crop.id);
        }

        public static List<ItemStack> Loot(
            BlockDefinition b,
            FarmingSettings s,
            float chance,
            float seedRoll,
            ItemDefinition held = null,
            float harvestRoll = 0
        )
        {
            var result = new List<ItemStack>();
            if (b.aquatic)
                return result;
            if (b.cropStage >= 0)
            {
                bool mature = string.IsNullOrEmpty(b.nextCropStage);
                if (mature)
                    result.Add(
                        new ItemStack
                        {
                            item = b.dropItem,
                            count = RollCount(b.cropHarvestMin, b.cropHarvestMax, harvestRoll),
                        }
                    );
                result.Add(
                    new ItemStack
                    {
                        item = b.cropSeed,
                        count = mature ? RollCount(s.minSeeds, s.maxSeeds, seedRoll) : 1,
                    }
                );
            }
            else
            {
                if (
                    !string.IsNullOrEmpty(b.dropItem)
                    && (string.IsNullOrEmpty(b.dropTool) || held?.tool == b.dropTool)
                )
                    result.Add(new ItemStack { item = b.dropItem, count = 1 });
                if (b.vegetation && !b.flower && chance < s.grassSeedChance)
                    result.Add(new ItemStack { item = "millet_seed", count = 1 });
            }
            return result;
        }

        static int RollCount(int min, int max, float roll) =>
            Mathf.Min(max, min + Mathf.FloorToInt(Mathf.Clamp01(roll) * (max - min + 1)));

        internal static List<ItemStack> RollLoot(
            BlockDefinition block,
            FarmingSettings settings,
            ItemDefinition held = null
        )
        {
            float chance = UnityEngine.Random.value,
                seedRoll = UnityEngine.Random.value;
            float harvestRoll =
                block.cropStage >= 0 && block.cropHarvestMax > block.cropHarvestMin
                    ? UnityEngine.Random.value
                    : 0;
            return Loot(block, settings, chance, seedRoll, held, harvestRoll);
        }

        internal static void DropLoot(
            EasyCraftGame game,
            Vector3Int cell,
            BlockDefinition block,
            ItemDefinition held = null
        )
        {
            var loot = RollLoot(block, game.World.Content.Farming, held);
            Vector3 center = (Vector3)cell + Vector3.one * .5f;
            foreach (var stack in loot)
            {
                Vector2 toss = UnityEngine.Random.insideUnitCircle * .8f;
                game.Drops.Spawn(
                    stack.item,
                    stack.count,
                    center,
                    new Vector3(toss.x, 1.8f, toss.y)
                );
            }
        }

        internal static bool IsWateringCan(string item) => item == EmptyCan || item == FilledCan;

        internal bool UseWateringCan(
            Vector3Int cell,
            string item,
            int meter,
            out string replacement,
            out int remaining
        )
        {
            replacement = item;
            remaining = meter;
            var world = game.World;
            if (
                !WorldBounds.Contains(cell)
                || cell.y <= 0
                || cell.y >= world.Content.Settings.worldHeight
            )
                return false;
            var block = world.Content.Block(world.Sample(cell));
            if (item == EmptyCan)
            {
                if (!FluidService.IsWater(block))
                    return false;
                replacement = FilledCan;
                remaining = 0;
                return true;
            }
            if (
                item != FilledCan
                || !progress.TryGetValue(cell, out float elapsed)
                || string.IsNullOrEmpty(block.nextCropStage)
                || !IsSoil(world.Content.Block(world.Sample(cell + Vector3Int.down)).id)
            )
                return false;

            int uses = world.Content.Items[FilledCan].MeterValue(meter);
            if (uses <= 0)
                return false;
            // A dose is a share of the entire growth cycle, including earlier stages.
            var last = block;
            while (!string.IsNullOrEmpty(last.nextCropStage))
                last = world.Content.Blocks[last.nextCropStage];
            var settings = world.Content.Farming;
            float fraction = UnityEngine.Random.Range(
                settings.wateringMinFraction,
                settings.wateringMaxFraction
            );
            if (!Advance(cell, block, elapsed + last.cropStage * settings.stageSeconds * fraction))
                return false;
            remaining = uses - 1;
            if (remaining == 0)
                replacement = EmptyCan;
            return true;
        }

        internal void PlayWatering(Vector3Int cell)
        {
            Vector3 center = (Vector3)cell + new Vector3(.5f, .4f, .5f);
            if ((game.Player.transform.position - center).sqrMagnitude > 24 * 24)
                return;
            game.BlockEffects?.WateringSplash(cell);
            game.Audio?.Play("water_pour", center);
        }

        public List<CropData> Snapshot()
        {
            var r = new List<CropData>();
            foreach (var p in progress)
                r.Add(
                    new CropData
                    {
                        cell = p.Key,
                        progress = p.Value,
                        stage = game.World.Content.Block(game.World.Sample(p.Key)).cropStage,
                    }
                );
            return r;
        }

        public void ApplyProgress(List<CropData> saved)
        {
            if (saved != null)
                foreach (var e in saved)
                    if (
                        progress.ContainsKey(e.cell)
                        && game.World.Content.Block(game.World.Sample(e.cell)).cropStage == e.stage
                        && !float.IsNaN(e.progress)
                        && !float.IsInfinity(e.progress)
                    )
                        progress[e.cell] = Mathf.Clamp(
                            e.progress,
                            0,
                            game.World.Content.Farming.stageSeconds
                        );
        }

        void Update()
        {
            elapsed += Time.deltaTime;
            if (elapsed < 1)
                return;
            float dt = elapsed;
            elapsed = 0;
            if (game.Online && !game.GetComponent<FusionSession>().Runner.IsSharedModeMasterClient)
                return;
            Tick(dt);
        }

        public void Tick(float dt)
        {
            var w = game.World;
            var s = w.Content.Farming;
            cells.Clear();
            cells.AddRange(progress.Keys);
            foreach (var p in cells)
            {
                var b = w.Content.Block(w.Sample(p));
                if (string.IsNullOrEmpty(b.nextCropStage))
                {
                    progress.Remove(p);
                    continue;
                }
                // Sky exposure stands in for block lighting, which this voxel engine does not yet implement.
                bool sky = true;
                for (int y = p.y + 1; y < w.Content.Settings.worldHeight; y++)
                    if (w.Content.Block(w.Sample(new Vector3Int(p.x, y, p.z))).opaque)
                    {
                        sky = false;
                        break;
                    }
                if (!sky)
                    continue;
                bool wet = false;
                for (int z = -s.waterRadius; z <= s.waterRadius && !wet; z++)
                for (int x = -s.waterRadius; x <= s.waterRadius; x++)
                    if (
                        FluidService.IsWater(
                            w.Content.Block(w.Sample(p + new Vector3Int(x, -1, z)))
                        )
                    )
                    {
                        wet = true;
                        break;
                    }
                float value = progress[p] + dt * (wet ? s.waterSpeedMultiplier : 1);
                Advance(p, b, value);
            }
        }

        bool Advance(Vector3Int cell, BlockDefinition block, float value)
        {
            var world = game.World;
            float stageSeconds = world.Content.Farming.stageSeconds;
            var next = block;
            while (value >= stageSeconds && !string.IsNullOrEmpty(next.nextCropStage))
            {
                next = world.Content.Blocks[next.nextCropStage];
                value -= stageSeconds;
            }
            if (next != block && !world.SetNetworkBlock(cell, next.id))
                return false;
            if (!string.IsNullOrEmpty(next.nextCropStage))
                progress[cell] = value;
            return true;
        }

        void OnDestroy()
        {
            if (game && game.World)
                game.World.BlockReplaced -= Changed;
        }
    }
}
