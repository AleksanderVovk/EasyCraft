using UnityEngine;

namespace EasyCraft
{
    [DefaultExecutionOrder(20)]
    public sealed class ThirdPersonView : MonoBehaviour
    {
        PlayerController player;
        HeldItemView hand;
        ExplorerAvatar avatar;
        FishingSystem fishing;
        internal Vector3 FishingTip => avatar.FishingTip;
        bool third;
        bool strike;
        float eyeHeight = PlayerController.EyeHeight;
        const float OrbitDistance = 3.2f;
        float distance = OrbitDistance;
        float shakeStarted,
            shakeStrength;
        const float GroundShakeDuration = .40f;
        internal bool Active => third;
        internal float HeadHeight => eyeHeight;
        internal float Yaw { get; private set; }
        Vector3 Pivot => player.transform.position + Vector3.up * (eyeHeight - .07f);
        internal Ray AimRay => new Ray(Pivot, player.View.transform.forward);

        public void Initialize(EasyCraftGame game)
        {
            player = game.Player;
            hand = game.Hand;
            fishing = game.Fishing;
            avatar = new GameObject("Local Explorer").AddComponent<ExplorerAvatar>();
            avatar.transform.SetParent(game.transform);
            avatar.Initialize(game.World);
            avatar.gameObject.SetActive(false);
            player.ActionPerformed += Action;
            player.ThirdPerson = this;
        }

        internal void Toggle()
        {
            third = !third;
            if (third)
            {
                Yaw = player.transform.eulerAngles.y;
                distance = OrbitDistance;
                player.View.transform.SetParent(transform, true);
            }
            else
            {
                player.transform.rotation = Quaternion.Euler(0, Yaw, 0);
                player.View.transform.SetParent(player.transform, true);
            }
            avatar.gameObject.SetActive(third);
            hand.HandCamera.gameObject.SetActive(!third);
        }

        internal void Rotate(float yawDelta) => Yaw = Mathf.Repeat(Yaw + yawDelta, 360);

        internal void ShakeGround(float strength)
        {
            shakeStarted = Time.unscaledTime;
            shakeStrength = strength;
        }

        Vector3 GroundShake()
        {
            float time = Time.unscaledTime - shakeStarted;
            if (shakeStrength <= 0 || time >= GroundShakeDuration)
                return Vector3.zero;
            float decay = 1 - time / GroundShakeDuration;
            return new Vector3(Mathf.Sin(time * 91) * .42f, Mathf.Sin(time * 118), 0)
                * shakeStrength
                * decay
                * decay;
        }

        internal void ApplyCamera()
        {
            eyeHeight = Mathf.MoveTowards(
                eyeHeight,
                player.SittingPose ? 1.34f : PlayerController.EyeHeight,
                Time.deltaTime * 1.9f
            );
            var view = player.View.transform;
            if (!third)
            {
                view.localPosition = Vector3.up * eyeHeight + GroundShake();
                view.localRotation = Quaternion.Euler(
                    player.Pitch,
                    0,
                    player.Stunned ? StunStars.Sway * .55f : 0
                );
                return;
            }
            var rotation = Quaternion.Euler(player.Pitch, Yaw, 0);
            var pivot = Pivot;
            var back = rotation * Vector3.back;
            float limit = OrbitDistance;
            if (
                Physics.SphereCast(
                    pivot,
                    .16f,
                    back,
                    out var hit,
                    limit,
                    ~(1 << 31),
                    QueryTriggerInteraction.Ignore
                )
            )
                limit = Mathf.Max(.05f, hit.distance - .06f);
            distance = Mathf.Min(limit, Mathf.MoveTowards(distance, limit, Time.deltaTime * 12));
            view.SetPositionAndRotation(
                pivot + back * distance + rotation * GroundShake(),
                rotation * Quaternion.Euler(0, 0, player.Stunned ? StunStars.Sway * .35f : 0)
            );
        }

        void Action(PlayerAction action)
        {
            if (action.Type == PlayerActionType.Swing || action.Type == PlayerActionType.Place)
                strike = true;
        }

        void LateUpdate()
        {
            if (!player)
                return;
            if (third)
            {
                avatar.transform.SetPositionAndRotation(
                    player.transform.position,
                    player.transform.rotation
                );
                avatar.SetArmor(player.Armor.Items);
                avatar.SetTalismans(player.Armor.Talismans);
                avatar.State(
                    player.PlanarSpeed,
                    player.HeldItem?.id,
                    strike,
                    player.SittingPose,
                    player.FoodBites,
                    player.IsEating,
                    player.IsRiding,
                    fishing.Active
                );
                avatar.SetBurning(player.IsBurning);
                avatar.SetStunned(player.Stunned);
            }
            strike = false;
        }

        void OnDestroy()
        {
            if (player)
                player.ActionPerformed -= Action;
            if (avatar)
                Destroy(avatar.gameObject);
        }
    }
}
