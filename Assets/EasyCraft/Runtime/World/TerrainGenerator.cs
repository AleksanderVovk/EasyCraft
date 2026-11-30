using System.Collections.Generic;
using UnityEngine;

namespace EasyCraft
{
    /// <summary>Pure coordinate-based generation. Chunk order never changes terrain or trees.</summary>
    public sealed partial class TerrainGenerator
    {
        public const int LegacyVersion = 0,
            ExpandedVersion = 1,
            JungleVersion = 2;
        public const int CaveVersion = 3,
            CurrentVersion = CaveVersion;

        public static bool SupportsVersion(int version) =>
            version >= LegacyVersion && version <= CurrentVersion;

        readonly ContentRegistry content;
        readonly WorldSettings settings;
        readonly float offset;
        readonly TerrainProfile profile;
        readonly ExpandedCaves expandedCaves;
        readonly ushort stone,
            bedrock,
            water,
            lava,
            sand,
            snow,
            deepStone;
        Vector2Int lastKey;
        Column lastColumn;
        readonly int grassInverse;
        readonly ushort[] naturalVariants;
        readonly uint[] variantChances;
        static readonly List<Canopy> EmptyCanopies = new List<Canopy>(0);
        readonly List<OreVeins> veins = new List<OreVeins>();
        readonly Dictionary<Vector2Int, Column> columns = new Dictionary<Vector2Int, Column>();
        const int DryTreeRegionSize = 24,
            DryTreeReach = 4;
        readonly Dictionary<Vector2Int, Vector3Int[]> dryTrees =
            new Dictionary<Vector2Int, Vector3Int[]>();
        static readonly Vector3Int[] DryTreeDirections =
        {
            Vector3Int.right,
            new Vector3Int(0, 0, 1),
            Vector3Int.left,
            new Vector3Int(0, 0, -1),
        };

        // Offsets from the first log, before rotation. All logs share a face with the trunk.
        static readonly Vector3Int[][] DryTreeShapes =
        {
            // Broken snag with a low branch.
            new Vector3Int[]
            {
                new(0, 0, 0),
                new(0, 1, 0),
                new(0, 2, 0),
                new(0, 3, 0),
                new(1, 1, 0),
                new(1, 2, 0),
            },
            // Tall fork with uneven arms.
            new Vector3Int[]
            {
                new(0, 0, 0),
                new(0, 1, 0),
                new(0, 2, 0),
                new(0, 3, 0),
                new(0, 4, 0),
                new(0, 5, 0),
                new(-1, 2, 0),
                new(-1, 3, 0),
                new(-1, 4, 0),
                new(1, 3, 0),
                new(1, 3, 1),
                new(1, 4, 1),
            },
            // Leaning trunk with a side branch.
            new Vector3Int[]
            {
                new(0, 0, 0),
                new(0, 1, 0),
                new(1, 1, 0),
                new(1, 2, 0),
                new(2, 2, 0),
                new(2, 3, 0),
                new(3, 3, 0),
                new(3, 4, 0),
                new(2, 3, 1),
                new(2, 4, 1),
            },
            // Fallen trunk and its snapped branches.
            new Vector3Int[]
            {
                new(0, 0, 0),
                new(1, 0, 0),
                new(2, 0, 0),
                new(3, 0, 0),
                new(4, 0, 0),
                new(0, 1, 0),
                new(2, 0, 1),
                new(2, 1, 1),
                new(3, 0, -1),
            },
        };

        sealed class Column
        {
            public int Height,
                TreeHeight,
                Crown,
                Thickness,
                TreeTop,
                DeepStoneTop,
                DryLogs;
            public float Climate;
            public BiomeDefinition Biome;
            public ushort Surface,
                Subsurface,
                Trunk,
                Leaves;
            public bool CavesReady,
                TropicalTree;
            public ExpandedCaves.Column Caves;
            public List<Canopy> Canopies;
            public bool RuinChecked;
            public RuinSite Ruin;
            public int RuinIndex;
        }

