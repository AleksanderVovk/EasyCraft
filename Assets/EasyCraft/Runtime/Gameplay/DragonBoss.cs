using System;
using System.Collections.Generic;
using Fusion;
using UnityEngine;
using UnityEngine.Rendering;

namespace EasyCraft
{
    /// <summary>Bounded attack pools: nine rocks, twenty-four burning surfaces and eighteen flame segments.</summary>
    public sealed class DragonBoss : MonoBehaviour
    {
        internal const int MaxRocks = 9,
            MaxFires = 24;

        sealed class Rock
        {
            internal Vector3 Point;
            internal float Elapsed;
            internal GameObject View,
                Marker;
            internal bool Active;
        }

        sealed class Fire
        {
            internal Vector3 Point;
            internal float Remaining;
            internal GameObject View;
        }

        readonly Rock[] rocks = new Rock[MaxRocks];
        readonly Fire[] fires = new Fire[MaxFires];
        readonly ParticleSystem[] breath = new ParticleSystem[3];
        Material breathMaterial;
        readonly Collider[] overlaps = new Collider[96];
        readonly RaycastHit[] rayHits = new RaycastHit[32];
        readonly HashSet<Component> victims = new HashSet<Component>();
        readonly HashSet<Component> attackVictims = new HashSet<Component>();
        readonly Dictionary<Component, float> damageAt = new Dictionary<Component, float>();
        MobActor actor;
        EasyCraftGame game;
        VoxelWorld world;
        DragonVisual visual;
        DragonSettings settings;
        Mesh rockMesh,
            markerMesh;
        Material rockMaterial,
            markerMaterial;
        int phase,
            sequence,
            lastAttack,
            attackCycle;
        float elapsed,
            cooldown = 2,
            traceTimer,
            hazardTimer,
            lockedYaw;
        bool reverse,
            impacted;
        Vector3 attackPoint;
        int breathHead = 1;
        readonly Vector3[] breathDirections = new Vector3[3];

        internal Vector3 BreathDirection(int head) =>
            breathDirections[head].sqrMagnitude > .01f ? breathDirections[head] : transform.forward;

        internal int BreathHead => breathHead;
        internal Vector3 BreathTarget => attackPoint;
        internal int Phase => phase;
        internal float Progress => phase == 0 ? 0 : Mathf.Clamp01(elapsed / Duration(phase));
        internal float Motion { get; private set; }
        internal float BreathYaw =>
            lockedYaw
            + Mathf.Lerp(
                reverse ? 55 : -55,
                reverse ? -55 : 55,
                Mathf.InverseLerp(
                    settings.flameWindup,
                    settings.flameWindup + settings.flameSeconds,
                    elapsed
                )
            );

        internal float Duration(int type) =>
            type == 1 ? settings.flameWindup + settings.flameSeconds
            : type == 2 ? 1.3f
            : type == 3 ? 2.15f
            : 1.3f;

        internal void Initialize(MobActor actor, EasyCraftGame game, DragonVisual visual)
        {
            this.actor = actor;
            this.game = game;
            this.visual = visual;
            world = game.World;
            settings = world.Content.Dragon;
            visual.Bind(this);
            for (int i = 0; i < MaxRocks; i++)
                rocks[i] = new Rock();
            for (int i = 0; i < MaxFires; i++)
                fires[i] = new Fire();
        }

