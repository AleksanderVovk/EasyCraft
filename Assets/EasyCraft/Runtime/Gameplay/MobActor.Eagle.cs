using UnityEngine;

namespace EasyCraft
{
    public sealed partial class MobActor
    {
        Vector3 eagleCenter;
        float eagleAngle;

        void MoveEagle(float dt)
        {
            if (eagleCenter == Vector3.zero)
            {
                eagleCenter = transform.position;
                eagleAngle = Random.value * Mathf.PI * 2;
            }
            birdFlight = BirdFlight.Orbit;
            visual.SetBirdFlight(true);
            if (stun.Active)
            {
                verticalSpeed -= world.Content.Settings.gravity * dt;
                controller.Move(Vector3.up * verticalSpeed * dt);
                return;
            }
            eagleAngle += dt * .24f;
            var goal =
                eagleCenter
                + new Vector3(
                    Mathf.Cos(eagleAngle) * 16,
                    Mathf.Sin(eagleAngle * .7f) * 2,
                    Mathf.Sin(eagleAngle) * 16
                );
            goal = WorldBounds.Clamp(goal);
            goal.y = Mathf.Clamp(
                Mathf.Max(goal.y, world.Generator.Height((int)goal.x, (int)goal.z) + 12),
                5,
                world.Content.Settings.worldHeight - 6
            );
            var previous = transform.position;
            controller.Move(
                Vector3.ClampMagnitude(goal - transform.position, Definition.flightSpeed * dt)
            );
            FaceBirdTravel(transform.position - previous, dt);
        }

        internal void LaunchUp(float power)
        {
            if (Health <= 0)
                return;
            verticalSpeed = Mathf.Max(verticalSpeed, power);
            recoverAt = Mathf.Max(recoverAt, Time.time + .18f);
        }
    }
}
