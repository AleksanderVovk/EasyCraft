using System.Collections.Generic;
using UnityEngine;

namespace EasyCraft
{
    public sealed partial class MobSpawner
    {
        readonly List<Vector3> wolfSpots = new List<Vector3>(4);
        readonly HashSet<int> wolfPacks = new HashSet<int>();
        float nextWolfPack;

        void UpdateWolfPacks(MobNavigation navigation, FusionSession session)
        {
            if (!navigation || Time.time < nextWolfPack)
                return;
            nextWolfPack = Time.time + Random.Range(26f, 43f);
            wolfPacks.Clear();
            foreach (var mob in mobs)
                if (mob && mob.Definition.IsWolf && mob.Health > 0)
                    wolfPacks.Add(mob.PatrolId);
            if (
                wolfPacks.Count >= (session ? 2 : 1)
                || !World.Content.Mobs.TryGetValue("wolf", out var wolf)
            )
                return;

            if (TrySpawnWolfPack(Player.transform.position, navigation, wolf) || !session)
                return;
            foreach (var origin in session.CampViewers())
                if (TrySpawnWolfPack(origin, navigation, wolf))
                    return;
        }

        bool TrySpawnWolfPack(Vector3 origin, MobNavigation navigation, MobDefinition wolf)
        {
            foreach (var mob in mobs)
                if (
                    mob
                    && mob.Definition.IsWolf
                    && mob.Health > 0
                    && HorizontalDistanceSquared(origin, mob.transform.position) < 46 * 46
                )
                    return false;

            int desired = Random.Range(2, 5);
            float rotation = Random.value * 2 * Mathf.PI;
            for (int i = 0; i < 16; i++)
            {
                float angle = rotation + i * (Mathf.PI / 8),
                    radius = Random.Range(15f, 31f);
                int x = Mathf.FloorToInt(origin.x + Mathf.Cos(angle) * radius);
                int z = Mathf.FloorToInt(origin.z + Mathf.Sin(angle) * radius);
                if (
                    !WorldBounds.Contains(x, z)
                    || !World.IsLoaded(new Vector3(x, 0, z))
                    || !World.Generator.ClimateBiome(x, z).wolfPacks
                )
                    continue;
                int y = World.Generator.Height(x, z) + 1;
                if (
                    y <= World.Content.Settings.seaLevel + 1
                    || Mathf.Abs(y - origin.y) > 9
                    || !TryPatrolStand(navigation, wolf, x, z, y, out var leader)
                )
                    continue;

                wolfSpots.Clear();
                wolfSpots.Add(leader);
                for (int dz = -1; dz <= 1 && wolfSpots.Count < desired; dz++)
                for (int dx = -1; dx <= 1 && wolfSpots.Count < desired; dx++)
                {
                    if (
                        dx == 0 && dz == 0
                        || !World.Generator.ClimateBiome(x + dx, z + dz).wolfPacks
                        || !TryPatrolStand(navigation, wolf, x + dx, z + dz, y, out var companion)
                    )
                        continue;
                    wolfSpots.Add(companion);
                }
                if (wolfSpots.Count < desired)
                    continue;

                int id = ++nextPatrolId;
                foreach (var feet in wolfSpots)
                    Spawn(wolf, feet).PatrolId = id;
                return true;
            }
            return false;
        }
    }
}
