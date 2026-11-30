using UnityEngine;

namespace EasyCraft
{
    public sealed class ArmorEquipment
    {
        public const int Count = 4,
            TalismanCount = 3;
        public const float MaximumProtection = .8f;
        public Inventory Inventory { get; }
        public float Protection { get; private set; }
        internal string[] Items { get; } = new string[Count];
        internal string[] Talismans { get; } = new string[TalismanCount];
        readonly ContentRegistry content;

        internal bool HasTalisman(string effect) => TalismanRules.Has(content, Talismans, effect);

        internal ItemStack[] Snapshot(bool talismans)
        {
            var result = new ItemStack[talismans ? TalismanCount : Count];
            for (int i = 0; i < result.Length; i++)
                result[i] = Inventory.Slots[i + (talismans ? Count : 0)].Copy();
            return result;
        }

        public ArmorEquipment(
            ContentRegistry content,
            ItemStack[] saved = null,
            ItemStack[] talismans = null
        )
        {
            this.content = content;
            Inventory = new Inventory(content, Count + TalismanCount) { InsertFilter = Accepts };
            if (saved != null)
            {
                for (int i = 0; i < Count && i < saved.Length; i++)
                    if (saved[i] != null && !saved[i].Empty && Accepts(i, saved[i].item))
                        Inventory.Slots[i] = new ItemStack
                        {
                            item = saved[i].item,
                            count = 1,
                            meter = content.Items[saved[i].item].NormalizeMeter(saved[i].meter),
                        };
            }
            if (talismans != null)
                for (int i = 0; i < TalismanCount && i < talismans.Length; i++)
                    if (
                        talismans[i] != null
                        && !talismans[i].Empty
                        && Accepts(Count + i, talismans[i].item)
                    )
                        Inventory.Slots[Count + i] = new ItemStack
                        {
                            item = talismans[i].item,
                            count = 1,
                        };
            Inventory.Changed += Refresh;
            Refresh();
        }

        public static int Slot(string type)
        {
            switch (type)
            {
                case "head":
                    return 0;
                case "chest":
                    return 1;
                case "legs":
                    return 2;
                case "feet":
                    return 3;
                default:
                    return -1;
            }
        }

        bool Accepts(int slot, string id) =>
            content.Items.TryGetValue(id, out var item)
            && (slot < Count ? Slot(item.armorSlot) == slot : !string.IsNullOrEmpty(item.talisman));

        void Refresh()
        {
            float protection = 0;
            for (int i = 0; i < Count; i++)
            {
                var stack = Inventory.Slots[i];
                Items[i] = stack.Empty ? null : stack.item;
                if (Items[i] != null)
                    protection += content.Items[Items[i]].armorProtection;
            }
            Protection = Mathf.Min(MaximumProtection, protection);
            for (int i = 0; i < TalismanCount; i++)
            {
                var stack = Inventory.Slots[Count + i];
                Talismans[i] = stack.Empty ? null : stack.item;
            }
        }
    }
}
