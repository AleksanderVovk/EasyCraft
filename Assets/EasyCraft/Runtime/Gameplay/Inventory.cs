using System;

namespace EasyCraft
{
    [Serializable]
    public sealed class ItemStack
    {
        public string item;
        public int count,
            meter,
            fishWeightGrams;
        public bool Empty => string.IsNullOrEmpty(item) || count <= 0;

        public ItemStack Copy() =>
            new ItemStack
            {
                item = item,
                count = count,
                meter = meter,
                fishWeightGrams = fishWeightGrams,
            };
    }

    /// <summary>Inventory and crafting are atomic: a failed operation never loses items.</summary>
    public sealed class Inventory
    {
        public const int SlotCount = 27;
        public ItemStack[] Slots { get; private set; }

        sealed class CursorData
        {
            public ItemStack Stack = new ItemStack();
            public int Origin = -1;
        }

        CursorData cursorData = new CursorData();
        public ItemStack Cursor
        {
            get => cursorData.Stack;
            private set => cursorData.Stack = value;
        }
        public int CursorOrigin
        {
            get => cursorData.Origin;
            private set => cursorData.Origin = value;
        }
        Inventory first,
            second;
        bool syncing;
        public event Action Changed;
        public Func<int, string, bool> InsertFilter;

        public bool CanInsert(int slot, string item) =>
            slot >= 0
            && slot < Slots.Length
            && (
                first != null
                    ? (
                        slot < first.Slots.Length
                            ? first.CanInsert(slot, item)
                            : second.CanInsert(slot - first.Slots.Length, item)
                    )
                    : InsertFilter == null || InsertFilter(slot, item)
            );

        public void SignalChanged() => NotifyChanged();

        readonly ContentRegistry content;

        public Inventory(ContentRegistry content, int slotCount = SlotCount)
        {
            if (slotCount <= 0 || slotCount > 108)
                throw new ArgumentOutOfRangeException(nameof(slotCount));
            this.content = content;
            Slots = new ItemStack[slotCount];
            for (int i = 0; i < Slots.Length; i++)
                Slots[i] = new ItemStack();
        }

        public Inventory OpenWindow(Inventory storage)
        {
            var view = new Inventory(content, Slots.Length + storage.Slots.Length)
            {
                first = this,
                second = storage,
                cursorData = cursorData,
            };
            Changed += view.SyncWindow;
            storage.Changed += view.SyncWindow;
            view.SyncWindow();
            return view;
        }

        public void SyncWindow()
        {
            if (first == null || syncing)
                return;
            Array.Copy(first.Slots, 0, Slots, 0, first.Slots.Length);
            Array.Copy(second.Slots, 0, Slots, first.Slots.Length, second.Slots.Length);
        }

        public void CloseWindow()
        {
            if (first == null)
                return;
            first.Changed -= SyncWindow;
            second.Changed -= SyncWindow;
            if (CursorOrigin >= first.Slots.Length)
                CursorOrigin = -1;
        }

        void NotifyChanged()
        {
            if (first != null)
            {
                syncing = true;
                Array.Copy(Slots, 0, first.Slots, 0, first.Slots.Length);
                Array.Copy(Slots, first.Slots.Length, second.Slots, 0, second.Slots.Length);
                first.Changed?.Invoke();
                second.Changed?.Invoke();
                syncing = false;
            }
            Changed?.Invoke();
        }

        ItemStack[] Copy()
        {
            var result = new ItemStack[Slots.Length];
            for (int i = 0; i < Slots.Length; i++)
                result[i] = Slots[i].Copy();
            return result;
        }

        bool AddTo(ItemStack[] slots, string id, int count, int meter = 0, int fishWeightGrams = 0)
        {
            if (count <= 0 || !content.Items.TryGetValue(id, out var item))
                return false;
            for (int index = 0; index < slots.Length; index++)
            {
                var s = slots[index];
                if (!CanInsert(index, id))
                    continue;
                if (
                    s.Empty
                    || s.item != id
                    || s.meter != item.NormalizeMeter(meter)
                    || s.fishWeightGrams != item.NormalizeFishWeight(fishWeightGrams)
                )
                    continue;
                int add = Math.Min(count, item.maxStack - s.count);
                s.count += add;
                count -= add;
                if (count == 0)
                    return true;
            }
            for (int index = 0; index < slots.Length; index++)
            {
                var s = slots[index];
                if (!CanInsert(index, id))
                    continue;
                if (!s.Empty)
                    continue;
                int add = Math.Min(count, item.maxStack);
                s.item = id;
                s.count = add;
                s.meter = item.NormalizeMeter(meter);
                s.fishWeightGrams = item.NormalizeFishWeight(fishWeightGrams);
                count -= add;
                if (count == 0)
                    return true;
            }
            return false;
        }

