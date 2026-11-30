using System;
using UnityEngine;

namespace EasyCraft
{
    [Serializable]
    public sealed class FishingRecord
    {
        public string item;
        public int grams;
    }

    public static class FishWeights
    {
        public static int Roll(FishDefinition fish)
        {
            float chance = UnityEngine.Random.value,
                value;
            if (chance < .84f)
                value = Mathf.Lerp(
                    fish.minGrams,
                    fish.commonGrams,
                    Mathf.Pow(UnityEngine.Random.value, .8f)
                );
            else if (chance < .975f)
                value = Mathf.Lerp(
                    fish.commonGrams,
                    Mathf.Lerp(fish.commonGrams, fish.maxGrams, .85f),
                    Mathf.Pow(UnityEngine.Random.value, 1.6f)
                );
            else
                value = Mathf.Lerp(
                    fish.commonGrams,
                    fish.maxGrams,
                    UnityEngine.Random.Range(.85f, 1f)
                );
            return Mathf.Clamp(Mathf.RoundToInt(value), fish.minGrams, fish.maxGrams);
        }

        public static int Grade(FishDefinition fish, int grams)
        {
            float ratio = Mathf.InverseLerp(fish.commonGrams, fish.maxGrams, grams);
            return ratio >= .85f ? 2
                : ratio >= .35f ? 1
                : 0;
        }

        public static float Size(FishDefinition fish, int grams) =>
            Mathf.InverseLerp(fish.minGrams, fish.maxGrams, grams);
    }
}
