using System.Collections.Generic;
using UnityEngine;

namespace EasyCraft
{
    public sealed partial class MobSpawner : MonoBehaviour
    {
        public VoxelWorld World;
        public PlayerController Player;
        const int NearbyMountLimit = 1,
            TotalMountLimit = 4;
        const float WildHorseSpawnChance = .4f;
        static readonly int[] MountSearchRadii = { 12, 18, 24, 30, 36 };
        float nextSpawn;
        readonly List<Vector3Int> campMarkers = new List<Vector3Int>(16);
        readonly Dictionary<Vector3Int, long> orcRespawns = new Dictionary<Vector3Int, long>();

        internal void ScheduleOrcRespawn(Vector3Int cell)
        {
            long deadline =
                System.DateTimeOffset.UtcNow.ToUnixTimeSeconds() + Random.Range(120, 241);
            var entry = new OrcRespawnData { cell = cell, utcSeconds = deadline };
            ApplyOrcRespawn(entry);
            var game = GetComponentInParent<EasyCraftGame>();
            if (game.Online)
                game.GetComponent<FusionSession>().BroadcastOrcRespawn(entry);
        }

        internal void ApplyOrcRespawn(OrcRespawnData entry)
        {
            if (entry != null && WorldBounds.Contains(entry.cell) && entry.utcSeconds > 0)
                orcRespawns[entry.cell] = entry.utcSeconds;
        }

        internal void RestoreOrcRespawns(List<OrcRespawnData> saved)
        {
            if (saved == null)
                return;
            foreach (var entry in saved)
                ApplyOrcRespawn(entry);
        }

        internal List<OrcRespawnData> SnapshotOrcRespawns()
        {
            var entries = new List<OrcRespawnData>(orcRespawns.Count);
            foreach (var pair in orcRespawns)
                entries.Add(new OrcRespawnData { cell = pair.Key, utcSeconds = pair.Value });
            return entries;
        }

        readonly List<MobActor> mobs = new List<MobActor>();
        readonly Dictionary<Fusion.PlayerRef, MobActor> personalHorses =
            new Dictionary<Fusion.PlayerRef, MobActor>();

        public void Adopt(MobActor mob)
        {
            if (!mobs.Contains(mob))
                mobs.Add(mob);
            if (mob.IsPersonalHorse)
                personalHorses[mob.HorseOwner] = mob;
            if (mob.Definition.IsMerchant)
                AdoptMerchant(mob);
            AdoptDragon(mob);
            nextPatrolId = Mathf.Max(nextPatrolId, mob.PatrolId);
        }

        internal MobActor FindPersonalHorse(Fusion.PlayerRef owner)
        {
            if (!personalHorses.TryGetValue(owner, out var horse))
                return null;
            if (horse && horse.Health > 0)
                return horse;
            personalHorses.Remove(owner);
            return null;
        }

        internal void RemovePersonalHorse(Fusion.PlayerRef owner)
        {
            var horse = FindPersonalHorse(owner);
            if (!horse)
                return;
            personalHorses.Remove(owner);
            Destroy(horse.gameObject);
        }

        internal bool CallPersonalHorse(Fusion.PlayerRef owner, Vector3 caller)
        {
            var horse = FindPersonalHorse(owner);
            if (horse && horse.Mounted)
                return false;
            var delta = horse ? horse.transform.position - caller : Vector3.zero;
            if (
                !horse
                || delta.sqrMagnitude > RecallRange * RecallRange
                || Mathf.Abs(delta.y) > 3
                || !World.IsLoaded(horse.transform.position)
            )
            {
                var definition = horse ? horse.Definition : World.Content.Mobs["horse"];
                if (!FindApproach(definition, caller, CallRadii, out var spot))
                    return false;
                if (horse)
                    horse.RelocateForCall(spot);
                else
                {
                    horse = Spawn(definition, spot);
                    horse.SetPersonalOwner(owner);
                    personalHorses[owner] = horse;
                }
            }
            horse.FollowCall();
            return true;
        }

        const int PreferredCallDistance = 30,
            RecallRange = 34;
        static readonly int[] CallRadii = { PreferredCallDistance, 24, 18, 12, 8, 5 };

