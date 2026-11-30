using UnityEngine;

namespace EasyCraft
{
    public sealed partial class MobActor
    {
        enum BirdFlight
        {
            Perched,
            Takeoff,
            EnterOrbit,
            Orbit,
            Approach,
            Descend,
        }

        BirdFlight birdFlight;
        Vector3 birdPerch,
            birdCenter;
        float birdCruise,
            birdAngle,
            birdRadius,
            birdNextAction,
            birdArc,
            birdBlocked,
            birdNextPerchCheck;
        bool birdHasPerch;
        internal bool BirdAirborne => Definition.IsFlyingBird && birdFlight != BirdFlight.Perched;
        internal Vector3 SeagullFlockCenter => birdHasPerch ? birdCenter : transform.position;

        internal void SetShoreFlight(
            Vector3 center,
            Vector3 perch,
            float heading,
            float radius,
            float height,
            float start
        )
        {
            birdHasPerch = true;
            birdCenter = center;
            birdPerch = perch;
            birdAngle = heading;
            birdRadius = radius;
            birdCruise = height;
            birdNextAction = start;
        }

        bool FindBirdPerch(Vector3 origin, int reach)
        {
            var cell = Vector3Int.FloorToInt(origin);
            for (int r = 0; r <= reach; r++)
            for (int z = -r; z <= r; z++)
            for (int x = -r; x <= r; x++)
            {
                if (
                    Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) != r
                    || !TryBirdPerch(cell.x + x, cell.z + z, out var perch)
                )
                    continue;
                if (
                    Physics.CheckBox(
                        perch + Vector3.up * (Definition.height * .5f),
                        new Vector3(Definition.width, Definition.height, Definition.width) * .5f,
                        Quaternion.identity,
                        ~0,
                        QueryTriggerInteraction.Ignore
                    )
                )
                    continue;
                birdPerch = perch;
                return true;
            }
            return false;
        }

        bool BirdPerchValid()
        {
            var cell = Vector3Int.FloorToInt(birdPerch);
            return world.IsLoaded(cell)
                && ValidBirdSupport(world.Content.Block(world.Sample(cell + Vector3Int.down)))
                && world.Sample(cell) == 0
                && world.Sample(cell + Vector3Int.up) == 0;
        }

        Vector3 BirdOrbitPoint() =>
            new Vector3(
                birdCenter.x + Mathf.Cos(birdAngle) * birdRadius,
                birdCruise + Mathf.Sin(birdAngle * 2) * .65f,
                birdCenter.z + Mathf.Sin(birdAngle) * birdRadius
            );

        bool FaceBirdTravel(Vector3 travel, float dt)
        {
            travel.y = 0;
            float minimumTravel = .18f * dt;
            if (travel.sqrMagnitude <= minimumTravel * minimumTravel)
                return false;
            transform.rotation = Quaternion.LookRotation(travel);
            return true;
        }

