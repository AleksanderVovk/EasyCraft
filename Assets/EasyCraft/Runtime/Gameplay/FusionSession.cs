using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using Fusion;
using Fusion.Sockets;
using UnityEngine;

namespace EasyCraft
{
    [Serializable]
    public sealed class MobPacket
    {
        public DragonAttackState dragon;
        public int id,
            rider,
            owner,
            patrolId;
        public bool personal,
            burning,
            camp,
            merchantLeaving,
            birdAirborne;
        public Vector3Int campHome;
        public string type;
        public Vector3 position;
        public float yaw,
            health,
            stunSeconds;
    }

    [Serializable]
    public sealed class SessionPacket
    {
        public float pickupDelay;
        public string kind,
            name,
            item;
        public int skin,
            body;
        public bool seated,
            eating,
            burning,
            stunned;
        public float stunSeconds,
            burnSeconds,
            launchPower;
        public int foodBites,
            mount;
        public string[] armor,
            talismans;
        public Vector3 position;
        public float yaw,
            speed;
        public int swing;
        public List<BlockEdit> edits;
        public List<StorageData> storage;
        public List<DroppedItemData> drops;
        public int count,
            meter,
            fishWeightGrams;
        public Vector3 velocity;
        public List<MobPacket> mobs;
        public List<OrcRespawnData> orcRespawns;
        public OrcRespawnData orcRespawn;
        public DragonRespawnData dragon;
        public int revision;
        public float damage;
        public float dayPhase = -1;
        public int weatherMode;
        public bool precipitation;
        public float weatherRemaining;
        public List<CropData> crops;
        public List<EggData> eggs;
    }

    public sealed partial class FusionSession : MonoBehaviour, INetworkRunnerCallbacks
    {
        public NetworkRunner Runner { get; private set; }
        public bool Connected => Runner && Runner.IsRunning;
        public string Status { get; private set; } = "";
        public string LastVerifiedState { get; private set; } = "";
        public string LastReceivedKind { get; private set; } = "";
        public string LastSentKind { get; private set; } = "";

        public void VerifyPeers(Vector3Int cell)
        {
            Broadcast(new SessionPacket { kind = "state_query", position = cell });
        }

        EasyCraftGame game;
        bool applying;
        int worldBatchDepth;
        readonly List<BlockEdit> batchedEdits = new List<BlockEdit>(32);

        public void BeginWorldBatch()
        {
            worldBatchDepth++;
        }

        public void EndWorldBatch()
        {
            if (worldBatchDepth <= 0)
                return;
            if (--worldBatchDepth > 0)
                return;
            if (batchedEdits.Count > 0 && Connected && Runner.IsSharedModeMasterClient)
                Broadcast(
                    new SessionPacket
                    {
                        kind = "commit",
                        edits = new List<BlockEdit>(batchedEdits),
                        revision = ++worldRevision,
                    }
                );
            batchedEdits.Clear();
        }

        int sequence,
            swing;
        int worldRevision;
        bool synchronized;
        readonly SortedDictionary<int, SessionPacket> commits =
            new SortedDictionary<int, SessionPacket>();
        readonly List<SessionPacket> delayedStorage = new List<SessionPacket>();
        PlayerRef knownMaster;
        float nextState;
        float nextHello;
        bool qaDeposit;
        float nextDrops;
        float nextCrops;
        int mobId;
        readonly Dictionary<int, MobActor> remoteMobs = new Dictionary<int, MobActor>();

        public Vector3 ClosestPlayer(Vector3 origin, out PlayerRef target)
        {
            target = Runner.LocalPlayer;
            Vector3 position = game.Player.transform.position;
            float distance = (position - origin).sqrMagnitude;
            foreach (var pair in poses)
                if ((pair.Value.position - origin).sqrMagnitude < distance)
                {
                    distance = (pair.Value.position - origin).sqrMagnitude;
                    position = pair.Value.position;
                    target = pair.Key;
                }
            return position;
        }

        internal MobActor MobTargetMount(PlayerRef target, out bool sitting)
        {
            if (target == Runner.LocalPlayer)
            {
                sitting = game.Player.SittingPose;
                return game.Player.RidingHorse;
            }
            var mount = OwnedMount(target);
            sitting = mount || poses.TryGetValue(target, out var pose) && pose.seated;
            return mount;
        }

        internal bool PlayerHasTalisman(PlayerRef peer, string effect) =>
            peer == default || peer == Runner.LocalPlayer
                ? game.Player.HasTalisman(effect)
                : poses.TryGetValue(peer, out var pose)
                    && TalismanRules.Has(game.World.Content, pose.talismans, effect);

        internal void FindMagnetTarget(Vector3 point, ref Vector3 target, ref float best)
        {
            foreach (var pair in poses)
            {
                if (pair.Key == Runner.LocalPlayer)
                    continue;
                var body = pair.Value.position + Vector3.up * .8f;
                float distance = (body - point).sqrMagnitude;
                if (
                    distance >= best
                    || !TalismanRules.Has(
                        game.World.Content,
                        pair.Value.talismans,
                        TalismanRules.Magnet
                    )
                    || !game.World.IsLoaded(body)
                )
                    continue;
                best = distance;
                target = body;
            }
        }

        public void DamagePlayer(
            PlayerRef target,
            float amount,
            Vector3 source,
            float stunSeconds = 0,
            float burnSeconds = 0,
            float launchPower = 0
        )
        {
            if (!Connected || !Runner.IsSharedModeMasterClient)
                return;
            if (target == Runner.LocalPlayer)
            {
                game.Player.Ignite(burnSeconds);
                game.Player.Damage(amount, source, stunSeconds: stunSeconds);
                game.Player.LaunchUp(launchPower);
            }
            else
                Send(
                    target,
                    new SessionPacket
                    {
                        kind = "player_hurt",
                        damage = amount,
                        position = source,
                        stunSeconds = stunSeconds,
                        burnSeconds = burnSeconds,
                        launchPower = launchPower,
                    }
                );
        }

        readonly Dictionary<PlayerRef, float> nextPlayerHit = new Dictionary<PlayerRef, float>();

        public void RequestPlayerHit(PlayerRef target)
        {
            if (!Connected || !synchronized)
                return;
            if (Runner.IsSharedModeMasterClient)
                ResolvePlayerHit(Runner.LocalPlayer, target);
            else
                Send(
                    Runner.GetMasterClient(),
                    new SessionPacket { kind = "player_attack", count = target.RawEncoded }
                );
        }

        internal bool TryCombatPose(PlayerRef peer, out Vector3 position, out string item)
        {
            if (peer == Runner.LocalPlayer)
            {
                position = game.Player.transform.position;
                item = game.Player.HeldItem?.id;
                return !game.Player.SittingPose && !game.Player.Stunned;
            }
            if (poses.TryGetValue(peer, out var pose))
            {
                position = pose.position;
                item = pose.item;
                return !pose.seated && !pose.stunned;
            }
            position = default;
            item = null;
            return false;
        }

        void ResolvePlayerHit(PlayerRef attacker, PlayerRef target)
        {
            if (
                attacker == target
                || target == default
                || nextPlayerHit.TryGetValue(attacker, out float next) && Time.unscaledTime < next
            )
                return;
            if (!TryCombatPose(attacker, out var from, out var held))
                return;
            Vector3 to;
            if (target == Runner.LocalPlayer)
                to = game.Player.transform.position;
            else if (poses.TryGetValue(target, out var targetPose))
                to = targetPose.position;
            else
                return;
            var world = game.World;
            float reach = world.Content.Settings.reach + .4f;
            if (
                (to - from).sqrMagnitude > reach * reach
                || !world.IsLoaded(from)
                || !world.IsLoaded(to)
                || Physics.Linecast(
                    from + Vector3.up * 1.35f,
                    to + Vector3.up * .95f,
                    ~(1 << 31),
                    QueryTriggerInteraction.Ignore
                )
            )
                return;
            var weapon =
                held != null && world.Content.Items.TryGetValue(held, out var equipped)
                    ? equipped
                    : null;
            nextPlayerHit[attacker] =
                Time.unscaledTime
                + (
                    weapon?.attackSeconds > 0
                        ? weapon.attackSeconds
                        : world.Content.Animations.swing.duration
                );
            float damage =
                (weapon?.damage ?? 1)
                * (PlayerHasTalisman(attacker, TalismanRules.Fists) ? 2f : 1f);
            float burn = TalismanRules.Ignition(PlayerHasTalisman(attacker, TalismanRules.Fire));
            DamagePlayer(
                target,
                damage,
                from,
                StunState.Roll(world.Content, weapon),
                burn,
                weapon?.launchPower ?? 0
            );
        }