        bool FindApproach(MobDefinition definition, Vector3 caller, int[] radii, out Vector3 spot)
        {
            spot = default;
            var navigation = GetComponentInParent<EasyCraftGame>().Navigation;
            if (!navigation)
                return false;
            int level = Mathf.FloorToInt(caller.y + .1f);
            float rotation = Random.value * 2 * Mathf.PI;
            // Prefer a clear approach. If terrain blocks the straight line, A* can take a detour.
            bool haveFallback = false;
            foreach (int radius in radii)
                for (int sector = 0; sector < 12; sector++)
                {
                    float angle = rotation + sector * (Mathf.PI / 6);
                    int x = Mathf.FloorToInt(caller.x + Mathf.Cos(angle) * radius);
                    int z = Mathf.FloorToInt(caller.z + Mathf.Sin(angle) * radius);
                    if (
                        !navigation.FindStand(x, z, level, definition, out var cell)
                        || Mathf.Abs(cell.y - level) > 2
                    )
                        continue;
                    var feet = (Vector3)cell + new Vector3(.5f, .06f, .5f);
                    if (!CanSpawn(definition, cell + Vector3Int.down, feet))
                        continue;
                    if (
                        !Physics.Linecast(
                            feet + Vector3.up * .8f,
                            caller + Vector3.up * .8f,
                            ~(1 << 31),
                            QueryTriggerInteraction.Ignore
                        )
                    )
                    {
                        spot = feet;
                        return true;
                    }
                    if (!haveFallback)
                    {
                        spot = feet;
                        haveFallback = true;
                    }
                }
            return haveFallback;
        }

        void Update()
        {
            var game = GetComponentInParent<EasyCraftGame>();
            var session = game.Online ? game.GetComponent<FusionSession>() : null;
            if (
                !Player
                || game.Online
                    && (!session || !session.Connected || !session.Runner.IsSharedModeMasterClient)
            )
                return;
            if (World.Generator.IsOneBlock)
                return;
            UpdateMerchant(session);
            if (Player.MenuOpen || Time.time < nextSpawn)
                return;
            nextSpawn = Time.time + 4;
            mobs.RemoveAll(m => !m);
            SpawnCampOrcs(Player.transform.position);
            UpdateDragon(Player.transform.position);
            if (session)
                foreach (var position in session.CampViewers())
                {
                    SpawnCampOrcs(position);
                    UpdateDragon(position);
                }
            UpdateOrcPatrols(game.Sky, game.Navigation, session);
            UpdateCrocodileSpawns(session);
            UpdateWolfPacks(game.Navigation, session);
            UpdateSeagullFlocks(session);
            UpdateCrabs(session);
            UpdateAdventureMobs();
            UpdateCrows(session);
            int hostile = 0,
                passive = 0,
                mounts = 0,
                nearbyMounts = 0;
            Vector3 origin = Player.transform.position;
            foreach (var mob in mobs)
            {
                if (
                    mob.IsPersonalHorse
                    || mob.CampHome.HasValue
                    || mob.PatrolId != 0
                    || mob.Definition.IsMerchant
                    || mob.Definition.IsCrocodile
                    || mob.Definition.IsFlyingBird
                    || mob.Definition.IsDragon
                    || mob.Definition.IsCrab
                )
                    continue;
                if (mob.Definition.IsMount)
                {
                    if (mob.Health <= 0)
                        continue;
                    mounts++;
                    var delta = mob.transform.position - origin;
                    if (delta.x * delta.x + delta.z * delta.z <= 40 * 40)
                        nearbyMounts++;
                }
                else if (mob.Definition.IsHostile)
                    hostile++;
                else
                    passive++;
            }
            if (
                mounts < TotalMountLimit
                && nearbyMounts < NearbyMountLimit
                && Random.value < WildHorseSpawnChance
            )
                TrySpawnMount(origin);
            if (
                game.Sky
                && game.Sky.IsNight
                && hostile < World.Content.Settings.maxNightMobs
                && TrySpawn(true)
            )
                return;
            if (passive < World.Content.Settings.maxMobs)
                TrySpawn(false);
        }

        void SpawnCampOrcs(Vector3 origin)
        {
            campMarkers.Clear();
            World.Generator.CollectOrcMarkers(origin, 34, campMarkers);
            long now = System.DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            foreach (var cell in campMarkers)
            {
                if (
                    !World.IsLoaded(cell)
                    || orcRespawns.TryGetValue(cell, out long deadline) && deadline > now
                    || mobs.Exists(mob => mob && mob.CampHome == cell)
                )
                    continue;
                var id = World.Content.Block(World.Generator.Sample(cell.x, cell.y, cell.z)).id;
                var definition = World.Content.Mobs[
                    id switch
                    {
                        TerrainGenerator.OrcChiefGround => "orc_chief",
                        TerrainGenerator.OrcArcherGround => "orc_archer",
                        _ => "orc_guard",
                    }
                ];
                if (TryOrcSpawnPoint(cell, definition, out var feet))
                    Spawn(definition, feet).CampHome = cell;
            }
        }

