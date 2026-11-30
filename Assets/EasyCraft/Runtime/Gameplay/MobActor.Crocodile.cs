using UnityEngine;

namespace EasyCraft
{
    public sealed partial class MobActor
    {
        internal const float CrocodileWindup = .22f;
        internal const float CrocodileLungeTime = .28f;
        internal const float CrocodileAttackDuration = .9f;
        internal const float CrocodileFloatDepth = .42f;
        const float CrocodileLeash = 23f;

        Vector3 crocodileHome,
            crocodilePatrol,
            crocodileLunge;
        float nextCrocodilePatrol,
            nextCrocodileSight,
            crocodileLungeAt,
            crocodileClimbUntil;
        bool crocodileSeesTarget,
            crocodileBit;

        void MoveCrocodile(
            FusionSession session,
            Fusion.PlayerRef target,
            Vector3 nearby,
            float now,
            float dt
        )
        {
            if (dt <= 0)
                return;
            dt = Mathf.Min(dt, .07f);
            Vector3 feet = transform.position;
            bool swimming = TryCrocodileWater(feet, out float surface);
            Vector3 motion = Vector3.zero;
            bool lunging = false,
                canClimb = false,
                diving = false;

            if (Health > 0 && !stun.Active)
            {
                if (now < attackUntil)
                {
                    lunging =
                        now >= crocodileLungeAt && now < crocodileLungeAt + CrocodileLungeTime;
                    if (lunging)
                        motion = crocodileLunge * Definition.lungeSpeed;
                }
                else
                {
                    Vector3 aim = CrocodileAim(session, target, nearby, feet.y + .38f);
                    Vector3 toTarget = aim - (feet + Vector3.up * .38f);
                    bool inRange =
                        toTarget.sqrMagnitude
                            <= Definition.detectionRange * Definition.detectionRange
                        && Flat(crocodileHome - feet).sqrMagnitude
                            < CrocodileLeash * CrocodileLeash;
                    if (now >= nextCrocodileSight)
                    {
                        crocodileSeesTarget =
                            inRange
                            && game.Arrows.ClearAttackPath(
                                feet + Vector3.up * .55f,
                                aim + Vector3.up * .27f
                            );
                        nextCrocodileSight = now + .14f;
                    }
                    if (inRange && crocodileSeesTarget)
                    {
                        Vector3 heading = Flat(toTarget);
                        if (
                            now >= nextAttack
                            && toTarget.sqrMagnitude
                                <= Definition.lungeRange * Definition.lungeRange
                            && (swimming || Mathf.Abs(toTarget.y) <= 1.25f)
                            && game.Arrows.ClearAttackPath(feet + Vector3.up * .38f, aim)
                        )
                        {
                            if (heading.sqrMagnitude > .0001f)
                                transform.rotation = Quaternion.LookRotation(heading);
                            crocodileLunge = transform.forward;
                            if (swimming && toTarget.sqrMagnitude > .0001f)
                                crocodileLunge = toTarget.normalized;
                            else
                            {
                                crocodileLunge.y = Mathf.Clamp(
                                    toTarget.y / Mathf.Max(.8f, heading.magnitude),
                                    -.32f,
                                    .34f
                                );
                                crocodileLunge.Normalize();
                            }
                            crocodileLungeAt = now + CrocodileWindup;
                            crocodileBit = false;
                            StartMobAttack(session, now);
                        }
                        else
                        {
                            if (heading.sqrMagnitude > .60f * .60f)
                            {
                                motion = Vector3.ClampMagnitude(
                                    heading / dt,
                                    Definition.speed * (swimming ? 1f : .88f)
                                );
                                canClimb = true;
                            }
                            if (swimming && toTarget.y < -.18f)
                            {
                                motion.y = Mathf.Max(-Definition.speed, toTarget.y * 4f);
                                diving = true;
                            }
                        }
                    }
                    else
                    {
                        Vector3 heading = CrocodilePatrol(feet, swimming, now);
                        motion = Vector3.ClampMagnitude(heading / dt, Definition.speed * .29f);
                        canClimb = !swimming;
                    }
                }
            }

            Vector3 horizontal = Flat(motion);
            if (!lunging && horizontal.sqrMagnitude > .001f)
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation,
                    Quaternion.LookRotation(horizontal),
                    620f * dt
                );
            var step = Flat(motion + knockback) * dt;
            knockback *= Mathf.Exp(-10 * dt);
            if (knockback.sqrMagnitude < .01f)
                knockback = Vector3.zero;
            if (!WorldBounds.Fits(feet + step, controller.radius) || !world.IsLoaded(feet + step))
                step = Vector3.zero;

