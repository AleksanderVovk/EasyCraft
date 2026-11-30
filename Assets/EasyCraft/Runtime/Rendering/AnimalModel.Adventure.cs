using System;
using UnityEngine;

namespace EasyCraft
{
    public sealed partial class AnimalModel
    {
        bool miner;

        void SetAdventureRest(MobDefinition d)
        {
            if (d.model == "mammoth")
            {
                rest[0] = new Vector3(0, 1.85f, -.1f);
                rest[1] = new Vector3(0, 2.35f, 1.25f);
                rest[6] = new Vector3(0, 1.7f, -1.65f);
                for (int i = 2; i < 6; i++)
                    rest[i] = new Vector3(i % 2 == 0 ? -.82f : .82f, .9f, i < 4 ? .95f : -1.05f);
            }
            if (d.model == "lion")
            {
                rest[0] = new Vector3(0, .92f, -.08f);
                rest[1] = new Vector3(0, 1.16f, .85f);
                rest[6] = new Vector3(0, .9f, -1.02f);
                for (int i = 2; i < 6; i++)
                    rest[i] = new Vector3(i % 2 == 0 ? -.34f : .34f, .53f, i < 4 ? .5f : -.65f);
            }
            if (d.model == "boar")
                for (int i = 0; i < 7; i++)
                    rest[i] *= 1.15f;
            if (d.model == "cave_gnome")
                for (int i = 0; i < 7; i++)
                    rest[i] *= .74f;
            if (d.IsEagle)
                for (int i = 0; i < 7; i++)
                    rest[i] *= 1.65f;
        }

        static void BuildAdventure(
            Action<Vector3, Vector3, Color, int, float> box,
            Vector3[] rest,
            MobDefinition d,
            Color main,
            Color detail
        )
        {
            Color ivory = new Color32(236, 215, 168, 255),
                dark = new Color32(44, 29, 24, 255);
            void B(int bone, Vector3 offset, Vector3 size, Color color, float tilt = 0) =>
                box(rest[bone] + offset, size, color, bone, tilt);
            if (d.model == "cave_gnome")
            {
                B(0, Vector3.zero, new Vector3(.42f, .42f, .31f), detail);
                B(0, new Vector3(0, -.19f, 0), new Vector3(.45f, .08f, .34f), dark);
                B(0, new Vector3(.07f, -.18f, .19f), new Vector3(.11f, .08f, .05f), ivory);
                B(1, Vector3.zero, new Vector3(.44f, .4f, .4f), main);
                for (int side = -1; side <= 1; side += 2)
                    B(
                        1,
                        new Vector3(side * .10f, .02f, .21f),
                        new Vector3(.07f, .055f, .022f),
                        dark
                    );
                for (int i = 2; i < 6; i++)
                {
                    bool arm = i >= 4;
                    B(
                        i,
                        new Vector3(0, arm ? -.17f : -.21f, 0),
                        new Vector3(.17f, arm ? .38f : .45f, .21f),
                        arm ? detail : dark
                    );
                    if (arm)
                        B(i, new Vector3(0, -.35f, .015f), new Vector3(.18f, .13f, .2f), main);
                    else
                        B(i, new Vector3(0, -.44f, .055f), new Vector3(.20f, .12f, .30f), dark);
                }
            }
            else if (d.model == "boar")
            {
                B(0, Vector3.zero, new Vector3(.85f, .67f, 1.35f), main);
                B(1, Vector3.zero, new Vector3(.62f, .58f, .65f), main);
                B(1, new Vector3(0, -.09f, .38f), new Vector3(.48f, .25f, .32f), detail);
                for (int side = -1; side <= 1; side += 2)
                {
                    B(
                        1,
                        new Vector3(side * .25f, -.08f, .38f),
                        new Vector3(.09f, .34f, .1f),
                        ivory,
                        side * 19
                    );
                    B(
                        1,
                        new Vector3(side * .25f, .37f, -.08f),
                        new Vector3(.18f, .23f, .15f),
                        detail,
                        side * 15
                    );
                    B(
                        1,
                        new Vector3(side * .318f, .07f, .16f),
                        new Vector3(.025f, .08f, .08f),
                        dark
                    );
                }
                for (int i = 2; i < 6; i++)
                    B(i, new Vector3(0, -.22f, 0), new Vector3(.23f, .56f, .27f), main);
                for (int i = 0; i < 6; i++)
                    B(0, new Vector3(0, .39f, -.5f + i * .19f), new Vector3(.14f, .2f, .09f), dark);
            }
            else if (d.model == "mammoth")
            {
                B(0, Vector3.zero, new Vector3(2.25f, 2.0f, 3.15f), main);
                B(0, new Vector3(0, .95f, -.2f), new Vector3(1.8f, .5f, 2.35f), main);
                B(1, Vector3.zero, new Vector3(1.55f, 1.65f, 1.4f), main);
                for (int i = 2; i < 6; i++)
                {
                    B(i, new Vector3(0, -.24f, 0), new Vector3(.65f, 1.3f, .72f), detail);
                    B(i, new Vector3(0, -.67f, .04f), new Vector3(.72f, .23f, .8f), dark);
                }
                for (int side = -1; side <= 1; side += 2)
                {
                    B(
                        1,
                        new Vector3(side * .87f, .05f, -.24f),
                        new Vector3(.25f, 1.05f, .75f),
                        detail
                    );
                    B(
                        1,
                        new Vector3(side * .78f, .23f, .42f),
                        new Vector3(.035f, .13f, .13f),
                        dark
                    );
                    for (int segment = 0; segment < 4; segment++)
                        B(
                            1,
                            new Vector3(
                                side * (.55f + segment * .09f),
                                -.5f + segment * segment * .06f,
                                .72f + segment * .31f
                            ),
                            new Vector3(.19f - segment * .025f, .21f - segment * .025f, .39f),
                            ivory,
                            side * 8
                        );
                }
                for (int i = 0; i < 5; i++)
                    B(
                        1,
                        new Vector3(0, -.25f - i * .27f, .8f + i * .09f),
                        new Vector3(.43f - i * .045f, .36f, .43f),
                        detail
                    );
                for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 6; i++)
                    B(
                        0,
                        new Vector3(side * 1.07f, -.85f, -1.2f + i * .45f),
                        new Vector3(.25f, .55f, .31f),
                        detail,
                        side * (i % 2 == 0 ? 8 : -8)
                    );
                B(6, new Vector3(0, -.32f, -.16f), new Vector3(.17f, .8f, .18f), detail);
            }
            else if (d.model == "lion")
            {
                B(0, Vector3.zero, new Vector3(.92f, .8f, 1.9f), main);
                B(1, new Vector3(0, -.06f, -.1f), new Vector3(1.07f, 1.03f, .9f), detail);
                B(1, new Vector3(0, 0, .29f), new Vector3(.66f, .61f, .63f), main);
                B(1, new Vector3(0, -.17f, .65f), new Vector3(.48f, .25f, .23f), ivory);
                B(1, new Vector3(0, -.08f, .78f), new Vector3(.17f, .13f, .05f), dark);
                for (int s = -1; s <= 1; s += 2)
                {
                    B(1, new Vector3(s * .3f, .37f, .18f), new Vector3(.2f, .19f, .15f), main);
                    B(1, new Vector3(s * .34f, .1f, .43f), new Vector3(.025f, .08f, .12f), dark);
                }
                for (int i = 2; i < 6; i++)
                {
                    B(i, new Vector3(0, -.18f, 0), new Vector3(.25f, .7f, .31f), main);
                    B(i, new Vector3(0, -.44f, .1f), new Vector3(.33f, .18f, .47f), main);
                }
                B(6, new Vector3(0, -.1f, -.42f), new Vector3(.1f, .1f, .9f), main);
                B(6, new Vector3(0, -.1f, -.91f), new Vector3(.22f, .19f, .24f), detail);
            }
        }

