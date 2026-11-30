using UnityEngine;

namespace EasyCraft
{
    internal struct StunState
    {
        internal const float MaxSeconds = 8;
        float until;
        public float Remaining => Mathf.Max(0, until - Time.unscaledTime);
        public bool Active => Remaining > 0;

        public void Extend(float seconds)
        {
            if (seconds > 0)
                until = Mathf.Max(until, Time.unscaledTime + Mathf.Min(seconds, MaxSeconds));
        }

        public void Synchronize(float seconds)
        {
            until = 0;
            Extend(seconds);
        }

        internal static float Roll(ContentRegistry content, ItemDefinition weapon)
        {
            if (weapon == null)
                return 0;
            float duration = 0;
            foreach (string id in weapon.enchantments)
            {
                var enchantment = content.Enchantments[id];
                if (enchantment.effect == "stun" && Random.value < enchantment.chance)
                    duration = Mathf.Max(
                        duration,
                        Random.Range(enchantment.minSeconds, enchantment.maxSeconds)
                    );
            }
            return duration;
        }
    }
}
