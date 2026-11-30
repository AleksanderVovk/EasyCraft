using UnityEngine;
using UnityEngine.InputSystem;

namespace EasyCraft
{
    public sealed partial class PlayerController
    {
        MobActor ridingHorse;
        Vector3 beforeRide;
        float nextHorseCall;
        internal int PersonalHorseCallVersion { get; private set; }
        internal MobActor PersonalHorse =>
            game.Online
                ? (session ? session.LocalPersonalHorse : null)
                : game.Spawner?.FindPersonalHorse(default);

        internal void CallPersonalHorse()
        {
            if (
                !game
                || !game.IsReady
                || IsRiding
                || SettingsOpen
                || AdminMenuOpen
                || Time.unscaledTime < nextHorseCall
            )
                return;
            if (game.Online && (!session || !session.CanCallPersonalHorse))
                return;
            nextHorseCall = Time.unscaledTime + 3;
            game.Audio?.Play("horse_whistle");
            if (game.Online)
                session.RequestPersonalHorse();
            else if (!game.Spawner.CallPersonalHorse(default, transform.position))
            {
                Notify(GameText.Get("Рядом нет места для лошади"));
                return;
            }
            PersonalHorseCallVersion++;
        }

        internal bool IsRiding => ridingHorse is not null;
        internal MobActor RidingHorse => ridingHorse;
        internal bool SittingPose => IsSeated || IsRiding;

        internal bool StartRiding(MobActor horse)
        {
            if (
                !horse
                || !horse.Definition.IsMount
                || horse.Health <= 0
                || IsRiding
                || IsSeated
                || Noclip
                || MenuOpen
            )
                return false;
            CancelEating();
            beforeRide = transform.position;
            ridingHorse = horse;
            ResetFallDistance();
            controller.enabled = false;
            sittingHitbox.enabled = true;
            verticalSpeed = 0;
            hitPush = Vector3.zero;
            hitControlUntil = 0;
            miningTime = MiningProgress = 0;
            transform.position = horse.RiderPosition;
            if (!Orbiting)
                transform.rotation = horse.transform.rotation;
            return true;
        }

        internal void Dismount(bool release = true)
        {
            if (!IsRiding)
                return;
            Vector3 destination = RidingSavePosition();
            var horse = ridingHorse;
            ridingHorse = null;
            sittingHitbox.enabled = false;
            if (release)
            {
                if (game.Online)
                {
                    if (session)
                        session.LeaveMount();
                }
                else if (horse)
                    horse.ReleaseRider();
            }
            transform.position = destination;
            ResetFallDistance();
            verticalSpeed = 0;
            controller.enabled = !Noclip;
        }

        Vector3 RidingSavePosition()
        {
            if (ridingHorse)
            {
                var mount = ridingHorse.transform;
                if (
                    DismountPoint(mount.position + mount.right * 1.15f, out var side)
                    || DismountPoint(mount.position - mount.right * 1.15f, out side)
                    || DismountPoint(mount.position - mount.forward * 1.45f, out side)
                )
                    return side;
            }
            if (CanExitFlight(beforeRide))
                return beforeRide;
            return World.FindSpawn();
        }

        bool DismountPoint(Vector3 near, out Vector3 feet)
        {
            feet = default;
            if (
                !World.IsLoaded(near)
                || !Physics.Raycast(
                    near + Vector3.up * .8f,
                    Vector3.down,
                    out var hit,
                    3.8f,
                    ~(1 << 31),
                    QueryTriggerInteraction.Ignore
                )
                || hit.normal.y < .65f
                || hit.collider.GetComponentInParent<MobActor>()
            )
                return false;
            feet = hit.point + Vector3.up * .025f;
            return CanExitFlight(feet);
        }

        void UpdateRiding(bool controls)
        {
            if (controls && PlayerInput.Dismount)
            {
                Dismount();
                ThirdPerson?.ApplyCamera();
                return;
            }
            if (!controls)
            {
                outline.enabled = false;
                HasBlockTarget = false;
                TargetName = "";
            }
            Vector3 input = controls ? MovementDirection(PlayerInput.Move) : Vector3.zero;
            bool jump = controls && PlayerInput.Press(Key.Space);
            if (game.Online)
                session.DriveMount(input, jump);
            else
                ridingHorse.RideInput(input, jump);
        }

        void FollowHorse()
        {
            if (!ridingHorse)
                return;
            Vector3 position = ridingHorse.RiderPosition;
            var delta = position - transform.position;
            PlanarSpeed =
                new Vector2(delta.x, delta.z).magnitude / Mathf.Max(Time.deltaTime, .001f);
            transform.position = position;
            if (Orbiting)
                transform.rotation = ridingHorse.transform.rotation;
            ThirdPerson?.ApplyCamera();
        }
    }
}
