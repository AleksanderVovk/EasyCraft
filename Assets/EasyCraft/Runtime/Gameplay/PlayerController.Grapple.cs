using UnityEngine;

namespace EasyCraft
{
    public sealed partial class PlayerController
    {
        const float HookRange = 18f,
            HookSpeed = 33f,
            PullSpeed = 13f;
        LineRenderer grappleLine;
        Material grappleMaterial;
        Transform grappleTip;
        Mesh grappleTipMesh;
        Vector3 hookPoint,
            hookOrigin,
            pullGoal,
            landingGoal;
        Vector3Int hookCell;
        float hookTravel;
        int grapplePhase;
        bool hookAttached,
            hookCanLand;

        void CastGrapple(Ray ray)
        {
            if (Noclip || IsRiding || IsSeated || Stunned || !controller.enabled)
                return;
            if (grapplePhase != 0)
            {
                StopGrapple();
                return;
            }
            hookOrigin = transform.position + Vector3.up * 1.19f;
            hookPoint = ray.GetPoint(HookRange);
            hookAttached = false;
            if (
                RaycastAim(ray, HookRange, ~(1 << 31), QueryTriggerInteraction.Ignore, out var hit)
                && hit.collider.TryGetComponent<VoxelChunk>(out var chunk)
            )
            {
                var cell = chunk.HitCell(hit);
                var block = World.Content.Block(World.Sample(cell));
                if (
                    block.solid
                    && World.IsLoaded(cell)
                    && (hit.point - hookOrigin).sqrMagnitude <= HookRange * HookRange
                    && game.Arrows.ClearAttackPath(hookOrigin, hit.point + hit.normal * .02f)
                )
                {
                    hookAttached = true;
                    hookPoint = hit.point;
                    hookCell = cell;
                    landingGoal = (Vector3)cell + new Vector3(.5f, 1.035f, .5f);
                    hookCanLand = !block.partial && hit.normal.y > -.5f;
                    var offset =
                        hit.normal.y > .5f ? Vector3.up * .035f
                        : hit.normal.y < -.5f ? Vector3.down * (CollisionHeight + .08f)
                        : hit.normal * (controller.radius + .12f) - Vector3.up * .64f;
                    pullGoal = hit.point + offset;
                }
            }
            hookTravel = 0;
            grapplePhase = 1;
            if (!grappleLine)
            {
                var rope = new GameObject("Grapple rope");
                rope.transform.SetParent(transform, false);
                grappleLine = rope.AddComponent<LineRenderer>();
                grappleMaterial = new Material(Resources.Load<Shader>("Animal"));
                grappleLine.sharedMaterial = grappleMaterial;
                grappleLine.positionCount = 2;
                grappleLine.useWorldSpace = true;
                grappleLine.startWidth = .031f;
                grappleLine.endWidth = .020f;
                grappleLine.startColor = new Color32(187, 144, 91, 255);
                grappleLine.endColor = new Color32(115, 108, 91, 255);
                grappleLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var tip = new GameObject(
                    "Grapple hook tip",
                    typeof(MeshFilter),
                    typeof(MeshRenderer)
                );
                grappleTip = tip.transform;
                grappleTip.SetParent(rope.transform, false);
                grappleTipMesh = ItemMeshBuilder.Extrude(
                    World.AtlasTexture,
                    World.Content.Atlas,
                    HeldItem,
                    .18f
                );
                tip.GetComponent<MeshFilter>().sharedMesh = grappleTipMesh;
                var renderer = tip.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = World.BlockMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                grappleTip.localScale = Vector3.one * .33f;
            }
            grappleLine.enabled = true;
            grappleTip.gameObject.SetActive(true);
            DrawGrapple(hookOrigin);
        }

        void DrawGrapple(Vector3 end)
        {
            grappleLine.SetPosition(
                0,
                transform.position + Vector3.up * 1.19f + transform.right * .21f
            );
            grappleLine.SetPosition(1, end);
            grappleTip.position = end;
            Vector3 direction = hookPoint - hookOrigin;
            if (direction.sqrMagnitude > .001f)
                grappleTip.rotation =
                    Quaternion.LookRotation(direction) * Quaternion.Euler(90, 0, 45);
        }

        void StopGrapple()
        {
            grapplePhase = 0;
            if (grappleLine)
                grappleLine.enabled = false;
            if (grappleTip)
                grappleTip.gameObject.SetActive(false);
        }

        bool MoveGrapple(float dt)
        {
            if (grapplePhase == 0)
                return false;
            if (PlayerInput.Use)
            {
                StopGrapple();
                return true;
            }
            if (HeldItem?.grappleHook != true || Noclip || IsSeated || IsRiding || Stunned)
            {
                StopGrapple();
                return false;
            }
            if (grapplePhase == 1)
            {
                hookTravel += HookSpeed * dt;
                float length = Vector3.Distance(hookOrigin, hookPoint);
                DrawGrapple(Vector3.MoveTowards(hookOrigin, hookPoint, hookTravel));
                if (hookTravel >= length)
                {
                    if (!hookAttached)
                        StopGrapple();
                    else
                        grapplePhase = 2;
                }
                return false;
            }
            if (!World.IsLoaded(hookCell) || !World.Content.Block(World.Sample(hookCell)).solid)
            {
                StopGrapple();
                return false;
            }

            Vector3 from = transform.position;
            var step = Vector3.ClampMagnitude(pullGoal - from, PullSpeed * dt);
            if (!WorldBounds.Fits(from + step) || !World.IsLoaded(from + step))
            {
                StopGrapple();
                return false;
            }
            verticalSpeed = 0;
            hitPush = Vector3.zero;
            controller.Move(step);
            ResetFallDistance();
            DrawGrapple(hookPoint);
            if ((transform.position - pullGoal).sqrMagnitude < .025f)
            {
                if (grapplePhase == 2 && hookCanLand && CanExitFlight(landingGoal))
                {
                    grapplePhase = 3;
                    pullGoal = new Vector3(
                        transform.position.x,
                        landingGoal.y,
                        transform.position.z
                    );
                }
                else if (grapplePhase == 3)
                {
                    grapplePhase = 4;
                    pullGoal = landingGoal;
                }
                else
                    StopGrapple();
            }
            else if (
                step.sqrMagnitude > .001f
                && (transform.position - from).sqrMagnitude < step.sqrMagnitude * .04f
            )
                StopGrapple();
            return true;
        }
    }
}
