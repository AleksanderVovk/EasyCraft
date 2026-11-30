using System;
using System.Collections.Generic;
using UnityEngine;

namespace EasyCraft
{
    [Serializable]
    public sealed class StorageData
    {
        public int x,
            y,
            z;
        public ItemStack[] items;
        public FurnaceState furnace;
    }

    /// <summary>Storage exists as data keyed by voxel coordinates, without a GameObject per crate.</summary>
    public sealed class StorageService : MonoBehaviour
    {
        readonly Dictionary<Vector3Int, Inventory> containers =
            new Dictionary<Vector3Int, Inventory>();
        readonly Dictionary<Vector3Int, FurnaceState> furnaces =
            new Dictionary<Vector3Int, FurnaceState>();
        float furnaceTime,
            nextPublish;

        BlockDefinition BlockAt(Vector3Int cell) =>
            game.World.Content.Block(game.World.Sample(cell));

        public bool IsFurnace(Vector3Int cell) => BlockAt(cell).furnace;

        public string OpenName => GameText.Get(BlockAt(OpenCell).displayName);

        public FurnaceState Furnace(Vector3Int cell)
        {
            if (!furnaces.TryGetValue(cell, out var state))
            {
                state = new FurnaceState();
                furnaces[cell] = state;
            }
            return state;
        }

        void Configure(Vector3Int cell, Inventory inv)
        {
            if (BlockAt(cell).IsFishTrap)
                inv.InsertFilter = (slot, id) =>
                    game.World.Content.Items.TryGetValue(id, out var fish) && fish.weightedFish;
            else if (IsFurnace(cell))
            {
                Furnace(cell);
                inv.InsertFilter = (slot, id) =>
                    slot == 0
                        ? FurnaceState.Recipe(game.World.Content.Furnaces, id) != null
                        : slot == 1 && FurnaceState.Fuel(game.World.Content.Furnaces, id) > 0;
            }
        }

        EasyCraftGame game;
        public Inventory OpenInventory { get; private set; }
        public Vector3Int OpenCell { get; private set; }
        public event Action<Vector3Int, Inventory> ContentsChanged;

        void Watch(Vector3Int cell, Inventory inventory)
        {
            inventory.Changed += () => ContentsChanged?.Invoke(cell, inventory);
        }

        public Inventory GetOrCreate(Vector3Int cell) => GetOrCreate(cell, true);

        Inventory GetOrCreate(Vector3Int cell, bool seedLoot)
        {
            var block = BlockAt(cell);
            if (block.storageSlots <= 0)
                throw new InvalidOperationException(GameText.Get("В этой точке нет ящика"));
            if (containers.TryGetValue(cell, out var inventory))
                return inventory;

            inventory = new Inventory(game.World.Content, block.storageSlots);
            if (seedLoot && TerrainGenerator.IsLootChest(block.id) && !game.World.HasEdit(cell))
                FillRuinChest(cell, inventory);
            containers.Add(cell, inventory);
            Configure(cell, inventory);
            Watch(cell, inventory);
            return inventory;
        }

        void FillRuinChest(Vector3Int cell, Inventory inventory)
        {
            uint Roll(int salt) =>
                game.World.Generator.Hash(cell.x + cell.y * 31 + salt * 8191, cell.z - salt * 4799);
            inventory.Add("stick", 2 + (int)(Roll(1) % 5));
            inventory.Add("apple", 1 + (int)(Roll(2) % 3));
            if (Roll(3) % 100 < 45)
                inventory.Add("coal", 1 + (int)(Roll(4) % 3));
            if (Roll(5) % 100 < 35)
                inventory.Add("iron_ingot", 1 + (int)(Roll(6) % 2));
            if (Roll(7) % 100 < 25)
                inventory.Add("millet_bread", 1);
            if (Roll(8) % 100 == 0)
                inventory.Add("ruby", 1);
            var talisman = TalismanRules.ChestTalisman(
                game.World.Content,
                game.World.Generator,
                cell
            );
            if (talisman != null)
                inventory.Add(talisman.id, 1);
        }

        public void ApplySnapshot(StorageData entry)
        {
            var inventory = GetOrCreate(new Vector3Int(entry.x, entry.y, entry.z), false);
            if (entry.items == null || entry.items.Length != inventory.Slots.Length)
                throw new InvalidOperationException("Storage size mismatch");
            foreach (var s in entry.items)
                if (
                    s != null
                    && !s.Empty
                    && (
                        !game.World.Content.Items.TryGetValue(s.item, out var d)
                        || s.count > d.maxStack
                    )
                )
                    throw new InvalidOperationException("Invalid storage item");
            for (int i = 0; i < inventory.Slots.Length; i++)
                inventory.Slots[i] = new ItemStack();
            inventory.Restore(entry.items);
            if (IsFurnace(new Vector3Int(entry.x, entry.y, entry.z)))
                RestoreFurnace(entry);
        }

