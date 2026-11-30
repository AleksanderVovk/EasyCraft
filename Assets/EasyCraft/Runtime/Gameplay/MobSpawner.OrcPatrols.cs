using System.Collections.Generic;
using UnityEngine;

namespace EasyCraft
{
    public sealed partial class MobSpawner
    {
        const int PatrolSpawnMinDistance = 25,
            PatrolSpawnMaxDistance = 38,
            PatrolSpacing = 56;
        static readonly Vector2Int[] PatrolFormation = { Vector2Int.right, Vector2Int.up };
        readonly HashSet<int> activePatrols = new HashSet<int>();
        float nextPatrolCheck;
        int nextPatrolId;

        internal MobActor PatrolLeader(int patrolId)
        {
            foreach (var mob in mobs)
                if (mob && mob.PatrolId == patrolId && mob.Health > 0)
                    return mob;
            return null;
        }

        void UpdateOrcPatrols(DayNightCycle sky, MobNavigation navigation, FusionSession session)
        {
            if (!sky || sky.IsNight || !navigation || Time.time < nextPatrolCheck)
                return;
            if (nextPatrolCheck == 0)
            {
                nextPatrolCheck = Time.time + Random.Range(65f, 100f);
                return;
            }

            nextPatrolCheck = Time.time + Random.Range(125f, 200f);
            activePatrols.Clear();
            foreach (var mob in mobs)
                if (mob && mob.PatrolId != 0 && !mob.Definition.IsWolf && mob.Health > 0)
                    activePatrols.Add(mob.PatrolId);
            if (activePatrols.Count >= (session ? 2 : 1))
                return;

            if (TrySpawnOrcPatrol(Player.transform.position, navigation))
                return;
            if (session)
                foreach (var position in session.CampViewers())
                    if (TrySpawnOrcPatrol(position, navigation))
                        return;
        }

        bool TrySpawnOrcPatrol(Vector3 origin, MobNavigation navigation)
        {
            foreach (var mob in mobs)
                if (
                    mob
                    && mob.PatrolId != 0
                    && !mob.Definition.IsWolf
                    && mob.Health > 0
                    && HorizontalDistanceSquared(origin, mob.transform.position)
                        < PatrolSpacing * PatrolSpacing
                )
                    return false;
            if (
                !World.Content.Mobs.TryGetValue("orc_archer", out var archer)
                || !World.Content.Mobs.TryGetValue("orc_guard", out var guard)
            )
                return false;

            float rotation = Random.value * 2 * Mathf.PI;
            for (int i = 0; i < 12; i++)
            {
                float angle = rotation + i * Mathf.PI / 6;
                float radius = Random.Range(PatrolSpawnMinDistance, PatrolSpawnMaxDistance);
                int x = Mathf.FloorToInt(origin.x + Mathf.Cos(angle) * radius);
                int z = Mathf.FloorToInt(origin.z + Mathf.Sin(angle) * radius);
                if (!WorldBounds.Contains(x, z) || !World.IsLoaded(new Vector3(x, 0, z)))
                    continue;
                int y = World.Generator.Height(x, z) + 1;
                if (
                    y <= World.Content.Settings.seaLevel + 1
                    || Mathf.Abs(y - origin.y) > 12
                    || !TryPatrolStand(navigation, archer, x, z, y, out var first)
                )
                    continue;

                campMarkers.Clear();
                World.Generator.CollectOrcMarkers(first, 24, campMarkers);
                if (campMarkers.Count > 0)
                    continue;

                // Reserve three separate, adjacent cells before creating any member.
                foreach (var axis in PatrolFormation)
                {
                    if (
                        !TryPatrolStand(
                            navigation,
                            guard,
                            x - axis.x,
                            z - axis.y,
                            y,
                            out var second
                        )
                        || !TryPatrolStand(
                            navigation,
                            guard,
                            x + axis.x,
                            z + axis.y,
                            y,
                            out var third
                        )
                    )
                        continue;
                    int id = ++nextPatrolId;
                    Spawn(archer, first).PatrolId = id;
                    Spawn(guard, second).PatrolId = id;
                    Spawn(guard, third).PatrolId = id;
                    return true;
                }
            }
            return false;
        }

        bool TryPatrolStand(
            MobNavigation navigation,
            MobDefinition definition,
            int x,
            int z,
            int y,
            out Vector3 feet
        )
        {
            feet = default;
            if (
                !WorldBounds.Contains(x, z)
                || !navigation.FindStand(x, z, y, definition, out var cell)
                || Mathf.Abs(cell.y - y) > 1
                || cell.y != World.Generator.Height(x, z) + 1
            )
                return false;
            feet = (Vector3)cell + new Vector3(.5f, .07f, .5f);
            return CanSpawn(definition, cell + Vector3Int.down, feet);
        }
    }
}
