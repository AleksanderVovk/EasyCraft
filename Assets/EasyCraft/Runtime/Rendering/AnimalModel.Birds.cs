using UnityEngine;

namespace EasyCraft
{
    public sealed partial class AnimalModel
    {
        bool flyingBird,
            birdAirborne;
        float birdSpread,
            birdBank,
            birdPitch,
            previousYaw;

        internal void SetBirdFlight(bool airborne) => birdAirborne = airborne;

        void SetBirdRest(bool crow)
        {
            rest[0] = new Vector3(0, .31f, -.07f);
            rest[1] = crow ? new Vector3(0, .50f, .235f) : new Vector3(0, .48f, .24f);
            rest[2] = new Vector3(-.087f, .18f, .02f);
            rest[3] = new Vector3(.087f, .18f, .02f);
            rest[4] = new Vector3(-.145f, .37f, -.02f);
            rest[5] = new Vector3(.145f, .37f, -.02f);
            rest[6] = new Vector3(0, .29f, -.31f);
            previousYaw = transform.eulerAngles.y;
        }

        void PoseBird(Vector3 delta, float recoil)
        {
            float dt = Mathf.Max(.001f, Time.deltaTime);
            float yaw = transform.parent.eulerAngles.y;
            float turn = Mathf.DeltaAngle(previousYaw, yaw) / dt;
            previousYaw = yaw;
            float smoothing = 1 - Mathf.Exp(-7 * dt);
            float vertical = delta.y / dt;
            float speed = new Vector2(delta.x, delta.z).magnitude / dt;
            birdSpread = Mathf.Lerp(birdSpread, birdAirborne && !stunned ? 1 : 0, smoothing);
            birdBank = Mathf.Lerp(
                birdBank,
                birdAirborne ? Mathf.Clamp(-turn * .23f, -23, 23) : 0,
                smoothing
            );
            birdPitch = Mathf.Lerp(
                birdPitch,
                birdAirborne ? Mathf.Clamp(-vertical * 4f, -22, 16) : 0,
                smoothing
            );

            float cycle = Time.time + phase;
            float effort =
                vertical > 1f || speed < 2.5f
                    ? 1f
                    : Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.38f, .88f, Mathf.Sin(cycle * 2f)));
            float wingBeat = 9 + Mathf.Sin(cycle * 22f) * 36 * effort;
            for (int i = 0; i < 2; i++)
            {
                int sign = i == 0 ? -1 : 1;
                bones[4 + i].localRotation = Quaternion.Euler(
                    0,
                    sign * Mathf.Lerp(80, 0, birdSpread),
                    sign * Mathf.Lerp(-25, wingBeat, birdSpread)
                );
                bones[2 + i].localRotation = Quaternion.Euler(birdSpread * 73, 0, 0);
            }
            bones[1].localRotation = Quaternion.Euler(
                -birdPitch * .44f,
                Mathf.Sin(cycle * 1.35f) * 13 * (1 - birdSpread),
                0
            );
            bones[6].localRotation = Quaternion.Euler(birdPitch * .52f, 0, 0);
            if (!stunned)
                transform.localRotation = Quaternion.Euler(birdPitch + recoil, 0, birdBank);
        }

        static void BuildSeagull(
            System.Action<Vector3, Vector3, Color, int, float> box,
            Vector3[] rest,
            Color white,
            Color gray
        )
        {
            Color shadow = new Color32(199, 204, 211, 255),
                tip = new Color32(51, 59, 72, 255);
            Color beak = new Color32(231, 179, 69, 255),
                feet = new Color32(201, 145, 62, 255);
            box(rest[0], new Vector3(.33f, .30f, .56f), white, 0, 0);
            box(
                rest[0] + new Vector3(0, .133f, -.048f),
                new Vector3(.31f, .066f, .49f),
                gray,
                0,
                0
            );
            box(new Vector3(0, .373f, .19f), new Vector3(.245f, .24f, .27f), white, 0, 0);
            box(rest[1], new Vector3(.24f, .235f, .25f), white, 1, 0);
            box(
                rest[1] + new Vector3(0, -.046f, .184f),
                new Vector3(.13f, .075f, .16f),
                beak,
                1,
                0
            );
            box(
                rest[1] + new Vector3(0, -.065f, .255f),
                new Vector3(.096f, .041f, .055f),
                feet,
                1,
                0
            );
            box(rest[6] + Vector3.back * .097f, new Vector3(.238f, .09f, .21f), shadow, 6, 0);
            box(rest[6] + Vector3.back * .219f, new Vector3(.155f, .072f, .072f), white, 6, 0);
            for (int i = 0; i < 2; i++)
            {
                int side = i == 0 ? -1 : 1,
                    leg = 2 + i,
                    wing = 4 + i;
                box(
                    rest[1] + new Vector3(side * .122f, .018f, .064f),
                    new Vector3(.022f, .053f, .054f),
                    tip,
                    1,
                    0
                );
                box(
                    rest[1] + new Vector3(side * .134f, .029f, .075f),
                    new Vector3(.009f, .015f, .016f),
                    white,
                    1,
                    0
                );
                box(
                    rest[leg] + Vector3.down * .075f,
                    new Vector3(.048f, .15f, .055f),
                    feet,
                    leg,
                    0
                );
                box(
                    rest[leg] + new Vector3(0, -.159f, .038f),
                    new Vector3(.10f, .042f, .123f),
                    beak,
                    leg,
                    0
                );
                box(
                    rest[wing] + new Vector3(side * .162f, 0, -.043f),
                    new Vector3(.36f, .085f, .35f),
                    gray,
                    wing,
                    0
                );
                box(
                    rest[wing] + new Vector3(side * .32f, -.021f, -.192f),
                    new Vector3(.31f, .057f, .19f),
                    shadow,
                    wing,
                    0
                );
                box(
                    rest[wing] + new Vector3(side * .461f, -.007f, -.083f),
                    new Vector3(.27f, .07f, .255f),
                    gray,
                    wing,
                    0
                );
                box(
                    rest[wing] + new Vector3(side * .575f, -.012f, -.133f),
                    new Vector3(.146f, .062f, .225f),
                    tip,
                    wing,
                    0
                );
                box(
                    rest[wing] + new Vector3(side * .667f, -.02f, -.178f),
                    new Vector3(.11f, .053f, .16f),
                    tip,
                    wing,
                    0
                );
                box(
                    rest[wing] + new Vector3(side * .662f, .009f, -.17f),
                    new Vector3(.049f, .014f, .063f),
                    white,
                    wing,
                    0
                );
            }
        }
    }
}