        static void BuildEagle(
            Action<Vector3, Vector3, Color, int, float> box,
            Vector3[] rest,
            Color main,
            Color detail
        )
        {
            const float scale = 1.65f;
            var small = new Vector3[rest.Length];
            for (int i = 0; i < rest.Length; i++)
                small[i] = rest[i] / scale;
            BuildCrow(
                (pos, size, color, bone, tilt) =>
                {
                    if (bone == 1)
                        color =
                            pos.z > small[1].z + .15f
                                ? new Color32(213, 162, 47, 255)
                                : new Color32(228, 221, 194, 255);
                    if (bone == 2 || bone == 3)
                        color = new Color32(194, 137, 36, 255);
                    box(pos * scale, size * scale, color, bone, tilt);
                },
                small,
                main,
                detail
            );
        }

        static void MinerHat(
            Action<Vector3, Vector3, Color, int, float> box,
            Vector3 head,
            bool gnome
        )
        {
            float s = gnome ? .8f : 1;
            Color cap = new Color32(186, 139, 46, 255),
                band = new Color32(47, 44, 38, 255),
                lamp = new Color32(255, 238, 146, 255);
            box(head + Vector3.up * .28f * s, new Vector3(.60f, .17f, .55f) * s, cap, 1, 0);
            box(head + Vector3.up * .18f * s, new Vector3(.64f, .07f, .60f) * s, band, 1, 0);
            box(
                head + new Vector3(0, .25f, .33f) * s,
                new Vector3(.22f, .20f, .08f) * s,
                band,
                1,
                0
            );
            box(
                head + new Vector3(0, .25f, .38f) * s,
                new Vector3(.15f, .135f, .025f) * s,
                lamp,
                1,
                0
            );
            if (gnome)
            {
                box(
                    head + new Vector3(0, -.26f, .20f),
                    new Vector3(.34f, .38f, .24f),
                    new Color32(203, 186, 156, 255),
                    1,
                    0
                );
                box(
                    head + new Vector3(0, .0f, .30f),
                    new Vector3(.15f, .14f, .16f),
                    new Color32(198, 139, 99, 255),
                    1,
                    0
                );
            }
        }
    }
}
