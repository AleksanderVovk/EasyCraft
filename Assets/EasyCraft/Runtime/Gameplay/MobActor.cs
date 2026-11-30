using System.Collections.Generic;
using UnityEngine;

namespace EasyCraft
{
    [RequireComponent(typeof(CharacterController))]
    public sealed partial class MobActor : MonoBehaviour
    {
        public MobDefinition Definition { get; private set; }
        public float Health { get; private set; }
        public int NetworkId;
        public bool RemoteControlled { get; private set; }
        public Vector3Int RequestedGoal { get; private set; }
        EasyCraftGame game;
        PlayerController player;
        VoxelWorld world;
        CharacterController controller;
        MobNavigation navigation;
        readonly List<Vector3Int> path = new List<Vector3Int>(64);
        int waypoint;
        float nextDecision,
            nextRepath,
            verticalSpeed,
            fleeUntil,
            stuck;
        const float FleeRecovery = .24f,
            DeathDuration = .5f;
        Vector3 networkPosition,
            knockback,
            fleeDirection;
        Quaternion networkRotation;
        float recoverAt,
            removeAt,
            aggressiveUntil,
            nextAmbient,
            nextStep,
            nextMilk;
        Vector3 lastAudioPosition;
        const float AttackMotion = .46f,
            AttackWindup = .23f;
        float nextAttack,
            attackUntil,
            strikeAt;
        Fusion.PlayerRef strikeTarget,
            provocateur;
        AnimalModel visual;
        internal DragonBoss Dragon { get; private set; }
        BurnState burning;
        StunState stun;
        internal float StunRemaining => stun.Remaining;
        GameObject fire;
        internal bool IsBurning => burning.Active;

        internal void NetworkBurning(bool active) =>
            FlameVisual.Set(
                ref fire,
                world,
                transform,
                active && Health > 0,
                Definition.width,
                Definition.height
            );

        public void Initialize(VoxelWorld world, PlayerController player, MobDefinition definition)
        {
            this.world = world;
            this.player = player;
            Definition = definition;
            Health = definition.health;
            game = player.GetComponentInParent<EasyCraftGame>();
            navigation = game.Navigation;
            controller = GetComponent<CharacterController>();
            controller.height = definition.height;
            controller.radius = definition.width * .5f;
            controller.center = Vector3.up * (definition.height * .5f);
            controller.skinWidth = .025f;
            controller.stepOffset = .15f;
            controller.slopeLimit = 48;
            controller.minMoveDistance = 0;
            visual = new GameObject("Mob Model").AddComponent<AnimalModel>();
            visual.transform.SetParent(transform, false);
            visual.Initialize(definition, world);
            visual.CreateHitboxes();
            nextDecision = Time.time + Random.Range(.1f, 1.5f);
            nextAmbient = Time.time + Random.Range(4f, 12f);
            lastAudioPosition = transform.position;
            if (definition.IsCrocodile)
                crocodileHome = transform.position;
            if (definition.IsWolf)
                nextHowl = Time.time + Random.Range(4f, definition.howlInterval);
            if (definition.IsDragon)
            {
                Dragon = gameObject.AddComponent<DragonBoss>();
                Dragon.Initialize(this, game, visual.GetComponent<DragonVisual>());
            }
        }

        public void NetworkHealth(float value)
        {
            if (Health <= 0)
                return;
            Health = value;
            if (Health <= 0)
                BeginDeath();
        }

        public void NetworkPose(Vector3 position, float yaw, bool birdAirborne = false)
        {
            RemoteControlled = true;
            networkPosition = position;
            networkRotation = Quaternion.Euler(0, yaw, 0);
            if (Definition.IsFlyingBird)
                visual.SetBirdFlight(birdAirborne);
        }

        public void BecomeAuthoritative()
        {
            ReleaseRider();
            RemoteControlled = false;
            controller.enabled = true;
            path.Clear();
            nextDecision = Time.time + .2f;
        }

        public void AcceptPath(List<Vector3Int> route)
        {
            if (Mounted || Health <= 0 || Time.time < recoverAt || Time.time < attackUntil)
                return;
            path.Clear();
            path.AddRange(route);
            waypoint = path.Count > 1 ? 1 : 0;
            stuck = 0;
        }

        public bool NavigateTo(Vector3Int goal)
        {
            if (!navigation || Health <= 0 || Time.time < recoverAt)
                return false;
            RequestedGoal = goal;
            navigation.Request(this);
            return true;
        }

