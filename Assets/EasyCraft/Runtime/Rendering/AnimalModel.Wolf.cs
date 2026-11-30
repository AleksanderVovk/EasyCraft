using System;
using UnityEngine;

namespace EasyCraft
{
    public sealed partial class AnimalModel
    {
        const int WolfJaw = 7;
        bool wolf;
        float wolfHowlAt = float.NegativeInfinity;

        void SetWolfRest()
        {
            rest[0] = new Vector3(0, .66f, -.02f);
            rest[1] = new Vector3(0, .87f, .52f);
            for (int i = 2; i < 6; i++)
                rest[i] = new Vector3(i % 2 == 0 ? -.19f : .19f, .55f, i < 4 ? .34f : -.37f);
            rest[6] = new Vector3(0, .69f, -.57f);
            rest[WolfJaw] = rest[1] + new Vector3(0, -.123f, .12f);
        }

        internal void PlayHowl()
        {
            if (wolf && !stunned)
                wolfHowlAt = Time.time;
        }

        void PoseWolf(float amount)
        {
            float elapsed = Time.time - wolfHowlAt;
            float howl = stunned
                ? 0
                : Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, .30f, elapsed))
                    * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.81f, 2.47f, elapsed)));
            float bite = Mathf.Sin(Mathf.Clamp01((Time.time - attackAt) / attackLength) * Mathf.PI);
            for (int i = 2; i < 6; i++)
                bones[i].localRotation = Quaternion.Euler(
                    Mathf.Sin(phase * .72f + ((i == 2 || i == 5) ? 0 : Mathf.PI)) * 31 * amount,
                    0,
                    0
                );
            float bob = Mathf.Abs(Mathf.Sin(phase * .72f)) * .024f * amount;
            bones[0].localPosition = rest[0] + Vector3.up * bob;
            bones[1].localPosition = rest[1] + Vector3.up * bob;
            bones[1].localRotation = Quaternion.Euler(
                -42 * howl + 15 * bite,
                Mathf.Sin(phase * .22f) * 3 * (1 - howl),
                0
            );
            bones[WolfJaw].localRotation = Quaternion.Euler(Mathf.Max(howl * 24, bite * 31), 0, 0);
            bones[6].localRotation = Quaternion.Euler(
                12 * amount,
                Mathf.Sin(Time.time * 3.6f + phase * .3f) * (5 + 12 * amount),
                0
            );
        }

        static void BuildWolf(
            Action<Vector3, Vector3, Color, int, float> box,
            Vector3[] rest,
            Color coat,
            Color light
        )
        {
            var dark = new Color32(45, 49, 58, 255);
            var eyes = new Color32(222, 167, 70, 255);
            var ivory = new Color32(229, 221, 193, 255);
            void Part(int bone, Vector3 offset, Vector3 size, Color color, float tilt = 0) =>
                box(rest[bone] + offset, size, color, bone, tilt);

            Part(0, Vector3.zero, new Vector3(.49f, .39f, 1.10f), coat);
            Part(
                0,
                new Vector3(0, .15f, .11f),
                new Vector3(.42f, .18f, .72f),
                Color.Lerp(coat, dark, .45f)
            );
            Part(0, new Vector3(0, .025f, .42f), new Vector3(.45f, .46f, .36f), coat);
            Part(0, new Vector3(0, -.11f, .47f), new Vector3(.32f, .27f, .30f), light);
            Part(1, Vector3.zero, new Vector3(.39f, .33f, .34f), coat);
            Part(1, new Vector3(0, -.053f, .224f), new Vector3(.28f, .179f, .28f), light);
            Part(1, new Vector3(0, -.019f, .369f), new Vector3(.166f, .115f, .064f), dark);
            Part(WolfJaw, new Vector3(0, -.031f, .103f), new Vector3(.216f, .073f, .259f), light);
            Part(WolfJaw, new Vector3(0, .008f, .122f), new Vector3(.18f, .015f, .197f), dark);
            for (int side = -1; side <= 1; side += 2)
            {
                Part(
                    1,
                    new Vector3(side * .147f, .198f, -.041f),
                    new Vector3(.111f, .183f, .128f),
                    coat,
                    -side * 11
                );
                Part(
                    1,
                    new Vector3(side * .159f, .249f, -.038f),
                    new Vector3(.069f, .10f, .081f),
                    coat,
                    -side * 11
                );
                Part(
                    1,
                    new Vector3(side * .151f, .206f, .019f),
                    new Vector3(.058f, .107f, .027f),
                    light,
                    -side * 11
                );
                Part(
                    1,
                    new Vector3(side * .127f, .044f, .174f),
                    new Vector3(.085f, .055f, .025f),
                    dark
                );
                Part(
                    1,
                    new Vector3(side * .128f, .044f, .187f),
                    new Vector3(.046f, .034f, .011f),
                    eyes
                );
                Part(
                    1,
                    new Vector3(side * .181f, -.097f, .059f),
                    new Vector3(.126f, .123f, .253f),
                    light,
                    side * 14
                );
                Part(
                    1,
                    new Vector3(side * .111f, -.133f, .293f),
                    new Vector3(.027f, .044f, .033f),
                    ivory
                );
            }

            for (int i = 2; i < 6; i++)
            {
                Part(i, new Vector3(0, -.08f, 0), new Vector3(.157f, .30f, .19f), coat);
                Part(i, new Vector3(0, -.29f, -.026f), new Vector3(.109f, .30f, .124f), light);
                Part(i, new Vector3(0, -.484f, .027f), new Vector3(.148f, .125f, .215f), dark);
            }
            Part(6, new Vector3(0, -.061f, -.147f), new Vector3(.193f, .179f, .40f), coat);
            Part(6, new Vector3(0, -.131f, -.378f), new Vector3(.157f, .156f, .22f), coat);
            Part(6, new Vector3(0, -.155f, -.483f), new Vector3(.109f, .126f, .103f), light);
        }
    }
}
