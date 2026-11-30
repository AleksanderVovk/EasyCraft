using System;

namespace EasyCraft
{
    [Serializable]
    public sealed class BlockDefinition
    {
        public string id,
            displayName,
            dropItem,
            dropTool,
            sound = "stone";
        public bool solid = true,
            opaque = true,
            transparent;
        public float hardness = 1;
        public float handMiningPower = 1;
        public string tool;
        public float requiredPower;

        // Insufficient tools slow mining down; they never prevent harvesting.
        public float MiningSpeed(ItemDefinition held)
        {
            if (hardness < 0)
                return 0;
            float hand = UnityEngine.Mathf.Max(.01f, handMiningPower);
            if (string.IsNullOrEmpty(tool) || held == null || held.tool != tool)
                return hand;
            float power = UnityEngine.Mathf.Max(0, held.miningPower);
            float efficiency =
                requiredPower > 0 ? UnityEngine.Mathf.Clamp01(power / requiredPower) : 1;
            return UnityEngine.Mathf.Max(hand, power * efficiency);
        }

        public int storageSlots;
        public bool furnace;
        public bool partial,
            opened;
        public string shape,
            connectionGroup;
        public bool connectToSolid;
        public bool IsFence => shape == "fence";
        public bool IsFishTrap => shape == "fish_trap";
        public string decor;
        public int decorSize = 1,
            decorTile = -1;
        internal string DecorRoot { get; private set; }
        internal DecorShape.Part[] DecorParts;
        public bool IsDecor => !string.IsNullOrEmpty(decor);
        public bool IsSeat => decor == "chair" || decor == "sofa" || decor == "throne";
        public bool DecorNeedsFloor => IsSeat || decor == "rug" || decor == "campfire";

        internal BlockDefinition FacingVariant(string id, int facing)
        {
            var copy = (BlockDefinition)MemberwiseClone();
            copy.id = id;
            copy.facing = facing;
            return copy;
        }

        internal BlockDefinition DecorVariant(string id, int facing, int part)
        {
            var copy = (BlockDefinition)MemberwiseClone();
            copy.DecorRoot = this.id;
            copy.id = id;
            copy.facing = facing;
            copy.part = part;
            return copy;
        }

        public string furniture;
        public int part,
            facing;
        public UnityEngine.Vector3 shapeMin = UnityEngine.Vector3.zero,
            shapeMax = UnityEngine.Vector3.one;
        public bool vegetation,
            flower,
            aquatic;
        public int aquaticTile = -1;
        public float aquaticHeight = .7f;
        public bool IsLadder => decor == "ladder";
        public bool IsEgg => decor == "egg";
        public bool decayingLeaves,
            supportsLeaves;
        public int waterLevel = -1;
        public int lavaLevel = -1;
        public bool lava => lavaLevel >= 0;
        public string naturalVariant;
        public float naturalVariantChance;
        public int cropStage = -1,
            cropHarvestMin = 1,
            cropHarvestMax = 1;
        public string cropSeed,
            nextCropStage;
        public float grassHeightMultiplier = 1;
        public int sideTile,
            topTile = -1,
            bottomTile = -1,
            frontTile = -1,
            panelTile = -1;

        public int Tile(int face) =>
            furniture == "door"
            && panelTile >= 0
            && ((shapeMax.x - shapeMin.x < .5f) ? face < 2 : face >= 4)
                ? panelTile
            : frontTile >= 0 && face == (furnace ? FurnaceBlock.FrontFace(facing) : 4) ? frontTile
            : face == 2 && topTile >= 0 ? topTile
            : face == 3 && bottomTile >= 0 ? bottomTile
            : sideTile;
    }

    [Serializable]
    public sealed class ItemDefinition
    {
        public string id,
            displayName,
            placeBlock,
            tool;
        public const int DefaultMaxStack = 99;
        public int tile,
            maxStack = DefaultMaxStack;
        public int meterCapacity;
        public string meterLabel;

        // Zero means the default full state, including saves made before meters existed.
        // Use -1 to store an explicitly depleted meter on an item that stays in inventory.
        internal int MeterValue(int stored) =>
            stored == 0 ? meterCapacity : Math.Clamp(stored, 0, meterCapacity);

        internal int NormalizeMeter(int stored) =>
            meterCapacity == 0 || stored >= meterCapacity ? 0 : Math.Max(-1, stored);

        public float damage = 1,
            miningPower = 1,
            heal,
            projectileDamage;
        public float attackSeconds,
            launchPower;
        public float eatSeconds = 1.05f;
        public bool healToFull,
            weightedFish,
            fireproof;