        public bool CanAddBundle(ShopReward[] rewards) => TryBundle(rewards, out _);

        internal void RestoreExact(ItemStack[] snapshot)
        {
            if (snapshot == null || snapshot.Length != Slots.Length)
                throw new ArgumentException("Invalid inventory snapshot");
            Slots = Array.ConvertAll(snapshot, s => s.Copy());
            NotifyChanged();
        }

        public bool AddBundle(ShopReward[] rewards)
        {
            if (!TryBundle(rewards, out var next))
                return false;
            Slots = next;
            NotifyChanged();
            return true;
        }

        bool TryBundle(ShopReward[] rewards, out ItemStack[] next)
        {
            next = Copy();
            if (rewards == null || rewards.Length == 0)
                return false;
            foreach (var reward in rewards)
                if (reward == null || !AddTo(next, reward.item, reward.count))
                    return false;
            return true;
        }

        public bool CanAdd(string id, int count) => AddTo(Copy(), id, count);

        public bool Add(string id, int count, int meter = 0, int fishWeightGrams = 0)
        {
            var next = Copy();
            if (!AddTo(next, id, count, meter, fishWeightGrams))
                return false;
            Slots = next;
            NotifyChanged();
            return true;
        }

        public bool RemoveAt(int slot, int count = 1)
        {
            if (slot < 0 || slot >= Slots.Length || count <= 0 || Slots[slot].count < count)
                return false;
            Slots[slot].count -= count;
            if (Slots[slot].count == 0)
                Slots[slot].item = null;
            NotifyChanged();
            return true;
        }

        public bool ExchangeAt(int slot, string expected, string replacement, int meter = 0)
        {
            if (
                slot < 0
                || slot >= Slots.Length
                || Slots[slot].item != expected
                || Slots[slot].count != 1
                || !content.Items.TryGetValue(replacement, out var definition)
                || !CanInsert(slot, replacement)
            )
                return false;
            Slots[slot] = new ItemStack
            {
                item = replacement,
                count = 1,
                meter = definition.NormalizeMeter(meter),
            };
            NotifyChanged();
            return true;
        }

        internal bool ReturnOneAt(int slot, string item, int meter = 0)
        {
            if (
                !content.Items.TryGetValue(item, out var definition)
                || !CanInsert(slot, item)
                || !Slots[slot].Empty
            )
                return false;
            Slots[slot] = new ItemStack
            {
                item = item,
                count = 1,
                meter = definition.NormalizeMeter(meter),
            };
            NotifyChanged();
            return true;
        }

        public void Swap(int a, int b)
        {
            if (a < 0 || b < 0 || a >= Slots.Length || b >= Slots.Length)
                return;
            if (
                !Slots[b].Empty && !CanInsert(a, Slots[b].item)
                || !Slots[a].Empty && !CanInsert(b, Slots[a].item)
            )
                return;
            var temp = Slots[a];
            Slots[a] = Slots[b];
            Slots[b] = temp;
            NotifyChanged();
        }

        public void Click(int slot, bool right = false)
        {
            if (slot < 0 || slot >= Slots.Length)
                return;
            var target = Slots[slot];
            if (!Cursor.Empty && !CanInsert(slot, Cursor.item))
                return;
            if (Cursor.Empty)
            {
                if (target.Empty)
                    return;
                int take = right ? (target.count + 1) / 2 : target.count;
                Cursor = new ItemStack
                {
                    item = target.item,
                    count = take,
                    meter = target.meter,
                    fishWeightGrams = target.fishWeightGrams,
                };
                CursorOrigin = slot;
                target.count -= take;
                if (target.Empty)
                    target.item = null;
            }
            else if (
                target.Empty
                || target.item == Cursor.item
                    && target.meter == Cursor.meter
                    && target.fishWeightGrams == Cursor.fishWeightGrams
            )
            {
                int amount = Math.Min(
                    right ? 1 : Cursor.count,
                    content.Items[Cursor.item].maxStack - (target.Empty ? 0 : target.count)
                );
                if (amount <= 0)
                    return;
                if (target.Empty)
                {
                    target.meter = Cursor.meter;
                    target.fishWeightGrams = Cursor.fishWeightGrams;
                }
                target.item = Cursor.item;
                target.count += amount;
                Cursor.count -= amount;
                if (Cursor.Empty)
                    Cursor = new ItemStack();
            }
            else
            {
                var old = Slots[slot];
                Slots[slot] = Cursor;
                Cursor = old;
                CursorOrigin = slot;
            }
            NotifyChanged();
        }

