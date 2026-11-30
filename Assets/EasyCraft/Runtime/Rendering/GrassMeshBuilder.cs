using System.Collections.Generic;
using UnityEngine;

namespace EasyCraft
{
    public struct GrassStyle
    {
        public float Density,
            Height;
        public Color Base,
            Tip,
            Dry;
    }

    /// <summary>Logical plant blocks batched into two crossed cards per cell.</summary>
    public static class GrassMeshBuilder
    {
        static GrassStyle From(BiomeDefinition biome)
        {
            ColorUtility.TryParseHtmlString(biome.grassColor, out var root);
            ColorUtility.TryParseHtmlString(biome.grassTipColor, out var tip);
            ColorUtility.TryParseHtmlString(biome.grassDryColor, out var dry);
            return new GrassStyle
            {
                Density = biome.grassDensity,
                Height = biome.grassHeight,
                Base = root,
                Tip = tip,
                Dry = dry,
            };
        }

        public static GrassStyle Style(ContentRegistry content, float climate) =>
            Style(content, climate, null);

        static GrassStyle Style(ContentRegistry content, float climate, GrassStyle[] palette)
        {
            var biomes = content.Biomes;
            var selected = palette == null ? From(biomes[0]) : palette[0];
            float blend = content.Grass.biomeBlend;
            for (int i = 1; i < biomes.Length; i++)
            {
                float threshold = biomes[i].minClimate;
                if (climate < threshold - blend)
                    return selected;
                var next = palette == null ? From(biomes[i]) : palette[i];
                if (climate <= threshold + blend)
                {
                    float t = Mathf.SmoothStep(
                        0,
                        1,
                        Mathf.InverseLerp(threshold - blend, threshold + blend, climate)
                    );
                    return new GrassStyle
                    {
                        Density = Mathf.Lerp(selected.Density, next.Density, t),
                        Height = Mathf.Lerp(selected.Height, next.Height, t),
                        Base = Color.Lerp(selected.Base, next.Base, t),
                        Tip = Color.Lerp(selected.Tip, next.Tip, t),
                        Dry = Color.Lerp(selected.Dry, next.Dry, t),
                    };
                }
                selected = next;
            }
            return selected;
        }

        static float Unit(uint hash, int shift) => ((hash >> shift) & 1023) / 1023f;

