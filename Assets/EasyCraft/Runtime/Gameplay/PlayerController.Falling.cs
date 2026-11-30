using UnityEngine;

namespace EasyCraft
{
    public sealed partial class PlayerController
    {
        FallTracker fall;

        void ResetFallDistance() => fall.Reset();

        void ResolveFall(Vector3 before, bool landed, bool supported)
        {
            bool liquid =
                FluidService.ContainsWater(
                    World,
                    transform.position + Vector3.up * .1f,
                    out _,
                    out _
                )
                || FluidService.ContainsLava(
                    World,
                    transform.position + Vector3.up * .1f,
                    out _,
                    out _
                );
            float distance = fall.Step(before.y, transform.position.y, landed, supported || liquid);
            float damage = FallTracker.Damage(
                distance,
                World.Content.Settings.safeFallHeight,
                World.Content.Settings.fallDamagePerBlock
            );
            if (damage > 0)
                Damage(damage, bypassArmor: true);
        }
    }
}