        void Decide()
        {
            nextDecision = Time.time + Random.Range(3, 6);
            if (Time.time >= fleeUntil && Random.value < .25f)
            {
                path.Clear();
                return;
            }
            for (int attempt = 0; attempt < 5; attempt++)
            {
                Vector2 offset = Random.insideUnitCircle * 7;
                if (Time.time < fleeUntil)
                    offset =
                        new Vector2(fleeDirection.x, fleeDirection.z) * 6
                        + Random.insideUnitCircle * 2;
                if (
                    navigation.FindStand(
                        Mathf.FloorToInt(transform.position.x + offset.x),
                        Mathf.FloorToInt(transform.position.z + offset.y),
                        Mathf.FloorToInt(transform.position.y + .1f),
                        Definition,
                        out var goal
                    )
                )
                {
                    NavigateTo(goal);
                    return;
                }
            }
        }

        bool IsOrcArcher => Definition.model == "orc_archer";
        float AttackDuration =>
            Definition.IsCrocodile ? CrocodileAttackDuration
            : IsOrcArcher ? .72f
            : AttackMotion;
        internal Vector3 ProjectileOrigin =>
            IsOrcArcher
                ? transform.TransformPoint(new Vector3(-.11f, 1.46f, .34f))
                : transform.position + Vector3.up * 1.38f;
        Vector3 AttackOrigin =>
            transform.position + Vector3.up * (Definition.ranged ? 1.38f : .85f);

        bool CanAttack(Vector3 aim)
        {
            var origin = AttackOrigin;
            return (aim - origin).sqrMagnitude <= Definition.attackRange * Definition.attackRange
                && game.Arrows.ClearAttackPath(origin, aim);
        }

        void Pursue(FusionSession session, Fusion.PlayerRef target, Vector3 position)
        {
            float now = Time.time;
            bool sitting = player.SittingPose;
            var mount = session ? session.MobTargetMount(target, out sitting) : player.RidingHorse;
            if (mount)
                position = mount.RiderPosition;
            var aim = position + Vector3.up * (sitting ? .96f : 1.07f);
            if (
                !Definition.ranged
                && mount
                && (aim - AttackOrigin).sqrMagnitude
                    > Definition.attackRange * Definition.attackRange
            )
                aim = mount.transform.position + Vector3.up * .84f;
            if (strikeAt > 0 && now >= strikeAt)
            {
                strikeAt = 0;
                if (strikeCreature is null && strikeTarget == target && CanAttack(aim))
                {
                    if (Definition.ranged)
                        game.Arrows.FireMob(this, aim);
                    else
                        game.Arrows.StrikeMob(this, AttackOrigin, aim, session);
                }
            }
            if (now < attackUntil || Slamming || ReturnToCamp(position))
                return;
            Vector3 direction = position - transform.position;
            if (direction.sqrMagnitude > Definition.detectionRange * Definition.detectionRange)
            {
                if (now >= nextDecision)
                {
                    if (PatrolId != 0)
                        WalkWithPatrol();
                    else
                        Decide();
                }
                return;
            }
            if (TrySlam(session, aim))
                return;
            if (CanAttack(aim))
            {
                path.Clear();
                direction.y = 0;
                if (direction.sqrMagnitude > .001f)
                    transform.rotation = Quaternion.LookRotation(direction);
                if (now < nextAttack)
                    return;
                strikeCreature = null;
                strikeTarget = target;
                StartMobAttack(session, now);
                return;
            }
            if (now < nextDecision)
                return;
            nextDecision = now + Definition.repathSeconds;
            var cell = Vector3Int.FloorToInt(position + Vector3.up * .05f);
            if (navigation.FindStand(cell.x, cell.z, cell.y, Definition, out var goal))
                NavigateTo(goal);
        }