        struct Canopy
        {
            public Column Root;
            public int X,
                Z;
        }

        public TerrainGenerator(ContentRegistry content, int seed, int? version = null)
        {
            Version = version ?? content.Settings.TerrainVersion;
            this.content = content = content.ForTerrain(Version);
            settings = content.Settings;
            offset = (seed & 65535) * .37f;
            Seed = seed;
            stone = content.BlockId(settings.stone);
            bedrock = content.BlockId(settings.bedrock);
            water = content.BlockId(settings.water);
            if (Version >= ExpandedVersion)
            {
                profile = settings.expandedTerrain;
                lava = content.BlockId("lava");
                sand = content.BlockId("sand");
                snow = content.BlockId("snow");
                deepStone = content.BlockId(profile.deepStone);
                expandedCaves = new ExpandedCaves(
                    this,
                    profile.caveRegionSize,
                    settings.seaLevel,
                    settings.caveEntrances,
                    profile.caveVariety
                );
            }
            foreach (var ore in settings.ores)
                if (ore.veinMax > 0)
                    veins.Add(new OreVeins(this, ore, content.BlockId(ore.block)));
            naturalVariants = new ushort[content.Blocks.Count];
            variantChances = new uint[content.Blocks.Count];
            foreach (var b in content.Blocks.Values)
                if (!string.IsNullOrEmpty(b.naturalVariant))
                {
                    int id = content.BlockId(b.id);
                    naturalVariants[id] = content.BlockId(b.naturalVariant);
                    variantChances[id] = (uint)Mathf.RoundToInt(b.naturalVariantChance * 10000);
                }
            LoadRuinTiles();
            InitializeDragonDungeon();
            int area = settings.chunkSize * settings.chunkSize;
            for (int n = 1; n < area; n++)
                if (n * 73 % area == 1)
                {
                    grassInverse = n;
                    break;
                }
        }

        public int Seed { get; }
        public bool IsOneBlock { get; set; }
        public int OneBlockMined { get; set; }
        public int Version { get; }

        public ushort NaturalLeaf(ushort block, int x, int y, int z)
        {
            uint chance = variantChances[block];
            if (chance == 0)
                return block;
            return Hash(x + y * 31 + 7193, z - y * 17 + 4139) % 10000 < chance
                ? naturalVariants[block]
                : block;
        }

        public float Noise(float x, float z, float scale, float salt = 0) =>
            Mathf.PerlinNoise(x * scale + offset + salt, z * scale + offset * .71f + salt);

        public BiomeDefinition Biome(int x, int z) => GetColumn(x, z).Biome;

        internal BiomeDefinition ClimateBiome(int x, int z) => BiomeForClimate(Climate(x, z));

        BiomeDefinition BiomeForClimate(float climate)
        {
            var biome = content.Biomes[0];
            foreach (var candidate in content.Biomes)
            {
                if (climate < candidate.minClimate)
                    break;
                biome = candidate;
            }
            return biome;
        }

        int JunglePondHeight(int x, int z, int height, float climate, BiomeDefinition biome)
        {
            const int spacing = 48;
            int rx = Mathf.FloorToInt(x / (float)spacing),
                rz = Mathf.FloorToInt(z / (float)spacing);
            uint patch = Hash(rx + 10357, rz - 23291);
            int dx = x - rx * spacing - 17 - (int)(patch % 14),
                dz = z - rz * spacing - 17 - (int)((patch >> 9) % 14);
            float radius = 10 + ((patch >> 18) % 4);
            float distanceSquared = dx * dx + dz * dz;
            if (distanceSquared >= radius * radius * 1.44f)
                return height;

            // Taper the bank into the next biome, so the pond cannot cut a vertical seam.
            int next = System.Array.IndexOf(content.Biomes, biome) + 1;
            float upper = next < content.Biomes.Length ? content.Biomes[next].minClimate : 1f;
            float interior = Mathf.SmoothStep(
                0,
                1,
                Mathf.InverseLerp(0, .025f, Mathf.Min(climate - biome.minClimate, upper - climate))
            );
            float depression =
                (
                    1
                    - Mathf.SmoothStep(
                        0,
                        1,
                        Mathf.InverseLerp(.48f, 1.2f, Mathf.Sqrt(distanceSquared) / radius)
                    )
                ) * interior;
            return Mathf.Min(
                height,
                Mathf.RoundToInt(Mathf.Lerp(height, settings.seaLevel - 4, depression))
            );
        }