        public bool CanDistribute(int slot) =>
            slot >= 0
            && slot < Slots.Length
            && !Cursor.Empty
            && CanInsert(slot, Cursor.item)
            && (
                Slots[slot].Empty
                || Slots[slot].item == Cursor.item
                    && Slots[slot].meter == Cursor.meter
                    && Slots[slot].fishWeightGrams == Cursor.fishWeightGrams
            )
            && Slots[slot].count < content.Items[Cursor.item].maxStack;

        // Each eligible slot receives one share; capped shares remain on the cursor.
        public void Distribute(System.Collections.Generic.IList<int> targets, bool oneEach)
        {
            if (Cursor.Empty)
                return;
            var valid = new System.Collections.Generic.List<int>();
            foreach (int slot in targets)
                if (CanDistribute(slot) && !valid.Contains(slot))
                    valid.Add(slot);
            if (valid.Count == 0)
                return;
            int share = oneEach ? 1 : Cursor.count / valid.Count;
            if (share == 0)
                return;
            foreach (int slot in valid)
            {
                var s = Slots[slot];
                int add = Math.Min(
                    Cursor.count,
                    Math.Min(share, content.Items[Cursor.item].maxStack - s.count)
                );
                if (s.Empty)
                {
                    s.meter = Cursor.meter;
                    s.fishWeightGrams = Cursor.fishWeightGrams;
                }
                s.item = Cursor.item;
                s.count += add;
                Cursor.count -= add;
                if (Cursor.Empty)
                {
                    Cursor = new ItemStack();
                    break;
                }
            }
            NotifyChanged();
        }

        public void QuickMove(int source)
        {
            if (source < 0 || source >= Slots.Length || Slots[source].Empty)
                return;
            var s = Slots[source];
            int begin =
                first != null ? (source < first.Slots.Length ? first.Slots.Length : 0)
                : source < 9 ? 9
                : 0;
            int end =
                first != null ? (source < first.Slots.Length ? Slots.Length : first.Slots.Length)
                : source < 9 ? Slots.Length
                : 9;
            for (int pass = 0; pass < 2; pass++)
            for (int i = begin; i < end && !s.Empty; i++)
            {
                if (!CanInsert(i, s.item))
                    continue;
                var d = Slots[i];
                if (
                    pass == 0
                        ? d.Empty
                            || d.item != s.item
                            || d.meter != s.meter
                            || d.fishWeightGrams != s.fishWeightGrams
                        : !d.Empty
                )
                    continue;
                int add = Math.Min(s.count, content.Items[s.item].maxStack - d.count);
                if (d.Empty)
                {
                    d.meter = s.meter;
                    d.fishWeightGrams = s.fishWeightGrams;
                }
                d.item = s.item;
                d.count += add;
                s.count -= add;
            }
            if (s.Empty)
                s.item = null;
            NotifyChanged();
        }

        public void Collect()
        {
            if (Cursor.Empty)
                return;
            int max = content.Items[Cursor.item].maxStack;
            foreach (var s in Slots)
            {
                if (
                    s.Empty
                    || s.item != Cursor.item
                    || s.meter != Cursor.meter
                    || s.fishWeightGrams != Cursor.fishWeightGrams
                )
                    continue;
                int take = Math.Min(s.count, max - Cursor.count);
                Cursor.count += take;
                s.count -= take;
                if (s.Empty)
                    s.item = null;
            }
            NotifyChanged();
        }

        public void ReturnCursor(int fallbackSlots = int.MaxValue)
        {
            if (Cursor.Empty)
                return;
            if (CanDistribute(CursorOrigin))
                Click(CursorOrigin);
            for (int pass = 0; pass < 2 && !Cursor.Empty; pass++)
            for (int i = 0; i < Math.Min(Slots.Length, fallbackSlots) && !Cursor.Empty; i++)
                if (
                    pass == 0
                        ? !Slots[i].Empty
                            && Slots[i].item == Cursor.item
                            && Slots[i].meter == Cursor.meter
                            && Slots[i].fishWeightGrams == Cursor.fishWeightGrams
                        : Slots[i].Empty
                )
                    Click(i);
        }

        public void RemoveCursor(int count)
        {
            if (count <= 0 || Cursor.count < count)
                return;
            Cursor.count -= count;
            if (Cursor.Empty)
                Cursor = new ItemStack();
            NotifyChanged();
        }