        public void HitMob(int id)
        {
            if (!Connected || !synchronized || id <= 0)
                return;
            Send(
                Runner.GetMasterClient(),
                new SessionPacket
                {
                    kind = "mob_hit",
                    count = id,
                    item = game.Player.HeldItem?.id,
                }
            );
        }

        public void BroadcastMobImpact(MobActor mob)
        {
            if (mob.NetworkId > 0)
                Broadcast(
                    new SessionPacket
                    {
                        kind = "mob_impact",
                        count = mob.NetworkId,
                        damage = mob.Health,
                        stunSeconds = mob.StunRemaining,
                    }
                );
        }

        internal void BroadcastHatch(Vector3Int cell) =>
            Broadcast(new SessionPacket { kind = "egg_hatch", position = cell });

        internal void BroadcastWolfHowl(MobActor mob)
        {
            if (mob.NetworkId > 0)
                Broadcast(new SessionPacket { kind = "wolf_howl", count = mob.NetworkId });
        }

        public void BroadcastMobAttack(MobActor mob)
        {
            if (mob.NetworkId > 0)
                Broadcast(new SessionPacket { kind = "mob_attack", count = mob.NetworkId });
        }

        internal void BroadcastOrcSlam(MobActor mob, bool landing)
        {
            if (mob.NetworkId == 0)
                mob.NetworkId = ++mobId;
            Broadcast(
                new SessionPacket
                {
                    kind = "orc_slam",
                    count = mob.NetworkId,
                    position = mob.transform.position,
                    swing = landing ? 1 : 0,
                }
            );
        }

        internal void BroadcastOrcRespawn(OrcRespawnData entry) =>
            Broadcast(new SessionPacket { kind = "orc_respawn", orcRespawn = entry });

        internal void BroadcastDragonRespawn(DragonRespawnData data) =>
            Broadcast(new SessionPacket { kind = "dragon_respawn", dragon = data });

        List<MobPacket> MobSnapshot()
        {
            var data = new List<MobPacket>();
            foreach (var mob in game.GetComponentsInChildren<MobActor>())
            {
                if (mob.NetworkId == 0)
                    mob.NetworkId = ++mobId;
                data.Add(
                    new MobPacket
                    {
                        dragon = mob.Dragon?.Snapshot(),
                        id = mob.NetworkId,
                        type = mob.Definition.id,
                        position = mob.transform.position,
                        yaw = mob.transform.eulerAngles.y,
                        health = mob.Health,
                        stunSeconds = mob.StunRemaining,
                        rider = mob.Rider.RawEncoded,
                        personal = mob.IsPersonalHorse,
                        owner = mob.HorseOwner.RawEncoded,
                        burning = mob.IsBurning,
                        camp = mob.CampHome.HasValue,
                        campHome = mob.CampHome.GetValueOrDefault(),
                        patrolId = mob.PatrolId,
                        merchantLeaving = mob.MerchantLeaving,
                        birdAirborne = mob.BirdAirborne,
                    }
                );
            }
            return data;
        }

        void ApplyMobs(List<MobPacket> data)
        {
            if (data == null)
                return;
            personalHorseReplica = null;
            foreach (var state in data)
            {
                if (!remoteMobs.TryGetValue(state.id, out var mob))
                {
                    if (!game.World.Content.Mobs.TryGetValue(state.type, out var def))
                        continue;
                    mob = new GameObject("Network Mob " + state.id).AddComponent<MobActor>();
                    mob.transform.SetParent(transform);
                    mob.transform.position = state.position;
                    mob.Initialize(game.World, game.Player, def);
                    mob.NetworkId = state.id;
                    remoteMobs.Add(state.id, mob);
                }
                if (mob.Definition.IsDragon)
                    game.Spawner.Adopt(mob);
                mob.Dragon?.Synchronize(state.dragon);
                mob.CampHome = state.camp ? state.campHome : null;
                mob.PatrolId = state.patrolId;
                if (mob.Definition.IsMerchant)
                    mob.NetworkMerchantLeaving(state.merchantLeaving);
                mob.NetworkPose(state.position, state.yaw, state.birdAirborne);
                mob.NetworkHealth(state.health);
                mob.SynchronizeStun(state.stunSeconds);
                mob.NetworkRider(PlayerRef.FromEncoded(state.rider));
                mob.NetworkBurning(state.burning);
                if (state.personal)
                {
                    var owner = PlayerRef.FromEncoded(state.owner);
                    mob.SetPersonalOwner(owner);
                    if (owner == Runner.LocalPlayer && mob.Health > 0)
                        personalHorseReplica = mob;
                }
            }
            var removed = new List<int>();
            foreach (var pair in remoteMobs)
                if (!data.Exists(s => s.id == pair.Key))
                {
                    Destroy(pair.Value.gameObject);
                    removed.Add(pair.Key);
                }
            foreach (int id in removed)
                remoteMobs.Remove(id);
        }

        readonly HashSet<int> pendingPickups = new HashSet<int>();
        readonly HashSet<int> pendingOperations = new HashSet<int>();
        int pendingWateringSlot = -1;
        int operation;
        readonly Dictionary<PlayerRef, Vector3Int> seats = new Dictionary<PlayerRef, Vector3Int>();
        float seatRequestUntil;

        public void RequestSeat(Vector3Int cell)
        {
            if (
                !Connected
                || !synchronized
                || game.Player.SittingPose
                || Time.unscaledTime < seatRequestUntil
            )
                return;
            if (Runner.IsSharedModeMasterClient)
                GrantSeat(Runner.LocalPlayer, cell);
            else
            {
                seatRequestUntil = Time.unscaledTime + 3;
                Send(
                    Runner.GetMasterClient(),
                    new SessionPacket { kind = "seat_request", position = cell }
                );
            }
        }

        void GrantSeat(PlayerRef owner, Vector3Int cell)
        {
            if (OwnedMount(owner))
                return;
            Vector3 position =
                owner == Runner.LocalPlayer ? game.Player.transform.position
                : poses.TryGetValue(owner, out var pose) ? pose.position
                : Vector3.one * 1e8f;
            if (!seats.TryGetValue(owner, out var seat))
            {
                if (!DecorRules.FindSeat(game.World, cell, position, seats.Values, out seat))
                {
                    if (owner == Runner.LocalPlayer)
                        game.Player.Notify(GameText.Get("Нет свободного места"));
                    else
                        Send(owner, new SessionPacket { kind = "seat_result" });
                    return;
                }
                seats.Add(owner, seat);
            }
            if (owner == Runner.LocalPlayer)
            {
                if (!game.Player.SitAt(seat))
                    seats.Remove(owner);
            }
            else
                Send(
                    owner,
                    new SessionPacket
                    {
                        kind = "seat_result",
                        position = seat,
                        count = 1,
                    }
                );
        }

        public void ReleaseSeat()
        {
            seatRequestUntil = 0;
            if (!Connected)
                return;
            if (Runner.IsSharedModeMasterClient)
                seats.Remove(Runner.LocalPlayer);
            else
                Send(Runner.GetMasterClient(), new SessionPacket { kind = "seat_leave" });
        }

        bool DecorEdit(Func<bool> edit)
        {
            BeginWorldBatch();
            try
            {
                return edit();
            }
            finally
            {
                EndWorldBatch();
            }
        }

        public bool RequestMine(Vector3Int cell, string tool)
        {
            if (!Connected || !synchronized || pendingOperations.Count > 0)
                return false;
            var packet = new SessionPacket
            {
                kind = "mine",
                position = cell,
                item = tool,
                swing = ++operation,
            };
            pendingOperations.Add(operation);
            if (Runner.IsSharedModeMasterClient)
                Operation(Runner.LocalPlayer, packet);
            else
                Send(Runner.GetMasterClient(), packet);
            return true;
        }

        public bool RequestBow(Vector3 direction, int ammo)
        {
            if (
                !Connected
                || !synchronized
                || pendingOperations.Count > 0
                || !ArrowService.ValidDirection(direction)
                || game.Player.HeldItem?.id != "bow"
                || ammo < 0
                || ammo >= game.Player.Inventory.Slots.Length
                || game.Player.Inventory.Slots[ammo].item != "arrow"
                || !game.Player.Inventory.RemoveAt(ammo)
            )
                return false;
            SubmitWildlife(
                new SessionPacket
                {
                    kind = "bow_fire",
                    velocity = direction,
                    swing = ++operation,
                }
            );
            return true;
        }

