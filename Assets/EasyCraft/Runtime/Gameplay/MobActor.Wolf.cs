using UnityEngine;

namespace EasyCraft
{
    public sealed partial class MobActor
    {
        float nextHowl;

        void UpdateWolfHowl(FusionSession session, float now)
        {
            if (
                Health <= 0
                || stun.Active
                || !game.Sky
                || !game.Sky.IsNight
                || now < nextHowl
                || now < attackUntil
            )
                return;
            if (PatrolId != 0 && game.Spawner.PatrolLeader(PatrolId) != this)
            {
                // Recheck after a leader dies without accumulating missed howls.
                nextHowl = now + 2f;
                return;
            }

            nextHowl = now + Definition.howlInterval;
            NetworkWolfHowl();
            if (session)
                session.BroadcastWolfHowl(this);
        }

        internal void NetworkWolfHowl()
        {
            if (Health <= 0)
                return;
            visual.PlayHowl();
            if ((transform.position - player.transform.position).sqrMagnitude <= 24 * 24)
                game.Audio?.Play("wolf_howl", transform.position);
        }
    }
}
