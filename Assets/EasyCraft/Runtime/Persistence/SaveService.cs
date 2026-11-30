using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace EasyCraft
{
    [Serializable]
    public sealed class BlockEdit
    {
        public int x,
            y,
            z;
        public string block;
    }

    [Serializable]
    public sealed class OrcRespawnData
    {
        public Vector3Int cell;
        public long utcSeconds;
    }

    [Serializable]
    public sealed class SaveData
    {
        public int version = 1,
            seed,
            selectedSlot,
            generationVersion;
        public Vector3 playerPosition;
        public bool hasBedSpawn;
        public Vector3Int bedSpawn;
        public float yaw,
            pitch,
            health;
        public float dayPhase = -1;
        public float merchantNextDay = -1,
            merchantStay;
        public float air = -1;
        public float burnSeconds;
        public int weatherMode;
        public bool precipitation;
        public float weatherRemaining;
        public ItemStack[] inventory,
            armor,
            talismans,
            tradePayment;
        public ItemStack cursor;
        public List<DroppedItemData> drops = new List<DroppedItemData>();
        public List<StorageData> storage = new List<StorageData>();
        public List<BlockEdit> edits = new List<BlockEdit>();
        public List<CropData> crops = new List<CropData>();
        public List<EggData> eggs = new List<EggData>();
        public List<OrcRespawnData> orcRespawns;
        public DragonRespawnData dragon;
        public bool oneBlock;
        public int oneBlockMined;
        public List<FishingNetData> fishingNets;
        public List<FishingRecord> fishingRecords;
        public List<string> purchaseTransactions = new List<string>();
    }

    public sealed class SaveService
    {
        public string Path { get; }
        public bool WritesAllowed { get; private set; } = true;

        public SaveService(string path = null)
        {
            Path = path
                ?? System.IO.Path.Combine(Application.persistentDataPath, "Worlds", "default.json");
        }

        public SaveData Load()
        {
            if (!File.Exists(Path))
                return null;
            try
            {
                return Read(Path);
            }
            catch (Exception original)
            {
                // Preserve the broken primary file for recovery instead of overwriting it silently.
                try
                {
                    var backup = Read(Path + ".bak");
                    File.Copy(
                        Path,
                        Path + ".corrupt-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss"),
                        true
                    );
                    Debug.LogWarning("EasyCraft: recovered save from backup: " + original.Message);
                    return backup;
                }
                catch
                {
                    WritesAllowed = false;
                    throw new InvalidDataException(
                        GameText.Get("Не удалось прочитать сохранение. Файл сохранён: ") + Path,
                        original
                    );
                }
            }
        }

        static SaveData Read(string path)
        {
            var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
            if (
                data == null
                || data.version != 1
                || !TerrainGenerator.SupportsVersion(data.generationVersion)
                || data.edits == null
                || data.inventory == null
                || !Finite(data.playerPosition.x)
                || !Finite(data.playerPosition.y)
                || !Finite(data.playerPosition.z)
                || !Finite(data.health)
                || !Finite(data.yaw)
                || !Finite(data.pitch)
            )
                throw new InvalidDataException("Unsupported or invalid save: " + path);
            return data;
        }

        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        public void Save(VoxelWorld world, PlayerController player)
        {
            if (!WritesAllowed)
                throw new IOException("Save writes are disabled after a load failure");
            player.GetComponentInParent<EasyCraftGame>()?.Fishing?.CollectPending();
            var data = new SaveData
            {
                seed = world.Generator.Seed,
                generationVersion = world.Generator.Version,
                playerPosition = player.SavePosition,
                yaw = player.transform.eulerAngles.y,
                pitch = player.Pitch,
                health = player.Health,
                selectedSlot = player.SelectedSlot,
                inventory = player.Inventory.Slots,
                hasBedSpawn = player.HasBedSpawn,
                bedSpawn = player.BedSpawn,
            };
            data.cursor = player.Inventory.Cursor.Copy();
            data.tradePayment = player.TradePayment;
            data.air = player.Air;
            data.burnSeconds = player.BurnSeconds;
            data.armor = player.Armor.Snapshot(false);
            data.talismans = player.Armor.Snapshot(true);
            var game = player.GetComponentInParent<EasyCraftGame>();
            if (game && game.Shop)
                data.purchaseTransactions = new List<string>(game.Shop.Granted);
            data.oneBlock = world.Generator.IsOneBlock;
            data.oneBlockMined = world.Generator.OneBlockMined;
            if (game && game.Sky)
                data.dayPhase = game.Sky.Phase;
            if (game && game.Weather)
            {
                data.weatherMode = (int)game.Weather.Mode;
                data.precipitation = game.Weather.Precipitation;
                data.weatherRemaining = game.Weather.Remaining;
            }
            var farming = game?.Farming;
            if (farming)
                data.crops = farming.Snapshot();
            if (game && game.Fishing)
            {
                data.fishingNets = game.Fishing.Snapshot();
                data.fishingRecords = game.Fishing.RecordSnapshot();
            }
            if (game && game.Eggs)
                data.eggs = game.Eggs.Snapshot();
            if (game && game.Spawner)
            {
                data.orcRespawns = game.Spawner.SnapshotOrcRespawns();
                data.dragon = game.Spawner.SnapshotDragon();
                game.Spawner.SaveMerchant(data);
            }
            var drops = player.GetComponentInParent<EasyCraftGame>()?.Drops;
            if (drops)
                data.drops = drops.Snapshot();
            var storage = player.GetComponentInParent<EasyCraftGame>()?.Storage;
            if (storage)
                data.storage = storage.Snapshot();
            foreach (var edit in world.Edits)
                data.edits.Add(
                    new BlockEdit
                    {
                        x = edit.Key.x,
                        y = edit.Key.y,
                        z = edit.Key.z,
                        block = world.Content.Block(edit.Value).id,
                    }
                );
            WriteAtomic(Path, JsonUtility.ToJson(data, true));
        }

        internal static void WriteAtomic(string path, string json)
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            string temp = path + ".tmp";
            File.WriteAllText(temp, json);
            if (File.Exists(path))
                File.Replace(temp, path, path + ".bak");
            else
                File.Move(temp, path);
        }
    }
}