        public void RequestMilk(int mobId)
        {
            if (
                !Connected
                || !synchronized
                || pendingOperations.Count > 0
                || mobId <= 0
                || game.Player.HeldItem?.id != "bucket"
                || !game.Player.Inventory.RemoveAt(game.Player.SelectedSlot)
            )
                return;
            SubmitWildlife(
                new SessionPacket
                {
                    kind = "milk",
                    count = mobId,
                    swing = ++operation,
                }
            );
        }

        void SubmitWildlife(SessionPacket packet)
        {
            pendingOperations.Add(packet.swing);
            if (Runner.IsSharedModeMasterClient)
                WildlifeOperation(Runner.LocalPlayer, packet);
            else
                Send(Runner.GetMasterClient(), packet);
        }

        readonly Dictionary<PlayerRef, float> nextBowShot = new Dictionary<PlayerRef, float>();

        void WildlifeOperation(PlayerRef owner, SessionPacket packet)
        {
            if (packet.swing <= 0)
                return;
            bool ok = false;
            string reward = packet.kind == "milk" ? "bucket" : "arrow";
            if (TryCombatPose(owner, out var source, out var held) && game.World.IsLoaded(source))
            {
                if (packet.kind == "milk")
                {
                    foreach (var mob in game.GetComponentsInChildren<MobActor>())
                    {
                        if (mob.NetworkId <= 0 || mob.NetworkId != packet.count)
                            continue;
                        ok = mob.TryMilk(source);
                        if (ok)
                            reward = "milk_bucket";
                        break;
                    }
                }
                else if (
                    held == "bow"
                    && (!nextBowShot.TryGetValue(owner, out var next) || Time.unscaledTime >= next)
                )
                {
                    ok = game.Arrows.FirePlayer(
                        source + Vector3.up * 1.49f,
                        packet.velocity,
                        owner
                    );
                    if (ok)
                    {
                        reward = null;
                        nextBowShot[owner] = Time.unscaledTime + ArrowService.ShotInterval * .8f;
                    }
                }
            }
            var result = new SessionPacket
            {
                kind = "operation_result",
                name = packet.kind,
                swing = packet.swing,
                count = ok ? 1 : 0,
                item = reward,
            };
            if (owner == Runner.LocalPlayer)
                OperationResult(result);
            else
                Send(owner, result);
        }

        internal void BroadcastArrow(Vector3 origin, Vector3 velocity)
        {
            if (Connected && Runner.IsSharedModeMasterClient)
                Broadcast(
                    new SessionPacket
                    {
                        kind = "arrow",
                        position = origin,
                        velocity = velocity,
                    }
                );
        }

        public bool RequestBucket(Vector3Int cell, string item)
        {
            if (
                !Connected
                || !synchronized
                || pendingOperations.Count > 0
                || !FluidService.Bucket(item)
                || game.Player.HeldItem?.id != item
                || !game.Player.Inventory.RemoveAt(game.Player.SelectedSlot)
            )
                return false;
            var packet = new SessionPacket
            {
                kind = "bucket",
                position = cell,
                item = item,
                swing = ++operation,
            };
            pendingOperations.Add(operation);
            if (Runner.IsSharedModeMasterClient)
                Operation(Runner.LocalPlayer, packet);
            else
                Send(Runner.GetMasterClient(), packet);
            return true;
        }

        internal bool RequestWateringCan(Vector3Int cell, string item)
        {
            if (
                !Connected
                || !synchronized
                || pendingOperations.Count > 0
                || !FarmingService.IsWateringCan(item)
                || game.Player.HeldItem?.id != item
            )
                return false;
            int slot = game.Player.SelectedSlot;
            int meter = game.Player.Inventory.Slots[slot].meter;
            if (!game.Player.Inventory.RemoveAt(slot))
                return false;
            pendingWateringSlot = slot;
            var packet = new SessionPacket
            {
                kind = "watering_can",
                position = cell,
                item = item,
                meter = meter,
                swing = ++operation,
            };
            pendingOperations.Add(packet.swing);
            if (Runner.IsSharedModeMasterClient)
                Operation(Runner.LocalPlayer, packet);
            else
                Send(Runner.GetMasterClient(), packet);
            return true;
        }

        public void RequestPlace(Vector3Int cell, string item, Vector3Int face = default)
        {
            if (
                !Connected
                || !synchronized
                || pendingOperations.Count > 0
                || !game.Player.Inventory.RemoveAt(game.Player.SelectedSlot)
            )
                return;
            var packet = new SessionPacket
            {
                kind = "place",
                position = cell,
                velocity = face,
                item = item,
                yaw = game.Player.transform.eulerAngles.y,
                swing = ++operation,
            };
            pendingOperations.Add(operation);
            if (Runner.IsSharedModeMasterClient)
                Operation(Runner.LocalPlayer, packet);
            else
                Send(Runner.GetMasterClient(), packet);
        }

        internal IEnumerable<Vector3> CampViewers() => PeerPositions();

        System.Collections.Generic.IEnumerable<Vector3> PeerPositions()
        {
            foreach (var pose in poses.Values)
                yield return pose.position;
        }

        public void RequestDoor(Vector3Int cell)
        {
            if (!Connected || !synchronized)
                return;
            if (Runner.IsSharedModeMasterClient)
                FurnitureRules.Toggle(game.World, cell, PeerPositions());
            else
                Send(
                    Runner.GetMasterClient(),
                    new SessionPacket { kind = "door", position = cell }
                );
        }

        void Operation(PlayerRef owner, SessionPacket packet)
        {
            var cell = Vector3Int.RoundToInt(packet.position);
            bool mine = packet.kind == "mine";
            bool ok = false;
            string blockId = game.World.Content.Block(game.World.Sample(cell)).id;
            Vector3 origin =
                owner == Runner.LocalPlayer ? game.Player.transform.position
                : poses.TryGetValue(owner, out var pose) ? pose.position
                : Vector3.one * 1e8f;
            bool withinReach =
                ((Vector3)cell + Vector3.one * .5f - origin).sqrMagnitude
                < Mathf.Pow(game.World.Content.Settings.reach + 2, 2);
            if (packet.kind == "watering_can")
            {
                if (!FarmingService.IsWateringCan(packet.item))
                    return;
                string replacement = packet.item;
                int remaining = packet.meter;
                ok =
                    withinReach
                    && game.Farming.UseWateringCan(
                        cell,
                        packet.item,
                        packet.meter,
                        out replacement,
                        out remaining
                    );
                if (ok && packet.item == FarmingService.FilledCan)
                {
                    game.Farming.PlayWatering(cell);
                    Broadcast(new SessionPacket { kind = "watering_splash", position = cell });
                }
                var response = new SessionPacket
                {
                    kind = "operation_result",
                    name = "watering_can",
                    swing = packet.swing,
                    count = ok ? 1 : 0,
                    item = replacement,
                    meter = remaining,
                };
                if (owner == Runner.LocalPlayer)
                    OperationResult(response);
                else
                    Send(owner, response);
                return;
            }
            if (packet.kind == "bucket")
            {
                string replacement = packet.item,
                    liquid = null;
                ok =
                    withinReach
                    && game.Fluids.UseBucket(cell, packet.item, out replacement, out liquid);
                var bucketResult = new SessionPacket
                {
                    kind = "operation_result",
                    name = "bucket",
                    position = cell,
                    swing = packet.swing,
                    count = ok ? 1 : 0,
                    item = replacement,
                    edits = ok ? new List<BlockEdit> { new BlockEdit { block = liquid } } : null,
                };
                if (owner == Runner.LocalPlayer)
                    OperationResult(bucketResult);
                else
                    Send(owner, bucketResult);
                return;
            }
            if (withinReach)
            {
                var block = game.World.Content.Blocks[blockId];
                if (
                    mine
                    && blockId != "air"
                    && block.hardness >= 0
                    && !storageLocks.ContainsKey(cell)
                )
                {
                    ok = block.IsDecor
                        ? DecorEdit(() => game.World.SetNetworkBlock(cell, "air"))
                        : game.World.SetNetworkBlock(
                            cell,
                            block.aquatic ? game.World.Content.Settings.water : "air"
                        );
                    if (ok)
                    {
                        var held =
                            !string.IsNullOrEmpty(packet.item)
                            && game.World.Content.Items.TryGetValue(packet.item, out var tool)
                                ? tool
                                : null;
                        FarmingService.DropLoot(game, cell, block, held);
                    }
                }
                else if (
                    !mine
                    && !block.solid
                    && !block.opaque
                    && game.World.Content.Items.TryGetValue(packet.item, out var item)
                    && !string.IsNullOrEmpty(item.placeBlock)
                )
                {
                    var definition = game.World.Content.Blocks[item.placeBlock];
                    float height = FenceShape.PlacementHeight(game.World, cell, definition);
                    bool occupied = false;
                    foreach (var other in poses.Values)
                        if (
                            Mathf.Abs(other.position.x - cell.x - .5f) < .8f
                            && Mathf.Abs(other.position.z - cell.z - .5f) < .8f
                            && other.position.y < cell.y + height
                            && other.position.y + PlayerController.CollisionHeight > cell.y
                        )
                            occupied = true;
                    if (definition.id == "fishing_net")
                        ok =
                            !occupied
                            && !PlayerController.PlacementBlocked(
                                game.World,
                                cell,
                                definition,
                                .025f
                            )
                            && FluidService.IsWater(
                                game.World.Content.Block(game.World.Sample(cell + Vector3Int.down))
                            )
                            && game.World.SetNetworkBlock(cell, definition.id);
                    else if (definition.cropStage == 0)
                        ok = FarmingService.Plant(game.World, cell, definition);
                    else if (definition.IsEgg)
                        ok = EggIncubation.Place(game.World, cell, PeerPositions());
                    else if (definition.IsDecor)
                        ok = DecorEdit(() =>
                            DecorRules.Place(
                                game.World,
                                cell,
                                definition,
                                packet.yaw,
                                PeerPositions(),
                                Vector3Int.RoundToInt(packet.velocity)
                            )
                        );
                    else if (!string.IsNullOrEmpty(definition.furniture))
                        ok = FurnitureRules.Place(
                            game.World,
                            cell,
                            definition.furniture,
                            packet.yaw,
                            PeerPositions()
                        );
                    else if (
                        !occupied
                        && !PlayerController.PlacementBlocked(game.World, cell, definition, .05f)
                    )
                    {
                        string placed = definition.furnace
                            ? FurnaceBlock.PlacementId(cell, origin, packet.yaw)
                            : item.placeBlock;
                        ok = game.World.SetNetworkBlock(cell, placed);
                    }
                    if (ok)
                        blockId = game.World.Content.Block(game.World.Sample(cell)).id;
                }
            }
            var result = new SessionPacket
            {
                kind = "operation_result",
                position = cell,
                swing = packet.swing,
                count = ok ? 1 : 0,
                name = mine ? "mine" : "place",
                item = mine ? null : packet.item,
                edits = new List<BlockEdit> { new BlockEdit { block = blockId } },
            };
            if (owner == Runner.LocalPlayer)
                OperationResult(result);
            else
                Send(owner, result);
        }

