using UnityEngine;

namespace EasyCraft
{
    /// <summary>One bounded GPU reaction. No mesh/collider rebuilds, scene searches or per-hit allocations.</summary>
    public sealed class BlockHitReaction : MonoBehaviour
    {
        static readonly int HitId = Shader.PropertyToID("_EasyCraftBlockHit");
        static readonly int ScaleId = Shader.PropertyToID("_EasyCraftBlockHitScale");
        static readonly int RotationId = Shader.PropertyToID("_EasyCraftBlockHitRotation");
        static readonly int OffsetId = Shader.PropertyToID("_EasyCraftBlockHitOffset");
        PlayerController player;
        BlockHitSettings settings;
        Vector3 normal,
            axis;
        float started;
        public bool Active { get; private set; }
        public Vector3Int Cell { get; private set; }
        public Vector3 Scale { get; private set; } = Vector3.one;
        public Quaternion Rotation { get; private set; } = Quaternion.identity;
        public Vector3 Offset { get; private set; }

        public void Initialize(PlayerController player)
        {
            this.player = player;
            settings = player.World.Content.Animations.hitReaction;
            player.ActionPerformed += OnAction;
            player.World.BlockChanged += OnBlockChanged;
            ResetReaction();
        }

        void OnAction(PlayerAction action)
        {
            if (action.Type == PlayerActionType.DigHit)
                Hit(Vector3Int.RoundToInt(action.Position));
            else if (action.Type == PlayerActionType.MenuOpen)
                ResetReaction();
        }

        void OnBlockChanged(Vector3Int cell, string id)
        {
            if (Active && cell == Cell)
                ResetReaction();
        }

        public void Hit(Vector3Int cell)
        {
            if (!settings.enabled || !enabled || player.MenuOpen || !player.World.IsLoaded(cell))
                return;
            var block = player.World.Content.Block(player.World.Sample(cell));
            if (block.hardness < 0 || !block.solid || block.vegetation)
                return;
            Cell = cell;
            Vector3 incoming = (Vector3)cell + Vector3.one * .5f - player.View.transform.position;
            Vector3 abs = new Vector3(
                Mathf.Abs(incoming.x),
                Mathf.Abs(incoming.y),
                Mathf.Abs(incoming.z)
            );
            normal =
                abs.y > abs.x && abs.y > abs.z ? Vector3.up * Mathf.Sign(incoming.y)
                : abs.x > abs.z ? Vector3.right * Mathf.Sign(incoming.x)
                : Vector3.forward * Mathf.Sign(incoming.z);
            axis = Vector3.Cross(Vector3.up, normal);
            if (axis.sqrMagnitude < .5f)
                axis = player.transform.right;
            started = Time.time;
            Active = true;
            Apply(0);
        }

        public static void Evaluate(
            BlockHitSettings settings,
            Vector3 normal,
            Vector3 axis,
            float time,
            out Vector3 scale,
            out Quaternion rotation,
            out Vector3 offset
        )
        {
            float t = Mathf.Clamp01(time);
            float pulse = Mathf.Sin(t * Mathf.PI * 2) * (1 - t) * (1 - t);
            Vector3 absolute = new Vector3(
                Mathf.Abs(normal.x),
                Mathf.Abs(normal.y),
                Mathf.Abs(normal.z)
            );
            scale =
                Vector3.one
                + ((Vector3.one - absolute) * .45f - absolute) * (pulse * settings.squash);
            rotation = Quaternion.AngleAxis(pulse * settings.tilt, axis);
            offset = normal * (pulse * settings.displacement);
        }

        void Apply(float t)
        {
            Evaluate(settings, normal, axis, t, out var scale, out var rotation, out var offset);
            Scale = scale;
            Rotation = rotation;
            Offset = offset;
            var center = (Vector3)Cell + Vector3.one * .5f;
            Shader.SetGlobalVector(ScaleId, scale);
            Shader.SetGlobalVector(
                RotationId,
                new Vector4(rotation.x, rotation.y, rotation.z, rotation.w)
            );
            Shader.SetGlobalVector(OffsetId, offset);
            Shader.SetGlobalVector(HitId, new Vector4(center.x, center.y, center.z, 1));
        }

        void Update()
        {
            if (!Active)
                return;
            if (!player || player.MenuOpen || !settings.enabled || !player.World.IsLoaded(Cell))
            {
                ResetReaction();
                return;
            }
            float t = (Time.time - started) / settings.duration;
            if (t >= 1)
                ResetReaction();
            else
                Apply(t);
        }

        public void ApplyOverlay(Transform overlay, Vector3Int cell, float baseScale)
        {
            bool match = Active && cell == Cell;
            overlay.position = (Vector3)cell + Vector3.one * .5f + (match ? Offset : Vector3.zero);
            overlay.rotation = match ? Rotation : Quaternion.identity;
            overlay.localScale = (match ? Scale : Vector3.one) * baseScale;
        }

        public void ResetReaction()
        {
            Active = false;
            Scale = Vector3.one;
            Rotation = Quaternion.identity;
            Offset = Vector3.zero;
            Shader.SetGlobalVector(HitId, Vector4.zero);
        }

        void OnDisable()
        {
            ResetReaction();
        }

        void OnDestroy()
        {
            if (player)
            {
                player.ActionPerformed -= OnAction;
                if (player.World)
                    player.World.BlockChanged -= OnBlockChanged;
            }
            ResetReaction();
        }
    }
}