        public float Climate(int x, int z) => Noise(x, z, settings.climateScale, 831);

        ushort GrassBlock(int x, int z, Column column, bool allowWildCrop = true)
        {
            var biome = column.Biome;
            if (profile != null && column.Surface != content.BlockId(biome.surface))
                return 0;
            if (
                allowWildCrop
                && column.Height > settings.seaLevel
                && biome.wildCropPatchChance > 0
                && WildCropPatch(x, z, biome.wildCropPatchChance)
                && !IsCave(x, column.Height, z, column.Height)
            )
                return content.BlockId(biome.wildCrop);
            if (column.Height > settings.seaLevel && biome.flowers.Length > 0)
            {
                uint flowers = Hash(x + 8219, z - 1217);
                if (
                    flowers % 10000 < biome.flowerChance * 10000
                    && !IsCave(x, column.Height, z, column.Height)
                )
                    return content.BlockId(
                        biome.flowers[(flowers >> 16) % (uint)biome.flowers.Length]
                    );
            }
            if (
                allowWildCrop
                && column.Height > settings.seaLevel
                && biome.secondaryWildCropPatchChance > 0
                && WildCropPatch(x, z, biome.secondaryWildCropPatchChance, 19477)
                && !IsCave(x, column.Height, z, column.Height)
            )
                return content.BlockId(biome.secondaryWildCrop);
            if (
                !content.Grass.enabled
                || column.Height <= settings.seaLevel
                || IsCave(x, column.Height, z, column.Height)
            )
                return 0;
            bool allowed = false;
            foreach (string surface in content.Grass.surfaces)
                if (surface == biome.surface)
                {
                    allowed = true;
                    break;
                }
            if (!allowed)
                return 0;
            int size = settings.chunkSize,
                area = size * size,
                cx = Mathf.FloorToInt(x / (float)size),
                cz = Mathf.FloorToInt(z / (float)size);
            int cell = (x - cx * size) + (z - cz * size) * size;
            int start = (int)(Hash(cx + 981, cz - 567) % (uint)area);
            int rank = ((cell - start + area) * grassInverse) % area;
            if (rank >= content.Grass.maxClumpsPerChunk)
                return 0;
            float climate = column.Climate,
                density = content.Biomes[0].grassDensity,
                blend = content.Grass.biomeBlend;
            for (int i = 1; i < content.Biomes.Length; i++)
            {
                var next = content.Biomes[i];
                if (climate < next.minClimate - blend)
                    break;
                if (climate <= next.minClimate + blend)
                {
                    density = Mathf.Lerp(
                        density,
                        next.grassDensity,
                        Mathf.SmoothStep(
                            0,
                            1,
                            Mathf.InverseLerp(
                                next.minClimate - blend,
                                next.minClimate + blend,
                                climate
                            )
                        )
                    );
                    break;
                }
                density = next.grassDensity;
            }
            uint hash = Hash(x + 4919, z - 811);
            if ((hash & 1023) / 1023f >= density)
                return 0;
            return content.BlockId(
                biome.grassBlocks[(hash >> 16) % (uint)biome.grassBlocks.Length]
            );
        }