        void OperationResult(SessionPacket result)
        {
            if (!pendingOperations.Remove(result.swing))
                return;
            if (result.name == "milk" || result.name == "bow_fire")
            {
                if (
                    !string.IsNullOrEmpty(result.item) && !game.Player.Inventory.Add(result.item, 1)
                )
                    game.Drops.Spawn(
                        result.item,
                        1,
                        game.Player.transform.position + Vector3.up,
                        Vector3.up
                    );
                if (result.name == "milk" && result.count == 0)
                    game.Player.Notify(GameText.Get("У коровы пока нет молока"));
                return;
            }
            if (result.name == "watering_can")
            {
                int slot = pendingWateringSlot;
                pendingWateringSlot = -1;
                var inventory = game.Player.Inventory;
                if (
                    !inventory.ReturnOneAt(slot, result.item, result.meter)
                    && !inventory.Add(result.item, 1, result.meter)
                )
                    game.Drops.Spawn(
                        result.item,
                        1,
                        game.Player.transform.position + Vector3.up,
                        Vector3.up,
                        result.meter
                    );
                return;
            }
            bool mine = result.name == "mine";
            if (result.name == "bucket")
            {
                if (!game.Player.Inventory.Add(result.item, 1))
                    game.Drops.Spawn(
                        result.item,
                        1,
                        game.Player.transform.position + Vector3.up,
                        Vector3.up
                    );
                if (result.count > 0)
                {
                    string liquid =
                        result.edits != null && result.edits.Count > 0
                            ? result.edits[0].block
                            : "water";
                    game.Player.NetworkAction(
                        false,
                        Vector3Int.RoundToInt(result.position),
                        liquid
                    );
                }
                return;
            }
            if (!mine && result.count == 0)
            {
                if (!game.Player.Inventory.Add(result.item, 1))
                    game.Drops.Spawn(
                        result.item,
                        1,
                        game.Player.transform.position + Vector3.up,
                        Vector3.up
                    );
            }
            if (result.count > 0)
                game.Player.NetworkAction(
                    mine,
                    Vector3Int.RoundToInt(result.position),
                    result.edits[0].block
                );
        }

        internal void BroadcastNetCatch(Vector3Int cell) =>
            Broadcast(new SessionPacket { kind = "net_catch", position = cell });

        public void RequestDrop(
            string item,
            int count,
            Vector3 position,
            Vector3 velocity,
            int meter = 0,
            int fishWeightGrams = 0,
            float pickupDelay = .15f
        )
        {
            Send(
                Runner.GetMasterClient(),
                new SessionPacket
                {
                    kind = "drop",
                    item = item,
                    count = count,
                    position = position,
                    velocity = velocity,
                    meter = meter,
                    fishWeightGrams = fishWeightGrams,
                    pickupDelay = pickupDelay,
                }
            );
        }

        public void RequestPickup(int id, int count)
        {
            if (pendingPickups.Add(id))
                Send(
                    Runner.GetMasterClient(),
                    new SessionPacket
                    {
                        kind = "pickup",
                        swing = id,
                        count = count,
                    }
                );
        }

        string nickname;
        const string TerrainProperty = "terrain";
        public string SavePath => RoomSavePath(Runner.SessionInfo.Name);
        public int RoomGeneration
        {
            get
            {
                var properties = Runner.SessionInfo.Properties;
                if (
                    properties != null
                    && properties.TryGetValue(TerrainProperty, out var property)
                    && property.IsInt
                )
                    return (int)property;
                return TerrainGenerator.ExpandedVersion;
            }
        }

        string RoomSavePath(string room)
        {
            using (var hash = System.Security.Cryptography.SHA256.Create())
            {
                var key = BitConverter
                    .ToString(
                        hash.ComputeHash(Encoding.UTF8.GetBytes(room + "\n" + nickname)),
                        0,
                        12
                    )
                    .Replace("-", "");
                return System.IO.Path.Combine(
                    Application.persistentDataPath,
                    "Worlds",
                    "Online",
                    key + ".json"
                );
            }
        }

        public bool ApplyingStorage { get; private set; }
        readonly Dictionary<Vector3Int, PlayerRef> storageLocks =
            new Dictionary<Vector3Int, PlayerRef>();
        int storageSequence;
        int storageRevision;
        readonly Dictionary<Vector3Int, int> storageVersions = new Dictionary<Vector3Int, int>();
        readonly Dictionary<PlayerRef, int> lastStorageWrite = new Dictionary<PlayerRef, int>();

        public void RequestStorage(Vector3Int cell)
        {
            if (!Connected || !synchronized)
                return;
            var packet = new SessionPacket { kind = "storage_open", position = cell };
            if (Runner.IsSharedModeMasterClient)
                HandleStorage(Runner.LocalPlayer, packet);
            else
                Send(Runner.GetMasterClient(), packet);
        }

        public bool CanSimulateStorage(Vector3Int cell)
        {
            if (!Connected)
                return false;
            if (Runner.IsSharedModeMasterClient)
                return !storageLocks.TryGetValue(cell, out var owner)
                    || owner == Runner.LocalPlayer;
            return game.Storage.OpenInventory != null && game.Storage.OpenCell == cell;
        }

        public void ReleaseStorage(Vector3Int cell, Inventory inventory)
        {
            if (!Connected)
                return;
            bool exists = game.World.Content.Block(game.World.Sample(cell)).storageSlots > 0;
            var packet = new SessionPacket
            {
                kind = "storage_close",
                position = cell,
                swing = ++storageSequence,
                storage = exists ? Container(cell) : null,
            };
            if (Runner.IsSharedModeMasterClient)
                HandleStorage(Runner.LocalPlayer, packet);
            else
                Send(Runner.GetMasterClient(), packet);
        }

        List<StorageData> Container(Vector3Int cell)
        {
            return new List<StorageData> { game.Storage.SnapshotCell(cell) };
        }

