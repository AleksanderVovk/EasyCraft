using System;
using UnityEngine;

namespace EasyCraft
{
    /// <summary>Composition root. Add game systems here; content does not require code changes.</summary>
    public sealed class EasyCraftGame : MonoBehaviour
    {
        internal const string WorldSavedNotice = "Мир сохранён";
        public VoxelWorld World { get; private set; }
        public PlayerController Player { get; private set; }
        public SaveService Saves { get; private set; }
        public SoundService Audio { get; private set; }
        public HeldItemView Hand { get; private set; }
        public GrassRenderer Grass { get; private set; }
        public DroppedItemSystem Drops { get; private set; }
        public BlockHitReaction BlockReaction { get; private set; }
        public BlockEffects BlockEffects { get; private set; }
        public StorageService Storage { get; private set; }
        public FarmingService Farming { get; private set; }
        public EggIncubation Eggs { get; private set; }
        public LeafDecayService LeafDecay { get; private set; }
        public FluidService Fluids { get; private set; }
        public MobNavigation Navigation { get; private set; }
        internal MobSpawner Spawner { get; private set; }
        public DayNightCycle Sky { get; private set; }
        public ArrowService Arrows { get; private set; }
        public WeatherService Weather { get; private set; }
        public FishingSystem Fishing { get; private set; }
        public ShopService Shop { get; private set; }
        public bool Online { get; private set; }
        public bool IsReady => ready;
        float nextSave;
        bool ready;

        void Start()
        {
            gameObject.AddComponent<SessionMenu>().Initialize(this);
        }

