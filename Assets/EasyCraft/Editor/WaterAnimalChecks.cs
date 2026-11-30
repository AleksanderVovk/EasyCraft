using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace EasyCraft.Editor
{
    public static class WaterAnimalChecks
    {
        static void Check(bool value, string message)
        {
            if (!value)
                throw new Exception("Water/animal check: " + message);
        }

        static void Set(EasyCraftGame g, string property, object value) =>
            typeof(EasyCraftGame)
                .GetField(
                    "<" + property + ">k__BackingField",
                    BindingFlags.NonPublic | BindingFlags.Instance
                )
                .SetValue(g, value);

        static void Settle(FluidService fluid, int ticks = 700)
        {
            for (int i = 0; i < ticks; i++)
            {
                fluid.Tick();
                Check(fluid.LastUpdates <= 128 && fluid.LastChanges <= 24, "fluid work budget");
            }
        }

        public static void Run() => RunChecks(true);

        public static void RunFluids() => RunChecks(false);

        static void RunChecks(bool includeCatalog)
        {
            var c = ContentRegistry.Load();
            var root = new GameObject("Water animals QA");
            try
            {
                var g = root.AddComponent<EasyCraftGame>();
                var w = new GameObject("QA World").AddComponent<VoxelWorld>();
                w.transform.SetParent(root.transform);
                w.Initialize(c, c.Settings.seed);
                Set(g, "World", w);
                w.EnsureChunk(Vector2Int.zero);
                int y = 50;
                for (int x = 0; x < 16; x++)
                for (int z = 0; z < 16; z++)
                {
                    w.SetNetworkBlock(new Vector3Int(x, y - 1, z), "stone");
                    for (int dy = 0; dy < 6; dy++)
                        w.SetNetworkBlock(
                            new Vector3Int(x, y + dy, z),
                            (x == 0 || x == 15 || z == 0 || z == 15) && dy < 3 ? "stone" : "air"
                        );
                }
                var fluid = root.AddComponent<FluidService>();
                Set(g, "Fluids", fluid);
                fluid.Initialize(g);
                var p = new Vector3Int(8, y, 8);
                var flush = typeof(VoxelWorld).GetMethod(
                    "LateUpdate",
                    BindingFlags.NonPublic | BindingFlags.Instance
                );
                flush.Invoke(w, null);
                w.TryGetChunk(Vector2Int.zero, out var terrain);
                var terrainMesh = terrain.GetComponent<MeshFilter>().sharedMesh;
                var physicsMesh = terrain.GetComponent<MeshCollider>().sharedMesh;
                Check(fluid.UseBucket(p, "water_bucket"), "place water source");
                Settle(fluid);
                flush.Invoke(w, null);
                Check(
                    terrainMesh == terrain.GetComponent<MeshFilter>().sharedMesh
                        && physicsMesh == terrain.GetComponent<MeshCollider>().sharedMesh,
                    "fluid updates preserve terrain and collision meshes"
                );
                Check(
                    terrain.transform.Find("Chunk Water").GetComponent<Collider>() == null,
                    "water has no per-block physics"
                );
                Check(
                    c.Block(w.Sample(p + Vector3Int.right)).waterLevel == 1,
                    "horizontal level one"
                );
                Check(
                    c.Block(w.Sample(p + Vector3Int.left * 7)).waterLevel == 7,
                    "seven-block spread"
                );
                Check(
                    Mathf.Abs(FluidService.Height(w, p, c.Block(w.Sample(p))) - .875f) < .001f,
                    "surface source height"
                );
                w.SetNetworkBlock(p + Vector3Int.up, "water");
                Check(
                    FluidService.Height(w, p, c.Block(w.Sample(p))) == 1,
                    "stacked water has no internal air gap"
                );
                w.SetNetworkBlock(p + Vector3Int.up, "air");
                Check(
                    FluidService.Raycast(
                        w,
                        new Ray((Vector3)p + new Vector3(.5f, 3, .5f), Vector3.down),
                        4,
                        out var rayCell
                    )
                        && rayCell == p,
                    "bucket ray hits source surface"
                );
                Check(fluid.UseBucket(p, "bucket"), "collect source");
                Settle(fluid, 1400);
                for (int x = 1; x < 15; x++)
                for (int z = 1; z < 15; z++)
                    Check(
                        !FluidService.IsWater(c.Block(w.Sample(new Vector3Int(x, y, z)))),
                        "receding flow after source removal"
                    );
                var high = new Vector3Int(4, y + 3, 4);
                Check(fluid.UseBucket(high, "water_bucket"), "fall source");
                Settle(fluid);
                Check(c.Block(w.Sample(high + Vector3Int.down)).waterLevel == 8, "falling column");
                Check(
                    c.Block(w.Sample(new Vector3Int(5, y, 4))).waterLevel >= 1,
                    "waterfall spreads on floor"
                );
                Check(
                    !fluid.UseBucket(high + Vector3Int.down, "bucket"),
                    "cannot collect flowing water"
                );
                Check(fluid.UseBucket(high, "bucket"), "collect falling source");
                Settle(fluid, 1400);
                w.SetNetworkBlock(new Vector3Int(6, y, 6), "water");
                w.SetNetworkBlock(new Vector3Int(8, y, 6), "water");
                Check(
                    fluid.Desired(new Vector3Int(7, y, 6)) == "water",
                    "two sources create renewable source"
                );
                for (int x = 1; x < 15; x++)
                for (int z = 1; z < 15; z++)
                    w.SetNetworkBlock(new Vector3Int(x, y, z), "air");
                Settle(fluid);
                var inv = new Inventory(c);
                inv.Add("bucket", 1);
                var player = new GameObject("QA Player").AddComponent<PlayerController>();
                player.transform.SetParent(root.transform);
                player.Initialize(w, inv, new Vector3(3.5f, y + .03f, 3.5f), null);
                Set(g, "Player", player);
                w.SetNetworkBlock(p, "water");
                Check(
                    player.UseBucket(p) && player.HeldItem.id == "water_bucket",
                    "player fills bucket atomically"
                );
                Check(
                    player.UseBucket(p) && player.HeldItem.id == "bucket",
                    "player empties bucket atomically"
                );
                Check(
                    !player.UseBucket(new Vector3Int(2, y - 1, 2))
                        && player.HeldItem.id == "bucket",
                    "failed fill preserves bucket"
                );
                w.SetNetworkBlock(p, "air");
                Settle(fluid, 1400);
                var nav = root.AddComponent<MobNavigation>();
                nav.Initialize(w);
                Set(g, "Navigation", nav);
                for (int z = 1; z < 15; z++)
                    if (z != 9)
                        for (int dy = 0; dy < 3; dy++)
                            w.SetNetworkBlock(new Vector3Int(7, y + dy, z), "stone");
                var actor = new GameObject("Pig QA").AddComponent<MobActor>();
                actor.transform.SetParent(root.transform);
                actor.transform.position = new Vector3(3.5f, y + .03f, 4.5f);
                actor.Initialize(w, player, c.Mobs["pig"]);
                actor.NavigateTo(new Vector3Int(12, y, 4));
                for (int i = 0; i < 100; i++)
                {
                    nav.Process();
                    Check(nav.LastExpanded <= 64, "navigation node budget");
                }
                var path =
                    (List<Vector3Int>)
                        typeof(MobActor)
                            .GetField("path", BindingFlags.NonPublic | BindingFlags.Instance)
                            .GetValue(actor);
                Check(
                    path.Count > 0 && path.Contains(new Vector3Int(7, y, 9)),
                    "A star routes through wall opening"
                );
                for (int dy = 0; dy < 3; dy++)
                    w.SetNetworkBlock(new Vector3Int(7, y + dy, 9), "stone");
                actor.NavigateTo(new Vector3Int(12, y, 4));
                for (int i = 0; i < 100; i++)
                    nav.Process();
                Check(path.Count == 0, "new wall invalidates route");
                w.SetNetworkBlock(new Vector3Int(4, y, 4), "stone");
                actor.NavigateTo(new Vector3Int(4, y + 1, 4));
                for (int i = 0; i < 100; i++)
                    nav.Process();
                Check(path.Count > 0 && path[path.Count - 1].y == y + 1, "one-block step route");
                if (!includeCatalog)
                {
                    Debug.Log(
                        "WATER_FLUID_REGRESSIONS_PASS: sources, spread, falling columns, source removal, renewable sources, bucket exchange, geometry budgets and navigation."
                    );
                    return;
                }
                foreach (var def in c.Mobs.Values)
                {
                    var model = new GameObject(def.id + " QA Model").AddComponent<AnimalModel>();
                    model.transform.SetParent(root.transform);
                    model.Initialize(def);
                    var skins = model.GetComponentsInChildren<SkinnedMeshRenderer>();
                    Check(
                        skins.Length == 1
                            && skins[0].bones.Length == 7
                            && skins[0].sharedMesh.vertexCount < 2000,
                        "one low-poly skinned renderer with seven bones"
                    );
                    foreach (var weight in skins[0].sharedMesh.boneWeights)
                        Check(Mathf.Abs(weight.weight0 - 1) < .001f, "valid rigid bone weights");
                }
                Check(
                    c.Mobs["zombie"].IsHostile
                        && c.Mobs["skeleton"].ranged
                        && c.Mobs["bear"].IsDefensive
                        && c.Mobs["cow"].milkable
                        && !c.Mobs.ContainsKey("slime")
                        && !c.Mobs.ContainsKey("sentinel"),
                    "passive, defensive and nocturnal mob catalog"
                );
                var craft = new Inventory(c);
                craft.Add("iron_ingot", 3);
                foreach (var r in c.Recipes)
                    if (r.id == "bucket")
                        Check(
                            craft.Craft(r) && craft.Count("bucket") == 1,
                            "three iron ingot bucket recipe"
                        );
                Debug.Log(
                    "WATER_ANIMALS_PASS: source/flow/fall, decay, renewable sources, bucket exchange, budgets, dynamic wall route, step, rigged models, old spawn removal, iron crafting."
                );
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
