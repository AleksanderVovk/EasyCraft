using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace EasyCraft
{
    [Serializable]
    public sealed class PurchaseRecord
    {
        public string transaction,
            product,
            worldPath;
        public bool delivered;
    }

    [Serializable]
    sealed class PurchaseJournal
    {
        public List<PurchaseRecord> records = new List<PurchaseRecord>();
    }

    /// <summary>Reserve destination, atomically save items + receipt ID, then confirm delivery.
    /// The installation journal prevents redelivery into a different world after a crash.</summary>
    public sealed class PurchaseDelivery
    {
        readonly string path;
        readonly PurchaseJournal journal;

        public PurchaseDelivery(string path = null)
        {
            this.path = path
                ?? Path.Combine(Application.persistentDataPath, "Purchases", "transactions.json");
            // Fail closed on corruption. Never silently discard paid-item history.
            journal = File.Exists(this.path)
                ? JsonUtility.FromJson<PurchaseJournal>(File.ReadAllText(this.path))
                : new PurchaseJournal();
            if (journal?.records == null)
                throw new InvalidDataException("Invalid purchase journal");
        }

        void Persist() => SaveService.WriteAtomic(path, JsonUtility.ToJson(journal, true));

        public bool TryDeliver(
            string transaction,
            ShopPack pack,
            Inventory inventory,
            List<string> granted,
            string worldPath,
            Action save,
            out string reason
        )
        {
            reason = "";
            if (string.IsNullOrWhiteSpace(transaction) || pack == null)
                throw new ArgumentException("Missing purchase identity");
            worldPath = Path.GetFullPath(worldPath);
            var record = journal.records.Find(r => r.transaction == transaction);
            if (record != null && record.product != pack.productId)
                throw new InvalidDataException("Purchase product mismatch");
            if (record == null)
            {
                record = new PurchaseRecord
                {
                    transaction = transaction,
                    product = pack.productId,
                    worldPath = worldPath,
                };
                journal.records.Add(record);
                try
                {
                    Persist();
                }
                catch
                {
                    journal.records.Remove(record);
                    throw;
                }
            }
            if (record.delivered)
                return true;
            // Recover the crash window between the world save and journal save, even in another world.
            if (File.Exists(record.worldPath))
            {
                var saved = JsonUtility.FromJson<SaveData>(File.ReadAllText(record.worldPath));
                if (saved?.purchaseTransactions?.Contains(transaction) == true)
                {
                    record.delivered = true;
                    Persist();
                    return true;
                }
            }
            if (!string.Equals(record.worldPath, worldPath, StringComparison.OrdinalIgnoreCase))
            {
                reason = "Откройте мир, в котором была начата покупка";
                return false;
            }
            if (granted.Contains(transaction))
            {
                save();
                record.delivered = true;
                Persist();
                return true;
            }
            if (!inventory.CanAddBundle(pack.rewards))
            {
                reason = "Освободите место в инвентаре — набор ожидает выдачи";
                return false;
            }
            var before = new ItemStack[inventory.Slots.Length];
            for (int i = 0; i < before.Length; i++)
                before[i] = inventory.Slots[i].Copy();
            if (!inventory.AddBundle(pack.rewards))
                throw new InvalidOperationException("Inventory changed during delivery");
            granted.Add(transaction);
            try
            {
                save();
            }
            catch
            {
                granted.Remove(transaction);
                inventory.RestoreExact(before);
                throw;
            }
            // If this write fails, the world receipt above proves delivery on retry.
            record.delivered = true;
            try
            {
                Persist();
            }
            catch
            {
                record.delivered = false;
                throw;
            }
            return true;
        }
    }
}
