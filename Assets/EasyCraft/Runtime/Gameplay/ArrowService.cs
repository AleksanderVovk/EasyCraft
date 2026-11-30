using Fusion;
using UnityEngine;
using UnityEngine.Rendering;

namespace EasyCraft
{
    /// <summary>Small, shared projectile pool. Only the world authority applies damage.</summary>
    public sealed class ArrowService : MonoBehaviour
    {
        const int Capacity = 40;
        const float Speed = 32,
            Gravity = 10.5f,
            Lifetime = 8f;
        internal const float ShotInterval = .48f;

        sealed class Arrow
        {
            public Transform View;
            public Vector3 Origin,
                Velocity;
            public float FlightTimeLeft,
                Damage;
            public PlayerRef Owner;
            public MobActor Shooter;
        }

        readonly Arrow[] arrows = new Arrow[Capacity];
        readonly RaycastHit[] hits = new RaycastHit[24];
        readonly Collider[] slamHits = new Collider[96];
        readonly System.Collections.Generic.HashSet<Component> slamTargets =
            new System.Collections.Generic.HashSet<Component>();
        EasyCraftGame game;
        Material material;
        Mesh mesh;
        int next;

        public void Initialize(EasyCraftGame owner)
        {
            game = owner;
            var world = game.World;
            var item = world.Content.Items["arrow"];
            mesh = ItemMeshBuilder.Extrude(world.AtlasTexture, world.Content.Atlas, item, .07f);
            material = new Material(Resources.Load<Shader>("VoxelAtlas"))
            {
                mainTexture = world.AtlasTexture,
            };
        }

        internal static bool ValidDirection(Vector3 direction) =>
            direction.sqrMagnitude > .8f && direction.sqrMagnitude < 1.2f;

        internal bool FirePlayer(Vector3 origin, Vector3 direction, PlayerRef owner = default)
        {
            if (!ValidDirection(direction))
                return false;
            var session = game.Online ? game.GetComponent<FusionSession>() : null;
            bool fists = session
                ? session.PlayerHasTalisman(owner, TalismanRules.Fists)
                : game.Player.HasTalisman(TalismanRules.Fists);
            Spawn(
                origin,
                direction.normalized * Speed,
                game.World.Content.Items["bow"].projectileDamage * (fists ? 2f : 1f),
                owner,
                null
            );
            return true;
        }

        internal void FireMob(MobActor mob, Vector3 target)
        {
            Vector3 origin = mob.ProjectileOrigin;
            float time = Vector3.Distance(origin, target) / Speed;
            Vector3 direction = (
                target + Vector3.up * (Gravity * .5f * time * time) - origin
            ).normalized;
            Spawn(origin, direction * Speed, mob.Definition.damage, default, mob);
        }

        void Spawn(
            Vector3 origin,
            Vector3 velocity,
            float damage,
            PlayerRef owner,
            MobActor shooter
        )
        {
            Launch(origin, velocity, damage, owner, shooter);
            if (game.Online)
                game.GetComponent<FusionSession>().BroadcastArrow(origin, velocity);
        }

        internal void Launch(
            Vector3 origin,
            Vector3 velocity,
            float damage = 0,
            PlayerRef owner = default,
            MobActor shooter = null
        )
        {
            int index = next++ % Capacity;
            var arrow = arrows[index];
            if (arrow == null)
            {
                var view = new GameObject("Arrow");
                view.transform.SetParent(transform, false);
                view.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = view.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                arrow = arrows[index] = new Arrow { View = view.transform };
            }
            arrow.Origin = origin;
            arrow.Velocity = velocity;
            arrow.FlightTimeLeft = Lifetime;
            arrow.Damage = damage;
            arrow.Owner = owner;
            arrow.Shooter = shooter;
            Pose(arrow, origin);
            arrow.View.gameObject.SetActive(true);
            game.Audio?.Play("bow_release", origin);
        }

        static void Pose(Arrow arrow, Vector3 position)
        {
            arrow.View.SetPositionAndRotation(
                position,
                Quaternion.LookRotation(arrow.Velocity) * Quaternion.Euler(90, 0, 45)
            );
            arrow.View.localScale = Vector3.one * .56f;
        }

        void Update()
        {
            if (!game || !game.IsReady)
                return;
            var session = game.Online ? game.GetComponent<FusionSession>() : null;
            bool authority =
                !game.Online || session.Connected && session.Runner.IsSharedModeMasterClient;
            float dt = Mathf.Min(Time.deltaTime, .08f);
            if (dt <= 0)
                return;
            for (int i = 0; i < arrows.Length; i++)
            {
                var arrow = arrows[i];
                if (arrow == null || !arrow.View.gameObject.activeSelf)
                    continue;
                float step = Mathf.Min(dt, arrow.FlightTimeLeft);
                arrow.FlightTimeLeft -= step;
                Vector3 position = arrow.View.position;
                Vector3 delta = (arrow.Velocity + Vector3.down * (Gravity * .5f * step)) * step;
                arrow.Velocity += Vector3.down * (Gravity * step);
                if (
                    Trace(
                        position,
                        delta,
                        arrow.Origin,
                        authority ? arrow.Damage : 0,
                        arrow.Owner,
                        arrow.Shooter,
                        session
                    )
                    || arrow.FlightTimeLeft <= 0
                )
                    arrow.View.gameObject.SetActive(false);
                else
                    Pose(arrow, position + delta);
            }
        }