        internal int NormalizeFishWeight(int grams) =>
            weightedFish ? Math.Clamp(grams, 0, 2000000) : 0;

        public string talisman,
            talismanHint;
        public bool grappleHook;
        public float talismanChestChance;
        public float heldScale = 1;
        public string[] enchantments = Array.Empty<string>();
        public string armorSlot,
            armorStyle;
        public float armorProtection;
        public int armorTile = -1,
            armorTrimTile = -1,
            armorDetailTile = -1;

        // Local correction for diagonal inventory art, around the pixel-space grip.
        public UnityEngine.Vector3 heldRotation;
        public UnityEngine.Vector2 grip = new UnityEngine.Vector2(2, 1);
    }

    [Serializable]
    public struct HeldGrip
    {
        public UnityEngine.Vector3 position,
            rotation;
        public float scale;
        public bool IsValid =>
            Finite(position.x)
            && Finite(position.y)
            && Finite(position.z)
            && Finite(rotation.x)
            && Finite(rotation.y)
            && Finite(rotation.z)
            && scale > 0
            && Finite(scale);

        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }

    [Serializable]
    public sealed class HeldGripEntry
    {
        public string item;
        public HeldGrip grip;
    }

    [Serializable]
    public sealed class HeldGripFile
    {
        public const string FileName = "held_grips.json";
        public HeldGripEntry[] grips = Array.Empty<HeldGripEntry>();
    }

    [Serializable]
    public sealed class EnchantmentDefinition
    {
        public string id,
            displayName,
            color,
            effect;
        public float chance,
            minSeconds,
            maxSeconds;
    }

    [Serializable]
    public sealed class EnchantmentFile
    {
        public EnchantmentDefinition[] enchantments;
    }

    [Serializable]
    public sealed class MobDefinition
    {
        public string weapon;
        public string model = "pig",
            bodyColor = "#E3A0A1",
            detailColor = "#B76476";
        public float rideSpeed,
            rideJumpHeight;
        public string[] variants = Array.Empty<string>();
        public bool IsMount => rideSpeed > 0;
        public bool IsMerchant => model == "merchant";
        public bool IsCrocodile => model == "crocodile";
        public bool IsWolf => model == "wolf";
        public bool IsDragon => model == "dragon";
        public bool IsCrab => model == "crab" || model == "crab_king";
        public bool IsSeagull => model == "seagull";
        public bool IsCrow => model == "crow";
        public bool IsEagle => model == "eagle";
        public bool IsFlyingBird => IsSeagull || IsCrow || IsEagle;
        public string id,
            displayName,
            behavior = "passive",
            dropItem;
        public bool IsHostile => behavior == "hostile";
        public bool IsDefensive => behavior == "defensive";
        public bool ranged,
            milkable;
        public string ambientCue,
            stepCue,
            hurtCue,
            attackCue;
        public MobLoot[] loot = Array.Empty<MobLoot>();
        public float health = 10,
            damage = 2,
            speed = 2,
            detectionRange = 12,
            attackRange = 1.7f,
            attackCooldown = 1;
        public float slamDamage,
            slamRadius,
            slamCooldown,
            slamJumpHeight;
        public float waterSpawnChance,
            lungeRange,
            lungeSpeed;
        public float howlInterval,
            flightSpeed;
        public float repathSeconds = .55f;
        public float width = .7f,
            height = .9f;
        public int tile,
            dropCount = 1;
    }

    [Serializable]
    public sealed class MobLoot
    {
        public string item;
        public int count = 1;
        public int maxCount;
        public float chance = 1;

        internal int RollCount() =>
            maxCount > count ? UnityEngine.Random.Range(count - 1, maxCount) + 1 : count;
    }

    [Serializable]
    public sealed class BiomeDefinition
    {
        public string id,
            displayName,
            surface,
            subsurface,
            trunk,
            leaves;
        public float minClimate,
            baseHeight = 23,
            amplitude = 8,
            treeChance = .01f;
        public string[] mobs = Array.Empty<string>();
        public string[] nightMobs = Array.Empty<string>();
        public string[] flowers = Array.Empty<string>();
        public float birchChance,
            flowerChance,
            dryTreeChance;
        public string wildCrop,
            secondaryWildCrop;
        public float wildCropPatchChance,
            secondaryWildCropPatchChance,
            crocodileSpawnChance;
        public int minTerrainVersion;
        public bool wolfPacks,
            crowSpawns;
        public float grassDensity = .4f,
            grassHeight = .5f;
        public string grassColor = "#70974C",
            grassTipColor = "#B4C77A",
            grassDryColor = "#A7AB62";
        public string[] grassBlocks = { "short_grass", "wild_grass" };
    }