            if (swimming && now >= crocodileClimbUntil)
                verticalSpeed =
                    lunging || diving
                        ? motion.y
                        : Mathf.Clamp((surface - CrocodileFloatDepth - feet.y) * 9f, -3.8f, 3.8f);
            else
            {
                if (controller.isGrounded && verticalSpeed < 0)
                    verticalSpeed = -2;
                if (lunging)
                    verticalSpeed = Mathf.Max(verticalSpeed, motion.y);
                verticalSpeed = Mathf.Max(-22, verticalSpeed - world.Content.Settings.gravity * dt);
            }

            var contacts = controller.Move(step + Vector3.up * (verticalSpeed * dt));
            if ((contacts & CollisionFlags.Above) != 0 && verticalSpeed > 0)
                verticalSpeed = 0;
            if (
                canClimb
                && now >= crocodileClimbUntil
                && (contacts & CollisionFlags.Sides) != 0
                && (swimming || controller.isGrounded)
                && horizontal.sqrMagnitude > .01f
                && navigation
            )
            {
                var lip = Vector3Int.FloorToInt(transform.position + horizontal.normalized * .65f);
                lip.y = Mathf.FloorToInt(transform.position.y + .08f) + 1;
                if (navigation.Stand(lip, Definition.height, Definition.width))
                {
                    verticalSpeed = Mathf.Sqrt(2 * world.Content.Settings.gravity * 1.18f);
                    crocodileClimbUntil = now + .37f;
                }
            }

            if (lunging && !crocodileBit)
            {
                var mouth = transform.position + Vector3.up * .38f + transform.forward * .28f;
                var direction = crocodileLunge;
                if (swimming)
                {
                    var aim = (CrocodileAim(session, target, nearby, mouth.y) - mouth).normalized;
                    if (Vector3.Dot(aim, crocodileLunge) > .5f)
                        direction = aim;
                }
                crocodileBit = game.Arrows.StrikeMob(
                    this,
                    mouth,
                    mouth + direction * Definition.attackRange,
                    session
                );
            }
        }

        Vector3 CrocodileAim(
            FusionSession session,
            Fusion.PlayerRef target,
            Vector3 nearby,
            float mouthHeight
        )
        {
            if (
                merchantOpponent
                && merchantOpponent.Health > 0
                && !merchantOpponent.MerchantLeaving
                && (merchantOpponent.transform.position - transform.position).sqrMagnitude
                    < Definition.detectionRange * Definition.detectionRange
            )
                return merchantOpponent.transform.position + Vector3.up * .65f;

            bool sitting = player.SittingPose;
            var mount = session ? session.MobTargetMount(target, out sitting) : player.RidingHorse;
            if (mount)
            {
                nearby = mount.RiderPosition;
                if (mouthHeight < nearby.y + .22f)
                    return mount.transform.position + Vector3.up * .62f;
            }
            nearby.y = Mathf.Clamp(
                mouthHeight,
                nearby.y + .32f,
                nearby.y + (sitting ? .96f : 1.42f)
            );
            return nearby;
        }

        Vector3 CrocodilePatrol(Vector3 feet, bool swimming, float now)
        {
            var home = Flat(crocodileHome - feet);
            if (!swimming || home.sqrMagnitude > 9 * 9)
            {
                nextCrocodilePatrol = 0;
                return home;
            }
            if (now >= nextCrocodilePatrol)
            {
                nextCrocodilePatrol = now + Random.Range(2.5f, 4.5f);
                crocodilePatrol = feet;
                for (int i = 0; i < 5; i++)
                {
                    Vector2 offset = Random.insideUnitCircle * 6;
                    var candidate =
                        crocodileHome + new Vector3(offset.x, feet.y - crocodileHome.y, offset.y);
                    if (
                        !world.IsLoaded(candidate)
                        || !TryCrocodileWater(candidate, out _)
                        || !game.Arrows.ClearAttackPath(
                            feet + Vector3.up * .24f,
                            candidate + Vector3.up * .24f
                        )
                    )
                        continue;
                    crocodilePatrol = candidate;
                    break;
                }
            }
            var direction = Flat(crocodilePatrol - feet);
            if (direction.sqrMagnitude < .16f)
                return Vector3.zero;
            if (TryCrocodileWater(feet + direction.normalized * .5f, out _))
                return direction;
            nextCrocodilePatrol = 0;
            return Vector3.zero;
        }

        bool TryCrocodileWater(Vector3 feet, out float surface)
        {
            if (
                !FluidService.ContainsWater(
                    world,
                    feet + Vector3.up * .10f,
                    out var cell,
                    out surface
                )
            )
                return false;
            // Most swimmers only sample the top block. Allow a dive during the lunge to rise again.
            for (int i = 0; i < 3; i++)
            {
                cell += Vector3Int.up;
                var block = world.Content.Block(world.Sample(cell));
                if (!FluidService.IsWater(block))
                    break;
                surface = cell.y + FluidService.Height(world, cell, block);
            }
            return true;
        }

        static Vector3 Flat(Vector3 value) => new Vector3(value.x, 0, value.z);
    }
}