        void StorageChanged(Vector3Int cell, Inventory inventory)
        {
            if (ApplyingStorage)
                return;
            if (Runner.IsSharedModeMasterClient && !storageLocks.ContainsKey(cell))
            {
                Broadcast(
                    new SessionPacket
                    {
                        kind = "storage_state",
                        position = cell,
                        storage = Container(cell),
                        revision = worldRevision,
                        count = ++storageRevision,
                    }
                );
                return;
            }
            var packet = new SessionPacket
            {
                kind = "storage_write",
                position = cell,
                storage = Container(cell),
                swing = ++storageSequence,
            };
            if (Runner.IsSharedModeMasterClient)
                HandleStorage(Runner.LocalPlayer, packet);
            else
                Send(Runner.GetMasterClient(), packet);
        }

        void HandleStorage(PlayerRef sender, SessionPacket packet)
        {
            var cell = Vector3Int.RoundToInt(packet.position);
            if (packet.kind == "storage_close")
            {
                if (storageLocks.TryGetValue(cell, out var owner) && owner == sender)
                {
                    if (game.World.Content.Block(game.World.Sample(cell)).storageSlots > 0)
                    {
                        packet.kind = "storage_write";
                        HandleStorage(sender, packet);
                    }
                    storageLocks.Remove(cell);
                }
                return;
            }
            if (packet.kind == "storage_open")
            {
                if (storageLocks.TryGetValue(cell, out var owner) && owner != sender)
                {
                    Send(
                        sender,
                        new SessionPacket
                        {
                            kind = "notice",
                            name = GameText.Get("Этот ящик уже открыт другим игроком"),
                        }
                    );
                    return;
                }
                var data = Container(cell);
                storageLocks[cell] = sender;
                if (sender == Runner.LocalPlayer)
                    GrantStorage(cell, data);
                else
                    Send(
                        sender,
                        new SessionPacket
                        {
                            kind = "storage_grant",
                            position = cell,
                            storage = data,
                            count = storageRevision,
                        }
                    );
            }
            else if (
                packet.kind == "storage_write"
                && storageLocks.TryGetValue(cell, out var owner)
                && owner == sender
            )
            {
                if (
                    lastStorageWrite.TryGetValue(sender, out int previous)
                    && previous >= packet.swing
                )
                    return;
                lastStorageWrite[sender] = packet.swing;
                if (sender != Runner.LocalPlayer)
                    ApplyStorage(packet.storage);
                packet.kind = "storage_state";
                packet.revision = worldRevision;
                packet.count = ++storageRevision;
                foreach (var peer in Runner.ActivePlayers)
                    if (peer != sender)
                        Send(peer, packet);
            }
        }

        void ApplyStorage(List<StorageData> data)
        {
            if (data == null)
                return;
            ApplyingStorage = true;
            try
            {
                foreach (var entry in data)
                    game.Storage.ApplySnapshot(entry);
            }
            finally
            {
                ApplyingStorage = false;
            }
        }

        void ApplyReplicatedStorage(SessionPacket packet)
        {
            if (packet.storage == null)
                return;
            foreach (var entry in packet.storage)
            {
                var cell = new Vector3Int(entry.x, entry.y, entry.z);
                if (storageVersions.TryGetValue(cell, out int previous) && previous >= packet.count)
                    continue;
                if (game.World.Content.Block(game.World.Sample(cell)).storageSlots <= 0)
                    continue;
                ApplyStorage(new List<StorageData> { entry });
                storageVersions[cell] = packet.count;
                storageRevision = Mathf.Max(storageRevision, packet.count);
            }
        }

        void GrantStorage(Vector3Int cell, List<StorageData> data)
        {
            ApplyStorage(data);
            ApplyingStorage = true;
            try
            {
                game.Storage.Open(cell);
            }
            finally
            {
                ApplyingStorage = false;
            }
        }

        readonly Dictionary<PlayerRef, ExplorerAvatar> avatars =
            new Dictionary<PlayerRef, ExplorerAvatar>();
        readonly Dictionary<PlayerRef, SessionPacket> poses =
            new Dictionary<PlayerRef, SessionPacket>();
        readonly Dictionary<PlayerRef, int> swings = new Dictionary<PlayerRef, int>();

        public async Task<bool> Connect(string room, string name, bool create)
        {
            if (!ContentRegistry.ReadMultiplayerEnabled())
            {
                Status = GameText.Get("Мультиплеер отключён");
                return false;
            }
            nickname = string.IsNullOrWhiteSpace(name)
                ? GameText.Get("Путешественник")
                : name.Trim();
            Status = GameText.Get("Подключение…");
            Runner = new GameObject("Photon Fusion Session").AddComponent<NetworkRunner>();
            Runner.AddCallbacks(this);
            try
            {
                room = room.Trim();
                Dictionary<string, SessionProperty> properties = null;
                if (create)
                {
                    int terrain = new SaveService(RoomSavePath(room)).Load()?.generationVersion
                        ?? TerrainGenerator.CurrentVersion;
                    properties = new Dictionary<string, SessionProperty>
                    {
                        { TerrainProperty, terrain },
                    };
                }
                var result = await Runner.StartGame(
                    new StartGameArgs
                    {
                        GameMode = GameMode.Shared,
                        SessionName = room,
                        PlayerCount = 8,
                        EnableClientSessionCreation = create,
                        IsVisible = false,
                        SessionProperties = properties,
                    }
                );
                if (!result.Ok)
                {
                    Status =
                        GameText.Get("Не удалось подключиться: ")
                        + GameText.ConnectionReason(result.ShutdownReason);
                    await Runner.Shutdown();
                    if (Runner)
                        Destroy(Runner.gameObject);
                    return false;
                }
                Status = GameText.Get("Комната: ") + room;
                return true;
            }
            catch (Exception e)
            {
                Status = GameText.Get("Ошибка подключения: ") + GameText.ErrorMessage(e);
                if (Runner)
                {
                    await Runner.Shutdown();
                    Destroy(Runner.gameObject);
                }
                return false;
            }
        }

        public void Attach(EasyCraftGame game)
        {
            this.game = game;
            game.World.BlockChanged += LocalBlock;
            game.Player.ActionPerformed += Action;
            synchronized = Runner.IsSharedModeMasterClient;
            knownMaster = Runner.GetMasterClient();
            game.Storage.ContentsChanged += StorageChanged;
            Broadcast(new SessionPacket { kind = "hello", name = nickname });
        }

        void Action(PlayerAction action)
        {
            if (action.Type == PlayerActionType.Swing || action.Type == PlayerActionType.Place)
                swing++;
        }

        void LocalBlock(Vector3Int cell, string block)
        {
            if (applying || !Connected)
                return;
            if (
                Runner.IsSharedModeMasterClient
                && seats.Count > 0
                && !game.World.Content.Blocks[block].IsSeat
            )
            {
                PlayerRef occupant = default;
                foreach (var pair in seats)
                    if (pair.Value == cell)
                    {
                        occupant = pair.Key;
                        break;
                    }
                if (occupant != default)
                    seats.Remove(occupant);
            }
            if (worldBatchDepth > 0 && Runner.IsSharedModeMasterClient)
            {
                batchedEdits.Add(
                    new BlockEdit
                    {
                        x = cell.x,
                        y = cell.y,
                        z = cell.z,
                        block = block,
                    }
                );
                return;
            }
            var packet = new SessionPacket
            {
                kind = Runner.IsSharedModeMasterClient ? "commit" : "edit",
                edits = new List<BlockEdit>
                {
                    new BlockEdit
                    {
                        x = cell.x,
                        y = cell.y,
                        z = cell.z,
                        block = block,
                    },
                },
            };
            if (Runner.IsSharedModeMasterClient)
            {
                packet.revision = ++worldRevision;
                Broadcast(packet);
            }
            else
                Send(Runner.GetMasterClient(), packet);
        }

        void Send(PlayerRef player, SessionPacket packet)
        {
            if (!Connected || player == Runner.LocalPlayer)
                return;
            if (packet.kind != "pose" && packet.kind != "drops")
                LastSentKind = packet.kind;
            var bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(packet));
            Runner.SendReliableDataToPlayer(
                player,
                ReliableKey.FromInts(1729, ++sequence, Runner.LocalPlayer.RawEncoded, 1),
                bytes
            );
        }

        void Broadcast(SessionPacket packet)
        {
            if (!Connected)
                return;
            foreach (var player in Runner.ActivePlayers)
                Send(player, packet);
        }

