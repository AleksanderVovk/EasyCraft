using System;
using UnityEngine;

namespace EasyCraft.Editor
{
    public static class AppleLeavesChecks
    {
        static void Check(bool ok, string message)
        {
            if (!ok)
                throw new Exception("Apple leaf check: " + message);
        }

        public static void Run()
        {
            var c = ContentRegistry.Load();
            var a = new TerrainGenerator(c, c.Settings.seed);
            var b = new TerrainGenerator(c, c.Settings.seed);
            ushort oak = c.BlockId("oak_leaves"),
                pine = c.BlockId("pine_leaves"),
                apple = c.BlockId("oak_apple_leaves");
            int variants = 0;
            for (int i = 0; i < 10000; i++)
            {
                int x = i % 200 - 100,
                    z = i / 200 - 25,
                    y = 26 + i % 5;
                ushort value = a.NaturalLeaf(oak, x, y, z);
                Check(value == b.NaturalLeaf(oak, x, y, z), "stable coordinates and seed");
                if (value == apple)
                    variants++;
                Check(a.NaturalLeaf(pine, x, y, z) == pine, "pine has no apples");
            }
            Check(variants > 500 && variants < 1100, "rare distribution: " + variants);
            int generated = 0;
            for (int z = -64; z <= 64 && generated < 8; z++)
            for (int x = -64; x <= 64 && generated < 8; x++)
            {
                int h = a.Height(x, z);
                for (int y = h + 3; y <= h + 6; y++)
                    if (a.Sample(x, y, z) == apple)
                    {
                        Check(b.Sample(x, y, z) == apple, "actual terrain stable");
                        generated++;
                    }
            }
            Check(generated >= 8, "actual tree generation contains apple foliage");
            var loot = FarmingService.Loot(c.Blocks["oak_apple_leaves"], c.Farming, 0, 0);
            Check(
                loot.Count == 1 && loot[0].item == "apple" && loot[0].count == 1,
                "exactly one apple per harvest"
            );
            Check(c.Blocks["oak_apple_leaves"].decayingLeaves, "joins leaf decay system");
            Check(c.Blocks["oak_apple_leaves"].MiningSpeed(null) > 0, "harvestable by hand");
            var atlas = AtlasBuilder.Build(c.Atlas);
            try
            {
                var rect = AtlasBuilder.UV(c.Atlas, 75);
                int red = 0,
                    green = 0;
                for (int y = 0; y < 8; y++)
                for (int x = 0; x < 8; x++)
                {
                    var p = atlas.GetPixel(
                        Mathf.RoundToInt(rect.x * atlas.width) + x,
                        Mathf.RoundToInt(rect.y * atlas.height) + y
                    );
                    if (p.a < .5f)
                        continue;
                    if (p.r > p.g * 1.5f)
                        red++;
                    if (p.g > p.r * 1.15f)
                        green++;
                }
                Check(red >= 8 && green >= 30, "red apples visible on green 8x8 leaf texture");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(atlas);
            }
            Debug.Log(
                "APPLE_LEAVES_PASS: "
                    + variants
                    + "/10000 rare variants, deterministic oak-only terrain generation, red pixel texture, hand harvest, one apple, decay integration."
            );
        }
    }
}