        internal bool ClearAttackPath(Vector3 origin, Vector3 target)
        {
            Vector3 delta = target - origin;
            float distance = delta.magnitude;
            if (distance <= 0)
                return true;
            int count = Physics.RaycastNonAlloc(
                origin,
                delta / distance,
                hits,
                distance,
                ~(1 << 31),
                QueryTriggerInteraction.Ignore
            );
            for (int i = 0; i < count; i++)
                if (!(hits[i].collider is CharacterController))
                    return false;
            return true;
        }

        internal bool StrikeMob(
            MobActor shooter,
            Vector3 origin,
            Vector3 target,
            FusionSession session
        ) =>
            Trace(
                origin,
                target - origin,
                shooter.transform.position,
                shooter.Definition.damage,
                default,
                shooter,
                session
            );

        internal void GroundSlam(MobActor source, FusionSession session)
        {
            var feet = source.transform.position;
            float radius = source.Definition.slamRadius,
                damage = source.Definition.slamDamage;
            int count = Physics.OverlapSphereNonAlloc(
                feet + Vector3.up * .45f,
                radius,
                slamHits,
                ~0,
                QueryTriggerInteraction.Collide
            );
            slamTargets.Clear();
            for (int i = 0; i < count; i++)
            {
                var collider = slamHits[i];
                var mob = collider.GetComponentInParent<MobActor>();
                var player = collider.GetComponentInParent<PlayerController>();
                var peer = collider.GetComponentInParent<ExplorerAvatar>();
                Component target =
                    mob ? (Component)mob
                    : player ? (Component)player
                    : peer;
                if (
                    !target
                    || target == source
                    || mob && mob.Health <= 0
                    || peer && peer.Peer == default
                    || !slamTargets.Add(target)
                )
                    continue;
                Vector3 delta = target.transform.position - feet;
                if (
                    Mathf.Abs(delta.y) > 1.6f
                    || delta.x * delta.x + delta.z * delta.z > radius * radius
                    || !ClearAttackPath(
                        feet + Vector3.up * .5f,
                        target.transform.position + Vector3.up * .6f
                    )
                )
                    continue;
                if (mob)
                    mob.Damage(damage, feet, default, true);
                else if (player)
                    player.Damage(damage, feet);
                else if (session)
                    session.DamagePlayer(peer.Peer, damage, feet);
            }
        }

        bool Trace(
            Vector3 position,
            Vector3 delta,
            Vector3 source,
            float amount,
            PlayerRef owner,
            MobActor shooter,
            FusionSession session
        )
        {
            bool damage = amount > 0;
            bool fromMob = shooter is not null;
            bool friendlyStrike = shooter && shooter.Definition.IsMerchant;
            float distance = delta.magnitude;
            if (distance <= 0)
                return false;
            int mask = damage ? ~0 : ~((1 << 31) | AnimalModel.HitboxMask);
            int count = Physics.RaycastNonAlloc(
                position,
                delta / distance,
                hits,
                distance,
                mask,
                QueryTriggerInteraction.Collide
            );
            float nearest = float.MaxValue;
            MobActor mob = null;
            PlayerController local = null;
            ExplorerAvatar peer = null;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.distance >= nearest)
                    continue;
                var collider = hit.collider;
                var hitMob = damage ? collider.GetComponentInParent<MobActor>() : null;
                var hitPlayer = damage ? collider.GetComponentInParent<PlayerController>() : null;
                var hitPeer = damage ? collider.GetComponentInParent<ExplorerAvatar>() : null;
                // The mount's tall movement capsule also covers the rider. Use its model hitboxes instead.
                if (
                    hitMob
                    && (
                        hitMob == shooter
                        || hitMob.Health <= 0
                        || hitMob.Mounted && collider is CharacterController
                    )
                )
                    continue;
                if (
                    hitMob
                    && shooter
                    && shooter.Definition.IsWolf
                    && shooter.PatrolId != 0
                    && hitMob.PatrolId == shooter.PatrolId
                )
                    continue;
                if (
                    friendlyStrike
                    && (hitPlayer || hitPeer || hitMob && !hitMob.Definition.IsHostile)
                )
                    continue;
                if (hitPlayer && !fromMob && (!session || owner == session.Runner.LocalPlayer))
                    continue;
                if (hitPeer && (hitPeer.Peer == default || hitPeer.Peer == owner))
                    continue;
                if (collider.isTrigger && !hitMob && !hitPeer && !hitPlayer)
                    continue;
                nearest = hit.distance;
                mob = hitMob;
                local = hitPlayer;
                peer = hitPeer;
            }
            if (nearest == float.MaxValue)
                return false;
            float burn =
                damage && !fromMob && (mob || local || peer)
                    ? TalismanRules.Ignition(
                        session
                            ? session.PlayerHasTalisman(owner, TalismanRules.Fire)
                            : game.Player.HasTalisman(TalismanRules.Fire)
                    )
                    : 0;
            if (mob)
            {
                mob.Damage(amount, source, owner, fromMob);
                mob.Ignite(burn);
                if (friendlyStrike)
                    mob.RetaliateAgainstMerchant(shooter);
            }
            else if (local)
            {
                local.Ignite(burn);
                local.Damage(amount, source);
            }
            else if (peer && session)
                session.DamagePlayer(peer.Peer, amount, source, burnSeconds: burn);
            return true;
        }

        void OnDestroy()
        {
            if (material)
                Destroy(material);
            if (mesh)
                Destroy(mesh);
        }
    }
}