        internal void Tick(FusionSession session, PlayerRef target, Vector3 position, float dt)
        {
            if (actor.Health <= 0)
            {
                ClearHazards();
                return;
            }
            TickHazards(session, dt, true);
            if (actor.StunRemaining > 0)
            {
                CancelAttack();
                Motion = 0;
                return;
            }
            if (phase != 0)
            {
                if (phase == 1)
                    TrackBreath(position + Vector3.up * 1.1f, dt);
                AdvanceAttack(session, dt, true);
                return;
            }
            cooldown -= dt;
            bool inArena = world.Generator.InDragonArena(position, 4);
            var home = (Vector3)world.Generator.DragonHome + new Vector3(.5f, .06f, 7.5f);
            var delta = (inArena ? position : home) - transform.position;
            delta.y = 0;
            float distance = delta.magnitude;
            Motion = inArena && distance > 7 || !inArena && distance > 1 ? 1 : 0;
            if (distance > .1f)
            {
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation,
                    Quaternion.LookRotation(delta),
                    dt * 65
                );
                if (Motion > 0)
                {
                    var motion = delta.normalized * (actor.Definition.speed * dt);
                    var controller = GetComponent<CharacterController>();
                    if (controller.enabled)
                        controller.Move(motion + Vector3.down * 2 * dt);
                }
            }
            if (
                inArena
                && distance < 28
                && cooldown <= 0
                && game.Arrows.ClearAttackPath(
                    transform.position + Vector3.up * 3,
                    position + Vector3.up
                )
            )
            {
                // Cycling the three special attacks guarantees variety; close targets also invite a bite.
                int type =
                    distance < 6.2f && lastAttack != 4 && UnityEngine.Random.value < .55f
                        ? 4
                        : 1 + (attackCycle++ % 3);
                StartAttack(type, position);
            }
        }

        internal void TickRemote(float dt)
        {
            if (actor.Health <= 0)
            {
                ClearHazards();
                return;
            }
            TickHazards(null, dt, false);
            if (phase != 0)
                AdvanceAttack(null, dt, false);
        }

        internal void StartAttack(int type, Vector3 target)
        {
            phase = type;
            lastAttack = type;
            elapsed = traceTimer = 0;
            sequence++;
            impacted = false;
            Motion = 0;
            attackVictims.Clear();
            attackPoint = target;
            var delta = target - transform.position;
            delta.y = 0;
            lockedYaw =
                delta.sqrMagnitude > .1f
                    ? Quaternion.LookRotation(delta).eulerAngles.y
                    : transform.eulerAngles.y;
            if (type != 3)
                transform.rotation = Quaternion.Euler(0, lockedYaw, 0);
            if (type == 1)
                for (int head = 0; head < 3; head++)
                    breathDirections[head] =
                        Quaternion.Euler(10, lockedYaw + (head - 1) * 24, 0) * Vector3.forward;
            reverse = UnityEngine.Random.value < .5f;
            game.Audio?.Play(
                type == 1 ? "dragon_breath"
                    : type == 3 ? "dragon_tail"
                    : "dragon_roar",
                transform.position
            );
        }

