using System.Collections.Generic;
using UnityEngine;

namespace EasyCraft
{
    public sealed partial class FishingSystem
    {
        readonly Dictionary<string, int> records = new Dictionary<string, int>();
        public string LastCatchItem { get; private set; }
        public int LastCatchGrams { get; private set; }
        public int LastCatchGrade { get; private set; }
        public bool LastCatchRecord { get; private set; }
        public float LastCatchTime { get; private set; } = float.NegativeInfinity;

        public FishDefinition Definition(string id)
        {
            foreach (var f in settings.fish)
                if (f.item == id)
                    return f;
            return null;
        }

        public static string WeightText(int grams) =>
            grams < 1000
                ? GameText.Format("{0} г", grams)
                : GameText.Format("{0:0.###} кг", grams / 1000f);

        public string DisplayName(string item, int grams)
        {
            string name = GameText.Get(game.World.Content.Items[item].displayName);
            var fish = Definition(item);
            return fish != null && grams > 0 && FishWeights.Grade(fish, grams) == 2
                ? GameText.Format("{0} (Трофей)", name)
                : name;
        }

        public int Record(string item) => records.TryGetValue(item, out int value) ? value : 0;

        void RestoreRecords(List<FishingRecord> saved)
        {
            if (saved != null)
                foreach (var record in saved)
                    if (record != null && Definition(record.item) != null && record.grams > 0)
                        records[record.item] = Mathf.Clamp(
                            record.grams,
                            0,
                            Definition(record.item).maxGrams
                        );
        }

        public List<FishingRecord> RecordSnapshot()
        {
            var result = new List<FishingRecord>();
            foreach (var pair in records)
                result.Add(new FishingRecord { item = pair.Key, grams = pair.Value });
            return result;
        }

        void AnnounceCatch(FishDefinition fish, int grams)
        {
            int before = Record(fish.item);
            LastCatchRecord = before > 0 && grams > before;
            if (grams > before)
                records[fish.item] = grams;
            LastCatchItem = fish.item;
            LastCatchGrams = grams;
            LastCatchGrade = FishWeights.Grade(fish, grams);
            LastCatchTime = Time.unscaledTime;
            game.Audio?.Play(LastCatchGrade > 0 || LastCatchRecord ? "craft" : "pickup");
        }
    }
}
