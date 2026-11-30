using System;
using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace EasyCraft.Editor
{
    public static class CaveGenerationChecks
    {
        const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;

        static void Check(bool pass, string message)
        {
            if (!pass)
                throw new Exception("Cave generation: " + message);
        }

        [MenuItem("EasyCraft/Check Cave Generation")]
        public static void Run()
        {
            var content = ContentRegistry.Load();
            ulong[] legacy =
            {
                15703122377007520518UL,
                12004170187423061192UL,
                4201127543875234554UL,
            };
            for (int version = 0; version <= 2; version++)
            {
                var old = new TerrainGenerator(content, 1729, version);
                ulong hash = 14695981039346656037UL;
                for (int z = -64; z <= 64; z += 8)
                for (int x = -64; x <= 64; x += 8)
                for (int y = 0; y < (version == 0 ? 64 : 160); y += 3)
                    hash = unchecked((hash ^ old.Sample(x, y, z)) * 1099511628211UL);
                Check(hash == legacy[version], "old world version " + version + " changed");
            }
            var first = new TerrainGenerator(content, 1729, 3);
            var reverse = new TerrainGenerator(content, 1729, 3);
            for (int z = 64; z >= -64; z -= 8)
            for (int x = 64; x >= -64; x -= 8)
            for (int y = 159; y >= 0; y -= 3)
                reverse.Sample(x, y, z);
            var timer = System.Diagnostics.Stopwatch.StartNew();
            int compared = 0;
            for (int z = -64; z <= 64; z += 8)
            for (int x = -64; x <= 64; x += 8)
            {
                Check(first.Sample(x, 0, z) == content.BlockId("bedrock"), "bedrock preserved");
                for (int y = 0; y < 160; y += 3)
                {
                    Check(
                        first.Sample(x, y, z) == reverse.Sample(x, y, z),
                        "chunk order changed terrain"
                    );
                    compared++;
                }
            }
            long milliseconds = timer.ElapsedMilliseconds;
            var caves = typeof(TerrainGenerator).GetField("expandedCaves", Private).GetValue(first);
            var region = caves.GetType().GetMethod("Region", Private);
            int canyons = 0,
                shafts = 0,
                openColumns = 0;
            Vector3Int example = default;
            for (int z = -7; z <= 7; z++)
            for (int x = -7; x <= 7; x++)
            {
                foreach (
                    var feature in (IEnumerable)
                        region.Invoke(caves, new object[] { new Vector2Int(x, z) })
                )
                {
                    var type = feature.GetType();
                    object Read(string name) => type.GetField(name, Private).GetValue(feature);
                    var a = (Vector3)Read("From");
                    var b = (Vector3)Read("To");
                    if ((bool)Read("Canyon"))
                    {
                        canyons++;
                        int sx = Mathf.RoundToInt((a.x + b.x) * .5f),
                            sz = Mathf.RoundToInt((a.z + b.z) * .5f);
                        int surface = first.Height(sx, sz);
                        if (surface > 72 && first.Sample(sx, surface, sz) == 0)
                        {
                            openColumns++;
                            if (example == default)
                                example = new Vector3Int(sx, surface, sz);
                        }
                    }
                    if (
                        (float)Read("RoomDepth") == 0
                        && Mathf.Abs(a.x - b.x) < .01f
                        && Mathf.Abs(a.z - b.z) < .01f
                        && Mathf.Abs(a.y - b.y) > 15
                    )
                        shafts++;
                }
            }
            Check(canyons >= 8 && openColumns > 0, "no open canyons");
            Check(shafts > 0, "no vertical cave connections");
            Check(first.Sample(WorldBounds.Max, 10, 0) == 0, "world bounds");
            var worldName = "cave-generation-section.png";
            var texture = new Texture2D(384, 160, TextureFormat.RGB24, false);
            var colors = new Color[384 * 160];
            for (int x = 0; x < 384; x++)
            for (int y = 0; y < 160; y++)
            {
                var block = content.Block(first.Sample(example.x - 192 + x, y, example.z));
                colors[y * 384 + x] =
                    block.id == "air" ? new Color(.1f, .13f, .18f)
                    : block.lava ? new Color(1, .3f, .05f)
                    : block.waterLevel >= 0 ? new Color(.15f, .4f, .8f)
                    : new Color(.55f, .48f, .38f);
            }
            texture.SetPixels(colors);
            texture.Apply();
            System.IO.File.WriteAllBytes(
                System.IO.Path.Combine(System.IO.Path.GetTempPath(), worldName),
                texture.EncodeToPNG()
            );
            UnityEngine.Object.DestroyImmediate(texture);
            WebContentPreparation.Prepare();
            Debug.Log(
                $"CAVES_PASS old versions unchanged, {compared} deterministic voxels in {milliseconds} ms; {canyons / 8} canyon sites, {openColumns} open sections, {shafts} shafts; example {example}."
            );
        }
    }
}