        void Update()
        {
            if (!player || Definition == null)
                return;
            visual.SetStunned(Health > 0 && stun.Active, Definition.height);
            if (Health > 0)
                UpdateAudio();
            if (RemoteControlled)
            {
                float dt = Time.deltaTime;
                Vector3 remoteStart = transform.position;
                transform.position = Vector3.Lerp(
                    remoteStart,
                    networkPosition,
                    1 - Mathf.Exp(-12 * dt)
                );
                if (
                    !Definition.IsFlyingBird
                    || !FaceBirdTravel(transform.position - remoteStart, dt)
                )
                    transform.rotation = Quaternion.Slerp(
                        transform.rotation,
                        networkRotation,
                        1 - Mathf.Exp(-10 * dt)
                    );
                Dragon?.TickRemote(dt);
                return;
            }
            var session = game.Online ? game.GetComponent<FusionSession>() : null;
            if (game.Online && (!session.Connected || !session.Runner.IsSharedModeMasterClient))
                return;
            if (Health <= 0 && Time.time >= removeAt)
            {
                Destroy(gameObject);
                return;
            }
            Fusion.PlayerRef target = default;
            Vector3 nearby = game.Online
                ? session.ClosestPlayer(transform.position, out target)
                : player.transform.position;
            Vector3 away = transform.position - nearby;
            away.y = 0;
            if (Definition.IsMerchant && MerchantLeaving && Time.unscaledTime >= merchantLeavesAt)
            {
                Destroy(gameObject);
                return;
            }
            if (
                !Definition.IsDragon
                    && !Mounted
                    && away.sqrMagnitude
                        > Mathf.Pow(
                            (world.Content.Settings.viewDistance + 2)
                                * world.Content.Settings.chunkSize,
                            2
                        )
                || transform.position.y < -10
            )
            {
                Destroy(gameObject);
                return;
            }
            if (!world.IsLoaded(transform.position) || !game.Online && player.MenuOpen)
                return;
            if (Health > 0)
            {
                bool lava =
                    !Definition.IsDragon
                    && LavaHazard.Touches(
                        world,
                        transform.position,
                        Definition.width * .4f,
                        Definition.height - .10f
                    );
                if (lava || burning.Active)
                {
                    bool wet = FluidService.ContainsWater(
                        world,
                        transform.position + Vector3.up * .12f,
                        out _,
                        out _
                    );
                    float damage = burning.Tick(Time.deltaTime, lava, wet);
                    if (damage > 0)
                        ApplyDamage(damage, null, default);
                }
                NetworkBurning(burning.Active);
            }
            if (Dragon)
            {
                Dragon.Tick(session, target, nearby, Time.deltaTime);
                return;
            }
            if (Definition.IsWolf)
                UpdateWolfHowl(session, Time.time);
            if (Definition.IsCrocodile)
            {
                MoveCrocodile(session, target, nearby, Time.time, Time.deltaTime);
                return;
            }
            if (Definition.IsEagle && Health > 0)
            {
                MoveEagle(Time.deltaTime);
                return;
            }
            if (Definition.IsFlyingBird && Health > 0)
            {
                MoveBird(Time.time, Time.deltaTime);
                return;
            }
            if (Mounted && Health > 0)
            {
                MoveMounted(Time.deltaTime);
                return;
            }
            bool following =
                Health > 0
                && !stun.Active
                && IsPersonalHorse
                && UpdatePersonalHorse(session, Time.deltaTime);
            if (Health > 0 && !stun.Active && Time.time >= recoverAt && !following)
            {
                if (Definition.IsMerchant)
                    UpdateMerchantBehavior(session, nearby);
                else if (Definition.IsHostile)
                {
                    if (!FightBackAgainstMerchant(session))
                        Pursue(session, target, nearby);
                }
                else if (Time.time < aggressiveUntil)
                {
                    if (
                        session
                        && provocateur != default
                        && session.TryCombatPose(provocateur, out var position, out _)
                    )
                    {
                        nearby = position;
                        target = provocateur;
                    }
                    if (
                        (nearby - transform.position).sqrMagnitude
                        <= Definition.detectionRange * Definition.detectionRange
                    )
                        aggressiveUntil = Time.time + 24;
                    Pursue(session, target, nearby);
                }
                else if (Time.time >= nextDecision)
                    Decide();
            }
            if (Health > 0)
                LaunchSlam(nearby);
            Vector3 movement = Vector3.zero;
            Vector3 before = transform.position;
            if (
                Health > 0
                && !stun.Active
                && Time.time >= recoverAt
                && Time.time >= attackUntil
                && !Slamming
                && waypoint < path.Count
            )
            {
                var node = path[waypoint];
                var desired = (Vector3)node + new Vector3(.5f, .03f, .5f);
                var delta = desired - transform.position;
                delta.y = 0;
                if (delta.sqrMagnitude < .04f)
                {
                    waypoint++;
                }
                else if (!navigation.Stand(node, Definition.height, Definition.width))
                {
                    path.Clear();
                    nextDecision = Time.time + .3f;
                }
                else
                {
                    movement =
                        delta.normalized
                        * (
                            following
                                ? Mathf.Max(8.8f, Definition.rideSpeed * .92f)
                                : Definition.speed * (Time.time < fleeUntil ? 1.6f : 1)
                        );
                    movement = Vector3.ClampMagnitude(
                        movement,
                        delta.magnitude / Mathf.Max(.001f, Time.deltaTime)
                    );
                    transform.rotation = Quaternion.Slerp(
                        transform.rotation,
                        Quaternion.LookRotation(delta),
                        1 - Mathf.Exp(-7 * Time.deltaTime)
                    );
                    if (controller.isGrounded && node.y > transform.position.y + .35f)
                        verticalSpeed = Mathf.Sqrt(2 * world.Content.Settings.gravity * 1.12f);
                }
            }
            if (slamAirborne)
                movement = slamMotion;
            Vector3 intent = movement;
            movement += knockback;
            knockback *= Mathf.Exp(-10 * Time.deltaTime);
            if (knockback.sqrMagnitude < .01f)
                knockback = Vector3.zero;
            if (controller.isGrounded && verticalSpeed < 0)
                verticalSpeed = -2;
            var water = world.Content.Block(
                world.Sample(Vector3Int.FloorToInt(transform.position + Vector3.up * .4f))
            );
            if (FluidService.IsWater(water))
            {
                verticalSpeed = 1.3f;
                movement *= .5f;
            }
            else
                verticalSpeed -= world.Content.Settings.gravity * Time.deltaTime;
            var contacts = controller.Move(
                (movement + Vector3.up * verticalSpeed) * Time.deltaTime
            );
            if ((contacts & CollisionFlags.Above) != 0 && verticalSpeed > 0)
                verticalSpeed = 0;
            if (Health > 0)
                ResolveSlam(session, contacts);
            if (
                intent.sqrMagnitude > .1f
                && (
                    new Vector2(transform.position.x - before.x, transform.position.z - before.z)
                ).sqrMagnitude < .00001f
            )
                stuck += Time.deltaTime;
            else
                stuck = 0;
            if (stuck > .8f && Time.time >= nextRepath)
            {
                path.Clear();
                nextDecision = Time.time;
                nextRepath = Time.time + 1;
                stuck = 0;
            }
        }

