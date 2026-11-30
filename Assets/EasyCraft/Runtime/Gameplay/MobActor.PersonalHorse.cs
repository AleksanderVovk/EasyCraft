using Fusion;
using UnityEngine;

namespace EasyCraft
{
    public sealed partial class MobActor
    {
        internal bool IsPersonalHorse { get; private set; }
        internal PlayerRef HorseOwner { get; private set; }
        internal bool IsAnsweringHorseCall => callTimeLeft > 0;
        float callTimeLeft,
            escortTimeLeft = -1,
            nextCallPath;

        internal void SetPersonalOwner(PlayerRef owner)
        {
            IsPersonalHorse = true;
            HorseOwner = owner;
        }

        internal void RelocateForCall(Vector3 feet)
        {
            controller.enabled = false;
            transform.position = feet;
            controller.enabled = true;
            verticalSpeed = 0;
            knockback = Vector3.zero;
        }

        internal void FollowCall()
        {
            callTimeLeft = 24;
            escortTimeLeft = -1;
            nextCallPath = 0;
            CancelCallPath();
        }

        void EndFollowCall()
        {
            callTimeLeft = 0;
            escortTimeLeft = -1;
            CancelCallPath();
            nextDecision = Time.time + 3;
        }

        void CancelCallPath()
        {
            path.Clear();
            if (navigation)
                navigation.Cancel(this);
        }

        bool UpdatePersonalHorse(FusionSession session, float dt)
        {
            if (callTimeLeft <= 0)
                return false;
            Vector3 target = player.transform.position;
            if (session && !session.TryHorseOwnerPosition(HorseOwner, out target))
            {
                EndFollowCall();
                return true;
            }
            bool escorting = escortTimeLeft >= 0;
            if (escorting)
                escortTimeLeft -= dt;
            else
                callTimeLeft -= dt;
            if (callTimeLeft <= 0 || escorting && escortTimeLeft <= 0)
            {
                EndFollowCall();
                return true;
            }

            var delta = target - transform.position;
            if (
                delta.x * delta.x + delta.z * delta.z <= 2.35f * 2.35f
                && Mathf.Abs(delta.y) <= 1.25f
            )
            {
                if (escortTimeLeft < 0)
                    escortTimeLeft = 3;
                CancelCallPath();
                return true;
            }

            if (Time.time >= nextCallPath)
            {
                nextCallPath = Time.time + .33f;
                var cell = Vector3Int.FloorToInt(target + Vector3.up * .05f);
                if (navigation.FindStand(cell.x, cell.z, cell.y, Definition, out var goal))
                    NavigateTo(goal);
            }
            return true;
        }
    }
}