    [Serializable]
    public sealed class Ingredient
    {
        public string item;
        public int count = 1;
        public string[] alternatives = Array.Empty<string>();

        public bool Accepts(string id) => id == item || Array.IndexOf(alternatives, id) >= 0;
    }

    [Serializable]
    public sealed class RecipeDefinition
    {
        public string id,
            result,
            displayName,
            category;
        public int count = 1;
        public Ingredient[] ingredients = Array.Empty<Ingredient>();
    }

    [Serializable]
    public sealed class TradeFile
    {
        public bool enabled;
        public RecipeDefinition[] offers;
    }

    [Serializable]
    public sealed class AtlasTile
    {
        public string id,
            color,
            accent,
            pattern = "noise";
        public int index;
        public string[] pixels;
        public string[] palette;
    }

    [Serializable]
    public sealed class AtlasDefinition
    {
        public int tileSize = 8,
            columns = 8,
            rows = 8;
        public AtlasTile[] tiles;
    }

    [Serializable]
    public sealed class OreDefinition
    {
        public string block;
        public int minY = 2,
            maxY = 24;
        public float chance = .02f;

        // When set, chance applies once per region instead of once per block.
        public int veinMin,
            veinMax,
            veinCellSize = 12;
        public float caveVeinChance;
        public int caveVeinMaxY;
    }

    [Serializable]
    public sealed class TerrainProfile
    {
        public CaveVarietySettings caveVariety = new CaveVarietySettings();
        public int worldHeight = 160,
            seaLevel = 68,
            snowLine = 115,
            deepStoneY = 34,
            caveRegionSize = 48;
        public float mountainScale = .0033f,
            mountainRelief = 62,
            riverScale = .0052f,
            riverWidth = .018f,
            lakeThreshold = .285f;
        public string deepStone = "deep_stone";
        public OreDefinition[] ores = Array.Empty<OreDefinition>();
    }

    [Serializable]
    public sealed class WorldSettings
    {
        public int seed = 1729,
            chunkSize = 16,
            worldHeight = 64,
            viewDistance = 3,
            seaLevel = 21,
            maxMobs = 12;
        public int maxNightMobs = 5;
        public TerrainProfile expandedTerrain;
        internal int TerrainVersion { get; private set; }
        WorldSettings legacyTerrain;

        internal WorldSettings ForTerrain(int version)
        {
            if (version == TerrainVersion)
                return this;
            if (version == TerrainGenerator.LegacyVersion && legacyTerrain != null)
                return legacyTerrain;
            if (!TerrainGenerator.SupportsVersion(version) || expandedTerrain == null)
                throw new ArgumentOutOfRangeException(
                    nameof(version),
                    "Unknown terrain generation version"
                );
            var copy = (WorldSettings)MemberwiseClone();
            copy.worldHeight = expandedTerrain.worldHeight;
            copy.seaLevel = expandedTerrain.seaLevel;
            copy.ores = expandedTerrain.ores;
            copy.TerrainVersion = version;
            copy.legacyTerrain = legacyTerrain ?? this;
            return copy;
        }

        public float terrainScale = .018f,
            climateScale = .0025f,
            caveThreshold = .72f;
        public float mouseSensitivity = .12f,
            walkSpeed = 5,
            sprintSpeed = 8,
            jumpHeight = 1.25f,
            gravity = 24;
        public float playerHealth = 20,
            reach = 5,
            autosaveSeconds = 90;
        public float safeFallHeight = 4,
            fallDamagePerBlock = 1;
        public float dayCycleSeconds = 720;
        public string stone = "stone",
            bedrock = "bedrock",
            water = "water",
            ore = "coal_ore";
        public float caveScale = .045f,
            caveWidth = .105f,
            cavernThreshold = .76f;
        public bool caveEntrances = true;
        public OreDefinition[] ores = Array.Empty<OreDefinition>();
        public string[] starterItems = { "wood_pickaxe", "dirt", "oak_log", "apple" };
        public int[] starterCounts = { 1, 32, 8, 4 };
    }

    [Serializable]
    public sealed class BlockFile
    {
        public BlockDefinition[] blocks;
    }

    [Serializable]
    public sealed class ItemFile
    {
        public ItemDefinition[] items;
    }