        internal void BroadcastWeather()
        {
            if (!Connected || !Runner.IsSharedModeMasterClient)
                return;
            Broadcast(WeatherState(new SessionPacket { kind = "weather" }));
        }

        SessionPacket WeatherState(SessionPacket packet)
        {
            packet.weatherMode = (int)game.Weather.Mode;
            packet.precipitation = game.Weather.Precipitation;
            packet.weatherRemaining = game.Weather.Remaining;
            return packet;
        }

        void Snapshot(PlayerRef player)
        {
            var edits = new List<BlockEdit>();
            foreach (var pair in game.World.Edits)
                edits.Add(
                    new BlockEdit
                    {
                        x = pair.Key.x,
                        y = pair.Key.y,
                        z = pair.Key.z,
                        block = game.World.Content.Block(pair.Value).id,
                    }
                );
            Send(
                player,
                WeatherState(
                    new SessionPacket
                    {
                        kind = "snapshot",
                        dragon = game.Spawner.SnapshotDragon(),
                        orcRespawns = game.Spawner.SnapshotOrcRespawns(),
                        edits = edits,
                        storage = game.Storage.Snapshot(),
                        crops = game.Farming.Snapshot(),
                        eggs = game.Eggs.Snapshot(),
                        revision = worldRevision,
                        count = storageRevision,
                        dayPhase = game.Sky.Phase,
                    }
                )
            );
        }

        void DrainCommits()
        {
            while (synchronized && commits.TryGetValue(worldRevision + 1, out var packet))
            {
                commits.Remove(worldRevision + 1);
                Apply(packet.edits);
                worldRevision = packet.revision;
            }
            for (int i = delayedStorage.Count - 1; i >= 0; i--)
                if (synchronized && delayedStorage[i].revision <= worldRevision)
                {
                    ApplyReplicatedStorage(delayedStorage[i]);
                    delayedStorage.RemoveAt(i);
                }
        }

        void Apply(List<BlockEdit> edits)
        {
            if (edits == null)
                return;
            applying = true;
            try
            {
                foreach (var e in edits)
                {
                    if (
                        !game.World.Content.HasBlock(e.block)
                        || e.y <= 0
                        || e.y >= game.World.Content.Settings.worldHeight
                    )
                        continue;
                    var p = new Vector3Int(e.x, e.y, e.z);
                    game.World.SetNetworkBlock(p, e.block);
                }
            }
            finally
            {
                applying = false;
            }
        }

        void Update()
        {
            if (!game || !game.Player || !Connected)
                return;
            if (qaDeposit && game.Storage.OpenInventory != null)
            {
                qaDeposit = false;
                var window = game.Player.Inventory.OpenWindow(game.Storage.OpenInventory);
                for (int i = 0; i < 27; i++)
                    if (window.Slots[i].item == "dirt")
                    {
                        window.QuickMove(i);
                        break;
                    }
                window.CloseWindow();
                game.Player.SetMenu(false);
            }
            if (
                !Runner.IsSharedModeMasterClient
                && (!synchronized || commits.Count > 0)
                && Time.unscaledTime >= nextHello
            )
            {
                nextHello = Time.unscaledTime + 2;
                Send(
                    Runner.GetMasterClient(),
                    new SessionPacket { kind = "hello", name = nickname }
                );
            }
            if (knownMaster != Runner.GetMasterClient())
            {
                knownMaster = Runner.GetMasterClient();
                ResetMounts();
                game.Storage.Close();
                game.Player.SetMenu(false);
                storageLocks.Clear();
                nextPlayerHit.Clear();
                nextBowShot.Clear();
                seatRequestUntil = 0;
                seats.Clear();
                if (Runner.IsSharedModeMasterClient)
                {
                    if (game.Player.IsSeated)
                        seats.Add(Runner.LocalPlayer, game.Player.SeatCell);
                    foreach (var pair in poses)
                    {
                        if (!pair.Value.seated)
                            continue;
                        var cell = Vector3Int.FloorToInt(pair.Value.position);
                        if (
                            game.World.Content.Block(game.World.Sample(cell)).IsSeat
                            && !seats.ContainsValue(cell)
                        )
                            seats.Add(pair.Key, cell);
                    }
                }
                if (Runner.IsSharedModeMasterClient)
                    foreach (var mob in remoteMobs.Values)
                        if (mob)
                        {
                            mob.BecomeAuthoritative();
                            mobId = Mathf.Max(mobId, mob.NetworkId);
                            game.Spawner.Adopt(mob);
                        }
            }
            if (Runner.IsSharedModeMasterClient && Time.unscaledTime >= nextDrops)
            {
                nextDrops = Time.unscaledTime + (mountedPlayers.Count > 0 ? .10f : .25f);
                Broadcast(
                    new SessionPacket
                    {
                        kind = "drops",
                        dragon = game.Spawner.SnapshotDragon(),
                        drops = game.Drops.Snapshot(),
                        mobs = MobSnapshot(),
                    }
                );
            }
            if (Runner.IsSharedModeMasterClient && Time.unscaledTime >= nextCrops)
            {
                nextCrops = Time.unscaledTime + 2;
                Broadcast(
                    WeatherState(
                        new SessionPacket
                        {
                            kind = "farm_state",
                            crops = game.Farming.Snapshot(),
                            eggs = game.Eggs.Snapshot(),
                            revision = worldRevision,
                            dayPhase = game.Sky.Phase,
                        }
                    )
                );
            }
            if (Time.unscaledTime >= nextState)
            {
                nextState = Time.unscaledTime + .1f;
                Broadcast(
                    new SessionPacket
                    {
                        kind = "pose",
                        body = ExplorerAvatar.SelectedBody,
                        skin = ExplorerAvatar.SelectedSkin,
                        name = nickname,
                        position = game.Player.transform.position,
                        yaw = game.Player.transform.eulerAngles.y,
                        speed = game.Player.PlanarSpeed,
                        item = game.Player.HeldItem?.id,
                        swing = swing,
                        seated = game.Player.SittingPose,
                        stunned = game.Player.Stunned,
                        mount = game.Player.RidingHorse ? game.Player.RidingHorse.NetworkId : 0,
                        eating = game.Player.IsEating,
                        foodBites = game.Player.FoodBites,
                        armor = game.Player.Armor.Items,
                        talismans = game.Player.Armor.Talismans,
                        burning = game.Player.IsBurning,
                    }
                );
            }
            foreach (var pair in poses)
            {
                if (!avatars.TryGetValue(pair.Key, out var avatar))
                {
                    avatar = new GameObject("Explorer " + pair.Key).AddComponent<ExplorerAvatar>();
                    avatar.transform.SetParent(transform);
                    avatar.transform.position = pair.Value.position;
                    avatar.Initialize(game.World, pair.Value.name, game.Player.View);
                    avatar.EnablePeerTarget(pair.Key, pair.Value.name);
                    avatars.Add(pair.Key, avatar);
                }
                var pose = pair.Value;
                var horse = PeerMount(pair.Key, pose.mount);
                if (horse)
                    avatar.transform.SetPositionAndRotation(
                        horse.RiderPosition,
                        horse.transform.rotation
                    );
                else
                {
                    avatar.transform.position = Vector3.Lerp(
                        avatar.transform.position,
                        pose.position,
                        1 - Mathf.Exp(-16 * Time.unscaledDeltaTime)
                    );
                    avatar.transform.rotation = Quaternion.Slerp(
                        avatar.transform.rotation,
                        Quaternion.Euler(0, pose.yaw, 0),
                        1 - Mathf.Exp(-16 * Time.unscaledDeltaTime)
                    );
                }
                bool strike =
                    swings.TryGetValue(pair.Key, out int previous) && previous != pose.swing;
                swings[pair.Key] = pose.swing;
                avatar.SetBody(pose.body);
                avatar.SetSkin(pose.skin);
                avatar.SetArmor(pose.armor);
                avatar.SetTalismans(pose.talismans);
                avatar.State(
                    pose.speed,
                    pose.item,
                    strike,
                    pose.seated || horse,
                    pose.foodBites,
                    pose.eating,
                    horse
                );
                avatar.SetBurning(pose.burning);
                avatar.SetStunned(pose.stunned);
            }
        }

