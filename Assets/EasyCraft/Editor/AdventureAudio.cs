using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace EasyCraft.Editor
{
    /// <summary>Reproducible offline processing of licensed recordings. No runtime synthesis.</summary>
    public static class AdventureAudio
    {
        public static void Prepare()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            string[] names = { "boar", "mammoth", "eagle", "lion", "gnome", "bones" };
            float[] pitch = { .91f, .72f, .94f, .8f, .88f, 1.04f };
            float[] duration = { 1.1f, 2.2f, 1.6f, 1.8f, .8f, .65f };
            Directory.CreateDirectory("Assets/EasyCraft/Resources/Audio/Adventure");
            for (int k = 0; k < names.Length; k++)
            {
                string source = "Assets/EasyCraft/AudioSources/Adventure/" + names[k] + ".mp3";
                var importer = (AudioImporter)AssetImporter.GetAtPath(source);
                var settings = importer.defaultSampleSettings;
                settings.loadType = AudioClipLoadType.DecompressOnLoad;
                settings.compressionFormat = AudioCompressionFormat.PCM;
                importer.defaultSampleSettings = settings;
                importer.loadInBackground = false;
                importer.SaveAndReimport();
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(source);
                clip.LoadAudioData();
                var data = new float[clip.samples * clip.channels];
                if (!clip.GetData(data, 0))
                    throw new Exception("Cannot decode " + source);
                var mono = new float[clip.samples];
                for (int i = 0; i < mono.Length; i++)
                for (int ch = 0; ch < clip.channels; ch++)
                    mono[i] += data[i * clip.channels + ch] / clip.channels;
                int window = Mathf.Min(mono.Length, (int)(duration[k] * clip.frequency * pitch[k]));
                int best = 0;
                double energy = 0,
                    bestEnergy = -1;
                for (int i = 0; i < mono.Length; i++)
                {
                    energy += mono[i] * mono[i];
                    if (i >= window)
                        energy -= mono[i - window] * mono[i - window];
                    if (i >= window - 1 && energy > bestEnergy)
                    {
                        bestEnergy = energy;
                        best = i - window + 1;
                    }
                }
                for (int variant = 1; variant <= 2; variant++)
                    foreach (bool hurt in new[] { false, true })
                    {
                        float rate = pitch[k] * (variant == 1 ? 1 : .94f) * (hurt ? 1.14f : 1);
                        float seconds = Mathf.Min(
                            hurt ? duration[k] * .43f : duration[k],
                            (mono.Length - best) / (float)clip.frequency / rate
                        );
                        int count = Mathf.Max(1, (int)(seconds * 22050));
                        var output = new float[count];
                        float filter = 0,
                            peak = .001f;
                        for (int i = 0; i < count; i++)
                        {
                            float cursor = best + i * clip.frequency * rate / 22050;
                            int at = Mathf.Clamp((int)cursor, 0, mono.Length - 2);
                            float raw = Mathf.Lerp(mono[at], mono[at + 1], cursor - at);
                            filter += .55f * (raw - filter);
                            float envelope =
                                Mathf.Min(1, i / 330f) * Mathf.Min(1, (count - i) / 660f);
                            output[i] = (float)Math.Tanh(filter * 1.3f) * envelope;
                            peak = Mathf.Max(peak, Mathf.Abs(output[i]));
                        }
                        string path =
                            "Assets/EasyCraft/Resources/Audio/Adventure/"
                            + names[k]
                            + (hurt ? "_hurt_" : "_call_")
                            + variant
                            + ".wav";
                        using (var writer = new BinaryWriter(File.Create(path)))
                        {
                            writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
                            writer.Write(36 + count * 2);
                            writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
                            writer.Write(16);
                            writer.Write((short)1);
                            writer.Write((short)1);
                            writer.Write(22050);
                            writer.Write(44100);
                            writer.Write((short)2);
                            writer.Write((short)16);
                            writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));
                            writer.Write(count * 2);
                            foreach (float sample in output)
                                writer.Write((short)(sample / peak * .78f * 32767));
                        }
                    }
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            foreach (
                string path in Directory.GetFiles(
                    "Assets/EasyCraft/Resources/Audio/Adventure",
                    "*.wav"
                )
            )
            {
                var importer = (AudioImporter)AssetImporter.GetAtPath(path.Replace('\\', '/'));
                var settings = importer.defaultSampleSettings;
                settings.loadType = AudioClipLoadType.DecompressOnLoad;
                settings.compressionFormat = AudioCompressionFormat.Vorbis;
                settings.quality = .65f;
                settings.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate;
                settings.sampleRateOverride = 22050;
                importer.forceToMono = true;
                importer.defaultSampleSettings = settings;
                importer.SaveAndReimport();
            }
            Debug.Log(
                "ADVENTURE_AUDIO_PASS: 24 edited recording clips, 22.05 kHz mono, normalized with fades."
            );
        }
    }
}
