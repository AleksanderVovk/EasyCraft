using System.Collections.Generic;
using UnityEngine;

namespace EasyCraft
{
    public sealed partial class MobSpawner
    {
        const float SeagullFlockSpacing = 20f;
        static readonly int[] SeagullRadii = { 8, 12, 16, 21, 27, 34 };
        static readonly Vector3Int[] ShoreDirections =
        {
            Vector3Int.right,
            Vector3Int.left,
            new(0, 0, 1),
            new(0, 0, -1),
        };
        readonly List<Vector3> seagullSpots = new List<Vector3>(4);
        float nextSeagullFlock;

        void UpdateSeagullFlocks(FusionSession session)
        {
            if (
                Time.time < nextSeagullFlock
                || !World.Content.Mobs.TryGetValue("seagull", out var definition)
            )
                return;
            nextSeagullFlock = Time.time + 6f;
            int count = 0;
            foreach (var mob in mobs)
                if (mob.Definition.IsSeagull && mob.Health > 0)
                    count++;
            int available = (session ? 12 : 8) - count;
            if (
                available < 2
                || TrySpawnSeagullFlock(Player.transform.position, definition, available)
                || !session
            )
                return;
            foreach (var origin in session.CampViewers())
                if (TrySpawnSeagullFlock(origin, definition, available))
                    return;
        }

        bool TrySpawnSeagullFlock(Vector3 origin, MobDefinition definition, int available)
        {
            int desired = Random.Range(2, Mathf.Min(4, available) + 1);
            float rotation = Random.value * 2 * Mathf.PI;
            foreach (int radius in SeagullRadii)
                for (int sector = 0; sector < 16; sector++)
                {
                    float angle = rotation + sector * (Mathf.PI / 8);
                    int x = Mathf.FloorToInt(origin.x + Mathf.Cos(angle) * radius);
                    int z = Mathf.FloorToInt(origin.z + Mathf.Sin(angle) * radius);
                    if (
                        !TryShorePerch(World, x, z, out var perch)
                        || Mathf.Abs(perch.y - origin.y) > 12
                        || !SeagullFlockSpace(perch)
                        || !CanSpawn(
                            definition,
                            Vector3Int.FloorToInt(perch) + Vector3Int.down,
                            perch
                        )
                    )
                        continue;

                    seagullSpots.Clear();
                    seagullSpots.Add(perch);
                    for (
                        int distance = 1;
                        distance <= 2 && seagullSpots.Count < desired;
                        distance++
                    )
                    for (int dz = -distance; dz <= distance && seagullSpots.Count < desired; dz++)
                    for (int dx = -distance; dx <= distance && seagullSpots.Count < desired; dx++)
                    {
                        if (
                            Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != distance
                            || !TryShorePerch(World, x + dx, z + dz, out var companion)
                            || Mathf.Abs(companion.y - perch.y) > 1
                            || !CanSpawn(
                                definition,
                                Vector3Int.FloorToInt(companion) + Vector3Int.down,
                                companion
                            )
                        )
                            continue;
                        seagullSpots.Add(companion);
                    }
                    if (seagullSpots.Count < 2)
                        continue;

                    float start = Time.time + Random.Range(2f, 5f);
                    float heading = Random.value * 2 * Mathf.PI;
                    float flightRadius = Random.Range(5f, 7f);
                    float cruiseHeight = perch.y + 6f;
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * Mathf.PI / 4;
                        int sampleX = Mathf.FloorToInt(perch.x + Mathf.Cos(a) * flightRadius);
                        int sampleZ = Mathf.FloorToInt(perch.z + Mathf.Sin(a) * flightRadius);
                        cruiseHeight = Mathf.Max(
                            cruiseHeight,
                            World.Generator.Height(sampleX, sampleZ) + 4f
                        );
                    }
                    for (int i = 0; i < seagullSpots.Count; i++)
                        Spawn(definition, seagullSpots[i])
                            .SetShoreFlight(
                                perch,
                                seagullSpots[i],
                                heading - i * .56f,
                                flightRadius,
                                cruiseHeight,
                                start + i * .16f
                            );
                    return true;
                }
            return false;
        }

        bool SeagullFlockSpace(Vector3 perch)
        {
            foreach (var mob in mobs)
                if (
                    mob.Definition.IsSeagull
                    && mob.Health > 0
                    && HorizontalDistanceSquared(perch, mob.SeagullFlockCenter)
                        < SeagullFlockSpacing * SeagullFlockSpacing
                )
                    return false;
            return true;
        }

        internal static bool TryShorePerch(VoxelWorld world, int x, int z, out Vector3 perch)
        {
            perch = default;
            if (!WorldBounds.Contains(x, z) || !world.IsLoaded(new Vector3(x, 0, z)))
                return false;
            int sea = world.Content.Settings.seaLevel;
            int floor = world.Generator.Height(x, z);
            if (floor < sea || floor > sea + 3)
                return false;
            var cell = new Vector3Int(x, floor, z);
            if (world.Sample(cell) != world.Content.BlockId("sand"))
                return false;
            for (int dy = 1; dy <= 8; dy++)
                if (world.Sample(cell + Vector3Int.up * dy) != 0)
                    return false;

            foreach (var direction in ShoreDirections)
                for (int distance = 1; distance <= 4; distance++)
                {
                    var water = new Vector3Int(x, sea, z) + direction * distance;
                    if (world.Generator.Height(water.x, water.z) >= sea)
                        continue;
                    if (
                        world.Content.Block(world.Sample(water)).waterLevel != 0
                        || world.Content.Block(world.Sample(water + Vector3Int.down)).waterLevel
                            != 0
                        || world.Sample(water + Vector3Int.up) != 0
                    )
                        continue;
                    perch = (Vector3)cell + new Vector3(.5f, 1.045f, .5f);
                    return true;
                }
            return false;
        }
    }
}