    [Serializable]
    public sealed class MobFile
    {
        public MobDefinition[] mobs;
    }

    [Serializable]
    public sealed class BiomeFile
    {
        public BiomeDefinition[] biomes;
    }

    [Serializable]
    public sealed class RecipeFile
    {
        public RecipeDefinition[] recipes;
    }

    [Serializable]
    public sealed class FuelDefinition
    {
        public string item;
        public float seconds;
    }

    [Serializable]
    public sealed class WaterAppearance
    {
        public string shallowColor = "#3C99AD",
            deepColor = "#174D70",
            skyColor = "#A8CFD2";
        public float shallowOpacity = .42f,
            deepOpacity = .66f;
    }

    [Serializable]
    public sealed class AquaticPlantSettings
    {
        public bool enabled = true;
        public int maxPerChunk = 32,
            minDepth = 2,
            maxDepth = 16;
        public float density = .55f,
            distance = 48;
    }

    [Serializable]
    public sealed class FluidSettings
    {
        public WaterAppearance appearance = new WaterAppearance();
        public AquaticPlantSettings aquaticPlants = new AquaticPlantSettings();
        public float lavaTickSeconds = .65f;
        public int lavaUpdatesPerTick = 96,
            lavaChangesPerTick = 12;
        public float tickSeconds = .2f;
        public int updatesPerTick = 128,
            changesPerTick = 24;
        public bool renewableSources = true;
    }

    [Serializable]
    public sealed class LeafDecaySettings
    {
        public bool enabled = true;
        public float minDelay = 8,
            maxDelay = 16,
            removalInterval = .15f;
        public int samplesPerFrame = 128,
            removalsPerFrame = 2;
    }

    [Serializable]
    public sealed class FarmingSettings
    {
        public float grassSeedChance = .15f,
            stageSeconds = 34.285714f,
            waterSpeedMultiplier = 2;
        public int waterRadius = 4,
            minSeeds = 2,
            maxSeeds = 4;
        public float wateringMinFraction = .10f,
            wateringMaxFraction = .20f;
    }

    [Serializable]
    public sealed class SmeltDefinition
    {
        public string input,
            result;
        public int count = 1;
        public float seconds = 10;
    }

    [Serializable]
    public sealed class FurnaceSettings
    {
        public FuelDefinition[] fuels;
        public SmeltDefinition[] recipes;
    }

    [Serializable]
    public sealed class MotionKey
    {
        public float time;
        public UnityEngine.Vector3 position,
            rotation;
    }

    [Serializable]
    public sealed class HandMotion
    {
        public float duration = .36f;
        public MotionKey[] keys;
    }

    [Serializable]
    public sealed class HandPose
    {
        public UnityEngine.Vector3 position,
            rotation;
        public float scale = 1;
    }

    [Serializable]
    public sealed class AnimationSettings
    {
        public int handTile = 38,
            sleeveTile = 39;
        public HandPose item,
            block,
            empty;
        public HandMotion swing,
            place,
            equip;
        public float pixelDepth = .09f,
            bobAmount = .009f,
            bobFrequency = 9,
            sway = .002f;
        public float debrisLifetime = .55f;
        public BlockBreakAnimation breaking;
        public BlockHitSettings hitReaction = new BlockHitSettings();
    }

    [Serializable]
    public sealed class BlockHitSettings
    {
        public bool enabled = true;
        public float duration = .23f,
            squash = .14f,
            tilt = 7,
            displacement = .025f;
    }

    [Serializable]
    public sealed class DamageFrame
    {
        public string[] pixels;
    }

    [Serializable]
    public sealed class BlockBreakAnimation
    {
        public string color = "#100C09D1";
        public int fragments = 12;
        public DamageFrame[] stages;
    }

    [Serializable]
    public sealed class SoundCue
    {
        public string id;
        public string[] clips;
        public float volume = .5f,
            pitchMin = .94f,
            pitchMax = 1.06f;
    }

    [Serializable]
    public sealed class SoundSettings
    {
        public float masterVolume = .65f;
        public SoundCue[] cues;
    }

    [Serializable]
    public sealed class GrassSettings
    {
        public bool enabled = true;
        public int maxClumpsPerChunk = 160;
        public float distance = 32,
            fadeStart = 20,
            biomeBlend = .035f;
        public float width = .45f,
            wind = .045f,
            windSpeed = 1.65f;
        public float bendRadius = 1.05f,
            bendStrength = .44f,
            recoverySeconds = .85f;
        public string[] surfaces = { "grass", "snow_grass", "sand" };
    }
}
