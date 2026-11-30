using UnityEngine;

namespace EasyCraft
{
    public sealed partial class MobSpawner
    {
        float nextCaveResident,
            nextEagle;

        void UpdateAdventureMobs()
        {
            if (Time.time >= nextEagle)
            {
                nextEagle = Time.time + 18;
                SpawnEagle();
            }
            if (Time.time < nextCaveResident)
                return;
            nextCaveResident = Time.time + 20;
            int miners = 0,
                gnomes = 0;
            foreach (var mob in mobs)
                if (mob && mob.Health > 0)
                {
                    if (mob.Definition.model == "skeleton_miner")
                        miners++;
                    if (mob.Definition.model == "cave_gnome")
                        gnomes++;
                }
            var player = Vector3Int.FloorToInt(Player.transform.position);
            if (player.y > World.Generator.Height(player.x, player.z) - 5)
                return;
            bool gnome = gnomes < 1 && Random.value < .18f;
            if (!gnome && (miners >= 3 || Random.value > .6f))
                return;
            var definition = Variant(World.Content.Mobs[gnome ? "cave_gnome" : "skeleton_miner"]);
            var nav = GetComponentInParent<EasyCraftGame>().Navigation;
            for (int attempt = 0; attempt < 12; attempt++)
            {
                var offset = Random.insideUnitCircle.normalized * Random.Range(10, 25);
                int x = player.x + Mathf.RoundToInt(offset.x),
                    z = player.z + Mathf.RoundToInt(offset.y);
                if (
                    !nav.FindStand(x, z, player.y + Random.Range(-4, 5), definition, out var cell)
                    || !World.IsLoaded(cell)
                    || cell.y > World.Generator.Height(x, z) - 5
                    || !World.Generator.IsDryCave(cell)
                )
                    continue;
                var feet = (Vector3)cell + new Vector3(.5f, .06f, .5f);
                if (!CanSpawn(definition, cell + Vector3Int.down, feet))
                    continue;
                Spawn(definition, feet);
                return;
            }
        }

        void SpawnEagle()
        {
            int count = 0;
            foreach (var mob in mobs)
                if (mob && mob.Definition.IsEagle)
                    count++;
            if (count >= 2)
                return;
            for (int i = 0; i < 12; i++)
            {
                var p =
                    Player.transform.position
                    + new Vector3(Random.Range(-30, 31), 0, Random.Range(-30, 31));
                int x = Mathf.FloorToInt(p.x),
                    z = Mathf.FloorToInt(p.z);
                if (World.Generator.Biome(x, z).id != "desert")
                    continue;
                p.y = Mathf.Min(
                    World.Content.Settings.worldHeight - 8,
                    World.Generator.Height(x, z) + 20
                );
                if (World.IsLoaded(p) && World.Sample(Vector3Int.FloorToInt(p)) == 0)
                {
                    Spawn(World.Content.Mobs["eagle"], p);
                    return;
                }
            }
        }
    }
}