        bool WildCropPatch(int x, int z, float chance, int salt = 0)
        {
            // A seed-stable center per region, with an uneven fringe and gaps between patches.
            const int size = 12;
            int regionX = Mathf.FloorToInt(x / (float)size),
                regionZ = Mathf.FloorToInt(z / (float)size);
            uint patch = Hash(regionX + 28741 + salt, regionZ - 39157 - salt);
            if ((patch & 1023) >= chance * 1024)
                return false;
            int dx = Mathf.Abs(x - regionX * size - 3 - (int)((patch >> 10) % 6));
            int dz = Mathf.Abs(z - regionZ * size - 3 - (int)((patch >> 18) % 6));
            int distance = dx + dz;
            return distance <= 1
                || distance == 2 && Hash(x + 619 + salt, z - 12713 - salt) % 4 == 0;
        }

        public int Height(int x, int z) => GetColumn(x, z).Height;

        int ComputeHeight(int x, int z, float climate)
        {
            // Blended heights prevent cliffs at biome borders; the surface still follows its biome.
            var a = content.Biomes[0];
            var b = a;
            float t = 0;
            for (int i = 1; i < content.Biomes.Length; i++)
            {
                b = content.Biomes[i];
                if (climate <= b.minClimate)
                {
                    t = Mathf.InverseLerp(a.minClimate, b.minClimate, climate);
                    break;
                }
                a = b;
            }
            float baseHeight = Mathf.Lerp(a.baseHeight, b.baseHeight, t);
            float amplitude = Mathf.Lerp(a.amplitude, b.amplitude, t);
            float n =
                Noise(x, z, settings.terrainScale) * .75f
                + Noise(x, z, settings.terrainScale * 2, 71) * .25f;
            float localHeight = baseHeight + (n - .5f) * amplitude * 2;
            if (profile == null)
                return Mathf.Clamp(Mathf.RoundToInt(localHeight), 5, settings.worldHeight - 10);
            return ExpandedHeight(x, z, localHeight + settings.seaLevel - 21);
        }

        int ExpandedHeight(int x, int z, float localHeight)
        {
            float sea = settings.seaLevel;
            float upland = Mathf.SmoothStep(
                0,
                1,
                Mathf.InverseLerp(.54f, .81f, Noise(x, z, profile.mountainScale, 2171))
            );
            float ridge = 1 - Mathf.Abs(2 * Noise(x, z, profile.mountainScale * 3.4f, 1931) - 1);
            float hills = (Noise(x, z, .0083f, 2239) - .5f) * 14;
            float relief = upland * profile.mountainRelief * (.30f + .70f * ridge * ridge);
            float land = Mathf.Max(sea + 3, localHeight + hills) + relief;

            // Distorted contours meet the same water plane across chunks.
            float wx = (Noise(x, z, .0036f, 2437) - .5f) * 76;
            float wz = (Noise(x, z, .0036f, 2647) - .5f) * 76;
            float channel = Mathf.Abs(Noise(x + wx, z + wz, profile.riverScale, 2861) - .5f);
            float width = profile.riverWidth * Mathf.Lerp(.73f, 1.25f, Noise(x, z, .008f, 3019));
            float shore = Mathf.SmoothStep(
                0,
                1,
                Mathf.InverseLerp(width * .22f, width * 1.28f, channel)
            );
            float valley = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(width, width * 5.1f, channel));
            float bed = sea - 5 + Noise(x, z, .037f, 3191) * 2.8f;
            float river = Mathf.Lerp(bed, sea + 1, shore) + (land - (sea + 1)) * valley;
            float basin = Mathf.SmoothStep(
                0,
                1,
                Mathf.InverseLerp(
                    profile.lakeThreshold - .055f,
                    profile.lakeThreshold + .065f,
                    Noise(x, z, .0066f, 3373)
                )
            );
            float lake = Mathf.Lerp(sea - 7, land, basin);
            return Mathf.Clamp(
                Mathf.RoundToInt(Mathf.Min(land, Mathf.Min(river, lake))),
                4,
                settings.worldHeight - 10
            );
        }

