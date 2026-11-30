using System;
using UnityEngine;

namespace EasyCraft
{
    [Serializable]
    public sealed class OneBlockPhase
    {
        public string name;
        public int start;
        public string[] blocks,
            mobs;
    }

    [Serializable]
    public sealed class OneBlockSettings
    {
        public OneBlockPhase[] phases;
    }

    public sealed class OneBlockMode : MonoBehaviour
    {
        public static readonly Vector3Int Anchor = new Vector3Int(0, 80, 0);
        EasyCraftGame game;
        bool replacing;
        public int Mined { get; private set; }
        public string PhaseName => Phase(game.World.Content.OneBlock, Mined).name;

        public static OneBlockPhase Phase(OneBlockSettings settings, int mined)
        {
            var phase = settings.phases[0];
            foreach (var p in settings.phases)
                if (mined >= p.start)
                    phase = p;
            return phase;
        }

        public static string Block(ContentRegistry c, int seed, int mined)
        {
            if (mined == 0)
                return "grass";
            var p = Phase(c.OneBlock, mined);
            uint n = unchecked((uint)(seed + mined * 747796405));
            n = (n ^ (n >> 16)) * 2246822519u;
            return mined > 0 && mined % 50 == 0
                ? "wooden_crate"
                : p.blocks[n % (uint)p.blocks.Length];
        }

        public void Initialize(EasyCraftGame owner, int mined)
        {
            game = owner;
            Mined = Mathf.Max(0, mined);
            game.World.BlockReplaced += Changed;
            var actual = game.World.Content.Block(game.World.Sample(Anchor));
            if (actual.id == "air")
                game.World.SetNetworkBlock(
                    Anchor,
                    Block(game.World.Content, game.World.Generator.Seed, Mined)
                );
        }

        void Changed(Vector3Int cell, ushort before, ushort after)
        {
            if (replacing || cell != Anchor || after != 0 || before == 0)
                return;
            Mined++;
            game.World.Generator.OneBlockMined = Mined;
            replacing = true;
            try
            {
                game.World.SetNetworkBlock(
                    Anchor,
                    Block(game.World.Content, game.World.Generator.Seed, Mined)
                );
            }
            finally
            {
                replacing = false;
            }
            if (Mined % 35 == 0)
                Invoke(nameof(SpawnVisitor), .25f);
            if (Mined % 50 == 0)
                FillChest();
        }

        void FillChest()
        {
            if (game.World.Content.Block(game.World.Sample(Anchor)).storageSlots <= 0)
                return;
            var inv = game.Storage.GetOrCreate(Anchor);
            inv.Add("apple", 3);
            inv.Add("iron_ingot", 2);
            inv.Add(Mined % 100 == 0 ? "water_bucket" : "millet_seeds", 1);
        }

        void SpawnVisitor()
        {
            var phase = Phase(game.World.Content.OneBlock, Mined);
            if (phase.mobs == null || phase.mobs.Length == 0)
                return;
            if (
                game.GetComponentsInChildren<MobActor>().Length
                >= game.World.Content.Settings.maxMobs + game.World.Content.Settings.maxNightMobs
            )
                return;
            var id = phase.mobs[UnityEngine.Random.Range(0, phase.mobs.Length)];
            if (!game.World.Content.Mobs.TryGetValue(id, out var def))
                return;
            for (int radius = 2; radius <= 6; radius++)
            for (int z = -radius; z <= radius; z++)
            for (int x = -radius; x <= radius; x++)
            {
                if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) != radius)
                    continue;
                var floor = Anchor + new Vector3Int(x, 0, z);
                if (
                    !game.World.Content.Block(game.World.Sample(floor)).solid
                    || game.World.Sample(floor + Vector3Int.up) != 0
                    || game.World.Sample(floor + Vector3Int.up * 2) != 0
                )
                    continue;
                var feet = (Vector3)floor + new Vector3(.5f, 1.06f, .5f);
                if (
                    Physics.CheckBox(
                        feet + Vector3.up * (def.height * .5f),
                        new Vector3(def.width, def.height, def.width) * .5f,
                        Quaternion.identity,
                        ~0,
                        QueryTriggerInteraction.Ignore
                    )
                )
                    continue;
                game.Spawner.Spawn(def, feet);
                return;
            }
        }

        void OnDestroy()
        {
            if (game && game.World)
                game.World.BlockReplaced -= Changed;
        }
    }
}
