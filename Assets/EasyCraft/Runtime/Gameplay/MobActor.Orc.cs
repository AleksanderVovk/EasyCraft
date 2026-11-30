using Fusion;
using UnityEngine;

namespace EasyCraft
{
    public sealed partial class MobActor
    {
        const float SlamWindup = .44f;
        const float SlamRecovery = .62f;
        const float CampLeash = 26;
        float nextSlam,
            liftAt,
            slamLaunchedAt;
        bool slamAirborne;
        Vector3 slamMotion;
        internal Vector3Int? CampHome { get; set; }
        internal int PatrolId { get; set; }

        void WalkWithPatrol()
        {
            var leader = game.Spawner.PatrolLeader(PatrolId);
            if (!leader || leader == this)
            {
                Decide();
                return;
            }

            nextDecision = Time.time + Random.Range(.9f, 1.35f);
            var delta = transform.position - leader.transform.position;
            var side = leader.transform.right;
            float lane = Vector3.Dot(delta, side) < 0 ? -1 : 1;
            var position =
                leader.transform.position - leader.transform.forward * 2 + side * (lane * 1.25f);
            var offset = transform.position - position;
            if (offset.sqrMagnitude <= 1.6f * 1.6f)
            {
                path.Clear();
                navigation.Cancel(this);
                return;
            }

            var cell = Vector3Int.FloorToInt(position + Vector3.up * .05f);
            if (!navigation.FindStand(cell.x, cell.z, cell.y, Definition, out var goal))
            {
                if (delta.sqrMagnitude < 4 * 4)
                    return;
                cell = Vector3Int.FloorToInt(leader.transform.position + Vector3.up * .05f);
                if (!navigation.FindStand(cell.x, cell.z, cell.y, Definition, out goal))
                    return;
            }
            NavigateTo(goal);
        }

        bool Slamming => liftAt > 0 || slamAirborne;

        bool ReturnToCamp(Vector3 target)
        {
            if (!CampHome.HasValue)
                return false;
            var home = (Vector3)CampHome.Value + new Vector3(.5f, 1, .5f);
            if ((target - home).sqrMagnitude <= CampLeash * CampLeash)
                return false;
            if (Time.time >= nextDecision)
            {
                nextDecision = Time.time + 2;
                if ((home - transform.position).sqrMagnitude > 4)
                {
                    var cell = Vector3Int.FloorToInt(home);
                    if (navigation.FindStand(cell.x, cell.z, cell.y, Definition, out var goal))
                        NavigateTo(goal);
                }
            }
            return true;
        }

        bool TrySlam(FusionSession session, Vector3 target)
        {
            if (
                Definition.slamDamage <= 0
                || Time.time < nextSlam
                || !controller.isGrounded
                || (target - transform.position).sqrMagnitude
                    > Mathf.Pow(Definition.slamRadius + 1.6f, 2)
                || !game.Arrows.ClearAttackPath(AttackOrigin, target)
            )
                return false;

            path.Clear();
            strikeAt = 0;
            nextSlam = Time.time + Definition.slamCooldown;
            liftAt = Time.time + SlamWindup;
            NetworkSlamWindup();
            if (session)
                session.BroadcastOrcSlam(this, false);
            return true;
        }

        internal void NetworkSlamWindup()
        {
            visual.PlaySlam();
            game.Audio?.Play("orc_chief", transform.position);
        }

        void InterruptSlam()
        {
            liftAt = 0;
            slamAirborne = false;
            visual.FinishSlam();
        }

        void LaunchSlam(Vector3 target)
        {
            if (liftAt <= 0 || Time.time < liftAt)
                return;
            liftAt = 0;
            slamAirborne = true;
            slamLaunchedAt = Time.time;
            float gravity = world.Content.Settings.gravity;
            verticalSpeed = Mathf.Sqrt(2 * gravity * Definition.slamJumpHeight);
            Vector3 travel = target - transform.position;
            travel.y = 0;
            float distance = Mathf.Clamp(travel.magnitude - .75f, 0, 4.6f);
            if (distance > .01f)
                transform.rotation = Quaternion.LookRotation(travel);
            slamMotion = travel.normalized * (distance * gravity / (2 * verticalSpeed));
        }

        void ResolveSlam(FusionSession session, CollisionFlags contacts)
        {
            if (!slamAirborne)
                return;
            if ((contacts & CollisionFlags.Sides) != 0)
                slamMotion = Vector3.zero;
            if (Time.time - slamLaunchedAt > 2)
            {
                slamAirborne = false;
                visual.FinishSlam();
                return;
            }
            if ((contacts & CollisionFlags.Below) == 0 || verticalSpeed > 0)
                return;
            slamAirborne = false;
            attackUntil = Time.time + SlamRecovery;
            nextAttack = attackUntil;
            NetworkSlamImpact(transform.position);
            game.Arrows.GroundSlam(this, session);
            if (session)
                session.BroadcastOrcSlam(this, true);
        }

        internal void NetworkSlamImpact(Vector3 position)
        {
            visual.FinishSlam();
            visual.PlayAttack(.42f);
            game.Audio?.Play("orc_slam", position);
            game.BlockEffects?.GroundImpact(position, Definition.slamRadius);
        }

        void ScheduleCampReturn()
        {
            if (!CampHome.HasValue || !game.Spawner)
                return;
            game.Spawner.ScheduleOrcRespawn(CampHome.Value);
        }
    }
}