        bool TryOrcSpawnPoint(Vector3Int home, MobDefinition definition, out Vector3 feet)
        {
            feet = (Vector3)home + new Vector3(.5f, 1.07f, .5f);
            if (CanSpawn(definition, home, feet))
                return true;

            var navigation = GetComponentInParent<EasyCraftGame>().Navigation;
            for (int radius = 0; radius <= 3; radius++)
            for (int z = -radius; z <= radius; z++)
            for (int x = -radius; x <= radius; x++)
            {
                if (
                    Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) != radius
                    || !navigation.FindStand(
                        home.x + x,
                        home.z + z,
                        home.y + 1,
                        definition,
                        out var stand
                    )
                )
                    continue;
                var point = (Vector3)stand + new Vector3(.5f, .07f, .5f);
                if (!World.IsLoaded(point) || !CanSpawn(definition, stand + Vector3Int.down, point))
                    continue;
                feet = point;
                return true;
            }
            return false;
        }

        internal MobActor Spawn(MobDefinition definition, Vector3 position)
        {
            var actor = new GameObject(definition.id).AddComponent<MobActor>();
            actor.transform.SetParent(transform);
            actor.transform.position = position;
            actor.Initialize(World, Player, definition);
            Adopt(actor);
            return actor;
        }

        bool TrySpawn(bool night)
        {
            for (int attempt = 0; attempt < 8; attempt++)
            {
                Vector2 direction =
                    Random.insideUnitCircle.normalized
                    * (night ? Random.Range(11f, 20f) : Random.Range(12f, 30f));
                int x = Mathf.FloorToInt(Player.transform.position.x + direction.x),
                    z = Mathf.FloorToInt(Player.transform.position.z + direction.y);
                int height = World.Generator.Height(x, z);
                Vector3 p = new Vector3(x + .5f, height + 1.1f, z + .5f);
                var biome = World.Generator.Biome(x, z);
                var pool = night ? biome.nightMobs : biome.mobs;
                if (
                    height <= World.Content.Settings.seaLevel
                    || !World.IsLoaded(p)
                    || pool.Length == 0
                )
                    continue;
                var definition = World.Content.Mobs[pool[Random.Range(0, pool.Length)]];
                if (
                    definition.IsMount
                    || definition.IsCrocodile
                    || definition.IsWolf
                    || definition.IsFlyingBird
                    || definition.IsCrab
                )
                    continue;
                definition = Variant(definition);
                if (!CanSpawn(definition, new Vector3Int(x, height, z), p))
                    continue;
                Spawn(definition, p);
                return true;
            }
            return false;
        }

        bool TrySpawnMount(Vector3 origin)
        {
            // Search the nearby rings first so a horse is likely to appear within sight.
            float rotation = Random.value * 2 * Mathf.PI;
            foreach (int radius in MountSearchRadii)
                for (int sector = 0; sector < 12; sector++)
                {
                    float angle = rotation + sector * (Mathf.PI / 6);
                    int x = Mathf.FloorToInt(origin.x + Mathf.Cos(angle) * radius);
                    int z = Mathf.FloorToInt(origin.z + Mathf.Sin(angle) * radius);
                    if (!WorldBounds.Contains(x, z) || !World.IsLoaded(new Vector3(x, 0, z)))
                        continue;
                    var biome = World.Generator.Biome(x, z);
                    foreach (string id in biome.mobs)
                    {
                        var definition = World.Content.Mobs[id];
                        if (!definition.IsMount)
                            continue;
                        int height = World.Generator.Height(x, z);
                        var floor = new Vector3Int(x, height, z);
                        var position = (Vector3)floor + new Vector3(.5f, 1.1f, .5f);
                        if (
                            height <= World.Content.Settings.seaLevel
                            || Mathf.Abs(position.y - origin.y) > 9
                            || World.Sample(floor) != World.Content.BlockId(biome.surface)
                        )
                            continue;
                        definition = Variant(definition);
                        if (!CanSpawn(definition, floor, position))
                            continue;
                        Spawn(definition, position);
                        return true;
                    }
                }
            return false;
        }

        MobDefinition Variant(MobDefinition definition)
        {
            if (definition.variants.Length == 0)
                return definition;
            int variant = Random.Range(0, definition.variants.Length + 1);
            return variant == 0 ? definition : World.Content.Mobs[definition.variants[variant - 1]];
        }

        bool CanSpawn(MobDefinition definition, Vector3Int floor, Vector3 feet)
        {
            var ground = World.Content.Block(World.Sample(floor));
            return ground.solid
                && !World.Content.Block(World.Sample(floor + Vector3Int.up)).solid
                && !Physics.CheckBox(
                    feet + Vector3.up * (definition.height * .5f),
                    new Vector3(definition.width, definition.height, definition.width) * .5f,
                    Quaternion.identity,
                    ~0,
                    QueryTriggerInteraction.Ignore
                );
        }
    }
}
