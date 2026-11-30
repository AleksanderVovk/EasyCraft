using System;

namespace EasyCraft
{
    [Serializable]
    public sealed class CaveVarietySettings
    {
        public bool canyons = true;
        public float canyonChance = .14f;
        public float canyonMinWidth = 3,
            canyonMaxWidth = 6.5f;
        public int canyonMinDepth = 24,
            canyonMaxDepth = 48;
    }
}
