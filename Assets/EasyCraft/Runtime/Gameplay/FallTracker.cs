using UnityEngine;

namespace EasyCraft
{
    public struct FallTracker
    {
        bool tracking;
        float peak;

        public void Reset()
        {
            tracking = false;
            peak = 0;
        }

        public float Step(float before, float after, bool landed, bool supported)
        {
            if (supported)
            {
                Reset();
                return 0;
            }
            if (!tracking)
            {
                tracking = true;
                peak = before;
            }
            peak = Mathf.Max(peak, Mathf.Max(before, after));
            if (!landed)
                return 0;
            float distance = Mathf.Max(0, peak - after);
            Reset();
            return distance;
        }

        public static float Damage(float distance, float safeHeight, float perBlock) =>
            Mathf.Ceil(Mathf.Max(0, distance - safeHeight - .1f)) * perBlock;
    }
}
