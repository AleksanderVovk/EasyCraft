using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace EasyCraft.Editor
{
    public static class WaterVisualChecks
    {
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        static void Check(bool value, string name)
        {
            if (!value)
                throw new Exception("Water visuals: " + name);
        }

        static void Set(object o, string name, object value) =>
            o.GetType().GetField("<" + name + ">k__BackingField", Private).SetValue(o, value);

        public static void Run()
        {
            var c = ContentRegistry.Load();
            foreach (string name in new[] { "Water", "AquaticPlants" })
            {
                var shader = Resources.Load<Shader>(name);
                Check(shader && shader.isSupported, "shader supported: " + name);
                Check(!ShaderUtil.ShaderHasError(shader), "shader compilation: " + name);
            }
            var types = c.Blocks.Values.Where(b => b.aquatic).ToArray();
            Check(
                types.Length == 3
                    && types.All(b =>
                        !b.solid && b.waterLevel == 0 && string.IsNullOrEmpty(b.dropItem)
                    ),
                "three non-solid aquatic species"
            );
            foreach (var plant in types)
                for (int i = 0; i < 100; i++)
                    Check(
                        FarmingService.Loot(plant, c.Farming, 0, 0, null, 1).Count == 0,
                        "plants never drop items/seeds: " + plant.id
                    );
            var generator = new TerrainGenerator(c, 731, TerrainGenerator.CurrentVersion);
            int found = 0;
            for (int x = -160; x <= 160 && found < 30; x += 2)
            for (int z = -160; z <= 160 && found < 30; z += 2)
            {
                int y = generator.Height(x, z) + 1;
                if (y >= c.Settings.expandedTerrain.seaLevel)
                    continue;
                if (c.Block(generator.Sample(x, y, z)).aquatic)
                    found++;
            }
            Check(found >= 10, "natural underwater generation");
            var root = new GameObject("Water visuals QA");
            var existing = UnityEngine.Object.FindObjectsByType<VoxelWorld>(
                FindObjectsSortMode.None
            );
            foreach (var w in existing)
                w.gameObject.SetActive(false);
            try
            {
                var game = root.AddComponent<EasyCraftGame>();
                game.enabled = false;
                var world = new GameObject("Water QA world").AddComponent<VoxelWorld>();
                world.transform.SetParent(root.transform);
                world.Initialize(c, 731, TerrainGenerator.CurrentVersion, true);
                world.enabled = false;
                world.EnsureChunk(Vector2Int.zero);
                Set(game, "World", world);
                for (int x = 0; x < 16; x++)
                for (int z = 0; z < 16; z++)
                {
                    world.SetBlock(new Vector3Int(x, 84, z), "sand");
                    bool wall = x == 0 || x == 15 || z == 0 || z == 15;
                    for (int y = 85; y <= 88; y++)
                        world.SetBlock(new Vector3Int(x, y, z), wall ? "stone" : "water");
                }
                var cells = new[]
                {
                    new Vector3Int(4, 85, 6),
                    new Vector3Int(8, 85, 6),
                    new Vector3Int(12, 85, 6),
                };
                for (int i = 0; i < 3; i++)
                    world.SetBlock(cells[i], types[i].id);
                var player = new GameObject("Water QA player").AddComponent<PlayerController>();
                player.transform.SetParent(root.transform);
                player.Initialize(world, new Inventory(c), new Vector3(8, 91, -2), null);
                player.enabled = false;
                Set(game, "Player", player);
                var drops = root.AddComponent<DroppedItemSystem>();
                drops.Initialize(player, null);
                drops.enabled = false;
                Set(game, "Drops", drops);
                var chunk = world.Loaded.First();
                chunk.Rebuild();
                Check(chunk.AquaticPlantCount == 3, "all species share one chunk mesh");
                var plants = chunk.transform.Find("Chunk Aquatic Plants");
                Check(
                    plants && plants.childCount == 0 && plants.GetComponent<Collider>() == null,
                    "no objects or physics per plant"
                );
                Check(
                    plants.GetComponent<MeshFilter>().sharedMesh.vertexCount <= 36
                        && !plants.GetComponent<MeshFilter>().sharedMesh.isReadable,
                    "small geometry budget without a retained CPU mesh copy"
                );
                var surface = chunk.transform.Find("Chunk Water");
                var materials = surface.GetComponent<MeshRenderer>().sharedMaterials;
                Check(
                    materials.Length == 2
                        && materials[1].shader.name == "EasyCraft/Water"
                        && materials[1].renderQueue >= 3000
                        && materials[1].GetColor("_Shallow").a >= .35f
                        && materials[1].GetColor("_Shallow").a < .6f,
                    "water uses transparent material"
                );
                Check(
                    FluidService.IsWater(c.Block(world.Sample(cells[0]))),
                    "plants retain water for swimming/breathing"
                );
                var ray = new Ray((Vector3)cells[0] + new Vector3(.5f, .3f, -2), Vector3.forward);
                Check(
                    world.RaycastVegetation(ray, 4, out var target, out _) && target == cells[0],
                    "aquatic plants can be targeted"
                );
                string path = Path.GetFullPath(
                    "Temp/water-plants-" + Guid.NewGuid().ToString("N") + ".json"
                );
                Render(world, root, "Temp/clear-water-preview.png", false);
                Render(world, root, "Temp/underwater-plants-preview.png", true);
                bool mined = (bool)
                    typeof(PlayerController)
                        .GetMethod("CompleteMining", Private)
                        .Invoke(player, new object[] { cells[0] });
                Check(
                    mined && world.Sample(cells[0]) == c.BlockId("water") && drops.Count == 0,
                    "breaking a plant leaves water and no loot"
                );
                chunk.RebuildWater();
                Check(chunk.AquaticPlantCount == 2, "removed plant disappears from shared mesh");
                new SaveService(path).Save(world, player);
                var data = new SaveService(path).Load();
                Check(
                    data.edits.Any(e =>
                        e.x == cells[0].x
                        && e.y == cells[0].y
                        && e.z == cells[0].z
                        && e.block == "water"
                    ),
                    "plant removal persists"
                );
                world.SetBlock(cells[1] + Vector3Int.down, "air");
                chunk.RebuildWater();
                Check(
                    !c.Block(world.Sample(cells[1])).aquatic && chunk.AquaticPlantCount == 1,
                    "unsupported roots disappear"
                );
                world.SetBlock(new Vector3Int(0, 90, 0), "lava");
                chunk.RebuildWater();
                Check(
                    surface.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0) > 0
                        && materials[0].shader.name == "EasyCraft/VoxelAtlas",
                    "lava remains opaque and uses its original shader"
                );
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                foreach (var w in existing)
                    if (w)
                        w.gameObject.SetActive(true);
            }
            WebContentPreparation.Prepare();
            Debug.Log(
                "WATER_VISUAL_CHECKS_PASS: transparent water shader, separate opaque lava, three naturally generated aquatic species, one tiny mesh per chunk, no colliders/objects per plant, break/no-loot/water conservation/save persistence."
            );
        }

        static void Render(VoxelWorld world, GameObject root, string path, bool underwater)
        {
            var go = new GameObject("Water preview camera");
            go.transform.SetParent(root.transform);
            var camera = go.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(110, 160, 183, 255);
            camera.nearClipPlane = .03f;
            camera.farClipPlane = 70;
            camera.fieldOfView = 58;
            camera.transform.position = underwater
                ? new Vector3(8, 86.25f, 1.2f)
                : new Vector3(8, 94, -4);
            camera.transform.LookAt(
                underwater ? new Vector3(8, 85.5f, 8) : new Vector3(8, 85.8f, 8)
            );
            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;
            var rt = new RenderTexture(960, 640, 24);
            rt.Create();
            camera.targetTexture = rt;
            camera.Render();
            var texture = new Texture2D(960, 640, TextureFormat.RGB24, false);
            RenderTexture.active = rt;
            texture.ReadPixels(new Rect(0, 0, 960, 640), 0, 0);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            RenderTexture.active = null;
            RenderSettings.fog = fog;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(texture);
            UnityEngine.Object.DestroyImmediate(go);
        }
    }
}