        public uint Hash(int x, int z)
        {
            uint h = unchecked((uint)(x * 374761393 + z * 668265263 + Seed));
            h = (h ^ h >> 13) * 1274126177u;
            return h ^ h >> 16;
        }

        float Noise3D(float x, float y, float z, float salt)
        {
            float scale = settings.caveScale;
            return (
                    Noise(x, y, scale, salt)
                    + Noise(y, z, scale, salt + 93)
                    + Noise(z, x, scale, salt + 217)
                ) / 3;
        }

        public bool IsCave(int x, int y, int z, int surface)
        {
            if (y <= 3)
                return false;
            if (expandedCaves != null)
            {
                var column = GetColumn(x, z);
                EnsureCaves(column, x, z);
                return column.Caves.Contains(y);
            }
            if (settings.caveEntrances && Entrance(x, y, z))
                return true;
            if (y >= surface - 4)
                return false;
            float a = Noise3D(x, y * 1.25f, z, 157);
            float b = Noise3D(x + 211, y * 1.1f, z - 149, 463);
            bool tunnel =
                Mathf.Abs(a - .5f) < settings.caveWidth
                && Mathf.Abs(b - .5f) < settings.caveWidth * .65f;
            bool chamber = Noise3D(x * .55f, y * .7f, z * .55f, 733) > settings.cavernThreshold;
            return tunnel || chamber;
        }

        void EnsureCaves(Column column, int x, int z)
        {
            if (column.CavesReady)
                return;
            column.Caves = expandedCaves.Project(x, z, column.Height);
            column.CavesReady = true;
        }

        internal bool IsOreHost(Vector3Int cell)
        {
            int surface = Height(cell.x, cell.z);
            return cell.y < surface - 5 && !IsCave(cell.x, cell.y, cell.z, surface);
        }

        internal bool IsDryCave(Vector3Int cell)
        {
            if (!WorldBounds.Contains(cell) || cell.y <= 3)
                return false;
            var column = GetColumn(cell.x, cell.z);
            if (cell.y > column.Height)
                return false;
            if (expandedCaves == null)
                return IsCave(cell.x, cell.y, cell.z, column.Height);
            EnsureCaves(column, cell.x, cell.z);
            return column.Caves.Contains(cell.y)
                && !column.Caves.IsWet(cell.y)
                && !column.Caves.IsLava(cell.y)
                && !IsLavaPocket(column, cell.x, cell.y, cell.z);
        }

        bool IsLavaPocket(Column column, int x, int y, int z) =>
            y <= 27
            && !column.Caves.Contains(y - 1)
            && Hash(x + y * 31 + 5987, z - y * 17 - 4411) % 1000 < 3;

        bool Entrance(int x, int y, int z)
        {
            int cellX = Mathf.FloorToInt(x / 32f),
                cellZ = Mathf.FloorToInt(z / 32f);
            for (int neighbor = -1; neighbor <= 0; neighbor++)
            {
                int cx = cellX + neighbor;
                uint hash = Hash(cx * 71, cellZ * 53);
                if (hash % 5 > 1)
                    continue;
                int rx = cx * 32 + 8 + (int)(hash % 12),
                    rz = cellZ * 32 + 8 + (int)((hash >> 8) % 12);
                int dx = x - rx,
                    dz = z - rz;
                if (dx < -2 || dx > 23 || Mathf.Abs(dz) > 2)
                    continue;
                int height = Height(rx, rz);
                if (height <= settings.seaLevel + 3)
                    continue;
                float cy = height - .3f - Mathf.Max(0, dx) * .46f;
                if ((dz * dz) / 4.5f + ((y - cy) * (y - cy)) / 4.1f < 1)
                    return true;
            }
            return false;
        }

