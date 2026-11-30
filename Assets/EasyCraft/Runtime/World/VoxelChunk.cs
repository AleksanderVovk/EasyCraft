using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace EasyCraft
{
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider))]
    public sealed partial class VoxelChunk : MonoBehaviour
    {
        public Vector2Int Coordinate { get; private set; }
        internal int TopY { get; private set; }
        internal int LavaCells => LavaSeeds.Count;
        internal readonly HashSet<Vector3Int> LavaSeeds = new HashSet<Vector3Int>();
        public readonly HashSet<Vector3Int> LeafCells = new HashSet<Vector3Int>();
        public readonly HashSet<Vector3Int> FluidSeeds = new HashSet<Vector3Int>();
        VoxelWorld world;
        ushort[] blocks;
        Mesh renderMesh,
            collisionMesh;
        readonly List<(int First, int End, Vector3Int Cell)> fenceHits =
            new List<(int, int, Vector3Int)>();
        Mesh waterMesh;
        GameObject waterObject;
        int Size => world.Content.Settings.chunkSize;
        static readonly Vector3Int[] Directions =
        {
            Vector3Int.right,
            Vector3Int.left,
            Vector3Int.up,
            Vector3Int.down,
            new Vector3Int(0, 0, 1),
            new Vector3Int(0, 0, -1),
        };

        // Counterclockwise from outside, Unity's visible winding.
        internal static readonly Vector3[][] Faces =
        {
            new[]
            {
                new Vector3(1, 0, 1),
                new Vector3(1, 0, 0),
                new Vector3(1, 1, 0),
                new Vector3(1, 1, 1),
            },
            new[]
            {
                new Vector3(0, 0, 0),
                new Vector3(0, 0, 1),
                new Vector3(0, 1, 1),
                new Vector3(0, 1, 0),
            },
            new[]
            {
                new Vector3(0, 1, 1),
                new Vector3(1, 1, 1),
                new Vector3(1, 1, 0),
                new Vector3(0, 1, 0),
            },
            new[]
            {
                new Vector3(0, 0, 0),
                new Vector3(1, 0, 0),
                new Vector3(1, 0, 1),
                new Vector3(0, 0, 1),
            },
            new[]
            {
                new Vector3(0, 0, 1),
                new Vector3(1, 0, 1),
                new Vector3(1, 1, 1),
                new Vector3(0, 1, 1),
            },
            new[]
            {
                new Vector3(1, 0, 0),
                new Vector3(0, 0, 0),
                new Vector3(0, 1, 0),
                new Vector3(1, 1, 0),
            },
        };

        int Index(int x, int y, int z) => x + Size * (z + Size * y);

        public ushort Get(int x, int y, int z) => blocks[Index(x, y, z)];

        public void Set(int x, int y, int z, ushort id)
        {
            int index = Index(x, y, z);
            ushort before = blocks[index];
            if (before == id)
                return;
            blocks[index] = id;
            if (id != 0 && y > TopY)
                TopY = y;
            bool was = before != 0 && world.Content.Block(before).decayingLeaves,
                isLeaf = id != 0 && world.Content.Block(id).decayingLeaves;
            var cell = new Vector3Int(Coordinate.x * Size + x, y, Coordinate.y * Size + z);
            if (was != isLeaf)
            {
                if (isLeaf)
                    LeafCells.Add(cell);
                else
                    LeafCells.Remove(cell);
            }
            var block = world.Content.Block(id);
            if (block.aquatic)
                AquaticCells.Add(cell);
            else
                AquaticCells.Remove(cell);
            bool wasLava = world.Content.Block(before).lava;
            if (wasLava != block.lava)
            {
                if (block.lava)
                    LavaSeeds.Add(cell);
                else
                    LavaSeeds.Remove(cell);
            }
            int water = block.waterLevel;
            if (water >= 0 || world.HasEdit(cell))
                FluidSeeds.Add(cell);
            else
                FluidSeeds.Remove(cell);
        }

        public void Initialize(VoxelWorld world, Vector2Int coordinate)
        {
            this.world = world;
            Coordinate = coordinate;
            transform.position = new Vector3(coordinate.x * Size, 0, coordinate.y * Size);
            blocks = new ushort[Size * Size * world.Content.Settings.worldHeight];
            for (int z = 0; z < Size; z++)
            for (int x = 0; x < Size; x++)
            for (int y = 0; y < world.Content.Settings.worldHeight; y++)
            {
                var cell = new Vector3Int(coordinate.x * Size + x, y, coordinate.y * Size + z);
                ushort id = world.Sample(cell, out bool edited);
                blocks[Index(x, y, z)] = id;
                if (edited)
                    FluidSeeds.Add(cell);
                if (id == 0)
                    continue;
                if (y > TopY)
                    TopY = y;
                var block = world.Content.Block(id);
                if (block.aquatic)
                    AquaticCells.Add(cell);
                if (block.decayingLeaves)
                    LeafCells.Add(cell);
                if (block.lava)
                    LavaSeeds.Add(cell);
                if (block.waterLevel > 0)
                    FluidSeeds.Add(cell);
            }
            GetComponent<MeshRenderer>().sharedMaterial = world.BlockMaterial;
        }

        public void Rebuild()
        {
            fenceHits.Clear();
            bool hasCampfire = false;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            List<int> glassTriangles = null;
            var uv = new List<Vector2>();
            var colors = new List<Color>();
            var blockCenters = new List<Vector4>();
            var collisionVertices = new List<Vector3>();
            var collisionTriangles = new List<int>();
            for (int y = 0; y <= TopY; y++)
            for (int z = 0; z < Size; z++)
            for (int x = 0; x < Size; x++)
            {
                ushort id = Get(x, y, z);
                if (id == 0)
                    continue;
                var block = world.Content.Block(id);
                var p = new Vector3Int(x, y, z);
                if (block.vegetation || FluidService.IsFluid(block))
                    continue; // Plants and liquids use separate batched meshes.
                if (block.IsFishTrap)
                {
                    AddFishTrap(p, block);
                    continue;
                }
                if (block.IsFence)
                {
                    AddFence(p, block);
                    continue;
                }
                if (block.IsDecor)
                {
                    AddDecor(p, block);
                    continue;
                }
                for (int f = 0; f < 6; f++)
                {
                    var n = p + Directions[f];
                    ushort adjacent =
                        n.x >= 0
                        && n.x < Size
                        && n.z >= 0
                        && n.z < Size
                        && n.y >= 0
                        && n.y < world.Content.Settings.worldHeight
                            ? Get(n.x, n.y, n.z)
                            : world.Sample(
                                n + new Vector3Int(Coordinate.x * Size, 0, Coordinate.y * Size)
                            );
                    var neighbor = world.Content.Block(adjacent);
                    bool visible =
                        block.partial || !neighbor.opaque && (adjacent != id || block.opaque);
                    bool collider =
                        block.solid && (block.partial || !neighbor.solid || neighbor.partial);
                    if (!visible && !collider)
                        continue;
                    if (visible)
                    {
                        int start = vertices.Count;
                        foreach (var corner in Faces[f])
                        {
                            var min = block.partial ? block.shapeMin : Vector3.zero;
                            var max = block.partial ? block.shapeMax : Vector3.one;
                            vertices.Add(p + min + Vector3.Scale(corner, max - min));
                            // World-space anchors remain valid even if Unity batches the render geometry.
                            blockCenters.Add(
                                new Vector4(
                                    Coordinate.x * Size + x + .5f,
                                    y + .5f,
                                    Coordinate.y * Size + z + .5f,
                                    1
                                )
                            );
                        }
                        AddQuad(
                            block.transparent ? (glassTriangles ??= new List<int>()) : triangles,
                            start
                        );
                        Rect r = AtlasBuilder.UV(world.Content.Atlas, block.Tile(f));
                        // Half-texel inset prevents adjacent tiles from bleeding at oblique angles.
                        float ix = .5f / world.AtlasTexture.width,
                            iy = .5f / world.AtlasTexture.height;
                        uv.Add(new Vector2(r.xMin + ix, r.yMin + iy));
                        uv.Add(new Vector2(r.xMax - ix, r.yMin + iy));
                        uv.Add(new Vector2(r.xMax - ix, r.yMax - iy));
                        uv.Add(new Vector2(r.xMin + ix, r.yMax - iy));
                        if (block.furniture == "bed" && f == 2 && block.facing != 0)
                        {
                            int offset = uv.Count - 4;
                            var q = new[]
                            {
                                uv[offset],
                                uv[offset + 1],
                                uv[offset + 2],
                                uv[offset + 3],
                            };
                            for (int i = 0; i < 4; i++)
                                uv[offset + i] = q[(i + 4 - block.facing) % 4];
                        }
                        float light =
                            f == 2 ? 1
                            : f == 3 ? .48f
                            : f < 2 ? .78f
                            : .88f;
                        int surface = world.Generator.Height(
                            Coordinate.x * Size + x,
                            Coordinate.y * Size + z
                        );
                        light *= Mathf.Lerp(
                            .48f,
                            1,
                            Mathf.InverseLerp(surface - 14, surface - 2, y)
                        );
                        for (int i = 0; i < 4; i++)
                            colors.Add(new Color(light, light, light, 1));
                    }
                    if (collider)
                    {
                        int start = collisionVertices.Count;
                        foreach (var corner in Faces[f])
                            collisionVertices.Add(
                                p
                                    + (
                                        block.partial
                                            ? block.shapeMin
                                                + Vector3.Scale(
                                                    corner,
                                                    block.shapeMax - block.shapeMin
                                                )
                                            : corner
                                    )
                            );
                        AddQuad(collisionTriangles, start);
                    }
                }
            }
            GetComponent<MeshCollider>().sharedMesh = null;
            bool hadGlass = renderMesh && renderMesh.subMeshCount > 1;
            Release(renderMesh);
            Release(collisionMesh);
            renderMesh = new Mesh { name = "Chunk render", indexFormat = IndexFormat.UInt32 };
            bool hasGlass = glassTriangles != null;
            renderMesh.subMeshCount = hasGlass ? 2 : 1;
            renderMesh.SetVertices(vertices);
            renderMesh.SetTriangles(triangles, 0);
            if (hasGlass)
                renderMesh.SetTriangles(glassTriangles, 1);
            if (hasGlass != hadGlass)
                GetComponent<MeshRenderer>().sharedMaterials = hasGlass
                    ? new[] { world.BlockMaterial, world.GlassMaterial }
                    : new[] { world.BlockMaterial };
            renderMesh.SetUVs(0, uv);
            renderMesh.SetColors(colors);
            renderMesh.RecalculateNormals();
            renderMesh.RecalculateBounds();
            renderMesh.SetUVs(1, blockCenters);
            var visualBounds = renderMesh.bounds;
            visualBounds.Expand(new Vector3(.5f, hasCampfire ? 1.6f : .5f, .5f));
            renderMesh.bounds = visualBounds;
            GetComponent<MeshFilter>().sharedMesh = renderMesh;
            collisionMesh = new Mesh { name = "Chunk physics", indexFormat = IndexFormat.UInt32 };
            collisionMesh.SetVertices(collisionVertices);
            collisionMesh.SetTriangles(collisionTriangles, 0);
            collisionMesh.RecalculateBounds();
            GetComponent<MeshCollider>().sharedMesh = collisionMesh;
            RebuildWater();

            void AddFishTrap(Vector3Int p, BlockDefinition block)
            {
                var cell = p + new Vector3Int(Coordinate.x * Size, 0, Coordinate.y * Size);
                var center = (Vector3)cell + Vector3.one * .5f;
                float brightness = Mathf.Lerp(
                    .48f,
                    1,
                    Mathf.InverseLerp(
                        world.Generator.Height(cell.x, cell.z) - 14,
                        world.Generator.Height(cell.x, cell.z) - 2,
                        cell.y
                    )
                );
                foreach (var face in FishTrapShape.Visual(block))
                {
                    int start = vertices.Count;
                    vertices.Add(p + face.A);
                    vertices.Add(p + face.B);
                    vertices.Add(p + face.C);
                    vertices.Add(p + face.D);
                    AddQuad(triangles, start);
                    var rect = AtlasBuilder.UV(world.Content.Atlas, face.Tile);
                    float ix = .5f / world.AtlasTexture.width,
                        iy = .5f / world.AtlasTexture.height;
                    uv.Add(new Vector2(rect.xMin + ix, rect.yMin + iy));
                    uv.Add(new Vector2(rect.xMax - ix, rect.yMin + iy));
                    uv.Add(new Vector2(rect.xMax - ix, rect.yMax - iy));
                    uv.Add(new Vector2(rect.xMin + ix, rect.yMax - iy));
                    float light =
                        brightness
                        * (
                            face.Side == 2 ? 1
                            : face.Side == 3 ? .5f
                            : .82f
                        );
                    for (int i = 0; i < 4; i++)
                    {
                        colors.Add(new Color(light, light, light, 1));
                        blockCenters.Add(new Vector4(center.x, center.y, center.z, 1));
                    }
                }
                for (int f = 0; f < 6; f++)
                {
                    int start = collisionVertices.Count;
                    foreach (var corner in Faces[f])
                        collisionVertices.Add(
                            (Vector3)p
                                + block.shapeMin
                                + Vector3.Scale(corner, block.shapeMax - block.shapeMin)
                        );
                    AddQuad(collisionTriangles, start);
                }
            }

            void AddDecor(Vector3Int p, BlockDefinition block)
            {
                var cell = p + new Vector3Int(Coordinate.x * Size, 0, Coordinate.y * Size);
                Vector3 center = (Vector3)cell + Vector3.one * .5f;
                int surface = world.Generator.Height(cell.x, cell.z);
                float brightness = Mathf.Lerp(
                    .48f,
                    1,
                    Mathf.InverseLerp(surface - 14, surface - 2, cell.y)
                );
                bool rug = block.decor == "rug";
                foreach (var part in DecorShape.Parts(block))
                {
                    Rect r = DecorShape.Uv(
                        block,
                        part.Tile,
                        world.Content.Atlas,
                        world.AtlasTexture.width,
                        world.AtlasTexture.height
                    );
                    var min = part.Bounds.min;
                    var size = part.Bounds.size;
                    for (int f = rug ? 2 : 0; f < (rug ? 3 : 6); f++)
                    {
                        int start = vertices.Count,
                            solid = collisionVertices.Count;
                        float light =
                            brightness
                            * (
                                f == 2 ? 1
                                : f == 3 ? .48f
                                : f < 2 ? .78f
                                : .88f
                            );
                        for (int i = 0; i < 4; i++)
                        {
                            var vertex = (Vector3)p + min + Vector3.Scale(Faces[f][i], size);
                            vertices.Add(vertex);
                            collisionVertices.Add(vertex);
                            colors.Add(new Color(light, light, light, 1));
                            blockCenters.Add(new Vector4(center.x, center.y, center.z, 1));
                            int j = rug ? (i + 4 - block.facing) % 4 : i;
                            uv.Add(
                                new Vector2(
                                    j == 0 || j == 3 ? r.xMin : r.xMax,
                                    j < 2 ? r.yMin : r.yMax
                                )
                            );
                        }
                        AddQuad(triangles, start);
                        AddQuad(collisionTriangles, solid);
                    }
                }
                if (block.decor == "campfire")
                {
                    hasCampfire = true;
                    FlameVisual.AppendCampfire(
                        world,
                        cell,
                        p,
                        block.decorTile,
                        vertices,
                        triangles,
                        uv,
                        colors,
                        blockCenters
                    );
                }
            }

            void AddFence(Vector3Int p, BlockDefinition block)
            {
                var cell = p + new Vector3Int(Coordinate.x * Size, 0, Coordinate.y * Size);
                int mask = FenceShape.Resolve(world, cell, block);
                int surface = world.Generator.Height(cell.x, cell.z);
                float brightness = Mathf.Lerp(
                    .48f,
                    1,
                    Mathf.InverseLerp(surface - 14, surface - 2, cell.y)
                );
                Vector3 center = (Vector3)cell + Vector3.one * .5f;
                foreach (var face in FenceShape.Visual(mask))
                {
                    int start = vertices.Count;
                    vertices.Add(p + face.A);
                    vertices.Add(p + face.B);
                    vertices.Add(p + face.C);
                    if (!face.Triangle)
                        vertices.Add(p + face.D);
                    if (face.Triangle)
                    {
                        triangles.Add(start);
                        triangles.Add(start + 1);
                        triangles.Add(start + 2);
                    }
                    else
                        AddQuad(triangles, start);
                    Rect r = AtlasBuilder.UV(world.Content.Atlas, block.Tile(face.Side));
                    float ix = .5f / world.AtlasTexture.width,
                        iy = .5f / world.AtlasTexture.height;
                    uv.Add(new Vector2(r.xMin + ix, r.yMin + iy));
                    uv.Add(new Vector2(r.xMax - ix, r.yMin + iy));
                    uv.Add(new Vector2(face.Triangle ? r.center.x : r.xMax - ix, r.yMax - iy));
                    if (!face.Triangle)
                        uv.Add(new Vector2(r.xMin + ix, r.yMax - iy));
                    float light =
                        brightness
                        * (
                            face.Side == 2 ? 1
                            : face.Side == 3 ? .48f
                            : face.Side < 2 ? .78f
                            : .88f
                        );
                    for (int i = start; i < vertices.Count; i++)
                    {
                        blockCenters.Add(new Vector4(center.x, center.y, center.z, 1));
                        colors.Add(new Color(light, light, light, 1));
                    }
                }
                int first = collisionTriangles.Count / 3;
                foreach (var box in FenceShape.Collision(mask))
                foreach (var face in Faces)
                {
                    int start = collisionVertices.Count;
                    foreach (var corner in face)
                        collisionVertices.Add(
                            (Vector3)p + box.min + Vector3.Scale(corner, box.size)
                        );
                    AddQuad(collisionTriangles, start);
                }
                fenceHits.Add((first, collisionTriangles.Count / 3, cell));
            }
        }

        public Vector3Int HitCell(RaycastHit hit)
        {
            // Tall fence geometry can be hit above the cell that owns it.
            int left = 0,
                right = fenceHits.Count - 1;
            while (left <= right)
            {
                int middle = (left + right) / 2;
                var range = fenceHits[middle];
                if (hit.triangleIndex < range.First)
                    right = middle - 1;
                else if (hit.triangleIndex >= range.End)
                    left = middle + 1;
                else
                    return range.Cell;
            }
            return Vector3Int.FloorToInt(hit.point - hit.normal * .01f);
        }

        public void RebuildWater()
        {
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            var waterTriangles = new List<int>();
            var glow = LavaCells > 0 ? new List<Vector4>() : null;
            for (int y = 1; y <= TopY; y++)
            for (int z = 0; z < Size; z++)
            for (int x = 0; x < Size; x++)
            {
                var b = world.Content.Block(Get(x, y, z));
                if (!FluidService.IsFluid(b))
                    continue;
                var p = new Vector3Int(x, y, z);
                var cell = p + new Vector3Int(Coordinate.x * Size, 0, Coordinate.y * Size);
                float height = FluidService.Height(world, cell, b);
                for (int f = 0; f < 6; f++)
                {
                    var n = p + Directions[f];
                    var adjacent = world.Content.Block(
                        n.x >= 0
                        && n.x < Size
                        && n.z >= 0
                        && n.z < Size
                        && n.y >= 0
                        && n.y < world.Content.Settings.worldHeight
                            ? Get(n.x, n.y, n.z)
                            : world.Sample(
                                n + new Vector3Int(Coordinate.x * Size, 0, Coordinate.y * Size)
                            )
                    );
                    bool adjacentFluid = FluidService.IsFluid(adjacent);
                    float adjacentHeight = adjacentFluid
                        ? FluidService.Height(world, cell + Directions[f], adjacent)
                        : 0;
                    bool side =
                        adjacentFluid && (f < 2 || f >= 4) && height > adjacentHeight + .001f;
                    if (!side && (adjacentFluid || adjacent.opaque))
                        continue;
                    var min = b.shapeMin;
                    var max = b.shapeMax;
                    max.y = height;
                    if (side)
                        min.y = adjacentHeight;
                    int start = vertices.Count;
                    foreach (var corner in Faces[f])
                        vertices.Add(p + min + Vector3.Scale(corner, max - min));
                    AddQuad(b.lava ? triangles : waterTriangles, start);
                    var r = AtlasBuilder.UV(world.Content.Atlas, b.Tile(f));
                    float ix = .5f / world.AtlasTexture.width,
                        iy = .5f / world.AtlasTexture.height;
                    uv.Add(new Vector2(r.xMin + ix, r.yMin + iy));
                    uv.Add(new Vector2(r.xMax - ix, r.yMin + iy));
                    uv.Add(new Vector2(r.xMax - ix, r.yMax - iy));
                    uv.Add(new Vector2(r.xMin + ix, r.yMax - iy));
                    float light =
                        f == 2 ? 1
                        : f == 3 ? .55f
                        : .83f;
                    float depth = 0;
                    if (!b.lava)
                    {
                        int samples = 1;
                        for (; samples < 12 && cell.y - samples >= 1; samples++)
                            if (
                                !FluidService.IsWater(
                                    world.Content.Block(Get(x, cell.y - samples, z))
                                )
                            )
                                break;
                        depth = Mathf.Clamp01((samples - 1) / 11f);
                    }
                    for (int i = 0; i < 4; i++)
                    {
                        colors.Add(
                            b.lava
                                ? new Color(light, light, light, 1)
                                : new Color(light, depth, 0, 1)
                        );
                        glow?.Add(b.lava ? new Vector4(cell.x, cell.y, cell.z, -1) : Vector4.zero);
                    }
                }
            }
            if (waterMesh)
            {
                Release(waterMesh);
                waterMesh = null;
            }
            if (vertices.Count == 0)
            {
                if (waterObject)
                    waterObject.SetActive(false);
                RebuildAquatic();
                return;
            }
            if (!waterObject)
            {
                waterObject = new GameObject(
                    "Chunk Water",
                    typeof(MeshFilter),
                    typeof(MeshRenderer)
                );
                waterObject.transform.SetParent(transform, false);
                waterObject.GetComponent<MeshRenderer>().sharedMaterials = new[]
                {
                    world.BlockMaterial,
                    world.WaterMaterial,
                };
                waterObject.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            waterObject.SetActive(true);
            waterMesh = new Mesh { name = "Chunk water", indexFormat = IndexFormat.UInt32 };
            waterMesh.subMeshCount = 2;
            waterMesh.SetVertices(vertices);
            waterMesh.SetTriangles(triangles, 0);
            waterMesh.SetTriangles(waterTriangles, 1);
            waterMesh.SetUVs(0, uv);
            if (glow != null)
                waterMesh.SetUVs(1, glow);
            waterMesh.SetColors(colors);
            waterMesh.RecalculateNormals();
            waterMesh.RecalculateBounds();
            waterObject.GetComponent<MeshFilter>().sharedMesh = waterMesh;
            RebuildAquatic();
        }

        static void AddQuad(List<int> list, int i)
        {
            list.Add(i);
            list.Add(i + 1);
            list.Add(i + 2);
            list.Add(i);
            list.Add(i + 2);
            list.Add(i + 3);
        }

        static void Release(Mesh mesh)
        {
            if (!mesh)
                return;
            if (Application.isPlaying)
                Destroy(mesh);
            else
                DestroyImmediate(mesh);
        }

        void OnDestroy()
        {
            Release(renderMesh);
            Release(collisionMesh);
            Release(waterMesh);
            Release(aquaticMesh);
        }
    }
}
