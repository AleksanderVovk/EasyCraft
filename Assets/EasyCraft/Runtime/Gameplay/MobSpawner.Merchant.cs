using UnityEngine;

namespace EasyCraft
{
    public sealed partial class MobSpawner
    {
        const double VisitInterval = 2,
            VisitLength = .5;
        internal const float MerchantFollowRange = 30;
        static readonly int[] MerchantRadii = { 18, 14, 10, 7, 4, 2 };
        static readonly int[] MerchantExitRadii = { 22, 16, 12, 8 };
        MobActor visitingMerchant;
        double merchantEpoch,
            nextVisitDay = 1,
            visitEndsDay;
        float nextMerchantCheck;

        double MerchantDay =>
            (Time.unscaledTimeAsDouble - merchantEpoch) / World.Content.Settings.dayCycleSeconds;

        internal void RestoreMerchant(SaveData data)
        {
            merchantEpoch = Time.unscaledTimeAsDouble;
            if (data == null)
                return;
            if (data.merchantNextDay >= 0)
                nextVisitDay = Mathf.Clamp(data.merchantNextDay, 0, (float)VisitInterval);
            if (data.merchantStay > 0)
                visitEndsDay = Mathf.Min(data.merchantStay, (float)VisitLength);
        }

        internal void SaveMerchant(SaveData data)
        {
            double now = MerchantDay;
            data.merchantNextDay = (float)System.Math.Max(0, nextVisitDay - now);
            data.merchantStay = (float)System.Math.Max(0, visitEndsDay - now);
        }

        void AdoptMerchant(MobActor actor)
        {
            visitingMerchant = actor;
            if (!actor.RemoteControlled && !actor.MerchantLeaving && visitEndsDay <= MerchantDay)
            {
                visitEndsDay = MerchantDay + VisitLength;
                nextVisitDay = MerchantDay + VisitInterval;
            }
        }

        bool TryMerchantDefinition(out MobDefinition definition)
        {
            definition = null;
            return World.Content.MerchantEnabled
                && World.Content.Trades.Length > 0
                && World.Content.Mobs.TryGetValue("wandering_merchant", out definition);
        }

        internal bool CallMerchant(Vector3 origin)
        {
            if (!TryMerchantDefinition(out var definition) || !PlaceMerchant(definition, origin))
                return false;
            double now = MerchantDay;
            visitEndsDay = now + VisitLength;
            nextVisitDay = now + VisitInterval;
            return true;
        }

        void UpdateMerchant(FusionSession session)
        {
            if (Time.unscaledTime < nextMerchantCheck || !TryMerchantDefinition(out var definition))
                return;
            nextMerchantCheck = Time.unscaledTime + 1;
            double now = MerchantDay;
            if (visitingMerchant)
            {
                if (visitingMerchant.MerchantLeaving)
                    return;
                if (visitingMerchant.Health <= 0)
                {
                    visitEndsDay = 0;
                    return;
                }
                var origin = session
                    ? session.ClosestPlayer(visitingMerchant.transform.position, out _)
                    : Player.transform.position;
                if (now >= visitEndsDay)
                {
                    visitEndsDay = 0;
                    var exit = FindApproach(definition, origin, MerchantExitRadii, out var point)
                        ? point
                        : visitingMerchant.transform.position;
                    visitingMerchant.LeaveMerchant(exit);
                }
                else if (
                    !World.IsLoaded(visitingMerchant.transform.position)
                    || HorizontalDistanceSquared(origin, visitingMerchant.transform.position)
                        > MerchantFollowRange * MerchantFollowRange
                )
                {
                    if (FindApproach(definition, origin, MerchantRadii, out var point))
                        visitingMerchant.ArriveMerchant(point);
                }
                return;
            }

            bool restoring = now < visitEndsDay;
            if (!restoring && now < nextVisitDay)
                return;
            double remaining = visitEndsDay;
            bool placed = PlaceMerchant(definition, Player.transform.position);
            if (!placed && session)
                foreach (var position in session.CampViewers())
                    if (PlaceMerchant(definition, position))
                    {
                        placed = true;
                        break;
                    }
            if (!placed)
                return;
            visitEndsDay = restoring ? remaining : now + VisitLength;
            if (!restoring)
                nextVisitDay = now + VisitInterval;
        }

        bool PlaceMerchant(MobDefinition definition, Vector3 origin)
        {
            if (
                visitingMerchant
                && visitingMerchant.Health > 0
                && (visitingMerchant.transform.position - origin).sqrMagnitude <= 6 * 6
            )
            {
                visitingMerchant.StayMerchant();
                return true;
            }
            if (!FindApproach(definition, origin, MerchantRadii, out var point))
                return false;
            if (visitingMerchant && visitingMerchant.Health > 0)
                visitingMerchant.ArriveMerchant(point);
            else
                Spawn(definition, point);
            return true;
        }

        internal MobActor MerchantThreat(Vector3 position, Vector3 protectedPlayer, float range)
        {
            MobActor best = null;
            float distance = range * range;
            foreach (var mob in mobs)
            {
                if (
                    !mob
                    || !mob.Definition.IsHostile
                    || mob.Health <= 0
                    || HorizontalDistanceSquared(mob.transform.position, protectedPlayer)
                        > MerchantFollowRange * MerchantFollowRange
                )
                    continue;
                float candidate = (mob.transform.position - position).sqrMagnitude;
                if (candidate >= distance)
                    continue;
                distance = candidate;
                best = mob;
            }
            return best;
        }

        static float HorizontalDistanceSquared(Vector3 a, Vector3 b)
        {
            var delta = a - b;
            return delta.x * delta.x + delta.z * delta.z;
        }
    }
}