        void MoveBird(float now, float dt)
        {
            if (!birdHasPerch)
            {
                if (!FindBirdPerch(transform.position, 12))
                {
                    Destroy(gameObject);
                    return;
                }
                if (Definition.IsCrow)
                    SetCrowPerch(birdPerch, now + 2f);
                else
                    SetShoreFlight(
                        birdPerch,
                        birdPerch,
                        Random.value * 2 * Mathf.PI,
                        6f,
                        Mathf.Max(birdPerch.y + 7f, transform.position.y),
                        now + 2f
                    );
                if (Definition.IsCrow)
                    birdCruise = CrowCruise(transform.position, birdPerch);
                birdFlight = BirdFlight.Approach;
            }
            if (stun.Active)
            {
                verticalSpeed -= world.Content.Settings.gravity * dt;
                var contacts = controller.Move(Vector3.up * verticalSpeed * dt);
                if ((contacts & CollisionFlags.Below) != 0)
                    verticalSpeed = 0;
                if (birdFlight != BirdFlight.Perched)
                    birdFlight = BirdFlight.Takeoff;
                return;
            }
            if (now < recoverAt)
            {
                verticalSpeed -= world.Content.Settings.gravity * dt;
                Vector3 before = transform.position;
                controller.Move((knockback + Vector3.up * verticalSpeed) * dt);
                FaceBirdTravel(transform.position - before, dt);
                knockback *= Mathf.Exp(-10 * dt);
                birdFlight = BirdFlight.Takeoff;
                visual.SetBirdFlight(true);
                return;
            }
            if (birdFlight == BirdFlight.Perched)
            {
                if (now < birdNextAction && (Definition.IsCrow || now >= fleeUntil))
                {
                    if (now < birdNextPerchCheck)
                        return;
                    birdNextPerchCheck = now + 1f;
                    if (BirdPerchValid())
                        return;
                }
                if (Definition.IsCrow && !ChooseCrowDestination())
                {
                    birdNextAction = now + 3f;
                    if (BirdPerchValid() && (transform.position - birdPerch).sqrMagnitude < .15f)
                        return;
                    if (!FindBirdPerch(transform.position, 7))
                    {
                        Destroy(gameObject);
                        return;
                    }
                    birdCruise = CrowCruise(transform.position, birdPerch);
                }
                birdFlight = BirdFlight.Takeoff;
            }

            Vector3 position = transform.position;
            Vector3 destination = position;
            switch (birdFlight)
            {
                case BirdFlight.Takeoff:
                    destination.y = birdCruise;
                    var entry = (Definition.IsCrow ? birdPerch : BirdOrbitPoint()) - position;
                    entry.y = 0;
                    if (entry.sqrMagnitude > .04f)
                        transform.rotation = Quaternion.RotateTowards(
                            transform.rotation,
                            Quaternion.LookRotation(entry),
                            220f * dt
                        );
                    if (position.y >= birdCruise - .12f)
                        birdFlight = Definition.IsCrow
                            ? BirdFlight.Approach
                            : BirdFlight.EnterOrbit;
                    break;
                case BirdFlight.EnterOrbit:
                    destination = BirdOrbitPoint();
                    if ((position - destination).sqrMagnitude < .16f)
                    {
                        birdArc = Random.Range(1.6f, 2.35f) * 2 * Mathf.PI;
                        birdFlight = BirdFlight.Orbit;
                    }
                    break;
                case BirdFlight.Orbit:
                    float turn = Definition.flightSpeed * .72f / birdRadius * dt;
                    birdAngle = Mathf.Repeat(birdAngle + turn, 2 * Mathf.PI);
                    birdArc -= turn;
                    destination = BirdOrbitPoint();
                    if (birdArc <= 0)
                        birdFlight = BirdFlight.Approach;
                    break;
                case BirdFlight.Approach:
                    if (!BirdPerchValid())
                    {
                        if (!FindBirdPerch(birdPerch, 7))
                        {
                            Destroy(gameObject);
                            return;
                        }
                        if (Definition.IsCrow)
                            birdCruise = CrowCruise(position, birdPerch);
                    }
                    destination = new Vector3(birdPerch.x, birdCruise, birdPerch.z);
                    if ((position - destination).sqrMagnitude < .075f)
                        birdFlight = BirdFlight.Descend;
                    break;
                case BirdFlight.Descend:
                    if (!BirdPerchValid())
                    {
                        birdFlight = BirdFlight.Approach;
                        break;
                    }
                    destination = birdPerch;
                    if ((position - destination).sqrMagnitude < .0009f)
                    {
                        birdFlight = BirdFlight.Perched;
                        birdNextAction =
                            now
                            + (Definition.IsCrow ? Random.Range(6f, 12f) : Random.Range(5f, 10f));
                        birdNextPerchCheck = now + 1f;
                        birdBlocked = verticalSpeed = 0;
                        visual.SetBirdFlight(false);
                        return;
                    }
                    break;
            }
            visual.SetBirdFlight(true);
            var offset = destination - position;
            var flat = new Vector3(offset.x, 0, offset.z);

            float liftSpeed = birdFlight == BirdFlight.Descend ? 2.7f : 4.6f;
            var motion =
                Vector3.ClampMagnitude(flat, Definition.flightSpeed * dt)
                + Vector3.up * Mathf.Clamp(offset.y, -liftSpeed * dt, liftSpeed * dt);
            var collision = controller.Move(motion);
            Vector3 travel = transform.position - position;
            FaceBirdTravel(travel, dt);
            bool blocked =
                (collision & CollisionFlags.Above) != 0 && motion.y > 0
                || (collision & CollisionFlags.Below) != 0
                    && motion.y < 0
                    && birdFlight == BirdFlight.Descend
                || motion.sqrMagnitude > .0001f && travel.sqrMagnitude < motion.sqrMagnitude * .07f;
            birdBlocked = blocked ? birdBlocked + dt : Mathf.Max(0, birdBlocked - dt);
            if (birdBlocked < .75f)
                return;

            // A new roof or wall can obstruct a route that was clear at spawn.
            birdBlocked = 0;
            if (birdFlight == BirdFlight.Descend || birdFlight == BirdFlight.Takeoff)
            {
                if (!FindBirdPerch(position, 7))
                {
                    Destroy(gameObject);
                    return;
                }
                birdCruise = Mathf.Max(position.y, birdPerch.y + 4f);
                birdFlight = BirdFlight.Approach;
                return;
            }
            birdCruise += 2f;
            if (birdCruise > birdCenter.y + 24f)
            {
                Destroy(gameObject);
                return;
            }
            if (birdFlight == BirdFlight.Orbit)
                birdFlight = BirdFlight.EnterOrbit;
        }
    }
}
