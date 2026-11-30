using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace EasyCraft
{
    public sealed class VoxelWorld : MonoBehaviour
    {
        public ContentRegistry Content { get; private set; }
        public TerrainGenerator Generator { get; private set; }
        public Texture2D AtlasTexture { get; private set; }
        public Material BlockMaterial { get; private set; }
        Material glassMaterial,
            waterMaterial,
            aquaticMaterial;
        internal Material WaterMaterial
        {
            get
            {
                if (waterMaterial)
                    return waterMaterial;
                var a = Content.Fluids.appearance;
                ColorUtility.TryParseHtmlString(a.shallowColor, out var shallow);
                ColorUtility.TryParseHtmlString(a.deepColor, out var deep);
                ColorUtility.TryParseHtmlString(a.skyColor, out var sky);
                shallow.a = a.shallowOpacity;
                deep.a = a.deepOpacity;
                waterMaterial = new Material(Resources.Load<Shader>("Water"));
                waterMaterial.SetColor("_Shallow", shallow);
                waterMaterial.SetColor("_Deep", deep);
                waterMaterial.SetColor("_Sky", sky);
                return waterMaterial;
            }
        }
        internal Material AquaticMaterial =>
            aquaticMaterial ? aquaticMaterial : aquaticMaterial = CreateAquaticMaterial();

        Material CreateAquaticMaterial()
        {
            var m = new Material(Resources.Load<Shader>("AquaticPlants"))
            {
                mainTexture = AtlasTexture,
            };
            m.SetFloat("_Distance", Content.Fluids.aquaticPlants.distance);
            return m;
        }

        internal Material GlassMaterial =>
            glassMaterial
                ? glassMaterial
                : glassMaterial = CreateTransparentMaterial(BlockMaterial);

        internal static Material CreateTransparentMaterial(Material source)
        {
            var material = new Material(source)
            {
                renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent,
            };
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0);
            material.SetFloat("_Cutoff", .01f);
            return material;
        }

        Mesh flameMesh;
        internal Mesh FlameMesh => flameMesh ? flameMesh : flameMesh = FlameVisual.Build(this);
        public Transform Follow;
        public int LoadedChunks => chunks.Count;
        public event Action<Vector3Int, string> BlockChanged;
        public event Action<Vector3Int, ushort, ushort> BlockReplaced;
        public event Action<VoxelChunk> ChunkLoaded;
        public event Action<Vector2Int> ChunkUnloaded;
        internal bool RemovingDecor;
        public IEnumerable<VoxelChunk> Loaded => chunks.Values;

        public bool TryGetChunk(Vector2Int key, out VoxelChunk chunk) =>
            chunks.TryGetValue(key, out chunk);

        readonly Dictionary<Vector2Int, VoxelChunk> chunks =
            new Dictionary<Vector2Int, VoxelChunk>();
        readonly Dictionary<Vector3Int, ushort> edits = new Dictionary<Vector3Int, ushort>();
        readonly HashSet<Vector2Int> dirty = new HashSet<Vector2Int>();
        readonly HashSet<Vector2Int> fluidDirty = new HashSet<Vector2Int>();
        readonly Queue<Vector2Int> pending = new Queue<Vector2Int>();
        Vector2Int lastCenter = new Vector2Int(int.MinValue, int.MinValue);
        public IEnumerable<KeyValuePair<Vector3Int, ushort>> Edits => edits;

        public bool HasEdit(Vector3Int cell) => edits.ContainsKey(cell);

        public void Initialize(
            ContentRegistry content,
            int seed,
            int? generationVersion = null,
            bool oneBlock = false,
            int mined = 0
        )
        {
            content = content.ForTerrain(generationVersion ?? content.Settings.TerrainVersion);
            Content = content;
            Generator = new TerrainGenerator(content, seed, generationVersion);
            Generator.IsOneBlock = oneBlock;
            Generator.OneBlockMined = mined;
            WorldBounds.CreateWalls(transform, content.Settings.worldHeight);
            string atlasPath = Path.Combine(content.Root, "atlas_8x8.png");
            if (content.Root.StartsWith("resources://", StringComparison.Ordinal))
            {
                var packed = Resources.Load<Texture2D>(content.Root.Substring(12) + "/atlas_8x8");
                AtlasTexture = packed ? Instantiate(packed) : AtlasBuilder.Build(content.Atlas);
            }
            else if (File.Exists(atlasPath))
            {
                AtlasTexture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (
                    !AtlasTexture.LoadImage(File.ReadAllBytes(atlasPath))
                    || AtlasTexture.width != content.Atlas.columns * 8
                    || AtlasTexture.height != content.Atlas.rows * 8
                )
                    throw new InvalidDataException(
                        GameText.Get(
                            "Размер atlas_8x8.png не соответствует сетке atlas.json. Пересоберите атлас."
                        )
                    );
                AtlasTexture.filterMode = FilterMode.Point;
                AtlasTexture.wrapMode = TextureWrapMode.Clamp;
            }
            else
                AtlasTexture = AtlasBuilder.Build(content.Atlas);
            var shader = Resources.Load<Shader>("VoxelAtlas");
            if (!shader)
                throw new InvalidOperationException("EasyCraft/VoxelAtlas shader missing");
            BlockMaterial = new Material(shader) { mainTexture = AtlasTexture };
        }

        public Vector2Int ChunkAt(Vector3 p) =>
            new Vector2Int(
                Mathf.FloorToInt(p.x / Content.Settings.chunkSize),
                Mathf.FloorToInt(p.z / Content.Settings.chunkSize)
            );

        public ushort Sample(Vector3Int p) => Sample(p, out _);

        internal ushort Sample(Vector3Int p, out bool edited)
        {
            ushort id = SampleRaw(p, out edited);
            var block = Content.Block(id);
            if (
                block.aquatic
                && (
                    !Content.Fluids.aquaticPlants.enabled
                    || !Content.Block(SampleRaw(p + Vector3Int.down, out _)).solid
                    || !FluidService.IsWater(Content.Block(SampleRaw(p + Vector3Int.up, out _)))
                )
            )
                return Content.BlockId(Content.Settings.water);
            if (
                !edited
                && block.cropStage >= 0
                && !FarmingService.IsSoil(Content.Block(SampleRaw(p + Vector3Int.down, out _)).id)
            )
                return 0;
            if (
                block.vegetation
                && block.cropStage < 0
                && (
                    (!Content.Grass.enabled && !block.flower)
                    || !Content.Block(Sample(p + Vector3Int.down)).solid
                )
            )
                return 0;
            return id;
        }

        internal ushort SampleRaw(Vector3Int p, out bool edited)
        {
            edited = false;
            if (!WorldBounds.Contains(p))
                return 0;
            edited = edits.TryGetValue(p, out var id);
            return edited ? id : Generator.Sample(p.x, p.y, p.z);
        }

        public bool IsLoaded(Vector3 p) => chunks.ContainsKey(ChunkAt(p));

        public bool SetNetworkBlock(Vector3Int p, string id)
        {
            if (!WorldBounds.Contains(p))
                return false;
            if (IsLoaded(p))
                return SetBlock(p, id);
            if (p.y <= 0 || p.y >= Content.Settings.worldHeight || !Content.HasBlock(id))
                return false;
            ushort before = edits.TryGetValue(p, out var value)
                ? value
                : Generator.Sample(p.x, p.y, p.z);
            if (before == Content.BlockId(id))
                return false;
            if (Content.Blocks[id].vegetation && !Content.Block(Sample(p + Vector3Int.down)).solid)
                return false;
            RestoreEdit(p, id);
            MarkGeometryDirty(p, Content.Block(before), Content.Blocks[id]);
            BlockChanged?.Invoke(p, id);
            BlockReplaced?.Invoke(p, before, Content.BlockId(id));
            FurnitureRules.AfterChange(this, p, Content.Block(before), Content.Blocks[id]);
            DecorRules.AfterChange(this, p, Content.Block(before), Content.Blocks[id]);
            return true;
        }

        public void RestoreEdit(Vector3Int p, string id)
        {
            if (Content.HasBlock(id))
                edits[p] = Content.BlockId(id);
        }

        public void EnsureChunk(Vector2Int key)
        {
            if (!WorldBounds.Chunk(key, Content.Settings.chunkSize))
                return;
            if (chunks.ContainsKey(key))
                return;
            var chunk = new GameObject($"Chunk {key.x}, {key.y}").AddComponent<VoxelChunk>();
            chunk.transform.SetParent(transform);
            chunk.Initialize(this, key);
            chunks.Add(key, chunk);
            chunk.Rebuild();
            ChunkLoaded?.Invoke(chunk);
        }

        public bool SetBlock(Vector3Int p, string id)
        {
            if (!WorldBounds.Contains(p))
                return false;
            if (p.y <= 0 || p.y >= Content.Settings.worldHeight || !Content.HasBlock(id))
                return false;
            if (
                Content.Blocks[id].vegetation
                && (
                    (
                        Content.Blocks[id].cropStage < 0
                        && !Content.Blocks[id].flower
                        && !Content.Grass.enabled
                    ) || !Content.Block(Sample(p + Vector3Int.down)).solid
                )
            )
                return false;
            var key = ChunkAt(p);
            if (!chunks.TryGetValue(key, out var chunk))
                return false;
            ushort value = Content.BlockId(id);
            ushort previous = edits.TryGetValue(p, out var old)
                ? old
                : Generator.Sample(p.x, p.y, p.z);
            if (previous == value)
                return false;
            if (Generator.Sample(p.x, p.y, p.z) == value)
                edits.Remove(p);
            else
                edits[p] = value;
            int size = Content.Settings.chunkSize;
            int x = p.x - key.x * size,
                z = p.z - key.y * size;
            chunk.Set(x, p.y, z, value);
            MarkGeometryDirty(p, Content.Block(previous), Content.Block(value));
            BlockChanged?.Invoke(p, id);
            BlockReplaced?.Invoke(p, previous, value);
            FurnitureRules.AfterChange(this, p, Content.Block(previous), Content.Block(value));
            DecorRules.AfterChange(this, p, Content.Block(previous), Content.Block(value));
            if (!Content.Block(value).solid && p.y + 1 < Content.Settings.worldHeight)
            {
                var above = p + Vector3Int.up;
                var supported = Content.Block(SampleRaw(above, out _));
                if (supported.vegetation)
                    SetBlock(above, "air");
                else if (supported.aquatic)
                    SetBlock(above, Content.Settings.water);
            }
            else if (
                FarmingService.IsSoil(id)
                && !FarmingService.IsSoil(Content.Block(previous).id)
                && p.y + 1 < Content.Settings.worldHeight
            )
            {
                var above = p + Vector3Int.up;
                ushort raw = SampleRaw(above, out bool editedAbove);
                if (
                    !editedAbove
                    && Content.Block(raw).cropStage >= 0
                    && chunk.Get(x, above.y, z) == 0
                )
                {
                    chunk.Set(x, above.y, z, raw);
                    BlockReplaced?.Invoke(above, 0, raw);
                }
            }
            return true;
        }

        void MarkGeometryDirty(Vector3Int cell, BlockDefinition before, BlockDefinition after)
        {
            bool beforeFluid = FluidService.IsFluid(before),
                afterFluid = FluidService.IsFluid(after);
            bool onlyFluid =
                (beforeFluid || afterFluid)
                && (beforeFluid || before.id == "air" || before.vegetation)
                && (afterFluid || after.id == "air" || after.vegetation);
            var targets = onlyFluid ? fluidDirty : dirty;
            var key = ChunkAt(cell);
            int size = Content.Settings.chunkSize;
            int x = cell.x - key.x * size,
                z = cell.z - key.y * size;
            targets.Add(key);
            if (x == 0)
                targets.Add(key + Vector2Int.left);
            if (x == size - 1)
                targets.Add(key + Vector2Int.right);
            if (z == 0)
                targets.Add(key + Vector2Int.down);
            if (z == size - 1)
                targets.Add(key + Vector2Int.up);
        }

        void Update()
        {
            if (!Follow)
                return;
            var center = ChunkAt(Follow.position);
            if (center != lastCenter)
            {
                lastCenter = center;
                pending.Clear();
                int radius = Content.Settings.viewDistance;
                for (int ring = 0; ring <= radius; ring++)
                for (int z = -ring; z <= ring; z++)
                for (int x = -ring; x <= ring; x++)
                    if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) == ring)
                    {
                        var key = center + new Vector2Int(x, z);
                        if (!chunks.ContainsKey(key))
                            pending.Enqueue(key);
                    }
                var remove = new List<Vector2Int>();
                foreach (var pair in chunks)
                    if (
                        Mathf.Max(
                            Mathf.Abs(pair.Key.x - center.x),
                            Mathf.Abs(pair.Key.y - center.y)
                        )
                        > radius + 1
                    )
                        remove.Add(pair.Key);
                foreach (var key in remove)
                {
                    ChunkUnloaded?.Invoke(key);
                    Destroy(chunks[key].gameObject);
                    chunks.Remove(key);
                }
            }
            if (pending.Count > 0)
                EnsureChunk(pending.Dequeue());
        }

        /// <summary>Short voxel DDA for plants. No per-plant collider or scene object is required.</summary>
        public bool RaycastVegetation(
            Ray ray,
            float maxDistance,
            out Vector3Int position,
            out Vector3Int normal
        )
        {
            Vector3 origin = ray.origin,
                direction = ray.direction.normalized;
            var cell = Vector3Int.FloorToInt(origin);
            int sx = direction.x >= 0 ? 1 : -1,
                sy = direction.y >= 0 ? 1 : -1,
                sz = direction.z >= 0 ? 1 : -1;
            float dx =
                Mathf.Abs(direction.x) < .00001f
                    ? float.PositiveInfinity
                    : Mathf.Abs(1 / direction.x);
            float dy =
                Mathf.Abs(direction.y) < .00001f
                    ? float.PositiveInfinity
                    : Mathf.Abs(1 / direction.y);
            float dz =
                Mathf.Abs(direction.z) < .00001f
                    ? float.PositiveInfinity
                    : Mathf.Abs(1 / direction.z);
            float tx = float.IsInfinity(dx)
                ? dx
                : (sx > 0 ? cell.x + 1 - origin.x : origin.x - cell.x) * dx;
            float ty = float.IsInfinity(dy)
                ? dy
                : (sy > 0 ? cell.y + 1 - origin.y : origin.y - cell.y) * dy;
            float tz = float.IsInfinity(dz)
                ? dz
                : (sz > 0 ? cell.z + 1 - origin.z : origin.z - cell.z) * dz;
            normal = Vector3Int.up;
            position = cell;
            float distance = 0;
            for (int i = 0; i < 128 && distance <= maxDistance; i++)
            {
                var block = Content.Block(Sample(cell));
                if (block.vegetation || block.aquatic)
                {
                    position = cell;
                    return true;
                }
                if (block.solid && !block.partial)
                    return false;
                if (tx < ty && tx < tz)
                {
                    cell.x += sx;
                    distance = tx;
                    tx += dx;
                    normal = new Vector3Int(-sx, 0, 0);
                }
                else if (ty < tz)
                {
                    cell.y += sy;
                    distance = ty;
                    ty += dy;
                    normal = new Vector3Int(0, -sy, 0);
                }
                else
                {
                    cell.z += sz;
                    distance = tz;
                    tz += dz;
                    normal = new Vector3Int(0, 0, -sz);
                }
            }
            return false;
        }

        void LateUpdate()
        {
            foreach (var key in dirty)
                if (chunks.TryGetValue(key, out var chunk))
                    chunk.Rebuild();
            foreach (var key in fluidDirty)
                if (!dirty.Contains(key) && chunks.TryGetValue(key, out var chunk))
                    chunk.RebuildWater();
            fluidDirty.Clear();
            dirty.Clear();
        }

        internal bool TryStructureArrival(
            Vector3 from,
            bool camp,
            out Vector3 destination,
            out Vector2Int facing
        )
        {
            destination = default;
            if (!Generator.TryNearestStructure(from, camp, out var gate, out facing))
                return false;
            var approach = gate - facing * 3;
            for (int ring = 0; ring <= 9; ring++)
            for (int dz = -ring; dz <= ring; dz++)
            for (int dx = -ring; dx <= ring; dx++)
            {
                if (
                    Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != ring
                    || dx * facing.x + dz * facing.y > 3
                )
                    continue;
                int x = approach.x + dx,
                    z = approach.y + dz;
                if (TrySurfaceArrival(x, z, out destination))
                    return true;
            }
            return false;
        }

        internal bool TryBiomeArrival(Vector3 from, string biomeId, out Vector3 destination)
        {
            destination = default;
            var biome = Array.Find(Content.Biomes, b => b.id == biomeId);
            if (biome == null)
                return false;
            const int stride = 16;
            int startX = Mathf.Clamp(
                Mathf.FloorToInt(from.x),
                WorldBounds.Min,
                WorldBounds.Max - 1
            );
            int startZ = Mathf.Clamp(
                Mathf.FloorToInt(from.z),
                WorldBounds.Min,
                WorldBounds.Max - 1
            );
            for (int ring = 0; ring <= WorldBounds.Size / stride; ring++)
            {
                int reach = ring * stride;
                for (int offset = -reach; offset <= reach; offset += stride)
                {
                    if (
                        Site(startX + offset, startZ - reach, out destination)
                        || ring > 0 && Site(startX + offset, startZ + reach, out destination)
                    )
                        return true;
                }
                for (int offset = -reach + stride; offset < reach; offset += stride)
                {
                    if (
                        Site(startX - reach, startZ + offset, out destination)
                        || Site(startX + reach, startZ + offset, out destination)
                    )
                        return true;
                }
            }
            return false;

            bool Site(int x, int z, out Vector3 feet)
            {
                feet = default;
                if (!WorldBounds.Contains(x, z) || Generator.ClimateBiome(x, z) != biome)
                    return false;

                // A sampled column can be underwater or occupied by a trunk. Check nearby ground too.
                for (int dz = -4; dz <= 4; dz += 4)
                for (int dx = -4; dx <= 4; dx += 4)
                {
                    int px = x + dx,
                        pz = z + dz;
                    if (
                        Generator.ClimateBiome(px, pz) == biome
                        && TrySurfaceArrival(px, pz, out feet)
                    )
                        return true;
                }
                return false;
            }
        }

        bool TrySurfaceArrival(int x, int z, out Vector3 destination)
        {
            destination = default;
            if (!WorldBounds.Contains(x, z))
                return false;
            var floor = new Vector3Int(x, Generator.Height(x, z), z);
            var ground = Content.Block(Sample(floor));
            if (!ground.solid || ground.partial || ground.decayingLeaves)
                return false;
            var feet = floor + Vector3Int.up;
            if (
                FluidService.IsFluid(Content.Block(Sample(feet)))
                || FluidService.IsFluid(Content.Block(Sample(feet + Vector3Int.up)))
            )
                return false;
            var point = (Vector3)feet + new Vector3(.5f, .06f, .5f);
            if (!FurnitureRules.FitsPlayer(this, point))
                return false;
            var half = new Vector3(.28f, PlayerController.CollisionHeight * .5f, .28f);
            if (
                IsLoaded(point)
                && Physics.CheckBox(
                    point + Vector3.up * half.y,
                    half,
                    Quaternion.identity,
                    ~(1 << 31),
                    QueryTriggerInteraction.Ignore
                )
            )
                return false;
            destination = point;
            return true;
        }

        public Vector3 FindSpawn(int x = 0, int z = 0)
        {
            if (Generator.IsOneBlock)
                return new Vector3(.5f, 81.06f, .5f);
            if (Generator.Version >= TerrainGenerator.ExpandedVersion)
                return FindExpandedSpawn(x, z);
            for (int radius = 0; radius < 128; radius += 4)
            for (int dx = -radius; dx <= radius; dx += 4)
            {
                int px = x + dx,
                    pz = z + radius,
                    height = Generator.Height(px, pz);
                if (!WorldBounds.Contains(px, pz))
                    continue;
                if (height <= Content.Settings.seaLevel)
                    continue;
                int y = height + 1;
                if (
                    Content.Block(Sample(new Vector3Int(px, height, pz))).solid
                    && Sample(new Vector3Int(px, y, pz)) == 0
                    && Sample(new Vector3Int(px, y + 1, pz)) == 0
                    && Sample(new Vector3Int(px, y + 2, pz)) == 0
                )
                    return new Vector3(px + .5f, y + .2f, pz + .5f);
            }
            return new Vector3(x + .5f, Content.Settings.worldHeight + 2, z + .5f);
        }

        Vector3 FindExpandedSpawn(int x, int z)
        {
            for (int ring = 0; ring <= 64; ring++)
            for (int dz = -ring; dz <= ring; dz++)
            for (int dx = -ring; dx <= ring; dx++)
            {
                if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != ring)
                    continue;
                int px = x + dx * 3,
                    pz = z + dz * 3;
                if (!WorldBounds.Contains(px, pz))
                    continue;
                int y = Generator.Height(px, pz);
                if (
                    y <= Content.Settings.seaLevel
                    || Mathf.Abs(Generator.Height(px + 1, pz) - y) > 2
                    || Mathf.Abs(Generator.Height(px, pz + 1) - y) > 2
                )
                    continue;
                var floor = new Vector3Int(px, y, pz);
                if (!Content.Block(Sample(floor)).solid)
                    continue;
                Vector3 feet = (Vector3)floor + new Vector3(.5f, 1.06f, .5f);
                if (FurnitureRules.FitsPlayer(this, feet))
                    return feet;
            }
            return new Vector3(x + .5f, Content.Settings.worldHeight + 2, z + .5f);
        }

        void OnDestroy()
        {
            if (waterMaterial)
            {
                if (Application.isPlaying)
                    Destroy(waterMaterial);
                else
                    DestroyImmediate(waterMaterial);
            }
            if (aquaticMaterial)
            {
                if (Application.isPlaying)
                    Destroy(aquaticMaterial);
                else
                    DestroyImmediate(aquaticMaterial);
            }
            if (flameMesh)
            {
                if (Application.isPlaying)
                    Destroy(flameMesh);
                else
                    DestroyImmediate(flameMesh);
            }
            if (Application.isPlaying)
            {
                if (glassMaterial)
                    Destroy(glassMaterial);
                if (BlockMaterial)
                    Destroy(BlockMaterial);
                if (AtlasTexture)
                    Destroy(AtlasTexture);
            }
            else
            {
                if (glassMaterial)
                    DestroyImmediate(glassMaterial);
                if (BlockMaterial)
                    DestroyImmediate(BlockMaterial);
                if (AtlasTexture)
                    DestroyImmediate(AtlasTexture);
            }
        }
    }
}
