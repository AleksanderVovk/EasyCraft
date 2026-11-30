using System;
using UnityEngine;

namespace EasyCraft
{
    public sealed partial class AnimalModel
    {
        static void BuildCrow(
            Action<Vector3, Vector3, Color, int, float> box,
            Vector3[] rest,
            Color plumage,
            Color sheen
        )
        {
            Color shadow = new Color32(32, 35, 44, 255),
                tip = new Color32(25, 28, 35, 255);
            Color bill = new Color32(58, 62, 70, 255),
                legs = new Color32(74, 72, 81, 255);
            Color eye = new Color32(178, 155, 112, 255),
                glint = new Color32(221, 218, 208, 255);
            box(rest[0], new Vector3(.34f, .31f, .59f), plumage, 0, 0);
            box(
                rest[0] + new Vector3(0, .131f, -.049f),
                new Vector3(.31f, .071f, .49f),
                sheen,
                0,
                0
            );
            box(new Vector3(0, .378f, .176f), new Vector3(.26f, .26f, .28f), shadow, 0, 0);
            box(rest[1], new Vector3(.25f, .255f, .27f), plumage, 1, 0);
            box(
                rest[1] + new Vector3(0, -.043f, .196f),
                new Vector3(.123f, .113f, .20f),
                bill,
                1,
                0
            );
            box(
                rest[1] + new Vector3(0, -.068f, .306f),
                new Vector3(.088f, .063f, .07f),
                tip,
                1,
                0
            );
            box(rest[6] + Vector3.back * .139f, new Vector3(.239f, .072f, .29f), shadow, 6, 0);
            box(rest[6] + Vector3.back * .299f, new Vector3(.18f, .057f, .085f), tip, 6, 0);
            box(rest[6] + Vector3.back * .35f, new Vector3(.111f, .047f, .057f), tip, 6, 0);
            for (int i = 0; i < 2; i++)
            {
                int side = i == 0 ? -1 : 1,
                    leg = 2 + i,
                    wing = 4 + i;
                box(
                    rest[1] + new Vector3(side * .127f, .021f, .075f),
                    new Vector3(.018f, .052f, .051f),
                    eye,
                    1,
                    0
                );
                box(
                    rest[1] + new Vector3(side * .137f, .019f, .083f),
                    new Vector3(.008f, .039f, .028f),
                    tip,
                    1,
                    0
                );
                box(
                    rest[1] + new Vector3(side * .143f, .031f, .091f),
                    new Vector3(.006f, .012f, .011f),
                    glint,
                    1,
                    0
                );
                box(
                    rest[leg] + Vector3.down * .075f,
                    new Vector3(.046f, .15f, .052f),
                    legs,
                    leg,
                    0
                );
                box(
                    rest[leg] + new Vector3(0, -.158f, .037f),
                    new Vector3(.085f, .044f, .133f),
                    legs,
                    leg,
                    0
                );
                box(
                    rest[wing] + new Vector3(side * .161f, 0, -.043f),
                    new Vector3(.36f, .087f, .34f),
                    sheen,
                    wing,
                    0
                );
                box(
                    rest[wing] + new Vector3(side * .323f, -.02f, -.191f),
                    new Vector3(.32f, .057f, .19f),
                    plumage,
                    wing,
                    0
                );
                box(
                    rest[wing] + new Vector3(side * .455f, -.008f, -.103f),
                    new Vector3(.27f, .07f, .269f),
                    shadow,
                    wing,
                    0
                );
                for (int feather = 0; feather < 3; feather++)
                    box(
                        rest[wing]
                            + new Vector3(
                                side * (.58f + feather * .047f),
                                -.014f,
                                -.112f - feather * .052f
                            ),
                        new Vector3(.17f, .055f, .055f),
                        tip,
                        wing,
                        0
                    );
            }
        }
    }
}
