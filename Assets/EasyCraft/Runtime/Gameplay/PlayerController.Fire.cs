using UnityEngine;

namespace EasyCraft
{
    public sealed partial class PlayerController
    {
        BurnState burning;
        internal bool IsBurning => burning.Active;
        internal float BurnSeconds => burning.Remaining;

        void TickFire(float dt)
        {
            bool lava = LavaHazard.Touches(World, transform.position, .23f, CollisionHeight - .10f);
            if (!lava && !burning.Active)
                return;
            bool water = FluidService.ContainsWater(
                World,
                transform.position + Vector3.up * .12f,
                out _,
                out _
            );
            float damage = burning.Tick(dt, lava, water);
            if (damage > 0)
                Damage(damage, bypassArmor: true);
        }
    }
}
