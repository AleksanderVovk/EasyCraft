using Fusion;
using UnityEngine;

namespace EasyCraft
{
    public sealed partial class MobActor
    {
        const float MountedHeight = 2.44f;
        static readonly Collider[] MountClearanceHits = new Collider[12];
        Vector3 rideInput,
            rideMotion;
        float rideInputUntil;
        bool rideJump;

        internal bool Mounted { get; private set; }
        internal PlayerRef Rider { get; private set; }
        internal Vector3 RiderPosition => transform.TransformPoint(new Vector3(0, .88f, -.11f));

        internal bool TryMount(Vector3 feet, PlayerRef owner = default)
        {
            if (
                !Definition.IsMount
                || Mounted
                || RemoteControlled
                || Health <= 0
                || (IsPersonalHorse && HorseOwner != owner)
                || !world.IsLoaded(transform.position)
            )
                return false;
            var origin = feet + Vector3.up * 1.4f;
            var target = transform.position + Vector3.up * 1.16f;
            float reach = world.Content.Settings.reach + .4f;
            if (
                (target - origin).sqrMagnitude > reach * reach
                || Physics.Linecast(
                    origin,
                    target,
                    out var hit,
                    ~((1 << 31) | AnimalModel.HitboxMask),
                    QueryTriggerInteraction.Ignore
                )
                    && hit.collider.GetComponentInParent<MobActor>() != this
            )
                return false;
            float radius = controller.radius - controller.skinWidth;
            int hits = Physics.OverlapCapsuleNonAlloc(
                transform.position + Vector3.up * (controller.height - radius),
                transform.position + Vector3.up * (MountedHeight - radius),
                radius,
                MountClearanceHits,
                ~(1 << 31),
                QueryTriggerInteraction.Ignore
            );
            if (hits == MountClearanceHits.Length)
                return false;
            for (int i = 0; i < hits; i++)
                if (MountClearanceHits[i] != controller)
                    return false;

            if (IsPersonalHorse)
                EndFollowCall();
            Mounted = true;
            Rider = owner;
            rideInput = rideMotion = knockback = Vector3.zero;
            rideJump = false;
            path.Clear();
            ResizeForRider(MountedHeight);
            return true;
        }

        internal void ReleaseRider()
        {
            if (!Mounted)
                return;
            Mounted = false;
            Rider = default;
            rideInput = rideMotion = Vector3.zero;
            rideJump = false;
            if (!RemoteControlled)
                ResizeForRider(Definition.height);
            nextDecision = Time.time + .65f;
        }

        internal void NetworkRider(PlayerRef owner)
        {
            Rider = owner;
            Mounted = owner != default;
        }

        void ResizeForRider(float height)
        {
            controller.height = height;
            controller.center = Vector3.up * (height * .5f);
        }

        internal void RideInput(Vector3 direction, bool jump)
        {
            if (!Mounted || RemoteControlled || stun.Active)
                return;
            direction.y = 0;
            if (!(direction.sqrMagnitude <= 1.05f))
                return;
            rideInput = Vector3.ClampMagnitude(direction, 1);
            rideInputUntil = Time.unscaledTime + .4f;
            rideJump |= jump;
        }

        void MoveMounted(float dt)
        {
            var input = Time.unscaledTime <= rideInputUntil ? rideInput : Vector3.zero;
            if (input.sqrMagnitude > .001f)
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation,
                    Quaternion.LookRotation(input),
                    480 * dt
                );
            rideMotion = Vector3.MoveTowards(
                rideMotion,
                input * Definition.rideSpeed,
                dt * (input.sqrMagnitude > .001f ? 23 : 32)
            );
            var step = rideMotion * dt;
            if (
                !WorldBounds.Fits(transform.position + step, controller.radius)
                || !world.IsLoaded(
                    transform.position + step + rideMotion.normalized * controller.radius
                )
            )
                step = Vector3.zero;
            var water = world.Content.Block(
                world.Sample(Vector3Int.FloorToInt(transform.position + Vector3.up * .4f))
            );
            bool swimming = FluidService.IsWater(water);
            bool canStep = !swimming && !rideJump && controller.isGrounded;
            if (swimming)
            {
                verticalSpeed = 1.3f;
                step *= .48f;
            }
            else
            {
                float gravity = world.Content.Settings.gravity;
                if (controller.isGrounded)
                    verticalSpeed = rideJump
                        ? Mathf.Sqrt(2 * gravity * Definition.rideJumpHeight)
                        : -2;
                verticalSpeed = Mathf.Max(-32, verticalSpeed - gravity * dt);
            }
            rideJump = false;
            Vector3 before = transform.position;
            var contacts = controller.Move(step + Vector3.up * (verticalSpeed * dt));
            if (canStep && (contacts & CollisionFlags.Sides) != 0 && step.sqrMagnitude > .00001f)
            {
                Vector3 traveled = transform.position - before;
                traveled.y = 0;
                Vector3 remaining = step - traveled;
                if (Vector3.Dot(remaining, step) > .00001f)
                {
                    // Use the tall step only on contact. Raising it on every move
                    // can lift the capsule into a ceiling even on flat ground.
                    float normalStep = controller.stepOffset;
                    controller.stepOffset = 1.05f;
                    contacts |= controller.Move(remaining + Vector3.down * .04f);
                    controller.stepOffset = normalStep;
                }
            }
            if ((contacts & CollisionFlags.Above) != 0 && verticalSpeed > 0)
                verticalSpeed = 0;
        }
    }
}
