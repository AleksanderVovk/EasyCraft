using System;
using UnityEngine;

namespace EasyCraft
{
    public sealed partial class AnimalModel
    {
        bool crab;

        void SetCrabRest(bool king)
        {
            float scale = king ? 2.6f : 1;
            rest[0] = new Vector3(0, .27f, 0) * scale;
            rest[1] = new Vector3(0, .43f, .25f) * scale;
            for (int i = 2; i < 6; i++)
                rest[i] =
                    new Vector3(i % 2 == 0 ? -.31f : .31f, .21f, i < 4 ? .18f : -.18f) * scale;
            rest[6] = new Vector3(0, .23f, -.25f) * scale;
            rest[7] = new Vector3(-.35f, .29f, .28f) * scale;
            rest[8] = new Vector3(.35f, .29f, .28f) * scale;
        }

        static void BuildCrab(
            Action<Vector3, Vector3, Color, int, float> box,
            Vector3[] rest,
            Color shell,
            Color detail,
            bool king
        )
        {
            float s = king ? 2.6f : 1;
            Color dark = new Color32(65, 8, 16, 255),
                accent = new Color32(220, 18, 28, 255);
            void B(Vector3 p, Vector3 size, Color color, int bone, float tilt = 0) =>
                box(p * s, size * s, color, bone, tilt);
            B(new Vector3(0, .28f, 0), new Vector3(.69f, .27f, .57f), shell, 0);
            B(new Vector3(0, .43f, -.015f), new Vector3(.51f, .085f, .43f), detail, 0);
            B(new Vector3(0, .145f, .025f), new Vector3(.52f, .07f, .45f), accent, 0);
            for (int side = -1; side <= 1; side += 2)
            {
                B(new Vector3(side * .19f, .48f, .25f), new Vector3(.065f, .19f, .065f), detail, 1);
                B(new Vector3(side * .19f, .56f, .27f), new Vector3(.12f, .09f, .1f), dark, 1);
                B(
                    new Vector3(side * .19f, .56f, .325f),
                    new Vector3(.055f, .055f, .015f),
                    accent,
                    1
                );
                for (int leg = 0; leg < 4; leg++)
                {
                    float z = .24f - leg * .16f;
                    int bone = (side < 0 ? 2 : 3) + (leg >= 2 ? 2 : 0);
                    B(
                        new Vector3(side * .45f, .21f, z),
                        new Vector3(.31f, .07f, .08f),
                        shell,
                        bone,
                        side * 16
                    );
                    B(
                        new Vector3(side * .60f, .12f, z - .045f),
                        new Vector3(.075f, .23f, .065f),
                        detail,
                        bone,
                        -side * 27
                    );
                    B(
                        new Vector3(side * .64f, .035f, z + .005f),
                        new Vector3(.12f, .04f, .12f),
                        dark,
                        bone
                    );
                }
                int claw = side < 0 ? 7 : 8;
                B(
                    new Vector3(side * .45f, .30f, .41f),
                    new Vector3(.11f, .11f, .34f),
                    shell,
                    claw,
                    -side * 12
                );
                B(
                    new Vector3(side * .48f, .33f, .61f),
                    new Vector3(.25f, .19f, .25f),
                    detail,
                    claw
                );
                B(
                    new Vector3(side * .56f, .34f, .79f),
                    new Vector3(.085f, .13f, .22f),
                    shell,
                    claw,
                    -side * 12
                );
                B(
                    new Vector3(side * .39f, .34f, .78f),
                    new Vector3(.075f, .12f, .18f),
                    accent,
                    claw,
                    side * 16
                );
            }
            B(new Vector3(0, .26f, .31f), new Vector3(.2f, .055f, .04f), dark, 0);
            for (int i = 0; i < 3; i++)
                B(
                    new Vector3(0, .48f, .15f - i * .15f),
                    new Vector3(.10f, .025f, .09f),
                    shell * .85f,
                    0
                );
            if (king)
            {
                B(new Vector3(0, .50f, -.02f), new Vector3(.34f, .08f, .28f), accent, 0);
                for (int i = -1; i <= 1; i++)
                    B(
                        new Vector3(i * .12f, .59f, -.04f),
                        new Vector3(.065f, .16f, .07f),
                        accent,
                        0
                    );
                B(new Vector3(0, .53f, .12f), new Vector3(.09f, .055f, .035f), dark, 0);
            }
        }

        void PoseCrab(float amount)
        {
            float step = Mathf.Sin(phase * 1.1f) * amount;
            for (int i = 2; i < 6; i++)
                bones[i].localRotation = Quaternion.Euler(
                    0,
                    step * ((i == 2 || i == 5) ? 18 : -18),
                    Mathf.Abs(step) * (i % 2 == 0 ? -9 : 9)
                );
            float strike = Mathf.Sin(
                Mathf.Clamp01((Time.time - attackAt) / attackLength) * Mathf.PI
            );
            bones[7].localRotation = Quaternion.Euler(
                -strike * 38,
                Mathf.Sin(Time.time * 1.3f) * 6 - strike * 19,
                0
            );
            bones[8].localRotation = Quaternion.Euler(
                -strike * 38,
                -Mathf.Sin(Time.time * 1.3f) * 6 + strike * 19,
                0
            );
            bones[1].localRotation = Quaternion.Euler(0, Mathf.Sin(Time.time * .9f) * 7, 0);
        }
    }
}