        Column GetColumn(int x, int z)
        {
            var key = new Vector2Int(x, z);
            if (lastColumn != null && key == lastKey)
                return lastColumn;
            if (columns.TryGetValue(key, out var column))
            {
                lastKey = key;
                lastColumn = column;
                return column;
            }
            if (columns.Count >= 65536)
                columns.Clear();
            float climate = Climate(x, z);
            var biome = BiomeForClimate(climate);
            bool jungle = biome.id == "jungle";
            int height = ComputeHeight(x, z, climate);
            if (jungle)
                height = JunglePondHeight(x, z, height, climate, biome);
            height = DragonMountainHeight(x, z, height);
            ushort surface = content.BlockId(biome.surface),
                subsurface = content.BlockId(biome.subsurface);
            if (profile != null)
            {
                if (height <= (jungle ? settings.seaLevel : settings.seaLevel + 1))
                    surface = subsurface = sand;
                else
                {
                    float roughness = (Noise(x, z, .048f, 3527) - .5f) * 12;
                    if (height + roughness >= profile.snowLine)
                    {
                        surface = snow;
                        subsurface = stone;
                    }
                    else if (height + roughness > profile.snowLine - 22)
                        surface = subsurface = stone;
                }
            }
            column = new Column
            {
                Height = height,
                Biome = biome,
                Climate = climate,
                Surface = surface,
                Subsurface = subsurface,
                DeepStoneTop =
                    profile != null ? profile.deepStoneY + (int)(Hash(x, z) % 3) - 1 : -1,
            };
            if (
                WorldBounds.Contains(x, z)
                && surface == content.BlockId(biome.surface)
                && biome.treeChance > 0
                && height > settings.seaLevel + 1
                && Hash(x, z) % 10000 < biome.treeChance * 10000
            )
            {
                uint shape = Hash(x + 5183, z - 7217);
                bool birch = biome.birchChance > 0 && shape % 10000 < biome.birchChance * 10000;
                bool spruce = biome.trunk == "pine_log";
                column.Trunk = content.BlockId(birch ? "birch_log" : biome.trunk);
                column.Leaves = content.BlockId(birch ? "birch_leaves" : biome.leaves);
                column.TropicalTree = jungle;
                column.TreeHeight =
                    jungle
                        ? Mathf.Min(8 + (int)((shape >> 12) % 7), settings.worldHeight - height - 2)
                    : spruce
                        ? Mathf.Min(9 + (int)((shape >> 12) % 8), settings.worldHeight - height - 2)
                    : 5 + (birch ? (int)((shape >> 14) % 3) : 0);
                column.Thickness = (spruce || jungle) && (shape >> 24) % 4 == 0 ? 2 : 1;
                column.Crown =
                    jungle ? 3
                    : spruce ? column.Thickness + 1 + (int)((shape >> 20) % 2)
                    : 2;
            }
            columns.Add(key, column);
            lastKey = key;
            lastColumn = column;
            return column;
        }

