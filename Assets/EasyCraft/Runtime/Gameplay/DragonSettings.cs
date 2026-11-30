using System;

namespace EasyCraft
{
    [Serializable]
    public sealed class DragonSettings
    {
        public bool spawnEnabled = true,
            generateDungeon = true;
        public float flameDamage = 4,
            rockDamage = 8,
            tailDamage = 9,
            biteDamage = 7;
        public float flameRange = 22,
            fireSeconds = 8,
            flameWindup = 1.25f,
            flameSeconds = 3.4f;
        public float rockWarningSeconds = 2.1f,
            rockFallSeconds = .65f,
            attackCooldown = 2.6f;
        public float breathTurnSpeed = 28,
            breathBodyTurnSpeed = 18,
            sideBreathTurnSpeed = 18;
        public int rockMin = 5,
            rockMax = 9,
            respawnMinSeconds = 300,
            respawnMaxSeconds = 600;
    }

    [Serializable]
    public sealed class DragonRespawnData
    {
        public long utcSeconds;
        public float health = -1;
    }

    [Serializable]
    public sealed class DragonRockState
    {
        public UnityEngine.Vector3 point;
        public float elapsed;
    }

    [Serializable]
    public sealed class DragonFireState
    {
        public UnityEngine.Vector3 point;
        public float remaining;
    }

    [Serializable]
    public sealed class DragonAttackState
    {
        public int phase,
            sequence,
            head = 1;
        public UnityEngine.Vector3 aim;
        public UnityEngine.Vector3[] directions;
        public float elapsed,
            yaw;
        public bool reverse;
        public DragonRockState[] rocks;
        public DragonFireState[] fires;
    }
}