        public void Initialize(EasyCraftGame game, List<StorageData> saved)
        {
            this.game = game;
            game.World.BlockReplaced += OnBlockReplaced;
            game.Player.ActionPerformed += OnAction;
            if (saved == null)
                return;
            foreach (var savedEntry in saved)
            {
                var entry = MigrateTrap(savedEntry);
                if (entry == null || entry.items == null)
                    throw new InvalidOperationException(GameText.Get("Повреждены данные ящика"));
                var cell = new Vector3Int(entry.x, entry.y, entry.z);
                int count = game.World.Content.Block(game.World.Sample(cell)).storageSlots;
                if (count <= 0 || containers.ContainsKey(cell) || entry.items.Length != count)
                    throw new InvalidOperationException(
                        GameText.Get("Сохранение ящика не соответствует блоку или числу слотов: ")
                            + cell
                    );
                foreach (var stack in entry.items)
                    if (
                        stack != null
                        && !stack.Empty
                        && (
                            !game.World.Content.Items.TryGetValue(stack.item, out var item)
                            || stack.count > item.maxStack
                        )
                    )
                        throw new InvalidOperationException(
                            GameText.Get("Некорректный предмет в ящике: ") + cell
                        );
                var inventory = new Inventory(game.World.Content, count);
                inventory.Restore(entry.items);
                containers.Add(cell, inventory);
                Configure(cell, inventory);
                if (IsFurnace(cell))
                    RestoreFurnace(entry);
                Watch(cell, inventory);
            }
        }

        StorageData MigrateTrap(StorageData entry)
        {
            if (entry?.items == null || entry.items.Length != 9)
                return entry;
            var cell = new Vector3Int(entry.x, entry.y, entry.z);
            if (!BlockAt(cell).IsFishTrap)
                return entry;
            var compact = new ItemStack[6];
            for (int i = 0; i < 6; i++)
                compact[i] = new ItemStack();
            int used = 0;
            foreach (var stack in entry.items)
            {
                if (stack == null || stack.Empty)
                    continue;
                if (
                    !game.World.Content.Items.TryGetValue(stack.item, out var item)
                    || stack.count > item.maxStack
                )
                    throw new InvalidOperationException("Invalid legacy fishing trap contents");
                if (item.weightedFish && used < 6)
                    compact[used++] = stack.Copy();
                else
                {
                    if (!game.Drops)
                        throw new InvalidOperationException(
                            "Fishing trap migration requires drop storage"
                        );
                    game.Drops.Spawn(
                        stack.item,
                        stack.count,
                        (Vector3)cell + new Vector3(.5f, 1.1f, .5f),
                        Vector3.up,
                        stack.meter,
                        stack.fishWeightGrams
                    );
                }
            }
            return new StorageData
            {
                x = entry.x,
                y = entry.y,
                z = entry.z,
                items = compact,
            };
        }

        public bool Open(Vector3Int cell)
        {
            var session = game.GetComponent<FusionSession>();
            if (game.Online && session && !session.ApplyingStorage)
            {
                session.RequestStorage(cell);
                return true;
            }
            int count = game.World.Content.Block(game.World.Sample(cell)).storageSlots;
            if (
                count <= 0
                || !game.World.IsLoaded(cell)
                || (
                    (Vector3)cell + Vector3.one * .5f - game.Player.View.transform.position
                ).sqrMagnitude > Mathf.Pow(game.World.Content.Settings.reach + 1, 2)
            )
                return false;
            if (OpenInventory != null)
                Close();
            var inventory = GetOrCreate(cell);
            OpenCell = cell;
            OpenInventory = inventory;
            game.Player.SetMenu(true);
            game.Audio.Play("crate_open", (Vector3)cell + Vector3.one * .5f);
            return true;
        }

        public void Close()
        {
            if (OpenInventory == null)
                return;
            if (game.Online)
                game.GetComponent<FusionSession>().ReleaseStorage(OpenCell, OpenInventory);
            var cell = OpenCell;
            OpenInventory = null;
            game.Audio.Play("crate_close", (Vector3)cell + Vector3.one * .5f);
        }

        void OnAction(PlayerAction action)
        {
            if (action.Type == PlayerActionType.MenuClose)
                Close();
        }

        void Update()
        {
            TickFurnaces();
            if (OpenInventory == null)
                return;
            if (
                !game.World.IsLoaded(OpenCell)
                || game.World.Content.Block(game.World.Sample(OpenCell)).storageSlots <= 0
                || (
                    (Vector3)OpenCell + Vector3.one * .5f - game.Player.transform.position
                ).sqrMagnitude > 64
            )
            {
                Close();
                game.Player.SetMenu(false);
            }
        }