        public static Mesh Build(
            VoxelWorld world,
            Vector2Int key,
            out int clumps,
            bool discardCpuData = true
        )
        {
            var settings = world.Content.Grass;
            int size = world.Content.Settings.chunkSize;
            var palette = new GrassStyle[world.Content.Biomes.Length];
            for (int i = 0; i < palette.Length; i++)
                palette[i] = From(world.Content.Biomes[i]);
            var vertices = new List<Vector3>(settings.maxClumpsPerChunk * 8);
            var uv = new List<Vector2>(settings.maxClumpsPerChunk * 8);
            var anchors = new List<Vector4>(settings.maxClumpsPerChunk * 8);
            var colors = new List<Color32>(settings.maxClumpsPerChunk * 8);
            var indices = new List<int>(settings.maxClumpsPerChunk * 12);
            clumps = 0;
            world.TryGetChunk(key, out var chunk);
            for (int z = 0; z < size; z++)
            for (int x = 0; x < size; x++)
            {
                int wx = key.x * size + x,
                    wz = key.y * size + z;
                uint hash = world.Generator.Hash(wx + 4919, wz - 811);
                var style = Style(world.Content, world.Generator.Climate(wx, wz), palette);
                int min = chunk ? 1 : world.Generator.Height(wx, wz) + 1,
                    max = chunk ? chunk.TopY + 1 : min + 1;
                for (int y = min; y < max; y++)
                {
                    ushort id = chunk
                        ? chunk.Get(x, y, z)
                        : world.Sample(new Vector3Int(wx, y, wz));
                    var block = world.Content.Block(id);
                    if (!block.vegetation || world.Sample(new Vector3Int(wx, y, wz)) == 0)
                        continue;
                    Vector3 root = new Vector3(x + .5f, y + .012f, z + .5f);
                    float patch = world.Generator.Noise(wx, wz, .075f, 51);
                    float tint = Mathf.Clamp01((patch - .3f) * 1.8f) * .65f;
                    Color bottom = Color.Lerp(style.Base, style.Dry, tint) * .67f;
                    bottom.a = 0; // Alpha stores normalized bend weight, not transparency.
                    Color top = Color.Lerp(style.Tip, style.Dry, tint * .6f);
                    top.a = 1;
                    float height = style.Height * block.grassHeightMultiplier;
                    float width = settings.width;
                    bool fullColor = block.cropStage >= 0 || block.flower;
                    if (fullColor)
                    {
                        bottom = new Color(.8f, .8f, .8f, 0);
                        top = new Color(1, 1, 1, 1);
                        height = block.grassHeightMultiplier;
                        width = .85f;
                    }
                    float angle = Mathf.PI * .25f;
                    Rect tile = AtlasBuilder.UV(world.Content.Atlas, block.sideTile);
                    float ix = .5f / world.AtlasTexture.width,
                        iy = .5f / world.AtlasTexture.height;
                    // Keep the fractional seed; the integer part selects full atlas color for flowers and crops.
                    var anchor = new Vector4(
                        root.x,
                        root.z,
                        root.y,
                        Unit(hash, 5) + (fullColor ? 2 : 0)
                    );
                    for (int plane = 0; plane < 2; plane++)
                    {
                        float a = angle + plane * Mathf.PI * .5f;
                        Vector3 right = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * width * .5f;
                        int start = vertices.Count;
                        vertices.Add(root - right);
                        vertices.Add(root + right);
                        vertices.Add(root + right + Vector3.up * height);
                        vertices.Add(root - right + Vector3.up * height);
                        uv.Add(new Vector2(tile.xMin + ix, tile.yMin + iy));
                        uv.Add(new Vector2(tile.xMax - ix, tile.yMin + iy));
                        uv.Add(new Vector2(tile.xMax - ix, tile.yMax - iy));
                        uv.Add(new Vector2(tile.xMin + ix, tile.yMax - iy));
                        colors.Add(bottom);
                        colors.Add(bottom);
                        colors.Add(top);
                        colors.Add(top);
                        for (int v = 0; v < 4; v++)
                            anchors.Add(anchor);
                        indices.Add(start);
                        indices.Add(start + 1);
                        indices.Add(start + 2);
                        indices.Add(start);
                        indices.Add(start + 2);
                        indices.Add(start + 3);
                    }
                    clumps++;
                }
            }
            var mesh = new Mesh
            {
                name = $"Grass {key.x},{key.y} ({clumps})",
                indexFormat =
                    vertices.Count > 65535
                        ? UnityEngine.Rendering.IndexFormat.UInt32
                        : UnityEngine.Rendering.IndexFormat.UInt16,
            };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetUVs(1, anchors);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);
            // Include shader bending/wind in bounds, including across chunk edges.
            mesh.RecalculateBounds();
            var bounds = mesh.bounds;
            bounds.Expand(3f);
            mesh.bounds = bounds;
            mesh.UploadMeshData(discardCpuData);
            return mesh;
        }

        public static Texture2D Texture()
        {
            string[] rows =
            {
                "..#.....",
                "..#..#..",
                "..#..#..",
                "#.#..#..",
                "#.#.##.#",
                "#.#.##.#",
                ".#####.#",
                "..#####.",
            };
            var pixels = new Color32[64];
            for (int y = 0; y < 8; y++)
            for (int x = 0; x < 8; x++)
                pixels[x + y * 8] =
                    rows[7 - y][x] == '#'
                        ? new Color32(
                            (byte)(225 + (x + y) % 3 * 15),
                            (byte)(225 + (x + y) % 3 * 15),
                            (byte)(225 + (x + y) % 3 * 15),
                            255
                        )
                        : new Color32(0, 0, 0, 0);
            var texture = new Texture2D(8, 8, TextureFormat.RGBA32, false)
            {
                name = "Grass 8x8",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }
    }
}
