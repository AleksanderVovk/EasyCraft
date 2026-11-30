using UnityEngine;
using UnityEngine.InputSystem;

namespace EasyCraft
{
    public sealed partial class PlayerController
    {
        float regenerationTime,
            wingTime,
            airborneTime;
        bool cloudJumpUsed,
            wallSlideContact;

        internal bool HasTalisman(string effect) => Armor != null && Armor.HasTalisman(effect);

        internal void Ignite(float seconds) => burning.Ignite(seconds);

        void TickTalismans(float dt)
        {
            if (
                !HasTalisman(TalismanRules.Regeneration)
                || Health >= World.Content.Settings.playerHealth
            )
            {
                regenerationTime = 0;
                return;
            }
            if (MenuOpen)
                return;
            regenerationTime += dt;
            if (regenerationTime < TalismanRules.RegenerationInterval)
                return;
            regenerationTime -= TalismanRules.RegenerationInterval;
            Heal(2f);
        }

        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (Mathf.Abs(hit.normal.y) < .25f && hit.collider.TryGetComponent<VoxelChunk>(out _))
                wallSlideContact = true;
        }

        void ResetAirTalismans()
        {
            cloudJumpUsed = wallSlideContact = false;
            airborneTime = wingTime = 0;
        }

        bool ApplyAirTalismans(bool jump, bool active, Vector3 motion, float dt)
        {
            airborneTime += dt;
            if (Armor.Items[1] == "eagle_cloak" && verticalSpeed < -2.5f)
            {
                verticalSpeed = -2.5f;
                ResetFallDistance();
            }
            if (!active)
                return false;
            if (jump && !cloudJumpUsed && HasTalisman(TalismanRules.Cloud))
            {
                cloudJumpUsed = true;
                ResetFallDistance();
                verticalSpeed = Mathf.Sqrt(
                    2 * World.Content.Settings.gravity * World.Content.Settings.jumpHeight
                );
                game.BlockEffects?.CloudPuff(transform.position);
                game.Audio?.Play("cloud_puff", transform.position);
                return true;
            }
            if (
                airborneTime > .22f
                && wingTime < TalismanRules.WingSeconds
                && HasTalisman(TalismanRules.Wings)
                && PlayerInput.Held(Key.Space)
            )
            {
                float remaining = TalismanRules.WingSeconds - wingTime;
                wingTime = Mathf.Min(TalismanRules.WingSeconds, wingTime + dt);
                ResetFallDistance();
                verticalSpeed = Mathf.Lerp(
                    verticalSpeed,
                    3.8f,
                    Mathf.Clamp01(remaining / Mathf.Max(dt, .0001f))
                );
                return true;
            }
            if (
                verticalSpeed < -2.8f
                && wallSlideContact
                && motion.sqrMagnitude > .001f
                && HasTalisman(TalismanRules.Claws)
            )
                verticalSpeed = -2.8f;
            return false;
        }
    }
}