        public void Damage(
            float amount,
            Vector3 attackerPosition,
            Fusion.PlayerRef attacker = default
        ) => ApplyDamage(amount, attackerPosition, attacker);

        internal void Damage(
            float amount,
            Vector3 attackerPosition,
            Fusion.PlayerRef attacker,
            bool fromMob
        ) => ApplyDamage(amount, attackerPosition, attacker, fromMob);

        internal void HitWith(
            ItemDefinition weapon,
            Vector3 source,
            Fusion.PlayerRef attacker = default
        )
        {
            var session = game.Online ? game.GetComponent<FusionSession>() : null;
            if (session && (!session.Connected || !session.Runner.IsSharedModeMasterClient))
            {
                ApplyDamage(weapon?.damage ?? 1, source, attacker, weapon: weapon);
                return;
            }
            bool HasEffect(string effect) =>
                session ? session.PlayerHasTalisman(attacker, effect) : player.HasTalisman(effect);
            ApplyDamage(
                (weapon?.damage ?? 1) * (HasEffect(TalismanRules.Fists) ? 2f : 1f),
                source,
                attacker,
                weapon: weapon
            );
            if (Health > 0)
            {
                Ignite(TalismanRules.Ignition(HasEffect(TalismanRules.Fire)));
                if (weapon != null && weapon.launchPower > 0)
                    LaunchUp(weapon.launchPower);
            }
        }

        internal void Ignite(float seconds)
        {
            if (seconds <= 0 || Health <= 0 || Definition.IsDragon)
                return;
            burning.Ignite(seconds);
            NetworkBurning(true);
        }

        internal void SynchronizeStun(float seconds)
        {
            stun.Synchronize(seconds);
            visual.SetStunned(Health > 0 && stun.Active, Definition.height);
        }

