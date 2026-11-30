using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace EasyCraft
{
    /// <summary>One validated catalog. String IDs are the public API and the save format.</summary>
    public sealed class ContentRegistry
    {
        public readonly Dictionary<string, BlockDefinition> Blocks =
            new Dictionary<string, BlockDefinition>();
        public readonly Dictionary<string, ItemDefinition> Items =
            new Dictionary<string, ItemDefinition>();
        public readonly Dictionary<string, EnchantmentDefinition> Enchantments =
            new Dictionary<string, EnchantmentDefinition>();
        public readonly Dictionary<string, MobDefinition> Mobs =
            new Dictionary<string, MobDefinition>();
        public BiomeDefinition[] Biomes { get; private set; }
        BiomeDefinition[] allBiomes;
        public RecipeDefinition[] Recipes { get; private set; }
        public RecipeDefinition[] Trades { get; private set; }
        public bool MerchantEnabled { get; private set; }
        public bool MultiplayerEnabled { get; private set; }
        public AtlasDefinition Atlas { get; private set; }
        public WorldSettings Settings { get; private set; }
        public AnimationSettings Animations { get; private set; }
        public SoundSettings Sounds { get; private set; }
        public GrassSettings Grass { get; private set; }
        public FurnaceSettings Furnaces { get; private set; }
        public FarmingSettings Farming { get; private set; }
        public LeafDecaySettings LeafDecay { get; private set; }
        public FluidSettings Fluids { get; private set; }
        public DragonSettings Dragon { get; private set; }
        public OneBlockSettings OneBlock { get; private set; }
        public FishingSettings Fishing { get; private set; }
        public ShopCatalog Shop { get; private set; }
        readonly Dictionary<string, HeldGripEntry> heldGrips =
            new Dictionary<string, HeldGripEntry>();

        public HeldGrip FirstPersonGrip(ItemDefinition item)
        {
            if (item != null && heldGrips.TryGetValue(item.id, out var entry))
                return entry.grip;
            return new HeldGrip
            {
                rotation = HeldItemView.IsCube(this, item)
                    ? Vector3.zero
                    : item?.heldRotation ?? Vector3.zero,
                scale = item?.heldScale ?? 1,
            };
        }

        readonly List<BlockDefinition> blockTable = new List<BlockDefinition>();
        readonly Dictionary<string, ushort> blockIds = new Dictionary<string, ushort>();

        internal bool IsTransparentItem(ItemDefinition item) =>
            item != null
            && !string.IsNullOrEmpty(item.placeBlock)
            && Blocks.TryGetValue(item.placeBlock, out var block)
            && block.transparent;

        public BlockDefinition Block(ushort id) => blockTable[id];

        public ushort BlockId(string id) => blockIds[id];

        public bool HasBlock(string id) => !string.IsNullOrEmpty(id) && Blocks.ContainsKey(id);

        public string Root { get; private set; }

        internal ContentRegistry ForTerrain(int version)
        {
            if (Settings.TerrainVersion == version)
                return this;
            var copy = (ContentRegistry)MemberwiseClone();
            copy.Settings = Settings.ForTerrain(version);
            copy.Biomes = Array.FindAll(allBiomes, b => b.minTerrainVersion <= version);
            return copy;
        }

        static string DefaultRoot =>
            Application.platform == RuntimePlatform.WebGLPlayer
                ? "resources://EasyCraftContent"
                : Path.Combine(Application.streamingAssetsPath, "EasyCraft");

        [Serializable]
        sealed class MultiplayerSettings
        {
            public bool enabled;
        }

        internal static ControlSettings ReadControls()
        {
            try
            {
                return Read<ControlSettings>(DefaultRoot, "controls.json", optional: true)
                    ?? new ControlSettings();
            }
            catch (InvalidDataException e)
            {
                Debug.LogWarning(e.Message);
                return new ControlSettings();
            }
        }

        internal static bool ReadMultiplayerEnabled(string root = null)
        {
            try
            {
                return Read<MultiplayerSettings>(
                    root ?? DefaultRoot,
                    "multiplayer.json",
                    optional: true
                )?.enabled
                    ?? true;
            }
            catch (InvalidDataException e)
            {
                Debug.LogWarning(e.Message);
                return false;
            }
        }

        public static ContentRegistry Load(string root = null)
        {
            var c = new ContentRegistry { Root = root ?? DefaultRoot };
            c.MultiplayerEnabled = ReadMultiplayerEnabled(c.Root);
            c.Settings = c.Read<WorldSettings>("world.json");
            c.Atlas = c.Read<AtlasDefinition>("atlas.json");
            c.Animations = c.Read<AnimationSettings>("animations.json");
            c.Sounds = c.Read<SoundSettings>("sounds.json");
            c.Grass = c.Read<GrassSettings>("grass.json");
            foreach (var b in c.Read<BlockFile>("blocks.json").blocks)
            {
                if (!b.IsDecor)
                {
                    Add(c.Blocks, b.id, b);
                    if (b.furnace)
                        for (int facing = 1; facing < 4; facing++)
                        {
                            string id = FurnaceBlock.Id(b.id, facing);
                            Add(c.Blocks, id, b.FacingVariant(id, facing));
                        }
                    continue;
                }
                Require(DecorRules.Valid(b), "Invalid decor: " + b.id);
                for (int facing = 0; facing < 4; facing++)
                for (int part = 0; part < DecorRules.PartCount(b); part++)
                {
                    string id = DecorRules.Id(b.id, facing, part);
                    Add(c.Blocks, id, b.DecorVariant(id, facing, part));
                }
            }
            foreach (var i in c.Read<ItemFile>("items.json").items)
                Add(c.Items, i.id, i);
            foreach (
                var entry in c.Read<HeldGripFile>(HeldGripFile.FileName, optional: true)?.grips
                    ?? Array.Empty<HeldGripEntry>()
            )
            {
                Require(
                    entry != null && entry.grip.IsValid,
                    "Invalid first-person grip: " + entry?.item
                );
                Add(c.heldGrips, entry.item, entry);
            }
            foreach (var enchantment in c.Read<EnchantmentFile>("enchantments.json").enchantments)
                Add(c.Enchantments, enchantment.id, enchantment);
            foreach (var m in c.Read<MobFile>("mobs.json").mobs)
                Add(c.Mobs, m.id, m);
            c.Biomes = c.Read<BiomeFile>("biomes.json").biomes;
            c.Recipes = c.Read<RecipeFile>("recipes.json").recipes;
            var trades = c.Read<TradeFile>("trades.json", optional: true);
            c.MerchantEnabled = trades?.enabled ?? false;
            c.Trades = trades?.offers ?? Array.Empty<RecipeDefinition>();
            c.Furnaces = c.Read<FurnaceSettings>("furnaces.json");
            c.Farming = c.Read<FarmingSettings>("farming.json");
            c.LeafDecay = c.Read<LeafDecaySettings>("leaf_decay.json");
            c.Fluids = c.Read<FluidSettings>("fluids.json");
            c.Dragon = c.Read<DragonSettings>("dragon.json", optional: true)
                ?? new DragonSettings();
            Require(
                c.Dragon.respawnMinSeconds >= 300
                    && c.Dragon.respawnMaxSeconds >= c.Dragon.respawnMinSeconds
                    && c.Dragon.respawnMaxSeconds <= 600
                    && c.Dragon.rockMin >= 5
                    && c.Dragon.rockMax <= 9
                    && c.Dragon.rockMax >= c.Dragon.rockMin
                    && c.Dragon.flameRange > 0
                    && c.Dragon.flameRange <= 30
                    && c.Dragon.flameWindup > .2f
                    && c.Dragon.flameSeconds > 0
                    && c.Dragon.rockWarningSeconds >= 1
                    && c.Dragon.rockFallSeconds > 0
                    && c.Dragon.attackCooldown > 0
                    && c.Dragon.fireSeconds > 0
                    && c.Dragon.fireSeconds <= 20
                    && c.Dragon.flameDamage > 0
                    && c.Dragon.rockDamage > 0
                    && c.Dragon.tailDamage > 0
                    && c.Dragon.biteDamage > 0,
                "Invalid dragon settings"
            );
            c.OneBlock = c.Read<OneBlockSettings>("oneblock.json");
            c.Fishing = c.Read<FishingSettings>("fishing.json");
            c.Shop = c.Read<ShopCatalog>("shop.json", optional: true)
                ?? new ShopCatalog { enabled = false };
            c.Shop.Validate(c);
            c.Validate();
            c.blockTable.Add(c.Blocks["air"]);
            c.blockIds.Add("air", 0);
            var keys = new List<string>(c.Blocks.Keys);
            keys.Sort(StringComparer.Ordinal);
            foreach (var key in keys)
                if (key != "air")
                {
                    c.blockIds.Add(key, (ushort)c.blockTable.Count);
                    c.blockTable.Add(c.Blocks[key]);
                }
            Array.Sort(c.Biomes, (a, b) => a.minClimate.CompareTo(b.minClimate));
            c.allBiomes = c.Biomes;
            c.Biomes = Array.FindAll(c.allBiomes, b =>
                b.minTerrainVersion <= c.Settings.TerrainVersion
            );
            return c;
        }

        T Read<T>(string file, bool optional = false) => Read<T>(Root, file, optional);

        static T Read<T>(string root, string file, bool optional)
        {
            string path = Path.Combine(root, file);
            try
            {
                if (root.StartsWith("resources://", StringComparison.Ordinal))
                {
                    var asset = Resources.Load<TextAsset>(
                        root.Substring(12) + "/" + Path.GetFileNameWithoutExtension(file)
                    );
                    if (!asset && optional)
                        return default;
                    if (!asset)
                        throw new FileNotFoundException(
                            "Prepare Web Content before building: " + file
                        );
                    return JsonUtility.FromJson<T>(asset.text);
                }
                if (optional && !File.Exists(path))
                    return default;
                return JsonUtility.FromJson<T>(File.ReadAllText(path));
            }
            catch (Exception e)
            {
                throw new InvalidDataException($"EasyCraft: cannot load {path}: {e.Message}", e);
            }
        }

        static void Add<T>(Dictionary<string, T> map, string id, T value)
        {
            Require(
                !string.IsNullOrWhiteSpace(id) && !map.ContainsKey(id),
                $"Empty or duplicate ID: {id}"
            );
            map.Add(id, value);
        }

        void ValidateExchanges(RecipeDefinition[] exchanges, bool trade)
        {
            var ids = new HashSet<string>();
            foreach (var entry in exchanges)
            {
                if (!trade)
                    Require(
                        string.IsNullOrEmpty(entry.category)
                            || RecipeBrowser.HasCategory(entry.category),
                        "Unknown crafting category: " + entry.id
                    );
                Require(
                    !string.IsNullOrEmpty(entry.id)
                        && ids.Add(entry.id)
                        && Items.ContainsKey(entry.result)
                        && entry.count > 0
                        && entry.ingredients != null
                        && entry.ingredients.Length > 0,
                    "Invalid exchange: " + entry.id
                );
                if (trade)
                    Require(
                        entry.ingredients.Length <= PlayerController.TradePaymentSlots
                            && entry.count <= Items[entry.result].maxStack,
                        "Trade does not fit its slots: " + entry.id
                    );
                var ingredients = new HashSet<string>();
                foreach (var input in entry.ingredients)
                {
                    Require(
                        input.count > 0
                            && !string.IsNullOrEmpty(input.item)
                            && Items.ContainsKey(input.item)
                            && ingredients.Add(input.item)
                            && input.alternatives != null,
                        "Invalid/duplicate ingredient: " + entry.id
                    );
                    if (trade)
                        Require(
                            input.count <= Items[input.item].maxStack,
                            "Trade payment exceeds stack size: " + entry.id
                        );
                    foreach (var alternative in input.alternatives)
                        Require(
                            !string.IsNullOrEmpty(alternative)
                                && Items.ContainsKey(alternative)
                                && ingredients.Add(alternative)
                                && (!trade || input.count <= Items[alternative].maxStack),
                            "Invalid/overlapping ingredient alternative: " + entry.id
                        );
                }
            }
        }

        void ValidateWildCrop(BiomeDefinition biome, string id, float chance)
        {
            Require(chance >= 0 && chance <= 1, "Invalid wild crop chance: " + biome.id);
            if (chance > 0)
                Require(
                    FarmingService.IsSoil(biome.surface)
                        && HasBlock(id)
                        && Blocks[id].cropStage > 0
                        && string.IsNullOrEmpty(Blocks[id].nextCropStage),
                    "Invalid wild crop: " + biome.id
                );
        }

        void ValidateOres(OreDefinition[] ores, int height)
        {
            Require(ores != null, "Missing ore rules");
            foreach (var ore in ores)
            {
                Require(
                    HasBlock(ore.block)
                        && ore.minY > 0
                        && ore.maxY >= ore.minY
                        && ore.maxY < height
                        && ore.chance >= 0
                        && ore.chance <= 1,
                    "Invalid ore rule"
                );
                Require(
                    ore.veinMin == 0 && ore.veinMax == 0
                        || ore.veinMin >= 2
                            && ore.veinMax >= ore.veinMin
                            && ore.veinMax <= 6
                            && ore.veinCellSize >= 6
                            && ore.veinCellSize <= 64
                            && ore.maxY > ore.minY,
                    "Invalid ore vein: " + ore.block
                );
                Require(
                    ore.caveVeinChance >= 0
                        && ore.caveVeinChance <= 1
                        && (
                            ore.caveVeinChance == 0
                            || ore.veinMin >= 2
                                && ore.caveVeinMaxY >= ore.maxY
                                && ore.caveVeinMaxY > Mathf.Max(4, ore.minY)
                                && ore.caveVeinMaxY < height
                        ),
                    "Invalid cave vein: " + ore.block
                );
            }
        }

        static void Require(bool ok, string error)
        {
            if (!ok)
                throw new InvalidDataException("EasyCraft content: " + error);
        }

        void Validate()
        {
            Require(
                Atlas.tileSize == 8 && Atlas.columns > 0 && Atlas.rows > 0,
                "Atlas must use 8x8 tiles."
            );
            var tiles = new HashSet<int>();
            foreach (var t in Atlas.tiles)
            {
                Require(
                    t.index >= 0 && t.index < Atlas.columns * Atlas.rows && tiles.Add(t.index),
                    "Invalid/duplicate atlas index " + t.index
                );
                Require(
                    ColorUtility.TryParseHtmlString(t.color, out _)
                        && ColorUtility.TryParseHtmlString(t.accent, out _),
                    "Invalid color: " + t.id
                );
                if (t.pixels != null && t.pixels.Length > 0)
                {
                    Require(
                        t.pixels.Length == 8
                            && t.palette != null
                            && t.palette.Length > 0
                            && t.palette.Length <= 16,
                        "Invalid pixel map: " + t.id
                    );
                    foreach (var color in t.palette)
                        Require(
                            ColorUtility.TryParseHtmlString(color, out _),
                            "Invalid palette: " + t.id
                        );
                    foreach (var row in t.pixels)
                    {
                        Require(
                            row.Length == 8,
                            "Pixel row must contain exactly 8 pixels: " + t.id
                        );
                        foreach (char pixel in row)
                            Require(
                                pixel == '.'
                                    || "0123456789ABCDEF".IndexOf(pixel) >= 0
                                        && "0123456789ABCDEF".IndexOf(pixel) < t.palette.Length,
                                "Invalid palette index: " + t.id
                            );
                    }
                }
            }
            Require(
                Blocks.ContainsKey("air") && !Blocks["air"].solid && !Blocks["air"].opaque,
                "air must be non-solid and non-opaque"
            );
            Require(Blocks.Count < ushort.MaxValue, "Too many blocks");
            Require(
                Fluids.tickSeconds >= .1f
                    && Fluids.tickSeconds <= 2
                    && Fluids.updatesPerTick >= 16
                    && Fluids.updatesPerTick <= 2048
                    && Fluids.changesPerTick >= 1
                    && Fluids.changesPerTick <= 64,
                "Invalid fluid settings"
            );
            Require(
                Fluids.lavaTickSeconds >= .3f
                    && Fluids.lavaTickSeconds <= 3
                    && Fluids.lavaUpdatesPerTick >= 16
                    && Fluids.lavaUpdatesPerTick <= 256
                    && Fluids.lavaChangesPerTick >= 1
                    && Fluids.lavaChangesPerTick <= 32,
                "Invalid lava settings"
            );
            var waterStyle = Fluids.appearance;
            var plants = Fluids.aquaticPlants;
            Require(
                waterStyle != null
                    && ColorUtility.TryParseHtmlString(waterStyle.shallowColor, out _)
                    && ColorUtility.TryParseHtmlString(waterStyle.deepColor, out _)
                    && ColorUtility.TryParseHtmlString(waterStyle.skyColor, out _)
                    && waterStyle.shallowOpacity >= .05f
                    && waterStyle.shallowOpacity <= .6f
                    && waterStyle.deepOpacity >= waterStyle.shallowOpacity
                    && waterStyle.deepOpacity <= .75f,
                "Invalid water appearance"
            );
            Require(
                plants != null
                    && plants.maxPerChunk >= 0
                    && plants.maxPerChunk <= 64
                    && plants.minDepth >= 2
                    && plants.maxDepth >= plants.minDepth
                    && plants.maxDepth <= 32
                    && plants.density >= 0
                    && plants.density <= 1
                    && plants.distance >= 16
                    && plants.distance <= 80,
                "Invalid aquatic plant settings"
            );
            Require(
                LeafDecay.minDelay >= 1
                    && LeafDecay.maxDelay >= LeafDecay.minDelay
                    && LeafDecay.maxDelay <= 300
                    && LeafDecay.removalInterval >= .05f
                    && LeafDecay.removalInterval <= 2
                    && LeafDecay.samplesPerFrame >= 16
                    && LeafDecay.samplesPerFrame <= 4096
                    && LeafDecay.removalsPerFrame >= 1
                    && LeafDecay.removalsPerFrame <= 8,
                "Invalid leaf decay settings"
            );
            Require(
                Farming.grassSeedChance >= 0
                    && Farming.grassSeedChance <= 1
                    && Farming.stageSeconds > 0
                    && Farming.waterRadius >= 0
                    && Farming.waterRadius <= 4
                    && Farming.waterSpeedMultiplier >= 1
                    && Farming.minSeeds >= 1
                    && Farming.maxSeeds >= Farming.minSeeds
                    && Farming.maxSeeds <= 64,
                "Invalid farming settings"
            );
            Require(
                Farming.wateringMinFraction > 0
                    && Farming.wateringMaxFraction >= Farming.wateringMinFraction
                    && Farming.wateringMaxFraction <= 1,
                "Invalid watering growth range"
            );
            foreach (var b in Blocks.Values)
            {
                Require(
                    tiles.Contains(b.sideTile)
                        && (b.topTile < 0 || tiles.Contains(b.topTile))
                        && (b.bottomTile < 0 || tiles.Contains(b.bottomTile)),
                    "Missing tile: " + b.id
                );
                Require(
                    string.IsNullOrEmpty(b.dropItem) || Items.ContainsKey(b.dropItem),
                    "Unknown drop: " + b.id
                );
                Require(
                    string.IsNullOrEmpty(b.dropTool) || !string.IsNullOrEmpty(b.dropItem),
                    "Drop tool without a drop: " + b.id
                );
                if (b.aquatic)
                    Require(
                        b.waterLevel == 0
                            && !b.lava
                            && !b.solid
                            && !b.opaque
                            && !b.vegetation
                            && string.IsNullOrEmpty(b.dropItem)
                            && tiles.Contains(b.aquaticTile)
                            && b.aquaticHeight > .1f
                            && b.aquaticHeight < .86f,
                        "Invalid aquatic plant: " + b.id
                    );
                if (b.cropStage >= 0)
                {
                    Require(
                        b.vegetation
                            && !b.solid
                            && !b.opaque
                            && !string.IsNullOrEmpty(b.cropSeed)
                            && Items.TryGetValue(b.cropSeed, out var seed)
                            && HasBlock(seed.placeBlock)
                            && Blocks[seed.placeBlock].cropStage == 0
                            && Blocks[seed.placeBlock].cropSeed == b.cropSeed,
                        "Invalid crop seed: " + b.id
                    );
                    if (string.IsNullOrEmpty(b.nextCropStage))
                        Require(
                            b.cropStage > 0
                                && !string.IsNullOrEmpty(b.dropItem)
                                && Items.TryGetValue(b.dropItem, out var harvest)
                                && b.cropHarvestMin > 0
                                && b.cropHarvestMax >= b.cropHarvestMin
                                && b.cropHarvestMax <= harvest.maxStack,
                            "Invalid crop harvest: " + b.id
                        );
                    else
                        Require(
                            HasBlock(b.nextCropStage)
                                && Blocks[b.nextCropStage].cropStage == b.cropStage + 1
                                && Blocks[b.nextCropStage].cropSeed == b.cropSeed,
                            "Invalid next crop stage: " + b.id
                        );
                }
                if (!string.IsNullOrEmpty(b.naturalVariant))
                    Require(
                        b.decayingLeaves
                            && Blocks.TryGetValue(b.naturalVariant, out var variant)
                            && variant.decayingLeaves
                            && variant.id != b.id
                            && b.naturalVariantChance >= 0
                            && b.naturalVariantChance <= 1,
                        "Invalid natural leaf variant: " + b.id
                    );
                Require(
                    b.storageSlots == 0
                        || b.IsFishTrap && b.storageSlots == 6 && b.solid && !b.opaque
                        || b.solid
                            && b.opaque
                            && (
                                b.furnace
                                    ? b.storageSlots == 3
                                    : b.storageSlots >= 9
                                        && b.storageSlots <= 54
                                        && b.storageSlots % 9 == 0
                            ),
                    "Invalid storage slots: " + b.id
                );
                Require(
                    b.frontTile < 0 || tiles.Contains(b.frontTile),
                    "Missing front tile: " + b.id
                );
                Require(
                    b.panelTile < 0 || tiles.Contains(b.panelTile),
                    "Missing panel tile: " + b.id
                );
                if (b.lava)
                    Require(
                        b.lavaLevel <= 4
                            && b.waterLevel < 0
                            && !b.solid
                            && !b.opaque
                            && b.shapeMax.y > 0
                            && b.shapeMax.y <= 1,
                        "Invalid lava block: " + b.id
                    );
                if (b.partial)
                    Require(
                        !b.opaque
                            && b.shapeMin.x >= 0
                            && b.shapeMin.y >= 0
                            && b.shapeMin.z >= 0
                            && b.shapeMax.x <= 1
                            && b.shapeMax.y <= 1
                            && b.shapeMax.z <= 1
                            && b.shapeMax.x > b.shapeMin.x
                            && b.shapeMax.y > b.shapeMin.y
                            && b.shapeMax.z > b.shapeMin.z,
                        "Invalid partial bounds: " + b.id
                    );
                if (b.IsFence)
                    Require(
                        b.partial && b.solid && !string.IsNullOrEmpty(b.connectionGroup),
                        "Invalid fence: " + b.id
                    );
                if (b.IsDecor)
                    Require(
                        b.decorTile < 0 || tiles.Contains(b.decorTile),
                        "Missing decor tile: " + b.id
                    );
                if (!string.IsNullOrEmpty(b.furniture))
                    Require(
                        (b.furniture == "bed" || b.furniture == "door")
                            && b.part >= 0
                            && b.part <= 1
                            && b.facing >= 0
                            && b.facing < 4
                            && b.partial,
                        "Invalid furniture: " + b.id
                    );
            }
            foreach (var enchantment in Enchantments.Values)
                Require(
                    !string.IsNullOrWhiteSpace(GameText.Get(enchantment.displayName))
                        && ColorUtility.TryParseHtmlString(enchantment.color, out _)
                        && enchantment.effect == "stun"
                        && enchantment.chance >= 0
                        && enchantment.chance <= 1
                        && enchantment.minSeconds > 0
                        && enchantment.maxSeconds >= enchantment.minSeconds
                        && enchantment.maxSeconds <= StunState.MaxSeconds,
                    "Invalid enchantment: " + enchantment.id
                );
            foreach (var i in Items.Values)
            {
                Require(
                    i.maxStack > 0
                        && i.damage >= 0
                        && i.miningPower > 0
                        && tiles.Contains(i.tile)
                        && (string.IsNullOrEmpty(i.placeBlock) || HasBlock(i.placeBlock)),
                    "Invalid item: " + i.id
                );
                Require(i.enchantments != null, "Missing enchantment list: " + i.id);
                foreach (string enchantment in i.enchantments)
                    Require(
                        !string.IsNullOrEmpty(enchantment) && Enchantments.ContainsKey(enchantment),
                        "Unknown enchantment on " + i.id
                    );
                if (!string.IsNullOrEmpty(i.armorSlot))
                    Require(
                        ArmorEquipment.Slot(i.armorSlot) >= 0
                            && i.maxStack == 1
                            && i.armorProtection > 0
                            && i.armorProtection <= ArmorEquipment.MaximumProtection
                            && tiles.Contains(i.armorTile)
                            && (i.armorTrimTile < 0 || tiles.Contains(i.armorTrimTile))
                            && (
                                string.IsNullOrEmpty(i.armorStyle)
                                || (
                                    i.armorStyle == "bear_hide"
                                    || i.armorStyle == "orc_leather"
                                    || i.armorStyle == "wolf_hide"
                                    || i.armorStyle == "dragon_scales"
                                    || i.armorStyle == "crab_shell"
                                    || i.armorStyle == "mammoth_hide"
                                    || i.armorStyle == "eagle_wings"
                                )
                                    && tiles.Contains(i.armorTrimTile)
                                    && tiles.Contains(i.armorDetailTile)
                            ),
                        "Invalid armor: " + i.id
                    );
                Require(
                    i.heal <= 0 || i.eatSeconds >= .25f && i.eatSeconds <= 30,
                    "Invalid eating duration: " + i.id
                );
                Require(
                    i.talismanChestChance >= 0
                        && i.talismanChestChance <= 1
                        && (
                            !i.grappleHook && string.IsNullOrEmpty(i.talisman)
                                ? i.talismanChestChance == 0
                                : i.maxStack == 1
                                    && string.IsNullOrEmpty(i.armorSlot)
                                    && (
                                        i.grappleHook
                                            ? string.IsNullOrEmpty(i.talisman)
                                            : TalismanRules.Known(i.talisman)
                                    )
                        ),
                    "Invalid talisman: " + i.id
                );
                Require(!i.healToFull || i.heal > 0, "Full healing requires a food item: " + i.id);
                Require(
                    i.meterCapacity >= 0 && (i.meterCapacity == 0 || i.maxStack == 1),
                    "Item meters require a non-stackable item: " + i.id
                );
            }
            var fuels = new HashSet<string>();
            foreach (var f in Furnaces.fuels)
                Require(
                    Items.ContainsKey(f.item) && f.seconds > 0 && fuels.Add(f.item),
                    "Invalid furnace fuel"
                );
            var smelts = new HashSet<string>();
            foreach (var r in Furnaces.recipes)
                Require(
                    Items.ContainsKey(r.input)
                        && Items.ContainsKey(r.result)
                        && r.seconds > 0
                        && r.count > 0
                        && r.count <= Items[r.result].maxStack
                        && smelts.Add(r.input),
                    "Invalid smelting recipe"
                );
            var biomeIds = new HashSet<string>();
            Require(Biomes != null && Biomes.Length > 0, "No biomes");
            foreach (var b in Biomes)
            {
                Require(
                    biomeIds.Add(b.id) && HasBlock(b.surface) && HasBlock(b.subsurface),
                    "Invalid biome: " + b.id
                );
                Require(
                    b.treeChance >= 0
                        && b.treeChance <= 1
                        && (b.treeChance == 0 || (HasBlock(b.trunk) && HasBlock(b.leaves))),
                    "Invalid trees: " + b.id
                );
                Require(
                    b.dryTreeChance >= 0
                        && b.dryTreeChance <= 1
                        && (b.dryTreeChance == 0 || HasBlock(b.trunk)),
                    "Invalid dry trees: " + b.id
                );
                foreach (var m in b.mobs)
                    Require(Mobs.ContainsKey(m), "Unknown biome mob: " + m);
                foreach (var m in b.nightMobs)
                    Require(
                        Mobs.TryGetValue(m, out var nightMob) && nightMob.IsHostile,
                        "Invalid night mob: " + m
                    );
            }
            foreach (var m in Mobs.Values)
                Require(
                    m.health > 0
                        && m.damage >= 0
                        && m.speed >= 0
                        && m.width > 0
                        && m.height >= m.width
                        && m.attackCooldown > 0
                        && m.repathSeconds >= .15f
                        && m.repathSeconds <= 5
                        && tiles.Contains(m.tile)
                        && (m.behavior == "passive" || m.IsHostile || m.IsDefensive)
                        && (string.IsNullOrEmpty(m.dropItem) || Items.ContainsKey(m.dropItem)),
                    "Invalid mob: " + m.id
                );
            foreach (var m in Mobs.Values)
            {
                Require(
                    m.slamDamage >= 0
                        && m.slamDamage <= 100
                        && (
                            m.slamDamage == 0
                            || m.IsHostile
                                && m.slamRadius >= 1
                                && m.slamRadius <= 8
                                && m.slamCooldown >= 2
                                && m.slamCooldown <= 60
                                && m.slamJumpHeight >= .25f
                                && m.slamJumpHeight <= 4
                        ),
                    "Invalid mob slam: " + m.id
                );
                if (m.IsCrocodile)
                    Require(
                        m.IsHostile
                            && !m.ranged
                            && m.waterSpawnChance >= 0
                            && m.waterSpawnChance <= 1
                            && m.detectionRange >= m.lungeRange
                            && m.lungeRange > 1
                            && m.lungeRange <= 6
                            && m.lungeSpeed > m.speed
                            && m.lungeSpeed <= 20
                            && m.attackRange >= .6f
                            && m.attackRange <= 2
                            && m.attackCooldown >= .9f,
                        "Invalid crocodile: " + m.id
                    );
                if (m.IsWolf)
                    Require(
                        m.IsHostile
                            && !m.ranged
                            && m.howlInterval >= 5
                            && m.howlInterval <= 600
                            && Array.Exists(Sounds.cues, c => c.id == "wolf_howl"),
                        "Invalid wolf: " + m.id
                    );
                if (m.IsFlyingBird)
                    Require(
                        m.behavior == "passive"
                            && m.flightSpeed >= 3
                            && m.flightSpeed <= 15
                            && Array.Exists(Sounds.cues, c => c.id == m.ambientCue)
                            && Array.Exists(Sounds.cues, c => c.id == m.hurtCue),
                        "Invalid flying bird: " + m.id
                    );
                Require(
                    m.rideSpeed >= 0
                        && m.rideSpeed <= 16
                        && (
                            !m.IsMount
                            || m.model == "horse" && m.rideJumpHeight > 0 && m.rideJumpHeight <= 3
                        ),
                    "Invalid mount: " + m.id
                );
                foreach (var id in m.variants)
                    Require(
                        id != m.id
                            && Mobs.TryGetValue(id, out var variant)
                            && variant.model == m.model
                            && variant.IsMount == m.IsMount,
                        "Invalid mob variant: " + m.id
                    );
            }
            foreach (var m in Mobs.Values)
            foreach (var drop in m.loot)
                Require(
                    Items.TryGetValue(drop.item, out var item)
                        && drop.count > 0
                        && drop.chance >= 0
                        && drop.chance <= 1
                        && (
                            drop.maxCount == 0
                            || drop.maxCount >= drop.count && drop.maxCount <= item.maxStack
                        ),
                    "Invalid mob loot: " + m.id
                );
            ValidateExchanges(Recipes, false);
            ValidateExchanges(Trades, true);
            var s = Settings;
            Require(s.maxNightMobs >= 0 && s.maxNightMobs <= 32, "Invalid night mob limit");
            Require(
                s.dayCycleSeconds >= 30 && s.dayCycleSeconds <= 86400,
                "Invalid day cycle duration"
            );
            Require(
                Grass.maxClumpsPerChunk >= 0
                    && Grass.maxClumpsPerChunk <= 512
                    && Grass.distance > 4
                    && Grass.distance <= 96
                    && Grass.fadeStart >= 0
                    && Grass.fadeStart < Grass.distance
                    && Grass.width > 0
                    && Grass.width <= 1
                    && Grass.biomeBlend > 0
                    && Grass.bendRadius > 0
                    && Grass.recoverySeconds > 0
                    && Grass.wind >= 0
                    && Grass.bendStrength >= 0,
                "Invalid grass settings"
            );
            foreach (string surface in Grass.surfaces)
                Require(HasBlock(surface), "Unknown grass surface: " + surface);
            foreach (var biome in Biomes)
            {
                Require(
                    biome.grassDensity >= 0
                        && biome.grassDensity <= 1
                        && biome.grassHeight > .05f
                        && biome.grassHeight <= 1.5f
                        && ColorUtility.TryParseHtmlString(biome.grassColor, out _)
                        && ColorUtility.TryParseHtmlString(biome.grassTipColor, out _)
                        && ColorUtility.TryParseHtmlString(biome.grassDryColor, out _),
                    "Invalid biome grass: " + biome.id
                );
                Require(
                    TerrainGenerator.SupportsVersion(biome.minTerrainVersion)
                        && biome.crocodileSpawnChance >= 0
                        && biome.crocodileSpawnChance <= 1,
                    "Invalid biome terrain settings: " + biome.id
                );
                Require(
                    biome.grassBlocks != null && biome.grassBlocks.Length > 0,
                    "No grass variants: " + biome.id
                );
                ValidateWildCrop(biome, biome.wildCrop, biome.wildCropPatchChance);
                ValidateWildCrop(
                    biome,
                    biome.secondaryWildCrop,
                    biome.secondaryWildCropPatchChance
                );
                foreach (string flower in biome.flowers)
                    Require(
                        HasBlock(flower) && Blocks[flower].flower,
                        "Invalid biome flower: " + flower
                    );
                foreach (string variant in biome.grassBlocks)
                    Require(
                        HasBlock(variant)
                            && Blocks[variant].vegetation
                            && !Blocks[variant].solid
                            && !Blocks[variant].opaque,
                        "Invalid grass block: " + variant
                    );
            }
            Require(
                s.chunkSize >= 8
                    && s.chunkSize <= 32
                    && s.worldHeight >= 32
                    && s.worldHeight <= 128
                    && s.viewDistance >= 1
                    && s.viewDistance <= 8,
                "World dimensions outside safe limits"
            );
            Require(
                s.seaLevel > 1
                    && s.seaLevel < s.worldHeight - 10
                    && s.terrainScale > 0
                    && s.climateScale > 0
                    && s.caveThreshold >= 0
                    && s.caveThreshold <= 1
                    && s.autosaveSeconds >= 10
                    && s.maxMobs >= 0
                    && s.playerHealth > 0
                    && s.gravity > 0
                    && s.reach > 0,
                "Invalid world settings"
            );
            Require(
                HasBlock(s.stone) && HasBlock(s.bedrock) && HasBlock(s.water) && HasBlock(s.ore),
                "Missing generator block"
            );
            ValidateOres(s.ores, s.worldHeight);
            var terrain = s.expandedTerrain;
            Require(
                terrain != null
                    && terrain.worldHeight >= 128
                    && terrain.worldHeight <= 192
                    && terrain.seaLevel >= 60
                    && terrain.seaLevel < terrain.worldHeight - 34
                    && terrain.snowLine > terrain.seaLevel + 10
                    && terrain.snowLine < terrain.worldHeight - 9
                    && terrain.deepStoneY > 4
                    && terrain.deepStoneY < terrain.seaLevel
                    && HasBlock(terrain.deepStone)
                    && terrain.mountainScale > 0
                    && terrain.mountainRelief > 0
                    && terrain.riverScale > 0
                    && terrain.riverWidth > 0
                    && terrain.riverWidth < .04f
                    && terrain.lakeThreshold > 0
                    && terrain.lakeThreshold < .4f
                    && terrain.caveRegionSize >= 40
                    && terrain.caveRegionSize <= 64,
                "Invalid expanded terrain profile"
            );
            ValidateOres(terrain.ores, terrain.worldHeight);
            var caves = terrain.caveVariety;
            Require(
                caves != null
                    && caves.canyonChance >= 0
                    && caves.canyonChance <= 1
                    && caves.canyonMinWidth >= 1.5f
                    && caves.canyonMaxWidth >= caves.canyonMinWidth
                    && caves.canyonMaxWidth <= 10
                    && caves.canyonMinDepth >= 12
                    && caves.canyonMaxDepth >= caves.canyonMinDepth
                    && caves.canyonMaxDepth <= 80,
                "Invalid cave variety settings"
            );
            Require(
                s.caveScale > 0
                    && s.caveWidth > 0
                    && s.caveWidth < .3f
                    && s.cavernThreshold > .5f
                    && s.cavernThreshold <= 1,
                "Invalid caves"
            );
            Require(
                s.starterItems.Length == s.starterCounts.Length,
                "Starter array lengths differ"
            );
            Require(
                s.safeFallHeight >= 0
                    && s.safeFallHeight <= 20
                    && s.fallDamagePerBlock >= 0
                    && s.fallDamagePerBlock <= 20,
                "Invalid fall damage settings"
            );
            for (int n = 0; n < s.starterItems.Length; n++)
                Require(
                    Items.ContainsKey(s.starterItems[n]) && s.starterCounts[n] > 0,
                    "Invalid starter item"
                );
            Require(
                Animations.item != null
                    && Animations.block != null
                    && Animations.empty != null
                    && Animations.pixelDepth > 0,
                "Invalid hand poses"
            );
            Require(
                tiles.Contains(Animations.handTile) && tiles.Contains(Animations.sleeveTile),
                "Missing hand/sleeve texture"
            );
            ValidateMotion(Animations.swing);
            ValidateMotion(Animations.place);
            ValidateMotion(Animations.equip);
            var hit = Animations.hitReaction;
            Require(
                hit != null
                    && hit.duration >= .06f
                    && hit.duration <= .6f
                    && hit.squash >= 0
                    && hit.squash <= .25f
                    && hit.tilt >= 0
                    && hit.tilt <= 12
                    && hit.displacement >= 0
                    && hit.displacement <= .06f,
                "Invalid block hit reaction settings"
            );
            Require(
                Animations.breaking != null
                    && Animations.breaking.stages != null
                    && Animations.breaking.stages.Length >= 2
                    && Animations.breaking.fragments >= 0
                    && Animations.breaking.fragments <= 48
                    && ColorUtility.TryParseHtmlString(Animations.breaking.color, out _),
                "Invalid block breaking animation"
            );
            foreach (var frame in Animations.breaking.stages)
            {
                Require(
                    frame.pixels != null && frame.pixels.Length == 8,
                    "Crack frame needs 8 rows"
                );
                foreach (string row in frame.pixels)
                {
                    Require(row.Length == 8, "Crack frame needs 8 pixels per row");
                    foreach (char pixel in row)
                        Require(pixel == '.' || pixel == '#', "Cracks use '.' and '#' pixels");
                }
            }
            Require(
                OneBlock?.phases != null
                    && OneBlock.phases.Length > 0
                    && OneBlock.phases[0].start == 0,
                "Missing OneBlock phases"
            );
            int phaseStart = -1;
            foreach (var p in OneBlock.phases)
            {
                Require(
                    p.start > phaseStart && p.blocks != null && p.blocks.Length > 0,
                    "Invalid OneBlock phase"
                );
                phaseStart = p.start;
                foreach (var id in p.blocks)
                    Require(
                        HasBlock(id)
                            && !FluidService.IsWater(Blocks[id])
                            && !Blocks[id].lava
                            && Blocks[id].hardness >= 0,
                        "Invalid OneBlock block: " + id
                    );
                foreach (var id in p.mobs ?? Array.Empty<string>())
                    Require(Mobs.ContainsKey(id), "Invalid OneBlock mob: " + id);
            }
            Require(
                Fishing?.fish != null
                    && Fishing.fish.Length > 0
                    && Fishing.minWait > 0
                    && Fishing.maxWait >= Fishing.minWait
                    && Fishing.netMinSeconds >= 1
                    && Fishing.netMaxSeconds >= Fishing.netMinSeconds,
                "Invalid fishing settings"
            );
            foreach (var f in Fishing.fish)
                Require(
                    Items.ContainsKey(f.item)
                        && f.weight > 0
                        && f.difficulty >= 0
                        && f.difficulty <= 1
                        && Items[f.item].weightedFish
                        && f.minGrams > 0
                        && f.commonGrams > f.minGrams
                        && f.maxGrams > f.commonGrams
                        && f.maxGrams <= 2000000,
                    "Invalid fish: " + f.item
                );
            foreach (var item in Items.Values)
                Require(
                    item.attackSeconds >= 0 && item.launchPower >= 0,
                    "Invalid weapon timing: " + item.id
                );
            foreach (var mob in Mobs.Values)
                Require(
                    string.IsNullOrEmpty(mob.weapon) || Items.ContainsKey(mob.weapon),
                    "Invalid mob weapon: " + mob.id
                );
            var cueIds = new HashSet<string>();
            foreach (var cue in Sounds.cues)
                Require(
                    cueIds.Add(cue.id)
                        && cue.clips != null
                        && cue.clips.Length > 0
                        && cue.volume >= 0
                        && cue.pitchMin > 0
                        && cue.pitchMax >= cue.pitchMin,
                    "Invalid sound cue: " + cue.id
                );
        }

        static void ValidateMotion(HandMotion motion)
        {
            Require(
                motion != null
                    && motion.duration > 0
                    && motion.keys != null
                    && motion.keys.Length >= 2,
                "Invalid hand animation"
            );
            Require(
                motion.keys[0].time == 0 && motion.keys[motion.keys.Length - 1].time == 1,
                "Animation must start at 0 and end at 1"
            );
            for (int i = 1; i < motion.keys.Length; i++)
                Require(
                    motion.keys[i].time > motion.keys[i - 1].time,
                    "Animation keys must be ordered"
                );
        }
    }
}
