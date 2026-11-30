using UnityEngine;

namespace EasyCraft
{
    internal static class TalismanRules
    {
        internal const float MagnetRange = 8f,
            WingSeconds = 10f,
            RegenerationInterval = 4f,
            FireSeconds = 5f;
        internal const string Magnet = "magnet",
            Claws = "cat_claws",
            Regeneration = "regeneration_ring",
            Cloud = "cloud_bottle",
            Fists = "steel_fists",
            Plate = "steel_plate",
            Wings = "wings",
            Fire = "fire_ring";

        internal static bool Known(string effect) =>
            effect is Magnet or Claws or Regeneration or Cloud or Fists or Plate or Wings or Fire;

        internal static bool Has(ContentRegistry content, string[] equipped, string effect)
        {
            if (equipped == null)
                return false;
            for (int i = 0; i < Mathf.Min(ArmorEquipment.TalismanCount, equipped.Length); i++)
                if (
                    !string.IsNullOrEmpty(equipped[i])
                    && content.Items.TryGetValue(equipped[i], out var item)
                    && item.talisman == effect
                )
                    return true;
            return false;
        }

        // A seeded exponential race chooses exactly one item, weighted by rarity.
        // Per-item hashes keep the result stable across dictionary order.
        internal static ItemDefinition ChestTalisman(
            ContentRegistry content,
            TerrainGenerator terrain,
            Vector3Int cell
        )
        {
            ItemDefinition selected = null;
            double best = double.PositiveInfinity;
            foreach (var item in content.Items.Values)
            {
                if (item.talismanChestChance <= 0)
                    continue;
                double score =
                    -System.Math.Log(1.0 - ChestRoll(terrain, cell, item.id))
                    / item.talismanChestChance;
                if (
                    score < best
                    || score == best
                        && (selected == null || string.CompareOrdinal(item.id, selected.id) < 0)
                )
                {
                    best = score;
                    selected = item;
                }
            }
            return selected;
        }

        internal static float ChestRoll(TerrainGenerator terrain, Vector3Int cell, string item)
        {
            unchecked
            {
                uint salt = 2166136261u;
                foreach (char c in item)
                    salt = (salt ^ c) * 16777619u;
                uint roll = terrain.Hash(
                    cell.x + (int)salt,
                    cell.z + cell.y * 8191 - (int)(salt >> 1)
                );
                return (roll >> 8) * (1f / 16777216f);
            }
        }

        internal static float Ignition(bool ring) => ring && Random.value < .30f ? FireSeconds : 0;
    }
}