        public void RestoreCursor(ItemStack stack)
        {
            Cursor =
                stack != null && !stack.Empty && content.Items.TryGetValue(stack.item, out var item)
                    ? new ItemStack
                    {
                        item = stack.item,
                        count = Math.Min(stack.count, item.maxStack),
                        meter = item.NormalizeMeter(stack.meter),
                        fishWeightGrams = item.NormalizeFishWeight(stack.fishWeightGrams),
                    }
                    : new ItemStack();
            NotifyChanged();
        }

        public int AddPartial(string id, int count, int meter = 0, int fishWeightGrams = 0)
        {
            if (count <= 0 || !content.Items.TryGetValue(id, out var item))
                return 0;
            int remaining = count;
            for (int pass = 0; pass < 2; pass++)
            for (int index = 0; index < Slots.Length; index++)
            {
                var s = Slots[index];
                if (!CanInsert(index, id))
                    continue;
                if (
                    pass == 0
                        ? s.Empty
                            || s.item != id
                            || s.meter != item.NormalizeMeter(meter)
                            || s.fishWeightGrams != item.NormalizeFishWeight(fishWeightGrams)
                        : !s.Empty
                )
                    continue;
                int add = Math.Min(remaining, item.maxStack - s.count);
                if (s.Empty)
                {
                    s.meter = item.NormalizeMeter(meter);
                    s.fishWeightGrams = item.NormalizeFishWeight(fishWeightGrams);
                }
                s.item = id;
                s.count += add;
                remaining -= add;
                if (remaining == 0)
                    break;
            }
            if (remaining != count)
                NotifyChanged();
            return count - remaining;
        }

        internal bool CanTakeTrade(RecipeDefinition offer)
        {
            if (first == null || offer == null || offer.ingredients.Length > second.Slots.Length)
                return false;
            for (int i = 0; i < offer.ingredients.Length; i++)
            {
                var input = offer.ingredients[i];
                var stack = Slots[first.Slots.Length + i];
                if (stack.count < input.count || !input.Accepts(stack.item))
                    return false;
            }
            return Cursor.Empty
                || Cursor.item == offer.result
                    && Cursor.count <= content.Items[offer.result].maxStack - offer.count;
        }

        internal bool TakeTrade(RecipeDefinition offer)
        {
            if (!CanTakeTrade(offer))
                return false;
            for (int i = 0; i < offer.ingredients.Length; i++)
            {
                var stack = Slots[first.Slots.Length + i];
                stack.count -= offer.ingredients[i].count;
                if (stack.Empty)
                    stack.item = null;
            }
            Cursor = new ItemStack { item = offer.result, count = Cursor.count + offer.count };
            CursorOrigin = -1;
            NotifyChanged();
            return true;
        }

        public bool Craft(RecipeDefinition recipe)
        {
            if (!TryCraft(recipe, out var next))
                return false;
            Slots = next;
            NotifyChanged();
            return true;
        }

        public bool CanCraft(RecipeDefinition recipe) => TryCraft(recipe, out _);

        bool TryCraft(RecipeDefinition recipe, out ItemStack[] next)
        {
            next = Copy();
            foreach (var ingredient in recipe.ingredients)
            {
                int remaining = ingredient.count;
                foreach (var s in next)
                {
                    if (s.Empty || !ingredient.Accepts(s.item))
                        continue;
                    int take = Math.Min(remaining, s.count);
                    s.count -= take;
                    remaining -= take;
                    if (s.count == 0)
                        s.item = null;
                    if (remaining == 0)
                        break;
                }
                if (remaining > 0)
                    return false;
            }
            return AddTo(next, recipe.result, recipe.count);
        }

        public int Count(string item)
        {
            int count = 0;
            foreach (var stack in Slots)
                if (stack.item == item && !stack.Empty)
                    count += stack.count;
            return count;
        }

        public int CountMatching(Ingredient ingredient)
        {
            int count = 0;
            foreach (var stack in Slots)
                if (!stack.Empty && ingredient.Accepts(stack.item))
                    count += stack.count;
            return count;
        }

        public void Restore(ItemStack[] slots)
        {
            if (slots == null)
                return;
            for (int i = 0; i < Math.Min(slots.Length, Slots.Length); i++)
            {
                var s = slots[i];
                if (s != null && !s.Empty && content.Items.TryGetValue(s.item, out var definition))
                    Slots[i] = new ItemStack
                    {
                        item = s.item,
                        count = Math.Min(s.count, definition.maxStack),
                        meter = definition.NormalizeMeter(s.meter),
                        fishWeightGrams = definition.NormalizeFishWeight(s.fishWeightGrams),
                    };
            }
            NotifyChanged();
        }
    }
}