        public void OnReliableDataReceived(
            NetworkRunner runner,
            PlayerRef player,
            ReliableKey key,
            ReadOnlySpan<byte> data
        )
        {
            if (!game || data.Length > 2 * 1024 * 1024)
                return;
            // Shared relay callbacks may expose the local recipient; carry the cooperative peer ID explicitly.
            key.GetInts(out int magic, out _, out int source, out int protocol);
            if (magic != 1729 || protocol != 1)
                return;
            player = PlayerRef.FromEncoded(source);
            if (
                player == runner.LocalPlayer
                || !System.Linq.Enumerable.Contains(runner.ActivePlayers, player)
            )
                return;
            try
            {
                var packet = JsonUtility.FromJson<SessionPacket>(Encoding.UTF8.GetString(data));
                if (packet == null || packet.kind == null)
                    return;
                if (
                    Array.IndexOf(Environment.GetCommandLineArgs(), "-easycraft-check") >= 0
                    && player == runner.GetMasterClient()
                )
                {
                    var cell = Vector3Int.RoundToInt(packet.position);
                    if (packet.kind == "qa_mine")
                    {
                        RequestMine(cell, game.Player.HeldItem?.id);
                        return;
                    }
                    if (packet.kind == "qa_bucket")
                    {
                        for (int i = 0; i < 9; i++)
                            if (game.Player.Inventory.Slots[i].item == packet.item)
                            {
                                game.Player.Select(i);
                                RequestBucket(cell, packet.item);
                                break;
                            }
                        return;
                    }
                    if (packet.kind == "qa_door")
                    {
                        RequestDoor(cell);
                        return;
                    }
                    if (packet.kind == "qa_bed_spawn")
                    {
                        if (game.Player.SetBedSpawn(cell))
                            game.Player.Damage(1000);
                        return;
                    }
                    if (packet.kind == "qa_place")
                    {
                        for (int i = 0; i < 9; i++)
                            if (game.Player.Inventory.Slots[i].item == "dirt")
                            {
                                game.Player.Select(i);
                                RequestPlace(cell, "dirt");
                                break;
                            }
                        return;
                    }
                    if (packet.kind == "qa_storage")
                    {
                        qaDeposit = true;
                        RequestStorage(cell);
                        return;
                    }
                }
                if (packet.kind != "pose" && packet.kind != "drops")
                {
                    LastReceivedKind = packet.kind;
                    if (Array.IndexOf(Environment.GetCommandLineArgs(), "-easycraft-check") >= 0)
                        Debug.Log("NETWORK_RX " + packet.kind);
                }
                if (packet.kind == "pose")
                {
                    if (
                        float.IsNaN(packet.position.x)
                        || float.IsNaN(packet.position.y)
                        || float.IsNaN(packet.position.z)
                    )
                        return;
                    poses[player] = packet;
                }
                else if (packet.kind == "state_query")
                {
                    var cell = Vector3Int.RoundToInt(packet.position);
                    var block = game.World.Content.Block(game.World.Sample(cell));
                    int count = 0;
                    if (block.storageSlots > 0)
                        foreach (var stack in game.Storage.GetOrCreate(cell).Slots)
                            count += stack.count;
                    Send(
                        player,
                        new SessionPacket
                        {
                            kind = "state_reply",
                            name = block.id,
                            count = count,
                            position = cell,
                        }
                    );
                }
                else if (packet.kind == "state_reply")
                    LastVerifiedState =
                        packet.position + "=" + packet.name + " items=" + packet.count;
                else if (packet.kind == "player_hurt" && player == runner.GetMasterClient())
                {
                    game.Player.Ignite(packet.burnSeconds);
                    game.Player.Damage(
                        packet.damage,
                        packet.position,
                        stunSeconds: packet.stunSeconds
                    );
                    game.Player.LaunchUp(packet.launchPower);
                }
                else if (packet.kind == "player_attack" && runner.IsSharedModeMasterClient)
                    ResolvePlayerHit(player, PlayerRef.FromEncoded(packet.count));
                else if (packet.kind == "hello" && runner.IsSharedModeMasterClient)
                    Snapshot(player);
                else if (
                    packet.kind == "horse_call"
                    && runner.IsSharedModeMasterClient
                    && synchronized
                )
                    CallPersonalHorse(player);
                else if (packet.kind.StartsWith("mount_", StringComparison.Ordinal))
                    ApplyMountPacket(player, packet);
                else if (packet.kind == "seat_request" && runner.IsSharedModeMasterClient)
                    GrantSeat(player, Vector3Int.RoundToInt(packet.position));
                else if (packet.kind == "seat_leave" && runner.IsSharedModeMasterClient)
                    seats.Remove(player);
                else if (packet.kind == "seat_result" && player == runner.GetMasterClient())
                {
                    bool pending = seatRequestUntil > 0;
                    seatRequestUntil = 0;
                    if (packet.count == 0)
                    {
                        if (pending)
                            game.Player.Notify(GameText.Get("Нет свободного места"));
                    }
                    else if (
                        !game.Player.IsSeated
                        && (!pending || !game.Player.SitAt(Vector3Int.RoundToInt(packet.position)))
                    )
                        ReleaseSeat();
                }
                else if (
                    packet.kind == "door"
                    && runner.IsSharedModeMasterClient
                    && poses.TryGetValue(player, out var user)
                    && (user.position - packet.position).sqrMagnitude < 64
                )
                {
                    if (
                        !FurnitureRules.Toggle(
                            game.World,
                            Vector3Int.RoundToInt(packet.position),
                            PeerPositions()
                        )
                    )
                        Send(
                            player,
                            new SessionPacket
                            {
                                kind = "notice",
                                name = GameText.Get("Дверь не может закрыться: проход занят"),
                            }
                        );
                }
                else if (packet.kind == "edit" && runner.IsSharedModeMasterClient)
                {
                    Apply(packet.edits);
                    packet.kind = "commit";
                    packet.revision = ++worldRevision;
                    Broadcast(packet);
                }
                else if (packet.kind == "commit" && player == runner.GetMasterClient())
                {
                    if (packet.revision > worldRevision)
                        commits[packet.revision] = packet;
                    DrainCommits();
                }
                else if (packet.kind == "snapshot" && player == runner.GetMasterClient())
                {
                    if (packet.revision >= worldRevision)
                    {
                        Apply(packet.edits);
                        worldRevision = packet.revision;
                        ApplyReplicatedStorage(packet);
                        game.Farming.ApplyProgress(packet.crops);
                        game.Eggs.ApplyProgress(packet.eggs);
                        game.Spawner.RestoreOrcRespawns(packet.orcRespawns);
                        game.Spawner.RestoreDragon(packet.dragon);
                        game.Sky.Synchronize(packet.dayPhase);
                        game.Weather.Synchronize(
                            packet.weatherMode,
                            packet.precipitation,
                            packet.weatherRemaining
                        );
                        synchronized = true;
                        var obsolete = new List<int>();
                        foreach (var revision in commits.Keys)
                            if (revision <= worldRevision)
                                obsolete.Add(revision);
                        foreach (int revision in obsolete)
                            commits.Remove(revision);
                        DrainCommits();
                    }
                }
                else if (
                    packet.kind.StartsWith("storage_")
                    && runner.IsSharedModeMasterClient
                    && (
                        packet.kind == "storage_open"
                        || packet.kind == "storage_close"
                        || packet.kind == "storage_write"
                    )
                )
                    HandleStorage(player, packet);
                else if (packet.kind == "storage_grant" && player == runner.GetMasterClient())
                {
                    storageVersions[Vector3Int.RoundToInt(packet.position)] = packet.count;
                    GrantStorage(Vector3Int.RoundToInt(packet.position), packet.storage);
                }
                else if (packet.kind == "storage_state" && player == runner.GetMasterClient())
                {
                    if (synchronized && packet.revision <= worldRevision)
                        ApplyReplicatedStorage(packet);
                    else
                        delayedStorage.Add(packet);
                }
                else if (packet.kind == "notice" && player == runner.GetMasterClient())
                    game.Player.Notify(packet.name);
                else if (packet.kind == "drops" && player == runner.GetMasterClient())
                {
                    game.Drops.ApplyNetwork(packet.drops);
                    ApplyMobs(packet.mobs);
                    game.Spawner.RestoreDragon(packet.dragon);
                }
                else if (packet.kind == "weather" && player == runner.GetMasterClient())
                    game.Weather.Synchronize(
                        packet.weatherMode,
                        packet.precipitation,
                        packet.weatherRemaining
                    );
                else if (packet.kind == "farm_state" && player == runner.GetMasterClient())
                {
                    game.Sky.Synchronize(packet.dayPhase);
                    game.Weather.Synchronize(
                        packet.weatherMode,
                        packet.precipitation,
                        packet.weatherRemaining
                    );
                    if (packet.revision == worldRevision)
                    {
                        game.Farming.ApplyProgress(packet.crops);
                        game.Eggs.ApplyProgress(packet.eggs);
                    }
                }
                else if (
                    (packet.kind == "bow_fire" || packet.kind == "milk")
                    && runner.IsSharedModeMasterClient
                )
                    WildlifeOperation(player, packet);
                else if (packet.kind == "arrow" && player == runner.GetMasterClient())
                    game.Arrows.Launch(packet.position, packet.velocity);
                else if (packet.kind == "mob_impact" && player == runner.GetMasterClient())
                {
                    if (remoteMobs.TryGetValue(packet.count, out var mob) && mob)
                    {
                        mob.NetworkImpact(packet.damage <= 0);
                        mob.SynchronizeStun(packet.stunSeconds);
                    }
                }
                else if (packet.kind == "net_catch" && player == runner.GetMasterClient())
                    game.Fishing.PlayNetCatch(Vector3Int.RoundToInt(packet.position));
                else if (packet.kind == "watering_splash" && player == runner.GetMasterClient())
                    game.Farming.PlayWatering(Vector3Int.RoundToInt(packet.position));
                else if (packet.kind == "egg_hatch" && player == runner.GetMasterClient())
                    game.Eggs.PlayHatch(Vector3Int.RoundToInt(packet.position));
                else if (packet.kind == "dragon_respawn" && player == runner.GetMasterClient())
                    game.Spawner.RestoreDragon(packet.dragon);
                else if (packet.kind == "orc_respawn" && player == runner.GetMasterClient())
                    game.Spawner.ApplyOrcRespawn(packet.orcRespawn);
                else if (packet.kind == "orc_slam" && player == runner.GetMasterClient())
                {
                    if (
                        remoteMobs.TryGetValue(packet.count, out var mob)
                        && mob
                        && mob.Definition.slamDamage > 0
                    )
                    {
                        if (packet.swing == 1)
                            mob.NetworkSlamImpact(packet.position);
                        else
                            mob.NetworkSlamWindup();
                    }
                }
                else if (packet.kind == "wolf_howl" && player == runner.GetMasterClient())
                {
                    if (
                        remoteMobs.TryGetValue(packet.count, out var wolf)
                        && wolf
                        && wolf.Definition.IsWolf
                    )
                        wolf.NetworkWolfHowl();
                }
                else if (packet.kind == "mob_attack" && player == runner.GetMasterClient())
                {
                    if (remoteMobs.TryGetValue(packet.count, out var mob) && mob)
                        mob.NetworkAttack();
                }
                else if (
                    packet.kind == "mob_hit"
                    && runner.IsSharedModeMasterClient
                    && poses.TryGetValue(player, out var attacker)
                    && !attacker.stunned
                )
                {
                    foreach (var mob in game.GetComponentsInChildren<MobActor>())
                    {
                        if (
                            mob.NetworkId != packet.count
                            || (mob.transform.position - attacker.position).sqrMagnitude >= 49
                        )
                            continue;
                        var weapon =
                            !string.IsNullOrEmpty(packet.item)
                            && game.World.Content.Items.TryGetValue(packet.item, out var equipped)
                                ? equipped
                                : null;
                        mob.HitWith(weapon, attacker.position, player);
                        break;
                    }
                }
                else if (
                    packet.kind == "drop"
                    && runner.IsSharedModeMasterClient
                    && game.World.Content.Items.TryGetValue(packet.item, out var item)
                    && packet.count > 0
                    && packet.count <= item.maxStack
                    && poses.TryGetValue(player, out var ownerPose)
                    && (ownerPose.position - packet.position).sqrMagnitude < 16
                )
                    game.Drops.Spawn(
                        packet.item,
                        packet.count,
                        packet.position,
                        Vector3.ClampMagnitude(packet.velocity, 6),
                        packet.meter,
                        packet.fishWeightGrams,
                        Mathf.Clamp(packet.pickupDelay, .15f, 1.1f)
                    );
                else if (
                    packet.kind == "pickup"
                    && runner.IsSharedModeMasterClient
                    && poses.TryGetValue(player, out var collector)
                )
                {
                    int count = game.Drops.TakeNetwork(
                        packet.swing,
                        packet.count,
                        collector.position,
                        out var id,
                        out int meter,
                        out int fishWeightGrams
                    );
                    Send(
                        player,
                        new SessionPacket
                        {
                            kind = "pickup_grant",
                            item = id,
                            count = count,
                            swing = packet.swing,
                            meter = meter,
                            fishWeightGrams = fishWeightGrams,
                        }
                    );
                }
                else if (packet.kind == "pickup_grant" && player == runner.GetMasterClient())
                {
                    pendingPickups.Remove(packet.swing);
                    if (packet.count > 0)
                    {
                        int added = game.Drops.Collect(
                            packet.item,
                            packet.count,
                            packet.meter,
                            packet.fishWeightGrams
                        );
                        if (added < packet.count)
                            RequestDrop(
                                packet.item,
                                packet.count - added,
                                game.Player.transform.position + Vector3.up,
                                Vector3.up,
                                packet.meter,
                                packet.fishWeightGrams
                            );
                    }
                }
                else if (
                    (
                        packet.kind == "mine"
                        || packet.kind == "place"
                        || packet.kind == "bucket"
                        || packet.kind == "watering_can"
                    ) && runner.IsSharedModeMasterClient
                )
                    Operation(player, packet);
                else if (packet.kind == "operation_result" && player == runner.GetMasterClient())
                    OperationResult(packet);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Session packet rejected: " + GameText.ErrorMessage(e));
            }
        }