        void OnBlockReplaced(Vector3Int cell, ushort before, ushort after)
        {
            var content = game.World.Content;
            var previous = content.Block(before);
            if (previous.storageSlots <= 0 || content.Block(after).storageSlots > 0)
                return;
            var session = game.GetComponent<FusionSession>();
            bool dropContents =
                !game.Online
                || (session && session.Runner && session.Runner.IsSharedModeMasterClient);

            if (!containers.TryGetValue(cell, out var inventory))
            {
                if (
                    !dropContents
                    || !TerrainGenerator.IsLootChest(previous.id)
                    || game.World.Generator.Sample(cell.x, cell.y, cell.z) != before
                )
                    return;
                inventory = new Inventory(content, previous.storageSlots);
                FillRuinChest(cell, inventory);
            }
            if (OpenInventory == inventory)
            {
                Close();
                game.Player.SetMenu(false);
            }
            containers.Remove(cell);
            furnaces.Remove(cell);
            if (!dropContents)
                return;
            foreach (var stack in inventory.Slots)
            {
                if (stack.Empty)
                    continue;
                game.Drops.Spawn(
                    stack.item,
                    stack.count,
                    (Vector3)cell + Vector3.one * .5f,
                    Vector3.up * 2,
                    stack.meter,
                    stack.fishWeightGrams
                );
                stack.count = 0;
                stack.item = null;
            }
        }

        public List<StorageData> Snapshot()
        {
            var result = new List<StorageData>();
            foreach (var pair in containers)
            {
                var copy = new ItemStack[pair.Value.Slots.Length];
                for (int i = 0; i < copy.Length; i++)
                    copy[i] = pair.Value.Slots[i].Copy();
                result.Add(
                    new StorageData
                    {
                        x = pair.Key.x,
                        y = pair.Key.y,
                        z = pair.Key.z,
                        items = copy,
                        furnace = IsFurnace(pair.Key) ? Furnace(pair.Key).Copy() : null,
                    }
                );
            }
            return result;
        }

        public StorageData SnapshotCell(Vector3Int cell)
        {
            var inv = GetOrCreate(cell);
            var copy = new ItemStack[inv.Slots.Length];
            for (int i = 0; i < copy.Length; i++)
                copy[i] = inv.Slots[i].Copy();
            return new StorageData
            {
                x = cell.x,
                y = cell.y,
                z = cell.z,
                items = copy,
                furnace = IsFurnace(cell) ? Furnace(cell).Copy() : null,
            };
        }

        void RestoreFurnace(StorageData entry)
        {
            var s = entry.furnace ?? new FurnaceState();
            if (
                float.IsNaN(s.burn)
                || float.IsInfinity(s.burn)
                || s.burn < 0
                || float.IsNaN(s.totalBurn)
                || float.IsInfinity(s.totalBurn)
                || s.totalBurn < s.burn
                || float.IsNaN(s.progress)
                || float.IsInfinity(s.progress)
                || s.progress < 0
            )
                throw new InvalidOperationException("Invalid furnace state");
            furnaces[new Vector3Int(entry.x, entry.y, entry.z)] = s.Copy();
        }

        void TickFurnaces()
        {
            furnaceTime += Time.deltaTime;
            if (furnaceTime < .1f)
                return;
            float dt = furnaceTime;
            furnaceTime = 0;
            bool publish = Time.unscaledTime >= nextPublish;
            if (publish)
                nextPublish = Time.unscaledTime + .25f;
            var session = game.GetComponent<FusionSession>();
            foreach (var pair in containers)
            {
                if (
                    !IsFurnace(pair.Key)
                    || game.Online && (!session || !session.CanSimulateStorage(pair.Key))
                )
                    continue;
                var state = Furnace(pair.Key);
                bool active = state.burn > 0 || !pair.Value.Slots[0].Empty;
                state.Tick(pair.Value, game.World.Content.Furnaces, game.World.Content, dt);
                var block = BlockAt(pair.Key);
                string target = FurnaceBlock.Id(
                    state.burn > 0 ? "furnace_lit" : "furnace",
                    block.facing
                );
                if (block.id != target)
                    game.World.SetNetworkBlock(pair.Key, target);
                if (active && publish)
                    pair.Value.SignalChanged();
            }
        }

        void OnDestroy()
        {
            if (game && game.World)
                game.World.BlockReplaced -= OnBlockReplaced;
            if (game && game.Player)
                game.Player.ActionPerformed -= OnAction;
        }
    }
}
