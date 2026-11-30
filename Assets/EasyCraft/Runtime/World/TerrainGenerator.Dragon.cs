using UnityEngine;

namespace EasyCraft
{
    public sealed partial class TerrainGenerator
    {
        // One seed-stable mountain, well inside the world border, away from the starting area.
        public Vector3Int DragonHome { get; private set; }
        public Vector3 DragonEntrance => (Vector3)DragonHome + new Vector3(.5f, .06f, -40.5f);
        ushort dragonStone,
            dragonCracked,
            dragonBrick,
            dragonScorched;

        void InitializeDragonDungeon()
        {
            uint hash = Hash(195731, -371977);
            int x = (hash % 2 == 0 ? -1 : 1) * (430 + (int)((hash >> 2) % 220));
            int z = ((hash >> 1) % 2 == 0 ? -1 : 1) * (360 + (int)((hash >> 12) % 270));
            DragonHome = new Vector3Int(
                x,
                Mathf.Max(settings.seaLevel + 8, settings.worldHeight - 48),
                z
            );
            dragonStone = content.BlockId("dragon_basalt");
            dragonCracked = content.BlockId("dragon_cracked_stone");
            dragonBrick = content.BlockId("dragon_masonry");
            dragonScorched = content.BlockId("dragon_scorched_stone");
        }

        int DragonMountainHeight(int x, int z, int original)
        {
            if (!content.Dragon.generateDungeon)
                return original;
            int dx = x - DragonHome.x,
                dz = z - DragonHome.z;
            if (Mathf.Abs(dx) > 76 || Mathf.Abs(dz) > 82)
                return original;
            float radius = Mathf.Sqrt(dx * dx + dz * dz * .85f);
            float edge = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(18, 75, radius));
            if (edge <= 0)
                return original;
            float peak = DragonHome.y + 35 + (Noise(x, z, .09f, 7311) - .5f) * 6;
            int height = Mathf.Max(original, Mathf.RoundToInt(Mathf.Lerp(original, peak, edge)));
            if (Mathf.Abs(dx) <= 5 && dz >= -78 && dz <= -43)
                height = DragonHome.y - 1 + Mathf.RoundToInt(Mathf.Min(0, dz + 46) * .62f);
            return Mathf.Min(settings.worldHeight - 5, height);
        }

        bool SampleDragonDungeon(int x, int y, int z, out ushort block)
        {
            if (!content.Dragon.generateDungeon)
            {
                block = 0;
                return false;
            }
            block = 0;
            int dx = x - DragonHome.x,
                dz = z - DragonHome.z,
                dy = y - DragonHome.y;
            if (Mathf.Abs(dx) > 32 || dz < -79 || dz > 31 || dy < -24 || dy > 30)
                return false;
            bool path = Mathf.Abs(dx) <= 5 && dz >= -78 && dz <= -23;
            if (path)
            {
                int floor = DragonHome.y - 1 + Mathf.RoundToInt(Mathf.Min(0, dz + 46) * .62f);
                if (y == floor)
                {
                    block = Hash(x, z) % 5 == 0 ? dragonCracked : dragonBrick;
                    return true;
                }
                // The outer staircase is open to the sky. The inner passage has a rough stone arch.
                if (y > floor && (dz < -45 || y < DragonHome.y + 8 - Mathf.Abs(dx) / 2))
                    return true;
                if (y < floor && y >= floor - 3)
                {
                    block = dragonStone;
                    return true;
                }
            }
            float ellipse = dx * dx / (24f * 24) + dz * dz / (27f * 27);
            if (ellipse > 1.18f)
                return false;
            int roof =
                13
                + Mathf.RoundToInt(6 * Mathf.Sqrt(Mathf.Max(0, 1 - ellipse)))
                + (int)(Hash(x + 71, z - 17) % 3);
            if (dy >= -3 && dy <= -1)
            {
                block =
                    dy == -1
                        ? (
                            Hash(x, z) % 11 < 3 ? dragonScorched
                            : Hash(x, z) % 7 == 0 ? dragonCracked
                            : dragonStone
                        )
                        : dragonStone;
                if (dy == -1 && Mathf.Abs(dx) < 8 && dz > 12)
                    block = dragonBrick;
                return true;
            }
            if (dy >= 0 && dy <= roof + 2)
            {
                if (ellipse >= 1 || dy >= roof)
                {
                    block = Hash(x + y, z) % 5 == 0 ? dragonCracked : dragonStone;
                    return true;
                }
                // Broken columns are placed around the arena's edge, leaving its center clear.
                bool pillar =
                    (Mathf.Abs(dx - 17) <= 1 || Mathf.Abs(dx + 17) <= 1)
                    && (Mathf.Abs(dz - 11) <= 1 || Mathf.Abs(dz + 11) <= 1);
                if (pillar && dy < 7 + (int)(Hash(x / 3, z / 3) % 5))
                {
                    block = dragonBrick;
                    return true;
                }
                int spike = (int)(Hash(Mathf.FloorToInt(x / 4f), Mathf.FloorToInt(z / 4f)) % 4);
                if (ellipse > .35f && dy > roof - spike && x % 4 == 0 && z % 3 == 0)
                {
                    block = dragonCracked;
                    return true;
                }
                return true;
            }
            return false;
        }

        internal bool InDragonArena(Vector3 position, float margin = 0)
        {
            var d = position - (Vector3)DragonHome;
            return Mathf.Abs(d.y) < 23
                && d.x * d.x / Mathf.Pow(24 + margin, 2) + d.z * d.z / Mathf.Pow(27 + margin, 2)
                    < 1;
        }
    }
}
