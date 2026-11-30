using UnityEngine;

namespace EasyCraft
{
    public sealed partial class MobSpawner
    {
        float nextCrabSpawn;

        void UpdateCrabs(FusionSession session)
        {
            if (Time.time < nextCrabSpawn)
                return;
            nextCrabSpawn = Time.time + 12;
            int small = 0,
                kings = 0;
            foreach (var mob in mobs)
                if (mob && mob.Health > 0 && mob.Definition.IsCrab)
                {
                    if (mob.Definition.model == "crab_king")
                        kings++;
                    else
                        small++;
                }
            if (small >= (session ? 12 : 8) && kings >= 1)
                return;
            if (TrySpawnCrabs(Player.transform.position, small, kings) || !session)
                return;
            foreach (var viewer in session.CampViewers())
                if (TrySpawnCrabs(viewer, small, kings))
                    return;
        }

        bool TrySpawnCrabs(Vector3 origin, int small, int kings)
        {
            bool king = kings == 0 && Random.value < .14f;
            if (!king && small >= 8)
                return false;
            if (!World.Content.Mobs.TryGetValue(king ? "crab_king" : "crab", out var definition))
                return false;
            float rotation = Random.value * Mathf.PI * 2;
            foreach (int radius in SeagullRadii)
                for (int sector = 0; sector < 12; sector++)
                {
                    float angle = rotation + sector * Mathf.PI / 6;
                    int x = Mathf.FloorToInt(origin.x + Mathf.Cos(angle) * radius),
                        z = Mathf.FloorToInt(origin.z + Mathf.Sin(angle) * radius);
                    if (
                        !TryShorePerch(World, x, z, out var feet)
                        || Mathf.Abs(feet.y - origin.y) > 8
                        || !CanSpawn(
                            definition,
                            Vector3Int.FloorToInt(feet) + Vector3Int.down,
                            feet
                        )
                    )
                        continue;
                    bool close = false;
                    foreach (var mob in mobs)
                        if (
                            mob
                            && mob.Health > 0
                            && mob.Definition.IsCrab
                            && (mob.transform.position - feet).sqrMagnitude < (king ? 18 : 5)
                        )
                        {
                            close = true;
                            break;
                        }
                    if (close)
                        continue;
                    Spawn(definition, feet);
                    return true;
                }
            return false;
        }
    }
}