        void ApplyDamage(
            float amount,
            Vector3? attackerPosition,
            Fusion.PlayerRef attacker,
            bool fromMob = false,
            ItemDefinition weapon = null
        )
        {
            if (Health <= 0 || !(amount > 0))
                return;
            var session = game.Online ? game.GetComponent<FusionSession>() : null;
            if (game.Online)
            {
                if (!session.Connected)
                    return;
                if (!session.Runner.IsSharedModeMasterClient)
                {
                    session.HitMob(NetworkId);
                    return;
                }
            }
            if (attackerPosition.HasValue)
            {
                Vector3 away = transform.position - attackerPosition.Value;
                away.y = 0;
                fleeDirection = away.sqrMagnitude > .001f ? away.normalized : -transform.forward;
                if (!Slamming)
                {
                    knockback = fleeDirection * 8f;
                    verticalSpeed = 4.6f;
                }
                if (Definition.IsDefensive && !fromMob)
                {
                    if (Time.time >= aggressiveUntil)
                    {
                        path.Clear();
                        recoverAt = nextDecision = Time.time;
                    }
                    aggressiveUntil = Time.time + 24;
                    fleeUntil = 0;
                    provocateur =
                        attacker != default ? attacker
                        : session ? session.Runner.LocalPlayer
                        : default;
                }
                else if (
                    !Definition.IsHostile
                    && !Definition.IsMerchant
                    && Time.time >= aggressiveUntil
                )
                {
                    fleeUntil = Time.time + 3;
                    recoverAt = nextDecision = Time.time + FleeRecovery;
                    path.Clear();
                }
            }
            Health = Mathf.Max(0, Health - amount);
            PlayImpact();
            if (Health > 0)
            {
                float seconds = StunState.Roll(world.Content, weapon);
                if (seconds > 0)
                {
                    stun.Extend(seconds);
                    knockback = rideInput = rideMotion = Vector3.zero;
                    rideJump = false;
                    verticalSpeed = Mathf.Min(0, verticalSpeed);
                    strikeAt = attackUntil = 0;
                    path.Clear();
                    InterruptSlam();
                    visual.SetStunned(true, Definition.height);
                }
                else if (stun.Active)
                {
                    knockback = Vector3.zero;
                    verticalSpeed = Mathf.Min(0, verticalSpeed);
                }
            }
            if (Health <= 0)
            {
                BeginDeath();
                ScheduleCampReturn();
                if (Definition.IsDragon)
                    game.Spawner.DragonKilled();
                if (!string.IsNullOrEmpty(Definition.dropItem))
                    game.Drops.Spawn(
                        Definition.dropItem,
                        Definition.dropCount,
                        transform.position + Vector3.up * .5f,
                        Vector3.up * 2
                    );
                foreach (var drop in Definition.loot)
                    if (drop.chance >= 1 || Random.value < drop.chance)
                        game.Drops.Spawn(
                            drop.item,
                            drop.RollCount(),
                            transform.position + Vector3.up * .5f,
                            Vector3.up * 2 + Random.insideUnitSphere
                        );
            }
            if (session)
                session.BroadcastMobImpact(this);
        }

        public void NetworkImpact(bool lethal)
        {
            PlayImpact();
            if (lethal)
                NetworkHealth(0);
        }

        public void NetworkAttack()
        {
            if (Health <= 0)
                return;
            visual.PlayAttack(AttackDuration);
            if (!string.IsNullOrEmpty(Definition.attackCue))
                game.Audio?.Play(Definition.attackCue, transform.position);
        }

        internal bool TryMilk(Vector3 source)
        {
            if (!Definition.milkable || Health <= 0 || Time.time < nextMilk)
                return false;
            float reach = world.Content.Settings.reach + .25f;
            Vector3 from = source + Vector3.up * 1.4f,
                to = transform.position + Vector3.up * .65f;
            if (
                (to - from).sqrMagnitude > reach * reach
                || Physics.Linecast(
                    from,
                    to,
                    out var hit,
                    ~((1 << 31) | AnimalModel.HitboxMask),
                    QueryTriggerInteraction.Ignore
                )
                    && hit.collider.GetComponentInParent<MobActor>() != this
            )
                return false;
            nextMilk = Time.time + 12;
            return true;
        }

        void UpdateAudio()
        {
            Vector3 current = transform.position;
            var movement = current - lastAudioPosition;
            movement.y = 0;
            lastAudioPosition = current;
            if ((current - player.transform.position).sqrMagnitude > 24 * 24)
                return;
            if (
                !string.IsNullOrEmpty(Definition.stepCue)
                && movement.sqrMagnitude > Time.deltaTime * Time.deltaTime * .20f
                && Time.time >= nextStep
            )
            {
                nextStep = Time.time + (Mounted ? .26f : .46f);
                game.Audio?.Play(Definition.stepCue, current);
            }
            if (!string.IsNullOrEmpty(Definition.ambientCue) && Time.time >= nextAmbient)
            {
                nextAmbient = Time.time + Random.Range(8f, 18f);
                game.Audio?.Play(Definition.ambientCue, current);
            }
        }

        void PlayImpact()
        {
            visual.PlayImpact();
            game.Audio?.Play(
                string.IsNullOrEmpty(Definition.hurtCue) ? "hurt" : Definition.hurtCue,
                transform.position + Vector3.up * (Definition.height * .5f)
            );
        }

        void BeginDeath()
        {
            ReleaseRider();
            burning = default;
            NetworkBurning(false);
            removeAt = Time.time + (Definition.IsDragon ? 1.2f : DeathDuration);
            Dragon?.ClearHazards();
            gameObject.layer = 31;
            visual.PlayDeath();
        }
    }
}
