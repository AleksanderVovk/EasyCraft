using UnityEngine;

namespace EasyCraft
{
    /// <summary>Shared skinned model; one-bone weights and one renderer. No per-frame allocations.</summary>
    public sealed class MobVisual : MonoBehaviour
    {
        Animation animationPlayer;
        SkinnedMeshRenderer skin;
        MaterialPropertyBlock properties;
        float lockedUntil,
            flashUntil,
            deathStarted = -1;
        string locomotion = "idle";
        static readonly int Flash = Shader.PropertyToID("_Flash"),
            Fade = Shader.PropertyToID("_Fade");
        public float DeathLength =>
            animationPlayer && animationPlayer["death"] ? animationPlayer["death"].length : 1.1f;

        public void Initialize()
        {
            animationPlayer = GetComponent<Animation>();
            skin = GetComponentInChildren<SkinnedMeshRenderer>();
            properties = new MaterialPropertyBlock();
            animationPlayer.Play("idle");
        }

        public void Locomotion(float speed, bool paused)
        {
            if (!animationPlayer || deathStarted >= 0)
                return;
            foreach (AnimationState state in animationPlayer)
                state.enabled = state.enabled; // No iterator allocation in the hot path below.
            animationPlayer["walk"].speed = paused ? 0 : Mathf.Clamp(speed / 1.1f, .65f, 2.1f);
            animationPlayer["idle"].speed = paused ? 0 : 1;
            animationPlayer["attack"].speed = paused ? 0 : 1;
            animationPlayer["hurt"].speed = paused ? 0 : 1;
            if (Time.time < lockedUntil || paused)
                return;
            string next = speed > .08f ? "walk" : "idle";
            if (locomotion != next || !animationPlayer.IsPlaying(next))
            {
                locomotion = next;
                animationPlayer.CrossFade(next, .14f);
            }
        }

        public void Attack()
        {
            if (deathStarted < 0)
                Play("attack", .78f);
        }

        public void Hurt()
        {
            if (deathStarted < 0)
            {
                flashUntil = Time.time + .16f;
                Play("hurt", .3f);
            }
        }

        public void Die()
        {
            if (deathStarted >= 0)
                return;
            deathStarted = Time.time;
            Play("death", DeathLength);
        }

        void Play(string clip, float duration)
        {
            animationPlayer.CrossFade(clip, .06f);
            lockedUntil = Time.time + duration;
        }

        void LateUpdate()
        {
            if (!skin || properties == null)
                return;
            properties.SetFloat(Flash, Time.time < flashUntil ? 1 : 0);
            properties.SetFloat(
                Fade,
                deathStarted < 0
                    ? 1
                    : Mathf.Clamp01((DeathLength - (Time.time - deathStarted)) / .28f)
            );
            skin.SetPropertyBlock(properties);
        }
    }
}
