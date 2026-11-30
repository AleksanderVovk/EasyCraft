using System;
using UnityEngine;

namespace EasyCraft
{
    public sealed partial class MobSpawner
    {
        MobActor dragon;
        DragonRespawnData dragonRespawn = new DragonRespawnData();
        internal MobActor Dragon => dragon;

        internal void AdoptDragon(MobActor actor)
        {
            if (actor.Definition.IsDragon)
                dragon = actor;
        }

        internal void RestoreDragon(DragonRespawnData data)
        {
            if (data == null)
                return;
            dragonRespawn = new DragonRespawnData
            {
                utcSeconds = Math.Max(0, data.utcSeconds),
                health =
                    float.IsNaN(data.health) || float.IsInfinity(data.health) ? -1 : data.health,
            };
        }

        internal DragonRespawnData SnapshotDragon() =>
            new DragonRespawnData
            {
                utcSeconds = dragonRespawn.utcSeconds,
                health = dragon && dragon.Health > 0 ? dragon.Health : dragonRespawn.health,
            };

        internal void DragonKilled()
        {
            var settings = World.Content.Dragon;
            dragonRespawn.utcSeconds =
                DateTimeOffset.UtcNow.ToUnixTimeSeconds()
                + UnityEngine.Random.Range(
                    settings.respawnMinSeconds,
                    settings.respawnMaxSeconds + 1
                );
            dragonRespawn.health = 0;
            var game = GetComponentInParent<EasyCraftGame>();
            if (game.Online)
                game.GetComponent<FusionSession>().BroadcastDragonRespawn(SnapshotDragon());
        }

        internal void UpdateDragon(Vector3 viewer)
        {
            if (!World.Content.Dragon.spawnEnabled || !World.Content.Dragon.generateDungeon)
                return;
            if (
                dragon || !World.Content.Mobs.TryGetValue("three_headed_dragon", out var definition)
            )
                return;
            var home = World.Generator.DragonHome;
            var delta = viewer - (Vector3)home;
            if (
                delta.sqrMagnitude > 80 * 80
                || !World.IsLoaded(home)
                || dragonRespawn.utcSeconds > DateTimeOffset.UtcNow.ToUnixTimeSeconds()
            )
                return;
            var feet = (Vector3)home + new Vector3(.5f, .06f, 7.5f);
            // Do not instantiate a boss in unloaded geometry or inside a player's solid construction.
            for (int y = 0; y < 5; y++)
                if (
                    World
                        .Content.Block(
                            World.Sample(Vector3Int.FloorToInt(feet) + Vector3Int.up * y)
                        )
                        .solid
                )
                    return;
            dragon = Spawn(definition, feet);
            dragon.transform.rotation = Quaternion.Euler(0, 180, 0);
            if (dragonRespawn.utcSeconds == 0 && dragonRespawn.health > 0)
                dragon.NetworkHealth(Mathf.Min(definition.health, dragonRespawn.health));
            dragonRespawn.utcSeconds = 0;
            dragonRespawn.health = dragon.Health;
        }
    }
}