        public void Launch(
            bool online = false,
            string worldPath = null,
            int? worldSeed = null,
            int generationVersion = TerrainGenerator.CurrentVersion,
            bool oneBlock = false
        )
        {
            if (Player)
                return;
            float loadStarted = Time.realtimeSinceStartup;
            try
            {
                var content = ContentRegistry.Load();
                if (online && !content.MultiplayerEnabled)
                    return;
                Online = online;
                GameMetrics.Current?.WorldLoading(online);
                var session = GetComponent<FusionSession>();
                Saves = new SaveService(online ? session.SavePath : worldPath);
                var save = Saves.Load();
                World = new GameObject("Voxel World").AddComponent<VoxelWorld>();
                World.transform.SetParent(transform);
                int terrainVersion = online
                    ? session.RoomGeneration
                    : save?.generationVersion ?? generationVersion;
                World.Initialize(
                    content,
                    online
                        ? content.Settings.seed
                        : save?.seed ?? worldSeed ?? content.Settings.seed,
                    terrainVersion,
                    save?.oneBlock ?? oneBlock,
                    save?.oneBlockMined ?? 0
                );
                content = World.Content;
                if (save != null && (!online || session.Runner.IsSharedModeMasterClient))
                    foreach (var e in save.edits)
                    {
                        if (!content.HasBlock(e.block))
                            throw new InvalidOperationException(
                                GameText.Get("Сохранение ссылается на удалённый блок: ") + e.block
                            );
                        World.RestoreEdit(new Vector3Int(e.x, e.y, e.z), e.block);
                    }
                Vector3 spawn = World.FindSpawn();
                if (online && save != null && save.generationVersion != terrainVersion)
                {
                    save.playerPosition = spawn;
                    save.hasBedSpawn = false;
                }
                Vector3 position = save != null ? save.playerPosition : spawn;
                if (!FurnitureRules.FitsPlayer(World, position))
                {
                    position = spawn;
                    if (save != null)
                        save.playerPosition = spawn;
                }
                var center = World.ChunkAt(position);
                for (int x = -1; x <= 1; x++)
                for (int z = -1; z <= 1; z++)
                    World.EnsureChunk(center + new Vector2Int(x, z));
                var inventory = new Inventory(content);
                if (save != null)
                    foreach (var stack in save.inventory)
                        if (stack != null && !stack.Empty && !content.Items.ContainsKey(stack.item))
                            throw new InvalidOperationException(
                                GameText.Get("Сохранение ссылается на удалённый предмет: ")
                                    + stack.item
                            );
                if (
                    save?.cursor != null
                    && !save.cursor.Empty
                    && !content.Items.ContainsKey(save.cursor.item)
                )
                    throw new InvalidOperationException(
                        GameText.Get("Удалён предмет на курсоре: ") + save.cursor.item
                    );
                if (save?.drops != null)
                    foreach (var drop in save.drops)
                        if (
                            drop == null
                            || drop.count <= 0
                            || !content.Items.ContainsKey(drop.item)
                            || float.IsNaN(drop.position.x)
                            || float.IsNaN(drop.position.y)
                            || float.IsNaN(drop.position.z)
                            || float.IsInfinity(drop.position.x)
                            || float.IsInfinity(drop.position.y)
                            || float.IsInfinity(drop.position.z)
                        )
                            throw new InvalidOperationException(
                                GameText.Get("Некорректный выброшенный предмет в сохранении")
                            );
                if (save != null)
                    inventory.Restore(save.inventory);
                else if (!World.Generator.IsOneBlock)
                    for (int i = 0; i < content.Settings.starterItems.Length; i++)
                        inventory.Add(
                            content.Settings.starterItems[i],
                            content.Settings.starterCounts[i]
                        );
                if (save != null)
                    inventory.RestoreCursor(save.cursor);
                Player = new GameObject("Player").AddComponent<PlayerController>();
                Player.transform.SetParent(transform);
                Player.Initialize(World, inventory, spawn, save);
                World.Follow = Player.transform;
                Player.SaveRequested += Save;
                Drops = new GameObject("Dropped Items").AddComponent<DroppedItemSystem>();
                Drops.transform.SetParent(transform);
                Drops.Initialize(
                    Player,
                    online && !session.Runner.IsSharedModeMasterClient ? null : save?.drops
                );
                Grass = new GameObject("Grass System").AddComponent<GrassRenderer>();
                Grass.transform.SetParent(transform);
                Grass.Initialize(World, Player);
                Farming = new GameObject("Farming").AddComponent<FarmingService>();
                Farming.transform.SetParent(transform);
                Farming.Initialize(
                    this,
                    online && !session.Runner.IsSharedModeMasterClient ? null : save?.crops
                );
                LeafDecay = new GameObject("Leaf Decay").AddComponent<LeafDecayService>();
                LeafDecay.transform.SetParent(transform);
                LeafDecay.Initialize(this);
                Fluids = new GameObject("Water Simulation").AddComponent<FluidService>();
                Fluids.transform.SetParent(transform);
                Fluids.Initialize(this);
                Navigation = new GameObject("Animal Navigation").AddComponent<MobNavigation>();
                Navigation.transform.SetParent(transform);
                Navigation.Initialize(World);
                Audio = new GameObject("Game Audio").AddComponent<SoundService>();
                Audio.transform.SetParent(transform);
                Audio.Initialize(Player);
                Storage = new GameObject("Block Storage").AddComponent<StorageService>();
                Storage.transform.SetParent(transform);
                Storage.Initialize(
                    this,
                    online && !session.Runner.IsSharedModeMasterClient ? null : save?.storage
                );
                Fishing = gameObject.AddComponent<FishingSystem>();
                Fishing.Initialize(this, save?.fishingNets, save?.fishingRecords);
                var furniture = new GameObject("Furniture rules").AddComponent<FurnitureService>();
                furniture.transform.SetParent(transform);
                furniture.Initialize(this);
                Hand = new GameObject("Held Item Rig").AddComponent<HeldItemView>();
                Hand.Initialize(Player);
                var third = new GameObject("Third Person View").AddComponent<ThirdPersonView>();
                third.transform.SetParent(transform);
                third.Initialize(this);
                BlockReaction = new GameObject(
                    "Block Hit Reaction"
                ).AddComponent<BlockHitReaction>();
                BlockReaction.transform.SetParent(transform);
                BlockReaction.Initialize(Player);
                var effects = BlockEffects = new GameObject(
                    "Block Effects"
                ).AddComponent<BlockEffects>();
                effects.transform.SetParent(transform);
                effects.Initialize(Player);
                var hud = new GameObject("Game HUD").AddComponent<GameHud>();
                hud.transform.SetParent(transform);
                hud.Initialize(Player);
                var spawner = Spawner = new GameObject("Mob Spawner").AddComponent<MobSpawner>();
                spawner.transform.SetParent(transform);
                spawner.World = World;
                spawner.Player = Player;
                if (World.Generator.IsOneBlock)
                    gameObject
                        .AddComponent<OneBlockMode>()
                        .Initialize(this, save?.oneBlockMined ?? 0);
                if (!online || session.Runner.IsSharedModeMasterClient)
                {
                    spawner.RestoreOrcRespawns(save?.orcRespawns);
                    spawner.RestoreDragon(save?.dragon);
                    spawner.RestoreMerchant(save);
                }
                Eggs = gameObject.AddComponent<EggIncubation>();
                Eggs.Initialize(
                    this,
                    spawner,
                    effects,
                    online && !session.Runner.IsSharedModeMasterClient ? null : save?.eggs
                );
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogStartDistance =
                    content.Settings.chunkSize * (content.Settings.viewDistance - .8f);
                RenderSettings.fogEndDistance =
                    content.Settings.chunkSize * (content.Settings.viewDistance + .2f);
                Sky = gameObject.AddComponent<DayNightCycle>();
                Sky.Initialize(Player.View, content.Settings.dayCycleSeconds, save?.dayPhase ?? -1);
                Arrows = gameObject.AddComponent<ArrowService>();
                Arrows.Initialize(this);
                Weather = gameObject.AddComponent<WeatherService>();
                Weather.Initialize(this, save);
                nextSave = Time.unscaledTime + content.Settings.autosaveSeconds;
                ready = true;
                Shop = gameObject.AddComponent<ShopService>();
                Shop.Initialize(this, save);
                GameMetrics.Current?.WorldReady(online, Time.realtimeSinceStartup - loadStarted);
                Debug.Log("EasyCraft ready. Content: " + content.Root + "; Save: " + Saves.Path);
            }
            catch (Exception error)
            {
                GameMetrics.Current?.WorldError(online);
                Debug.LogException(error);
                enabled = false;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        void Update()
        {
            if (Player && Time.unscaledTime >= nextSave)
                Save();
        }

        public void Save()
        {
            if (!ready || !Player || Saves == null)
                return;
            nextSave = Time.unscaledTime + World.Content.Settings.autosaveSeconds;
            try
            {
                Saves.Save(World, Player);
                Player.Notify(WorldSavedNotice);
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                Player.Notify(GameText.Get("Ошибка сохранения: ") + error.Message);
            }
        }

        void OnApplicationQuit()
        {
            Save();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused)
                Save();
        }

        void OnDestroy()
        {
            if (ready)
                GameMetrics.Current?.StopGameplay();
            if (Player)
                Player.SaveRequested -= Save;
        }
    }
}
