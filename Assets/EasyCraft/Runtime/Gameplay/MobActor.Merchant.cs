using UnityEngine;

namespace EasyCraft
{
    public sealed partial class MobActor
    {
        MobActor merchantOpponent,
            strikeCreature;
        float nextThreatCheck,
            merchantLeavesAt;
        Vector3 merchantExit;
        internal bool MerchantLeaving { get; private set; }

        internal void LeaveMerchant(Vector3 exit)
        {
            MerchantLeaving = true;
            merchantLeavesAt = Time.unscaledTime + 9;
            merchantExit = exit;
            ClearMerchantMovement();
        }

        internal void StayMerchant()
        {
            if (!MerchantLeaving)
                return;
            MerchantLeaving = false;
            ClearMerchantMovement();
        }

        internal void ArriveMerchant(Vector3 point)
        {
            controller.enabled = false;
            transform.position = point;
            controller.enabled = true;
            MerchantLeaving = false;
            verticalSpeed = 0;
            knockback = Vector3.zero;
            ClearMerchantMovement();
        }

        internal void NetworkMerchantLeaving(bool leaving)
        {
            if (leaving && !MerchantLeaving)
                merchantLeavesAt = Time.unscaledTime + 9;
            MerchantLeaving = leaving;
        }

        void ClearMerchantMovement()
        {
            path.Clear();
            navigation.Cancel(this);
            nextDecision = nextThreatCheck = 0;
            merchantOpponent = strikeCreature = null;
            strikeAt = attackUntil = 0;
        }

        void UpdateMerchantBehavior(FusionSession session, Vector3 companion)
        {
            if (MerchantLeaving)
            {
                if ((merchantExit - transform.position).sqrMagnitude < .6f)
                {
                    Destroy(gameObject);
                    return;
                }
                NavigateNear(merchantExit);
                return;
            }

            if (Time.time >= nextThreatCheck && Time.time >= attackUntil)
            {
                nextThreatCheck = Time.time + .45f;
                var threat = game.Spawner.MerchantThreat(
                    transform.position,
                    companion,
                    Definition.detectionRange
                );
                if (merchantOpponent != threat)
                    nextDecision = 0;
                merchantOpponent = threat;
            }
            if (merchantOpponent && merchantOpponent.Health > 0)
                PursueCreature(session, merchantOpponent);
            else
                FollowMerchant(companion);
        }

        void FollowMerchant(Vector3 target)
        {
            var delta = target - transform.position;
            float vertical = Mathf.Abs(delta.y);
            delta.y = 0;
            if (
                delta.sqrMagnitude <= 2.5f * 2.5f
                && vertical < 1.4f
                && game.Arrows.ClearAttackPath(
                    transform.position + Vector3.up * .9f,
                    target + Vector3.up * .9f
                )
            )
            {
                path.Clear();
                navigation.Cancel(this);
                if (delta.sqrMagnitude > .04f)
                    transform.rotation = Quaternion.Slerp(
                        transform.rotation,
                        Quaternion.LookRotation(delta),
                        Time.deltaTime * 7
                    );
                return;
            }
            NavigateNear(target);
        }

        void NavigateNear(Vector3 position)
        {
            if (Time.time < nextDecision)
                return;
            nextDecision = Time.time + Definition.repathSeconds;
            var cell = Vector3Int.FloorToInt(position + Vector3.up * .05f);
            if (navigation.FindStand(cell.x, cell.z, cell.y, Definition, out var goal))
                NavigateTo(goal);
        }

        internal void RetaliateAgainstMerchant(MobActor merchant)
        {
            if (Definition.IsHostile && Health > 0)
                merchantOpponent = merchant;
        }

        bool FightBackAgainstMerchant(FusionSession session)
        {
            if (
                !merchantOpponent
                || merchantOpponent.Health <= 0
                || merchantOpponent.MerchantLeaving
                || (merchantOpponent.transform.position - transform.position).sqrMagnitude
                    > Definition.detectionRange * Definition.detectionRange
            )
                return false;
            if (!ReturnToCamp(merchantOpponent.transform.position))
                PursueCreature(session, merchantOpponent);
            return true;
        }

        void StartMobAttack(FusionSession session, float now)
        {
            nextAttack = now + Definition.attackCooldown;
            attackUntil = now + AttackDuration;
            strikeAt = now + (IsOrcArcher ? AttackDuration * .5f : AttackWindup);
            NetworkAttack();
            if (session)
                session.BroadcastMobAttack(this);
        }

        void PursueCreature(FusionSession session, MobActor target)
        {
            float now = Time.time;
            var aim = target.transform.position + Vector3.up * (target.Definition.height * .52f);
            if (strikeAt > 0 && now >= strikeAt)
            {
                strikeAt = 0;
                if (strikeCreature == target && CanAttack(aim))
                {
                    if (Definition.ranged)
                        game.Arrows.FireMob(this, aim);
                    else
                        game.Arrows.StrikeMob(this, AttackOrigin, aim, session);
                }
            }
            if (now < attackUntil || Slamming)
                return;
            if (!CanAttack(aim))
            {
                NavigateNear(target.transform.position);
                return;
            }
            path.Clear();
            navigation.Cancel(this);
            var direction = target.transform.position - transform.position;
            direction.y = 0;
            if (direction.sqrMagnitude > .001f)
                transform.rotation = Quaternion.LookRotation(direction);
            if (now < nextAttack)
                return;
            strikeCreature = target;
            StartMobAttack(session, now);
        }
    }
}
