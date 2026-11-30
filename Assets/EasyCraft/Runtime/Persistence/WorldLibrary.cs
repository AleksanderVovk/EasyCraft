using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace EasyCraft
{
    [Serializable]
    public sealed class WorldSlot
    {
        public int id,
            seed,
            generationVersion;
        public string name,
            createdUtc;
        public bool oneBlock;
    }

    [Serializable]
    sealed class WorldIndex
    {
        public int version = 1;
        public List<WorldSlot> worlds = new List<WorldSlot>();
    }

    /// <summary>Names are display text only. Fixed slot IDs own independent saves.</summary>
    public sealed class WorldLibrary
    {
        public const int Capacity = 2;
        readonly string root,
            legacy;
        readonly bool oneBlock;
        public bool IsOneBlock => oneBlock;
        WorldIndex index;
        string IndexPath => Path.Combine(root, "worlds.json");

        public WorldLibrary(
            string directory = null,
            string legacyPath = null,
            bool oneBlock = false
        )
        {
            this.oneBlock = oneBlock;
            root = directory
                ?? Path.Combine(
                    Application.persistentDataPath,
                    "Worlds",
                    oneBlock ? "OneBlock" : "SinglePlayer"
                );
            legacy = legacyPath
                ?? (
                    oneBlock
                        ? Path.Combine(root, "no-legacy.json")
                        : Path.Combine(Application.persistentDataPath, "Worlds", "default.json")
                );
        }

        public IReadOnlyList<WorldSlot> Worlds
        {
            get
            {
                Load();
                return index.worlds.AsReadOnly();
            }
        }

        public string SavePath(int id)
        {
            if (id < 1 || id > Capacity)
                throw new ArgumentOutOfRangeException(nameof(id));
            return Path.Combine(root, "slot" + id + ".json");
        }

        void Load()
        {
            if (index != null)
                return;
            Directory.CreateDirectory(root);
            if (File.Exists(IndexPath))
            {
                var loaded = JsonUtility.FromJson<WorldIndex>(File.ReadAllText(IndexPath));
                if (
                    loaded == null
                    || loaded.version != 1
                    || loaded.worlds == null
                    || loaded.worlds.Count > Capacity
                )
                    throw new InvalidDataException(
                        GameText.Get("Не удалось прочитать список миров")
                    );
                var ids = new HashSet<int>();
                foreach (var w in loaded.worlds)
                    if (
                        w == null
                        || w.id < 1
                        || w.id > Capacity
                        || !ids.Add(w.id)
                        || string.IsNullOrWhiteSpace(w.name)
                    )
                        throw new InvalidDataException(GameText.Get("Повреждён список миров"));
                index = loaded;
                return;
            }
            index = new WorldIndex();
            try
            {
                // Keep the original single-world save untouched, and migrate only once.
                if (File.Exists(legacy) || File.Exists(legacy + ".bak"))
                {
                    var data = new SaveService(legacy).Load();
                    if (data != null)
                    {
                        if (!File.Exists(SavePath(1)))
                            File.WriteAllText(SavePath(1), JsonUtility.ToJson(data, true));
                        index.worlds.Add(
                            new WorldSlot
                            {
                                id = 1,
                                seed = data.seed,
                                generationVersion = data.generationVersion,
                                name = GameText.Get("Мой мир"),
                                createdUtc = DateTime.UtcNow.ToString("o"),
                            }
                        );
                    }
                }
                Write();
            }
            catch
            {
                index = null;
                throw;
            }
        }

        void Write()
        {
            string temp = IndexPath + ".tmp";
            File.WriteAllText(temp, JsonUtility.ToJson(index, true));
            if (File.Exists(IndexPath))
                File.Replace(temp, IndexPath, IndexPath + ".bak");
            else
                File.Move(temp, IndexPath);
        }

        public WorldSlot Create(string name)
        {
            Load();
            name = (name ?? "").Trim();
            if (name.Length == 0 || name.Length > 24)
                throw new ArgumentException(
                    GameText.Get("Название мира должно содержать от 1 до 24 символов")
                );
            foreach (char c in name)
                if (char.IsControl(c))
                    throw new ArgumentException(GameText.Get("Недопустимый символ в названии"));
            if (index.worlds.Count >= Capacity)
                throw new InvalidOperationException(GameText.Get("Уже создано два мира"));
            int id = 1;
            while (index.worlds.Exists(w => w.id == id))
                id++;
            var slot = new WorldSlot
            {
                id = id,
                name = name,
                oneBlock = oneBlock,
                generationVersion = TerrainGenerator.CurrentVersion,
                seed = Guid.NewGuid().GetHashCode() & int.MaxValue,
                createdUtc = DateTime.UtcNow.ToString("o"),
            };
            // An orphaned save must never become a newly created world accidentally.
            Archive(id);
            index.worlds.Add(slot);
            try
            {
                Write();
            }
            catch
            {
                index.worlds.Remove(slot);
                throw;
            }
            return slot;
        }

        public WorldSlot Get(int id)
        {
            Load();
            return index.worlds.Find(w => w.id == id)
                ?? throw new ArgumentException(GameText.Get("Мир не найден"));
        }

        public void Delete(int id)
        {
            var slot = Get(id);
            var moved = Archive(id);
            index.worlds.Remove(slot);
            try
            {
                Write();
            }
            catch
            {
                index.worlds.Add(slot);
                foreach (var pair in moved)
                    File.Move(pair.Value, pair.Key);
                throw;
            }
        }

        Dictionary<string, string> Archive(int id)
        {
            var moved = new Dictionary<string, string>();
            string destination = Path.Combine(
                root,
                "Deleted",
                DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N")
            );
            try
            {
                foreach (string suffix in new[] { "", ".bak", ".tmp" })
                {
                    string source = SavePath(id) + suffix;
                    if (!File.Exists(source))
                        continue;
                    Directory.CreateDirectory(destination);
                    string target = Path.Combine(destination, Path.GetFileName(source));
                    File.Move(source, target);
                    moved.Add(source, target);
                }
                return moved;
            }
            catch
            {
                foreach (var pair in moved)
                    File.Move(pair.Value, pair.Key);
                throw;
            }
        }
    }
}