        public ushort Sample(int x, int y, int z)
        {
            if (IsOneBlock)
                return x == 0 && y == 80 && z == 0
                    ? content.BlockId(OneBlockMode.Block(content, Seed, OneBlockMined))
                    : (ushort)0;
            if (!WorldBounds.Contains(x, z))
                return 0;
            if (y < 0)
                return bedrock;
            if (y >= settings.worldHeight)
                return 0;
            if (y > 0 && SampleDragonDungeon(x, y, z, out ushort dungeon))
                return dungeon;
            var column = GetColumn(x, z);
            int height = column.Height;
            if (y == 0)
                return bedrock;
            if (y <= height)
            {
                if (expandedCaves != null)
                {
                    EnsureCaves(column, x, z);
                    if (column.Caves.Contains(y))
                    {
                        if (column.Caves.IsWet(y))
                            return water;
                        if (column.Caves.IsLava(y))
                            return lava;
                        // Rare pockets sit on the floor of otherwise dry deep passages.
                        if (IsLavaPocket(column, x, y, z))
                            return lava;
                        return 0;
                    }
                }
                else if (IsCave(x, y, z, height))
                    return 0;
                if (y == height)
                    return TrySampleRuin(column, x, y, z, out ushort ground)
                        ? ground
                        : column.Surface;
                if (y > height - 4)
                    return column.Subsurface;
                if (y < height - 5)
                {
                    foreach (var vein in veins)
                        if (vein.Contains(x, y, z))
                            return vein.Block;
                    foreach (var ore in settings.ores)
                        if (
                            ore.veinMax == 0
                            && y >= ore.minY
                            && y <= ore.maxY
                            && Hash(x + y * 31 + ore.maxY, z - y * 17) % 10000 < ore.chance * 10000
                        )
                            return content.BlockId(ore.block);
                }
                return y <= column.DeepStoneTop ? deepStone : stone;
            }
            if (y <= settings.seaLevel)
                return y == height + 1 ? AquaticAt(x, y, z, column) : water;
            if (y <= height + RuinClearance && TrySampleRuin(column, x, y, z, out ushort ruin))
                return ruin;
            if (column.Canopies == null)
            {
                BuildCanopies(column, x, z);
                column.DryLogs = DryLogsAt(column, x, z);
            }
            int levelAboveGround = y - height - 1;
            if (levelAboveGround < 32 && (column.DryLogs & (1 << levelAboveGround)) != 0)
                return content.BlockId(column.Biome.trunk);
            if (y <= column.TreeTop)
            {
                ushort leaves = 0;
                foreach (var canopy in column.Canopies)
                {
                    var tree = canopy.Root;
                    int level = y - tree.Height;
                    int dx = Mathf.Abs(canopy.X),
                        dz = Mathf.Abs(canopy.Z);
                    bool thick = tree.Thickness == 2;
                    if (
                        level >= 1
                        && level <= tree.TreeHeight
                        && (
                            dx + dz == 0
                            || thick && canopy.X >= 0 && dx <= 1 && canopy.Z >= 0 && dz <= 1
                        )
                    )
                        return tree.Trunk;
                    if (leaves != 0 || level < 3 || level > tree.TreeHeight + 1)
                        continue;
                    if (tree.TropicalTree)
                    {
                        int belowTip = tree.TreeHeight - level;
                        int canopyRadius = belowTip == 0 || belowTip == 1 ? 3 : 2;
                        if (thick && canopy.X > 0)
                            dx--;
                        if (thick && canopy.Z > 0)
                            dz--;
                        if (
                            belowTip <= 3
                            && Mathf.Max(dx, dz) <= canopyRadius
                            && dx + dz <= canopyRadius + 1
                        )
                            leaves = tree.Leaves;
                        continue;
                    }
                    if (tree.Biome.trunk != "pine_log")
                    {
                        if (
                            level >= tree.TreeHeight - 2
                            && (level <= tree.TreeHeight || dx + dz <= 1)
                        )
                            leaves = tree.Leaves;
                        continue;
                    }
                    if (level < tree.TreeHeight / 3)
                        continue;
                    int down = tree.TreeHeight + 1 - level;
                    int radius = Mathf.Min(
                        tree.Crown,
                        down / 2 + (down % 3 == 0 && down > 0 ? 1 : 0)
                    );
                    if (thick && canopy.X > 0)
                        dx--;
                    if (thick && canopy.Z > 0)
                        dz--;
                    if (
                        Mathf.Max(dx, dz) <= radius
                        && dx + dz <= radius * 2 - (radius >= 2 ? 1 : 0)
                    )
                        leaves = tree.Leaves;
                }
                if (leaves != 0)
                    return NaturalLeaf(leaves, x, y, z);
            }
            return y == height + 1 ? GrassBlock(x, z, column) : (ushort)0;
        }