        public void OnPlayerLeft(NetworkRunner runner, PlayerRef player)
        {
            ReleaseMount(player);
            RemovePersonalHorse(player);
            nextPlayerHit.Remove(player);
            nextBowShot.Remove(player);
            seats.Remove(player);
            poses.Remove(player);
            swings.Remove(player);
            var cells = new List<Vector3Int>();
            foreach (var pair in storageLocks)
                if (pair.Value == player)
                    cells.Add(pair.Key);
            foreach (var cell in cells)
                storageLocks.Remove(cell);
            if (avatars.TryGetValue(player, out var avatar))
            {
                Destroy(avatar.gameObject);
                avatars.Remove(player);
            }
        }

        public void OnShutdown(NetworkRunner runner, ShutdownReason reason)
        {
            Status = GameText.Get("Соединение закрыто: ") + GameText.ConnectionReason(reason);
            if (game && game.Player)
            {
                game.Player.Notify(Status);
                game.Player.SetMenu(true);
            }
        }

        public void OnDisconnectedFromServer(NetworkRunner runner, NetDisconnectReason reason)
        {
            Status = GameText.Get("Соединение потеряно: ") + GameText.ConnectionReason(reason);
            if (game && game.IsReady)
            {
                GameMetrics.Current?.ConnectionError();
                GameMetrics.Current?.StopGameplay();
            }
        }

        void OnDestroy()
        {
            if (game && game.World)
                game.World.BlockChanged -= LocalBlock;
            if (game && game.Player)
                game.Player.ActionPerformed -= Action;
            if (game && game.Storage)
                game.Storage.ContentsChanged -= StorageChanged;
            if (Runner)
            {
                Runner.RemoveCallbacks(this);
                _ = Runner.Shutdown();
            }
        }

        public void OnObjectExitAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }

        public void OnObjectEnterAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }

        public void OnPlayerJoined(NetworkRunner runner, PlayerRef player) { }

        public void OnInput(NetworkRunner runner, NetworkInput input) { }

        public void OnInputMissing(NetworkRunner runner, PlayerRef player, NetworkInput input) { }

        public void OnConnectedToServer(NetworkRunner runner) { }

        public void OnConnectRequest(
            NetworkRunner runner,
            NetworkRunnerCallbackArgs.ConnectRequest request,
            byte[] token
        ) { }

        public void OnConnectFailed(
            NetworkRunner runner,
            NetAddress address,
            NetConnectFailedReason reason
        ) { }

        public void OnSessionListUpdated(NetworkRunner runner, List<SessionInfo> list) { }

        public void OnCustomAuthenticationResponse(
            NetworkRunner runner,
            Dictionary<string, object> data
        ) { }

        public void OnHostMigration(NetworkRunner runner, HostMigrationToken token) { }

        public void OnReliableDataProgress(
            NetworkRunner runner,
            PlayerRef player,
            ReliableKey key,
            float progress
        ) { }

        public void OnSceneLoadStart(NetworkRunner runner) { }

        public void OnSceneLoadDone(NetworkRunner runner) { }
    }
}
