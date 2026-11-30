using UnityEngine;

namespace EasyCraft
{
    public sealed partial class MobSpawner
    {
        const float CrowSpacing = 32f;
        static readonly int[] CrowSpawnRadii = { 12, 18, 25, 32 };
        float nextCrowSpawn;

        void UpdateCrows(FusionSession session)
        {
            if (
                Time.time < nextCrowSpawn
                || !World.Content.Mobs.TryGetValue("crow", out var definition)
            )
                return;
            nextCrowSpawn = Time.time + Random.Range(12f, 20f);
            int count = 0;
            foreach (var mob in mobs)
                if (mob.Definition.IsCrow && mob.Health > 0)
                    count++;
            if (
                count >= (session ? 4 : 2)
                || TrySpawnCrow(Player.transform.position, definition)
                || !session
            )
                return;
            foreach (var origin in session.CampViewers())
                if (TrySpawnCrow(origin, definition))
                    return;
        }

        bool TrySpawnCrow(Vector3 origin, MobDefinition definition)
        {
            float startAngle = Random.value * 2 * Mathf.PI;
            foreach (int radius in CrowSpawnRadii)
                for (int i = 0; i < 12; i++)
                {
                    float angle = startAngle + i * (Mathf.PI / 6);
                    int x = Mathf.FloorToInt(origin.x + Mathf.Cos(angle) * radius);
                    int z = Mathf.FloorToInt(origin.z + Mathf.Sin(angle) * radius);
                    if (
                        !TryCrowPerch(World, x, z, out var perch)
                        || Mathf.Abs(perch.y - origin.y) > 20f
                        || !CrowHasSpace(perch)
                        || !CanSpawn(
                            definition,
                            Vector3Int.FloorToInt(perch) + Vector3Int.down,
                            perch
                        )
                    )
                        continue;
                    Spawn(definition, perch).SetCrowPerch(perch, Time.time + Random.Range(3f, 7f));
                    return true;
                }
            return false;
        }

        bool CrowHasSpace(Vector3 perch)
        {
            foreach (var mob in mobs)
                if (
                    mob.Definition.IsCrow
                    && mob.Health > 0
                    && HorizontalDistanceSquared(perch, mob.CrowTerritory)
                        < CrowSpacing * CrowSpacing
                )
                    return false;
            return true;
        }

        internal static bool TryCrowPerch(VoxelWorld world, int x, int z, out Vector3 perch)
        {
            perch = default;
            if (
                !WorldBounds.Contains(x, z)
                || !world.IsLoaded(new Vector3(x, 0, z))
                || !world.Generator.Biome(x, z).crowSpawns
            )
                return false;

            int ground = world.Generator.Height(x, z);
            int top = Mathf.Min(world.Content.Settings.worldHeight - 2, ground + 16);
            for (int y = top; y > ground + 2; y--)
            {
                var cell = new Vector3Int(x, y, z);
                var block = world.Content.Block(world.Sample(cell));
                if (block.id == "air")
                    continue;
                if (!block.solid || !block.decayingLeaves || y > top - 2)
                    return false;
                perch = (Vector3)cell + new Vector3(.5f, 1.045f, .5f);
                return true;
            }
            return false;
        }
    }
}
