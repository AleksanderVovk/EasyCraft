using UnityEngine;
using UnityEngine.InputSystem;

namespace EasyCraft
{
    public sealed partial class PlayerController
    {
        public const float MaxAir = 15;
        const float AirRefillPerSecond = 5;
        const float DrowningInterval = 1.2f;
        public float Air { get; private set; } = MaxAir;
        public bool HeadUnderwater { get; private set; }
        internal float WaterViewBlend { get; private set; }
        internal float LavaViewBlend { get; private set; }
        float drowningElapsed;
        float nextShoreJump;
        bool shoreJump;

        void LateUpdate()
        {
            if (!World || !View)
                return;
            if (IsRiding)
                FollowHorse();
            float dt = Time.deltaTime;
            bool cameraWet = FluidService.ContainsWater(
                World,
                View.transform.position,
                out _,
                out _
            );
            WaterViewBlend = Mathf.MoveTowards(WaterViewBlend, cameraWet ? 1 : 0, dt * 7);
            bool cameraLava = FluidService.ContainsLava(
                world: World,
                point: View.transform.position,
                out _,
                out _
            );
            LavaViewBlend = Mathf.MoveTowards(LavaViewBlend, cameraLava ? 1 : 0, dt * 7);
            float head = ThirdPerson ? ThirdPerson.HeadHeight : EyeHeight;
            var eye = transform.position + Vector3.up * head;
            HeadUnderwater = FluidService.ContainsWater(World, eye, out _, out _);
            if (Noclip)
            {
                ResetBreath();
                burning = default;
                return;
            }
            if ((!MenuOpen || game && game.Online) && World.IsLoaded(eye))
            {
                AdvanceBreathing(dt, HeadUnderwater);
                TickFire(dt);
            }
        }

        void ResetBreath()
        {
            Air = MaxAir;
            drowningElapsed = 0;
        }

        void AdvanceBreathing(float delta, bool submerged)
        {
            if (!submerged)
            {
                Air = Mathf.MoveTowards(Air, MaxAir, delta * AirRefillPerSecond);
                drowningElapsed = 0;
                return;
            }
            float previous = Air;
            Air = Mathf.Max(0, Air - delta);
            if (Air > 0)
                return;
            drowningElapsed += Mathf.Max(0, delta - previous);
            if (drowningElapsed < DrowningInterval)
                return;
            drowningElapsed -= DrowningInterval;
            Damage(2, bypassArmor: true);
        }

        void Swim(
            ref Vector3 motion,
            Vector3Int cell,
            float surface,
            bool useInput,
            bool stunned,
            float delta
        )
        {
            bool rise = useInput && !stunned && PlayerInput.Held(Key.Space);
            if (shoreJump && verticalSpeed > 0)
            {
                verticalSpeed -= World.Content.Settings.gravity * delta;
            }
            else
            {
                shoreJump = false;
                if (
                    rise
                    && Time.time >= nextShoreJump
                    && TryShoreStep(motion, surface, out float top)
                )
                {
                    float lift = top - transform.position.y + .28f;
                    verticalSpeed = Mathf.Sqrt(2 * World.Content.Settings.gravity * lift);
                    nextShoreJump = Time.time + .28f;
                    shoreJump = true;
                    Emit(PlayerActionType.Jump, transform.position);
                }
                else
                {
                    bool dive = useInput && !stunned && PlayerInput.Held(Key.LeftCtrl);
                    float target =
                        rise ? 3
                        : dive ? -3.6f
                        : -2.35f;
                    verticalSpeed = Mathf.MoveTowards(
                        Mathf.Max(verticalSpeed, -3.6f),
                        target,
                        delta * (rise ? 24 : 15)
                    );
                }
            }
            motion = motion * (shoreJump ? .8f : .55f) + FluidService.Current(World, cell);
        }

        bool TryShoreStep(Vector3 motion, float surface, out float top)
        {
            top = Mathf.Ceil(surface - .015f);
            float distance = top - transform.position.y;
            if (distance < .05f || distance > .85f || motion.sqrMagnitude < .01f)
                return false;

            var position = transform.position + motion.normalized * (controller.radius + .33f);
            var floor = new Vector3Int(
                Mathf.FloorToInt(position.x),
                (int)top - 1,
                Mathf.FloorToInt(position.z)
            );
            if (!World.IsLoaded(floor) || !WorldBounds.Contains(floor))
                return false;
            var block = World.Content.Block(World.Sample(floor));
            if (!block.solid || block.partial)
                return false;
            return FurnitureRules.FitsPlayer(World, (Vector3)floor + new Vector3(.5f, 1.03f, .5f));
        }
    }
}
