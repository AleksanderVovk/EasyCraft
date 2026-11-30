using UnityEngine;

namespace EasyCraft
{
    public sealed partial class MobSpawner
    {
        const int CrocodileLimit = 3,
            JungleCrocodileLimit = 5;
        const float CrocodileSpacing = 54f,
            JungleCrocodileSpacing = 22f;
        static readonly int[] CrocodileRadii = { 10, 14, 20, 27, 34 };
        static readonly Vector3Int[] CrocodileNeighbors =
        {
            Vector3Int.right,
            Vector3Int.left,
            new Vector3Int(0, 0, 1),
            new Vector3Int(0, 0, -1),
        };
        float nextCrocodileSpawn,
            nextJungleCrocodileSpawn;

        void UpdateCrocodileSpawns(FusionSession session)
        {
            if (!World.Content.Mobs.TryGetValue("crocodile", out var definition))
                return;
            float now = Time.time;
            bool hasJungle = World.Generator.Version >= TerrainGenerator.JungleVersion;
            bool ordinary = false;
            float tropicalRoll = 1;
            if (now >= nextCrocodileSpawn)
            {
                nextCrocodileSpawn = now + Random.Range(18f, 28f);
                ordinary = Random.value < definition.waterSpawnChance;
            }
            if (hasJungle && now >= nextJungleCrocodileSpawn)
            {
                nextJungleCrocodileSpawn = now + Random.Range(5f, 9f);
                tropicalRoll = Random.value;
            }
            if (!ordinary && tropicalRoll >= 1)
                return;

            int count = 0;
            foreach (var mob in mobs)
                if (mob && mob.Definition.IsCrocodile && mob.Health > 0)
                    count++;
            if (count >= (hasJungle ? JungleCrocodileLimit : CrocodileLimit))
                return;
            ordinary &= count < CrocodileLimit;

            if (
                TrySpawnCrocodile(Player.transform.position, definition, ordinary, tropicalRoll)
                || !session
            )
                return;
            foreach (var position in session.CampViewers())
                if (TrySpawnCrocodile(position, definition, ordinary, tropicalRoll))
                    return;
        }

        bool TrySpawnCrocodile(
            Vector3 origin,
            MobDefinition definition,
            bool ordinary,
            float tropicalRoll
        )
        {
            if (ordinary && !CrocodileSpace(origin, CrocodileSpacing))
                ordinary = false;
            if (!ordinary && tropicalRoll >= 1)
                return false;
            float rotation = Random.value * 2 * Mathf.PI;
            foreach (int radius in CrocodileRadii)
                for (int sector = 0; sector < 12; sector++)
                {
                    float angle = rotation + sector * (Mathf.PI / 6);
                    int x = Mathf.FloorToInt(origin.x + Mathf.Cos(angle) * radius);
                    int z = Mathf.FloorToInt(origin.z + Mathf.Sin(angle) * radius);
                    if (!WorldBounds.Contains(x, z) || !World.IsLoaded(new Vector3(x, 0, z)))
                        continue;
                    float tropicalChance = World.Generator.ClimateBiome(x, z).crocodileSpawnChance;
                    if (
                        tropicalChance > 0
                            ? tropicalRoll >= tropicalChance
                            : !ordinary || radius < 14
                    )
                        continue;
                    int top = Mathf.Max(
                        World.Content.Settings.seaLevel,
                        World.Generator.Height(x, z) + 1
                    );
                    if (
                        Mathf.Abs(top - origin.y) > 10
                        || !CrocodilePool(new Vector3Int(x, top, z), definition, out var point)
                        || tropicalChance > 0 && !CrocodileSpace(point, JungleCrocodileSpacing)
                    )
                        continue;
                    Spawn(definition, point);
                    return true;
                }
            return false;
        }

        bool CrocodileSpace(Vector3 origin, float radius)
        {
            foreach (var mob in mobs)
            {
                if (!mob || !mob.Definition.IsCrocodile || mob.Health <= 0)
                    continue;
                var delta = mob.transform.position - origin;
                if (delta.x * delta.x + delta.z * delta.z < radius * radius)
                    return false;
            }
            return true;
        }

        bool CrocodilePool(Vector3Int cell, MobDefinition definition, out Vector3 feet)
        {
            feet = default;
            var surface = World.Content.Block(World.Sample(cell));
            if (
                surface.waterLevel != 0
                || World.Content.Block(World.Sample(cell + Vector3Int.down)).waterLevel != 0
                || World.Content.Block(World.Sample(cell + Vector3Int.up)).id != "air"
            )
                return false;
            foreach (var direction in CrocodileNeighbors)
                if (World.Content.Block(World.Sample(cell + direction)).waterLevel != 0)
                    return false;

            feet =
                (Vector3)cell
                + new Vector3(
                    .5f,
                    FluidService.Height(World, cell, surface) - MobActor.CrocodileFloatDepth,
                    .5f
                );
            return !Physics.CheckBox(
                feet + Vector3.up * (definition.height * .5f),
                new Vector3(definition.width * .5f, definition.height * .5f, 1.18f),
                Quaternion.identity,
                ~0,
                QueryTriggerInteraction.Ignore
            );
        }
    }
}
