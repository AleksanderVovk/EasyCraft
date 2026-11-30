using System;
using UnityEngine;

namespace EasyCraft
{
    public sealed partial class AnimalModel
    {
        const int CrocodileJaw = 7,
            CrocodileTailTip = 8;
        bool crocodile;
        VoxelWorld crocodileWorld;

        void SetCrocodileRest()
        {
            rest[0] = new Vector3(0, .34f, 0);
            rest[1] = new Vector3(0, .38f, .48f);
            for (int i = 2; i < 6; i++)
                rest[i] = new Vector3(i % 2 == 0 ? -.26f : .26f, .24f, i < 4 ? .39f : -.39f);
            rest[6] = new Vector3(0, .32f, -.59f);
            rest[CrocodileJaw] = rest[1] + new Vector3(0, -.11f, .07f);
            rest[CrocodileTailTip] = rest[6] + new Vector3(0, -.045f, -.49f);
        }

        void PoseCrocodile(float speed, float amount)
        {
            bool swimming =
                crocodileWorld
                && FluidService.ContainsWater(
                    crocodileWorld,
                    transform.position + Vector3.up * .10f,
                    out _,
                    out _
                );
            float time = Time.time - attackAt;
            float windup = MobActor.CrocodileWindup;
            float open =
                Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, windup, time))
                * (
                    1
                    - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(windup + .03f, windup + .17f, time))
                );
            float tail = stunned
                ? 0
                : Mathf.Sin(phase * .73f + Time.time * .95f)
                    * (swimming ? 5 + 22 * amount : 4 + 9 * amount);
            bones[6].localRotation = Quaternion.Euler(0, tail, 0);
            bones[CrocodileTailTip].localRotation = Quaternion.Euler(0, tail * .72f, 0);
            bones[CrocodileJaw].localRotation = Quaternion.Euler(open * 36, 0, 0);
            bones[1].localRotation = Quaternion.Euler(-open * 11, tail * .09f, 0);
            for (int i = 2; i < 6; i++)
            {
                float side = i % 2 == 0 ? -1 : 1;
                float stride =
                    Mathf.Sin(phase * .82f + ((i == 2 || i == 5) ? 0 : Mathf.PI)) * amount;
                bones[i].localRotation = swimming
                    ? Quaternion.Euler(-12 + stride * 6, stride * 14, -side * 16)
                    : Quaternion.Euler(stride * 22, 0, stride * side * 5);
            }
            bones[0].localPosition =
                rest[0]
                + Vector3.up
                    * (
                        swimming
                            ? Mathf.Sin(Time.time * 3f) * .012f
                            : Mathf.Abs(Mathf.Sin(phase)) * Mathf.Min(speed * .006f, .027f)
                    );
        }

        static void BuildCrocodile(
            Action<Vector3, Vector3, Color, int, float> box,
            Vector3[] rest,
            Color green,
            Color scute
        )
        {
            var underside = new Color32(159, 143, 91, 255);
            var dark = new Color32(41, 48, 34, 255);
            var ivory = new Color32(228, 219, 183, 255);
            var amber = new Color32(247, 175, 65, 255);
            void Part(int joint, Vector3 offset, Vector3 size, Color color) =>
                box(rest[joint] + offset, size, color, joint, 0);

            Part(0, Vector3.zero, new Vector3(.63f, .36f, 1.24f), green);
            Part(0, new Vector3(0, -.135f, .01f), new Vector3(.52f, .15f, 1.09f), underside);
            for (int row = 0; row < 5; row++)
            {
                float z = -.45f + row * .20f;
                for (int side = -1; side <= 1; side += 2)
                {
                    Part(
                        0,
                        new Vector3(side * .13f, .187f, z),
                        new Vector3(.147f, .12f, .155f),
                        scute
                    );
                    Part(
                        0,
                        new Vector3(side * .305f, -.009f, z + .035f),
                        new Vector3(.049f, .11f, .133f),
                        Color.Lerp(green, scute, row % 2 == 0 ? .34f : .58f)
                    );
                }
            }

            Part(1, new Vector3(0, .031f, .051f), new Vector3(.51f, .278f, .37f), green);
            Part(1, new Vector3(0, -.01f, .331f), new Vector3(.385f, .171f, .42f), green);
            Part(
                1,
                new Vector3(0, -.02f, .591f),
                new Vector3(.318f, .148f, .146f),
                Color.Lerp(green, scute, .25f)
            );
            Part(
                CrocodileJaw,
                new Vector3(0, -.026f, .266f),
                new Vector3(.386f, .096f, .58f),
                underside
            );
            Part(
                CrocodileJaw,
                new Vector3(0, .018f, .251f),
                new Vector3(.354f, .031f, .555f),
                dark
            );
            Part(
                CrocodileJaw,
                new Vector3(0, -.02f, .553f),
                new Vector3(.304f, .084f, .102f),
                underside
            );
            for (int side = -1; side <= 1; side += 2)
            {
                Part(
                    1,
                    new Vector3(side * .17f, .132f, .148f),
                    new Vector3(.185f, .165f, .22f),
                    scute
                );
                Part(
                    1,
                    new Vector3(side * .259f, .135f, .191f),
                    new Vector3(.030f, .084f, .110f),
                    dark
                );
                Part(
                    1,
                    new Vector3(side * .276f, .138f, .196f),
                    new Vector3(.016f, .061f, .075f),
                    amber
                );
                Part(
                    1,
                    new Vector3(side * .285f, .138f, .205f),
                    new Vector3(.012f, .055f, .023f),
                    dark
                );
                Part(
                    1,
                    new Vector3(side * .089f, .056f, .609f),
                    new Vector3(.059f, .017f, .052f),
                    dark
                );
                for (int tooth = 0; tooth < 4; tooth++)
                    Part(
                        1,
                        new Vector3(
                            side * (tooth == 3 ? .143f : .171f),
                            -.115f,
                            .27f + tooth * .104f
                        ),
                        new Vector3(.039f, tooth % 2 == 0 ? .084f : .057f, .041f),
                        ivory
                    );
            }

            for (int i = 2; i < 6; i++)
            {
                float side = i % 2 == 0 ? -1 : 1;
                Part(
                    i,
                    new Vector3(side * .071f, -.048f, 0),
                    new Vector3(.211f, .186f, .221f),
                    scute
                );
                Part(
                    i,
                    new Vector3(side * .134f, -.138f, .025f),
                    new Vector3(.145f, .15f, .154f),
                    green
                );
                Part(
                    i,
                    new Vector3(side * .149f, -.184f, .101f),
                    new Vector3(.179f, .095f, .209f),
                    green
                );
                for (int toe = -1; toe <= 1; toe++)
                    Part(
                        i,
                        new Vector3(side * .149f + toe * .053f, -.197f, .204f),
                        new Vector3(.026f, .045f, .056f),
                        dark
                    );
            }
            Part(6, new Vector3(0, -.021f, -.198f), new Vector3(.416f, .278f, .525f), green);
            Part(6, new Vector3(0, .107f, -.22f), new Vector3(.201f, .124f, .385f), scute);
            Part(
                CrocodileTailTip,
                new Vector3(0, -.022f, -.163f),
                new Vector3(.272f, .198f, .404f),
                green
            );
            Part(
                CrocodileTailTip,
                new Vector3(0, .055f, -.172f),
                new Vector3(.138f, .104f, .304f),
                scute
            );
            Part(
                CrocodileTailTip,
                new Vector3(0, -.038f, -.391f),
                new Vector3(.169f, .143f, .212f),
                green
            );
            Part(
                CrocodileTailTip,
                new Vector3(0, -.046f, -.533f),
                new Vector3(.086f, .093f, .148f),
                scute
            );
        }
    }
}
