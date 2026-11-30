using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace EasyCraft.Editor
{
    public static class AudioAssetGenerator
    {
        const int SampleRate = 44100;

        [MenuItem("EasyCraft/Rebuild Generated Sounds")]
        public static void Generate()
        {
            Directory.CreateDirectory("Assets/EasyCraft/Resources/Audio/Generated");
            Write("swing", .18f, 1, (t, n, f) => n * Mathf.Sin(t * Mathf.PI) * .5f);
            Write("jump", .10f, 2, (t, n, f) =>
                (Mathf.Sin((1 - t) * t * 160) * .22f + n * .15f) * Mathf.Pow(1 - t, 2)
            );
            Write("hurt", .22f, 3, (t, n, f) =>
                (Mathf.Sin(t * 190 * (1 - t * .4f)) * .4f + n * .35f) * Mathf.Pow(1 - t, 2)
            );
            Write("eat", .21f, 4, (t, n, f) =>
                n
                * (.2f + .8f * Mathf.Pow(Mathf.Max(0, Mathf.Sin(t * 23)), 4))
                * Mathf.Pow(1 - t, 1.4f)
            );
            Write("break_soft", .28f, 5, (t, n, f) => (n * .8f + f * .4f) * Mathf.Pow(1 - t, 2));
            for (int variant = 0; variant < 2; variant++)
            {
                Write("dig_soft_" + variant, .12f, 10 + variant, (t, n, f) =>
                    (n * .4f + f * .6f) * Mathf.Pow(1 - t, 3)
                );
                Write("step_soft_" + variant, .14f, 20 + variant, (t, n, f) =>
                    (n * .4f + f * .5f) * Mathf.Pow(1 - t, 3)
                );
                Write("step_stone_" + variant, .105f, 30 + variant, (t, n, f) =>
                    (Mathf.Sin(t * 140) * .2f + n * .45f) * Mathf.Pow(1 - t, 5)
                );
                Write("step_wood_" + variant, .13f, 40 + variant, (t, n, f) =>
                    (Mathf.Sin(t * 190) * .28f + n * .22f) * Mathf.Pow(1 - t, 4)
                );
            }
            AssetDatabase.Refresh();
            Debug.Log("EasyCraft original synthesized sounds generated.");
        }

        static void Write(
            string name,
            float seconds,
            int seed,
            Func<float, float, float, float> signal
        )
        {
            int count = (int)(seconds * SampleRate);
            var random = new System.Random(seed);
            float filtered = 0;
            string path = "Assets/EasyCraft/Resources/Audio/Generated/" + name + ".wav";
            using (var writer = new BinaryWriter(File.Create(path)))
            {
                writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
                writer.Write(36 + count * 2);
                writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)1);
                writer.Write(SampleRate);
                writer.Write(SampleRate * 2);
                writer.Write((short)2);
                writer.Write((short)16);
                writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));
                writer.Write(count * 2);
                for (int i = 0; i < count; i++)
                {
                    float t = (float)i / (count - 1),
                        noise = (float)(random.NextDouble() * 2 - 1);
                    filtered = Mathf.Lerp(filtered, noise, .18f);
                    float fade = Mathf.Min(1, i / 100f) * Mathf.Min(1, (count - i) / 200f);
                    float sample = Mathf.Clamp(
                        signal(t, noise, filtered) * fade * .7f,
                        -.95f,
                        .95f
                    );
                    writer.Write((short)(sample * short.MaxValue));
                }
            }
        }
    }
}