        internal void TrackBreath(Vector3 target, float dt)
        {
            attackPoint = target;
            var horizontal = target - transform.position;
            horizontal.y = 0;
            if (horizontal.sqrMagnitude > .01f)
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation,
                    Quaternion.LookRotation(horizontal),
                    settings.breathBodyTurnSpeed * dt
                );
            float best = (visual.Mouth(breathHead) - target).magnitude;
            int selected = breathHead;
            for (int head = 0; head < 3; head++)
            {
                float distance = (visual.Mouth(head) - target).magnitude;
                if (distance + .65f < best)
                {
                    best = distance;
                    selected = head;
                }
            }
            breathHead = selected;
            for (int head = 0; head < 3; head++)
            {
                var desired =
                    head == breathHead
                        ? (target - visual.Mouth(head)).normalized
                        : Quaternion.Euler(
                            12,
                            lockedYaw + (head - 1) * 26 + Mathf.Sin(elapsed * .85f + head) * 18,
                            0
                        ) * Vector3.forward;
                float speed =
                    head == breathHead ? settings.breathTurnSpeed : settings.sideBreathTurnSpeed;
                breathDirections[head] = Vector3
                    .RotateTowards(BreathDirection(head), desired, speed * Mathf.Deg2Rad * dt, 0)
                    .normalized;
            }
        }

        void AdvanceAttack(FusionSession session, float dt, bool authority)
        {
            elapsed += dt;
            if (phase == 1)
            {
                bool active = elapsed >= settings.flameWindup && elapsed < Duration(phase);
                if (active)
                {
                    traceTimer -= dt;
                    if (traceTimer <= 0)
                    {
                        traceTimer = .14f;
                        TraceBreath(session, authority);
                    }
                }
                else
                    SetBreathVisible(false);
            }
            if (phase == 2 && !impacted && elapsed >= .82f)
            {
                impacted = true;
                game.Audio?.Play("dragon_stomp", transform.position);
                game.BlockEffects?.GroundImpact(transform.position, 5);
                if (authority)
                    PrepareRocks(attackPoint);
            }
            if (phase == 3 && Progress > .3f && Progress < .85f && authority)
                DamageSphere(
                    transform.position + Vector3.up,
                    7.5f,
                    settings.tailDamage,
                    0,
                    session,
                    true,
                    0,
                    true
                );
            if (phase == 4 && !impacted && elapsed >= .72f)
            {
                impacted = true;
                if (authority)
                    DamageSphere(
                        transform.position + transform.forward * 4 + Vector3.up * 1.4f,
                        2.3f,
                        settings.biteDamage,
                        0,
                        session,
                        true
                    );
                game.Audio?.Play("dragon_bite", transform.position + transform.forward * 4);
            }
            if (elapsed >= Duration(phase))
            {
                phase = 0;
                elapsed = 0;
                cooldown = settings.attackCooldown;
                SetBreathVisible(false);
                attackVictims.Clear();
            }
        }

        void TraceBreath(FusionSession session, bool authority)
        {
            for (int head = 0; head < 3; head++)
            {
                var origin = visual.Mouth(head);
                var direction = BreathDirection(head);
                if (direction.sqrMagnitude < .01f)
                    direction = transform.forward;
                var end = origin + direction * settings.flameRange;
                int count = Physics.RaycastNonAlloc(
                    origin,
                    direction,
                    rayHits,
                    settings.flameRange,
                    ~((1 << 31) | AnimalModel.HitboxMask),
                    QueryTriggerInteraction.Ignore
                );
                float nearest = settings.flameRange;
                bool contact = false;
                Vector3 normal = Vector3.up;
                for (int i = 0; i < count; i++)
                {
                    var hit = rayHits[i];
                    if (hit.collider is CharacterController || hit.distance >= nearest)
                        continue;
                    nearest = hit.distance;
                    end = hit.point;
                    normal = hit.normal;
                    contact = true;
                }
                if (authority)
                {
                    DamageCapsule(origin, end, .75f, settings.flameDamage, 5, session, false, .7f);
                    if (contact)
                        IgniteSurface(end + normal * .065f);
                }
                var particles = breath[head];
                if (!particles)
                {
                    particles = CreateBreathParticles();
                    breath[head] = particles;
                }
                particles.transform.position = origin;
                particles.transform.rotation = Quaternion.LookRotation(direction);
                var main = particles.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(
                    Mathf.Clamp(nearest / 24, .04f, .95f) * .85f,
                    Mathf.Clamp(nearest / 24, .04f, .95f)
                );
                if (!particles.isEmitting)
                    particles.Play();
            }
        }

        ParticleSystem CreateBreathParticles()
        {
            var go = new GameObject("Dragon flamethrower particles");
            go.transform.SetParent(world.transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 6;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 96;
            main.gravityModifier = -.09f;
            main.startSpeed = 24;
            main.startSize = new ParticleSystem.MinMaxCurve(.32f, .58f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 90;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 4;
            shape.radius = .12f;
            var colors = ps.colorOverLifetime;
            colors.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1, .96f, .55f), 0),
                    new GradientColorKey(new Color(1, .52f, .08f), .3f),
                    new GradientColorKey(new Color(.65f, .14f, .025f), .7f),
                    new GradientColorKey(new Color(.16f, .12f, .1f), 1),
                },
                new[]
                {
                    new GradientAlphaKey(0, 0),
                    new GradientAlphaKey(.9f, .08f),
                    new GradientAlphaKey(.8f, .65f),
                    new GradientAlphaKey(0, 1),
                }
            );
            colors.color = gradient;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(
                1,
                new AnimationCurve(
                    new Keyframe(0, .5f),
                    new Keyframe(.35f, 1.6f),
                    new Keyframe(1, 2.8f)
                )
            );
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            if (!breathMaterial)
                breathMaterial = new Material(Resources.Load<Shader>("DragonFlame"));
            renderer.sharedMaterial = breathMaterial;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.maxParticleSize = .25f;
            return ps;
        }

        GameObject NewFire(string name)
        {
            var result = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            result.transform.SetParent(world.transform, false);
            result.GetComponent<MeshFilter>().sharedMesh = world.FlameMesh;
            var renderer = result.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = world.BlockMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return result;
        }

        void IgniteSurface(Vector3 point)
        {
            int free = -1;
            float shortest = float.MaxValue;
            int oldest = 0;
            for (int i = 0; i < MaxFires; i++)
            {
                if (fires[i].Remaining > 0 && (fires[i].Point - point).sqrMagnitude < 1.8f)
                {
                    fires[i].Remaining = settings.fireSeconds;
                    return;
                }
                if (fires[i].Remaining <= 0 && free < 0)
                    free = i;
                if (fires[i].Remaining < shortest)
                {
                    shortest = fires[i].Remaining;
                    oldest = i;
                }
            }
            var fire = fires[free >= 0 ? free : oldest];
            fire.Point = point;
            fire.Remaining = settings.fireSeconds;
            if (!fire.View)
                fire.View = NewFire("Burning dungeon surface");
            fire.View.transform.position = point;
            fire.View.transform.rotation = Quaternion.identity;
            fire.View.transform.localScale = new Vector3(1.25f, 1.7f, 1.25f);
            fire.View.SetActive(true);
        }

        internal void PrepareRocks(Vector3 target)
        {
            int count = UnityEngine.Random.Range(settings.rockMin, settings.rockMax + 1);
            for (int i = 0; i < count; i++)
            {
                var offset = i == 0 ? Vector2.zero : UnityEngine.Random.insideUnitCircle * 9;
                var point = target + new Vector3(offset.x, 0, offset.y);
                var home = world.Generator.DragonHome;
                point.x = Mathf.Clamp(point.x, home.x - 20, home.x + 20);
                point.z = Mathf.Clamp(point.z, home.z - 22, home.z + 22);
                point.y = home.y + .055f;
                // Query from inside the chamber, so the roof itself is never mistaken for the arena floor.
                if (
                    Physics.Raycast(
                        new Vector3(
                            point.x,
                            Mathf.Clamp(target.y + 4, home.y + 2, home.y + 8),
                            point.z
                        ),
                        Vector3.down,
                        out var hit,
                        16,
                        ~((1 << 31) | AnimalModel.HitboxMask),
                        QueryTriggerInteraction.Ignore
                    ) && !(hit.collider is CharacterController)
                )
                    point.y = hit.point.y + .055f;
                var rock = rocks[i];
                rock.Point = point;
                rock.Elapsed = -i * .12f;
                rock.Active = true;
                EnsureRock(rock);
                PoseRock(rock);
            }
        }

        void EnsureRock(Rock rock)
        {
            if (!rockMesh)
            {
                var b = new DragonVisual.Builder();
                b.Box(Vector3.zero, new Vector3(1.45f, 1.5f, 1.3f), new Color32(91, 80, 94, 255));
                b.Box(
                    new Vector3(.12f, .52f, -.16f),
                    new Vector3(.95f, .62f, .9f),
                    new Color32(116, 100, 117, 255),
                    0,
                    Quaternion.Euler(12, 24, 6)
                );
                rockMesh = b.Finish("Phantom cave boulder");
                rockMesh.boneWeights = Array.Empty<BoneWeight>();
                rockMaterial = new Material(Resources.Load<Shader>("Animal"));
                var vertices = new List<Vector3>();
                var triangles = new List<int>();
                for (int i = 0; i < 32; i++)
                {
                    float a = i * Mathf.PI / 16,
                        bAngle = (i + 1) * Mathf.PI / 16;
                    int start = vertices.Count;
                    vertices.Add(new Vector3(Mathf.Cos(a) * 1.52f, 0, Mathf.Sin(a) * 1.52f));
                    vertices.Add(new Vector3(Mathf.Cos(a) * 1.25f, 0, Mathf.Sin(a) * 1.25f));
                    vertices.Add(
                        new Vector3(Mathf.Cos(bAngle) * 1.52f, 0, Mathf.Sin(bAngle) * 1.52f)
                    );
                    vertices.Add(
                        new Vector3(Mathf.Cos(bAngle) * 1.25f, 0, Mathf.Sin(bAngle) * 1.25f)
                    );
                    triangles.AddRange(
                        new[] { start, start + 1, start + 2, start + 2, start + 1, start + 3 }
                    );
                }
                markerMesh = new Mesh { name = "Rockfall warning ring" };
                markerMesh.SetVertices(vertices);
                markerMesh.SetTriangles(triangles, 0);
                markerMesh.RecalculateNormals();
                markerMaterial = new Material(Resources.Load<Shader>("Selection"));
                markerMaterial.color = new Color(1, .08f, .04f, .95f);
            }
            GameObject Make(string name, Mesh mesh, Material material)
            {
                var view = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                view.transform.SetParent(world.transform, false);
                view.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = view.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                return view;
            }
            if (!rock.View)
                rock.View = Make("Phantom falling rock", rockMesh, rockMaterial);
            if (!rock.Marker)
                rock.Marker = Make("Red rockfall warning", markerMesh, markerMaterial);
        }

        void PoseRock(Rock rock)
        {
            float falling = Mathf.Clamp01(
                (rock.Elapsed - settings.rockWarningSeconds) / settings.rockFallSeconds
            );
            rock.Marker.SetActive(rock.Active);
            rock.Marker.transform.position = rock.Point;
            rock.Marker.transform.localScale =
                Vector3.one * (.94f + .06f * Mathf.Sin(rock.Elapsed * 12));
            rock.View.SetActive(rock.Active && rock.Elapsed >= settings.rockWarningSeconds);
            float top = world.Generator.DragonHome.y + 17;
            rock.View.transform.position = new Vector3(
                rock.Point.x,
                Mathf.Lerp(top, rock.Point.y + .65f, falling * falling),
                rock.Point.z
            );
            rock.View.transform.rotation = Quaternion.Euler(
                falling * 130,
                falling * 97,
                falling * 35
            );
        }

        void TickHazards(FusionSession session, float dt, bool authority)
        {
            hazardTimer -= dt;
            bool hurt = authority && hazardTimer <= 0;
            if (hurt)
                hazardTimer = .2f;
            foreach (var fire in fires)
            {
                fire.Remaining = Mathf.Max(0, fire.Remaining - dt);
                if (fire.View)
                    fire.View.SetActive(fire.Remaining > 0);
                if (hurt && fire.Remaining > 0)
                    DamageSphere(fire.Point + Vector3.up * .5f, 1.05f, 2, 5, session, false, .8f);
            }
            foreach (var rock in rocks)
            {
                if (!rock.Active)
                    continue;
                rock.Elapsed += dt;
                PoseRock(rock);
                if (rock.Elapsed < settings.rockWarningSeconds + settings.rockFallSeconds)
                    continue;
                rock.Active = false;
                rock.View.SetActive(false);
                rock.Marker.SetActive(false);
                if (authority)
                    DamageSphere(
                        rock.Point + Vector3.up * .5f,
                        1.65f,
                        settings.rockDamage,
                        0,
                        session,
                        false,
                        .12f
                    );
                game.BlockEffects?.GroundImpact(rock.Point, 2.1f, 10, 1.8f);
                game.Audio?.Play("dragon_rock_impact", rock.Point);
            }
        }

        void DamageSphere(
            Vector3 center,
            float radius,
            float amount,
            float burn,
            FusionSession session,
            bool once,
            float interval = 0,
            bool tail = false
        ) =>
            DamageHits(
                Physics.OverlapSphereNonAlloc(
                    center,
                    radius,
                    overlaps,
                    ~0,
                    QueryTriggerInteraction.Collide
                ),
                center,
                amount,
                burn,
                session,
                once,
                interval,
                tail
            );

        void DamageCapsule(
            Vector3 start,
            Vector3 end,
            float radius,
            float amount,
            float burn,
            FusionSession session,
            bool once,
            float interval
        ) =>
            DamageHits(
                Physics.OverlapCapsuleNonAlloc(
                    start,
                    end,
                    radius,
                    overlaps,
                    ~0,
                    QueryTriggerInteraction.Collide
                ),
                start,
                amount,
                burn,
                session,
                once,
                interval,
                false
            );

        void DamageHits(
            int count,
            Vector3 source,
            float amount,
            float burn,
            FusionSession session,
            bool once,
            float interval,
            bool tail
        )
        {
            victims.Clear();
            for (int i = 0; i < count; i++)
            {
                var collider = overlaps[i];
                var mob = collider.GetComponentInParent<MobActor>();
                var local = mob ? null : collider.GetComponentInParent<PlayerController>();
                var peer = mob || local ? null : collider.GetComponentInParent<ExplorerAvatar>();
                Component victim =
                    mob ? mob
                    : local ? (Component)local
                    : peer;
                if (
                    !victim
                    || mob == actor
                    || mob && mob.Health <= 0
                    || peer && peer.Peer == default
                    || !victims.Add(victim)
                )
                    continue;
                var aim = collider.ClosestPoint(source);
                var delta = victim.transform.position - transform.position;
                if (tail)
                {
                    delta.y = 0;
                    var tailDirection =
                        Quaternion.Euler(
                            0,
                            Mathf.SmoothStep(0, 360, Mathf.InverseLerp(.3f, .85f, Progress)),
                            0
                        ) * -transform.forward;
                    if (delta.sqrMagnitude > 1 && Vector3.Angle(tailDirection, delta) > 45)
                        continue;
                }
                if (!game.Arrows.ClearAttackPath(source, aim))
                    continue;
                if (once && !attackVictims.Add(victim))
                    continue;
                if (
                    interval > 0
                    && damageAt.TryGetValue(victim, out float deadline)
                    && Time.time < deadline
                )
                    continue;
                if (interval > 0)
                    damageAt[victim] = Time.time + interval;
                if (mob)
                {
                    mob.Damage(amount, transform.position, default, true);
                    mob.Ignite(burn);
                }
                else if (local)
                {
                    local.Ignite(burn);
                    local.Damage(amount, transform.position);
                }
                else if (session)
                    session.DamagePlayer(peer.Peer, amount, transform.position, burnSeconds: burn);
            }
        }

        internal DragonAttackState Snapshot()
        {
            var rockData = new List<DragonRockState>(9);
            var fireData = new List<DragonFireState>(24);
            foreach (var rock in rocks)
                if (rock.Active)
                    rockData.Add(
                        new DragonRockState { point = rock.Point, elapsed = rock.Elapsed }
                    );
            foreach (var fire in fires)
                if (fire.Remaining > 0)
                    fireData.Add(
                        new DragonFireState { point = fire.Point, remaining = fire.Remaining }
                    );
            return new DragonAttackState
            {
                phase = phase,
                sequence = sequence,
                elapsed = elapsed,
                yaw = lockedYaw,
                head = breathHead,
                aim = attackPoint,
                directions = (Vector3[])breathDirections.Clone(),
                reverse = reverse,
                rocks = rockData.ToArray(),
                fires = fireData.ToArray(),
            };
        }

        internal void Synchronize(DragonAttackState state)
        {
            if (state == null)
                return;
            if (state.sequence != sequence && state.phase != 0)
                game.Audio?.Play(
                    state.phase == 1 ? "dragon_breath"
                        : state.phase == 3 ? "dragon_tail"
                        : "dragon_roar",
                    transform.position
                );
            phase = Mathf.Clamp(state.phase, 0, 4);
            sequence = state.sequence;
            elapsed = Mathf.Max(0, state.elapsed);
            lockedYaw = state.yaw;
            reverse = state.reverse;
            breathHead = Mathf.Clamp(state.head, 0, 2);
            attackPoint = state.aim;
            for (int head = 0; head < 3; head++)
                if (
                    state.directions != null
                    && head < state.directions.Length
                    && state.directions[head].sqrMagnitude > .01f
                )
                    breathDirections[head] = state.directions[head].normalized;
            impacted = phase == 2 && elapsed >= .82f || phase == 4 && elapsed >= .72f;
            for (int i = 0; i < MaxRocks; i++)
            {
                var rock = rocks[i];
                rock.Active = state.rocks != null && i < state.rocks.Length;
                if (rock.Active)
                {
                    rock.Point = state.rocks[i].point;
                    rock.Elapsed = state.rocks[i].elapsed;
                    EnsureRock(rock);
                    PoseRock(rock);
                }
                else
                {
                    if (rock.View)
                        rock.View.SetActive(false);
                    if (rock.Marker)
                        rock.Marker.SetActive(false);
                }
            }
            for (int i = 0; i < MaxFires; i++)
            {
                var fire = fires[i];
                fire.Remaining =
                    state.fires != null && i < state.fires.Length ? state.fires[i].remaining : 0;
                if (fire.Remaining > 0)
                {
                    fire.Point = state.fires[i].point;
                    if (!fire.View)
                        fire.View = NewFire("Network dragon fire");
                    fire.View.transform.position = fire.Point;
                    fire.View.transform.localScale = new Vector3(1.25f, 1.7f, 1.25f);
                }
                if (fire.View)
                    fire.View.SetActive(fire.Remaining > 0);
            }
            if (phase != 1)
                SetBreathVisible(false);
        }

        void SetBreathVisible(bool active)
        {
            if (!active)
                foreach (var ps in breath)
                    if (ps && ps.isEmitting)
                        ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        void CancelAttack()
        {
            phase = 0;
            elapsed = 0;
            cooldown = settings.attackCooldown;
            SetBreathVisible(false);
        }

        internal void ClearHazards()
        {
            CancelAttack();
            foreach (var rock in rocks)
            {
                rock.Active = false;
                if (rock.View)
                    rock.View.SetActive(false);
                if (rock.Marker)
                    rock.Marker.SetActive(false);
            }
            foreach (var ps in breath)
                if (ps)
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            foreach (var fire in fires)
            {
                fire.Remaining = 0;
                if (fire.View)
                    fire.View.SetActive(false);
            }
        }

        void OnDestroy()
        {
            foreach (var view in breath)
                if (view)
                    Destroy(view.gameObject);
            if (breathMaterial)
                Destroy(breathMaterial);
            foreach (var rock in rocks)
                if (rock != null)
                {
                    if (rock.View)
                        Destroy(rock.View);
                    if (rock.Marker)
                        Destroy(rock.Marker);
                }
            foreach (var fire in fires)
                if (fire != null && fire.View)
                    Destroy(fire.View);
            if (rockMesh)
                Destroy(rockMesh);
            if (markerMesh)
                Destroy(markerMesh);
            if (rockMaterial)
                Destroy(rockMaterial);
            if (markerMaterial)
                Destroy(markerMaterial);
        }
    }
}