        int DryLogsAt(Column column, int x, int z)
        {
            if (column.Biome.dryTreeChance <= 0)
                return 0;
            var region = new Vector2Int(
                Mathf.FloorToInt(x / (float)DryTreeRegionSize),
                Mathf.FloorToInt(z / (float)DryTreeRegionSize)
            );
            if (!dryTrees.TryGetValue(region, out var logs))
            {
                logs = BuildDryTree(region);
                dryTrees.Add(region, logs);
            }
            if (logs == null)
                return 0;
            int mask = 0;
            foreach (var log in logs)
                if (log.x == x && log.z == z)
                    mask |= 1 << (log.y - column.Height - 1);
            return mask;
        }

        Vector3Int[] BuildDryTree(Vector2Int region)
        {
            uint shape = Hash(region.x + 8171, region.y - 4231);
            int span = DryTreeRegionSize - 2 * DryTreeReach;
            int x = region.x * DryTreeRegionSize + DryTreeReach + (int)(shape % span);
            int z = region.y * DryTreeRegionSize + DryTreeReach + (int)((shape >> 8) % span);
            if (!WorldBounds.Contains(x, z))
                return null;
            var root = GetColumn(x, z);
            uint chance = Hash(region.x - 9347, region.y + 6217);
            if (
                chance % 10000 >= root.Biome.dryTreeChance * 10000
                || root.Height <= settings.seaLevel + 1
            )
                return null;

            var offsets = DryTreeShapes[(shape >> 16) % DryTreeShapes.Length];
            int facing = (int)((shape >> 24) % DryTreeDirections.Length);
            Vector3Int forward = DryTreeDirections[facing],
                side = DryTreeDirections[(facing + 1) % DryTreeDirections.Length];
            var origin = new Vector3Int(x, root.Height + 1, z);
            var ground = content.BlockId(root.Biome.surface);
            var logs = new Vector3Int[offsets.Length];
            for (int i = 0; i < offsets.Length; i++)
            {
                var offset = offsets[i];
                var log = origin + forward * offset.x + side * offset.z + Vector3Int.up * offset.y;
                if (!WorldBounds.Contains(log) || log.y >= settings.worldHeight)
                    return null;
                var column = GetColumn(log.x, log.z);
                if (
                    column.Biome != root.Biome
                    || column.Surface != ground
                    || column.Height < root.Height - 1
                    || column.Height >= log.y
                )
                    return null;
                if (
                    offset.y == 0
                    && (
                        column.Height != root.Height
                        || IsCave(log.x, column.Height, log.z, column.Height)
                    )
                )
                    return null;
                logs[i] = log;
            }
            return logs;
        }

        void BuildCanopies(Column column, int x, int z)
        {
            List<Canopy> canopies = null;
            // Standard crowns need a 5 by 5 scan. Broad spruces can reach farther from the trunk.
            int reach =
                column.Climate >= .70f ? 5
                : Version >= JungleVersion && column.Climate >= .46f && column.Climate <= .64f ? 4
                : 2;
            for (int dx = -reach; dx <= reach; dx++)
            for (int dz = -reach; dz <= reach; dz++)
            {
                var other = GetColumn(x - dx, z - dz);
                int width = other.Crown + other.Thickness - 1;
                if (other.Trunk == 0 || Mathf.Abs(dx) > width || Mathf.Abs(dz) > width)
                    continue;
                if (RuinAt(other, x - dx, z - dz) != null)
                    continue;
                if (Version >= CaveVersion && IsCave(x - dx, other.Height, z - dz, other.Height))
                    continue;
                (canopies ??= new List<Canopy>()).Add(
                    new Canopy
                    {
                        Root = other,
                        X = dx,
                        Z = dz,
                    }
                );
                column.TreeTop = Mathf.Max(column.TreeTop, other.Height + other.TreeHeight + 1);
            }
            column.Canopies = canopies ?? EmptyCanopies;
        }
    }
}
