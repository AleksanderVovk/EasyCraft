using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace EasyCraft.Editor
{
    public static class FishingChecks
    {
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        static void Check(bool value, string name)
        {
            if (!value)
                throw new Exception("Fishing check: " + name);
        }

        static void Set(object o, string name, object v) =>
            o.GetType().GetField("<" + name + ">k__BackingField", Private).SetValue(o, v);

        static object Call(object o, string name, params object[] args) =>
            o.GetType().GetMethod(name, Private).Invoke(o, args);

        public static void Run()
        {
            var c = ContentRegistry.Load();
            Check(
                c.Fishing.fish.Count(f => f.lava) == 4 && c.Fishing.fish.Count(f => !f.lava) == 10,
                "10 water and 4 lava species"
            );
            var patterns = c
                .Fishing.fish.Select(f =>
                    Array.Find(c.Atlas.tiles, t => t.index == c.Items[f.item].tile)
                )
                .ToArray();
            Check(
                patterns.Select(t => string.Join("", t.pixels)).Distinct().Count() == 14,
                "fourteen distinct silhouettes and markings"
            );
            var randomState = UnityEngine.Random.state;
            UnityEngine.Random.InitState(731);
            try
            {
                foreach (var f in c.Fishing.fish)
                {
                    int normal = 0,
                        trophy = 0;
                    for (int i = 0; i < 10000; i++)
                    {
                        int grams = FishWeights.Roll(f);
                        Check(
                            grams >= f.minGrams && grams <= f.maxGrams,
                            "weight bounds " + f.item
                        );
                        if (FishWeights.Grade(f, grams) == 2)
                            trophy++;
                        else
                            normal++;
                    }
                    Check(
                        trophy >= 150 && trophy <= 400 && normal > trophy * 10,
                        "rare trophies " + f.item
                    );
                }
            }
            finally
            {
                UnityEngine.Random.state = randomState;
            }
            var inventory = new Inventory(c);
            inventory.Add("fish_perch", 1, fishWeightGrams: 321);
            inventory.Add("fish_perch", 1, fishWeightGrams: 1245);
            Check(
                inventory.Slots[0].fishWeightGrams == 321
                    && inventory.Slots[1].fishWeightGrams == 1245,
                "different weights remain distinct"
            );
            inventory.Click(0);
            inventory.Click(1);
            Check(
                inventory.Cursor.fishWeightGrams == 1245
                    && inventory.Slots[1].fishWeightGrams == 321,
                "cursor swap preserves both weights"
            );
            inventory.Click(2);
            inventory.QuickMove(1);
            Check(inventory.Slots[9].fishWeightGrams == 321, "shift move preserves weight");
            inventory.Click(9);
            inventory.Distribute(new[] { 3 }, true);
            Check(inventory.Slots[3].fishWeightGrams == 321, "drag split preserves weight");
            inventory.Click(3);
            inventory.Collect();
            Check(
                inventory.Cursor.count == 1 && inventory.Cursor.fishWeightGrams == 321,
                "double click does not absorb different weight"
            );
            inventory.ReturnCursor();
            var restored = new Inventory(c);
            restored.Restore(
                JsonUtility
                    .FromJson<SaveData>(
                        JsonUtility.ToJson(new SaveData { inventory = inventory.Slots })
                    )
                    .inventory
            );
            Check(
                restored
                    .Slots.Where(s => !s.Empty)
                    .Select(s => s.fishWeightGrams)
                    .OrderBy(g => g)
                    .SequenceEqual(new[] { 321, 1245 }),
                "JSON inventory weight roundtrip"
            );
            var legacy = new Inventory(c);
            legacy.Restore(
                new[]
                {
                    new ItemStack { item = "fish_perch", count = 42 },
                }
            );
            Check(legacy.Count("fish_perch") == 42, "legacy stacks are preserved");
            var packet = JsonUtility.FromJson<SessionPacket>(
                JsonUtility.ToJson(
                    new SessionPacket
                    {
                        kind = "drop",
                        item = "fish_perch",
                        count = 1,
                        fishWeightGrams = 1245,
                    }
                )
            );
            Check(packet.fishWeightGrams == 1245, "network metadata roundtrip");
            var root = new GameObject("Fishing QA");
            var worlds = UnityEngine.Object.FindObjectsByType<VoxelWorld>(FindObjectsSortMode.None);
            foreach (var w in worlds)
                w.gameObject.SetActive(false);
            try
            {
                var game = root.AddComponent<EasyCraftGame>();
                game.enabled = false;
                var world = new GameObject("Fishing QA World").AddComponent<VoxelWorld>();
                world.transform.SetParent(root.transform);
                world.Initialize(c, 123, TerrainGenerator.CurrentVersion, true);
                world.enabled = false;
                Set(game, "World", world);
                world.EnsureChunk(Vector2Int.zero);
                var player = new GameObject("Fishing QA Player").AddComponent<PlayerController>();
                player.transform.SetParent(root.transform);
                player.Initialize(world, new Inventory(c), new Vector3(.5f, 90, -3), null);
                player.enabled = false;
                Set(game, "Player", player);
                var drops = root.AddComponent<DroppedItemSystem>();
                drops.Initialize(player, null);
                drops.enabled = false;
                Set(game, "Drops", drops);
                var fishing = root.AddComponent<FishingSystem>();
                fishing.Initialize(game, null);
                fishing.enabled = false;
                Set(game, "Fishing", fishing);
                for (int i = 0; i < 1000; i++)
                {
                    Check(
                        !fishing.Roll().lava && fishing.Roll(true).lava,
                        "liquid-specific loot pools"
                    );
                }
                var lava = new Vector3Int(3, 88, 3);
                world.SetBlock(lava, "lava");
                var target = (Vector3)lava + new Vector3(.5f, .75f, .5f);
                fishing.Cast(
                    new Ray(player.View.transform.position, target - player.View.transform.position)
                );
                Check(
                    fishing.Active
                        && (bool)
                            typeof(FishingSystem).GetField("castLava", Private).GetValue(fishing),
                    "actual cast accepts lava"
                );
                Check((bool)Call(fishing, "LiquidAtHook"), "hook recognizes lava");
                var bobber = (GameObject)
                    typeof(FishingSystem).GetField("bobber", Private).GetValue(fishing);
                Check(
                    bobber.GetComponent<MeshFilter>().sharedMesh.bounds.min.y < -.26f,
                    "cast hook has a visible J bend"
                );
                fishing.Cancel();
                typeof(FishingSystem).GetField("hookedGrams", Private).SetValue(fishing, 3421);
                Call(fishing, "FlyFish", "fish_perch", target);
                fishing.CollectPending();
                fishing.CollectPending();
                Check(
                    player.Inventory.Count("fish_perch") == 1
                        && player.Inventory.Slots.First(s => s.item == "fish_perch").fishWeightGrams
                            == 3421,
                    "exact caught weight awarded once"
                );
                Check(
                    fishing.LastCatchGrade == 2 && fishing.Record("fish_perch") == 3421,
                    "trophy and record"
                );
                drops.Spawn("fish_perch", 1, target, Vector3.zero, fishWeightGrams: 3421);
                drops.Spawn("fish_perch", 1, target, Vector3.zero, fishWeightGrams: 321);
                Check(
                    drops.Snapshot().Count == 2
                        && drops.Snapshot().Any(d => d.fishWeightGrams == 3421)
                        && drops.Snapshot().Any(d => d.fishWeightGrams == 321),
                    "world drops do not merge different weights"
                );
                var records = JsonUtility.FromJson<SaveData>(
                    JsonUtility.ToJson(new SaveData { fishingRecords = fishing.RecordSnapshot() })
                );
                var second = root.AddComponent<FishingSystem>();
                second.Initialize(game, null, records.fishingRecords);
                second.enabled = false;
                Check(second.Record("fish_perch") == 3421, "record save roundtrip");
                RenderRod(world, root);
                RenderTextures(world);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                foreach (var w in worlds)
                    if (w)
                        w.gameObject.SetActive(true);
            }
            LocalizationChecks.Run();
            WebContentPreparation.Prepare();
            Debug.Log(
                "FISHING_CHECKS_PASS: 14 textures, realistic ranges, rare trophies, all inventory transfers, legacy stacks, save/network metadata, lava casting/pools, J hook, records and both avatar grips."
            );
        }

        static void RenderRod(VoxelWorld world, GameObject root)
        {
            var sheet = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            var rt = new RenderTexture(640, 720, 24);
            rt.Create();
            var cameraObject = new GameObject("Rod QA Camera");
            cameraObject.transform.SetParent(root.transform);
            var camera = cameraObject.AddComponent<Camera>();
            camera.targetTexture = rt;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(42, 49, 59, 255);
            camera.orthographic = true;
            camera.nearClipPlane = .05f;
            camera.farClipPlane = 100;
            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;
            try
            {
                for (int body = 0; body < 2; body++)
                {
                    var avatar = new GameObject("Rod QA Avatar").AddComponent<ExplorerAvatar>();
                    avatar.transform.SetParent(root.transform);
                    avatar.transform.position = new Vector3(body * 20, 250, 0);
                    avatar.Initialize(world, previewLighting: true);
                    avatar.SetBody(body);
                    avatar.State(0, "fishing_rod", false);
                    Call(avatar, "LateUpdate");
                    avatar.enabled = false;
                    var held = (Transform)
                        typeof(ExplorerAvatar).GetField("held", Private).GetValue(avatar);
                    var mesh = held.GetComponent<MeshFilter>().sharedMesh;
                    Check(
                        mesh.name.Contains("J hook") && mesh.vertexCount >= 240,
                        "idle rod is a modeled rod with hook"
                    );
                    var tip = avatar.transform.InverseTransformVector(
                        held.TransformVector(new Vector3(.55f, .9f, 0))
                    );
                    Check(
                        tip.y > .5f && tip.z > .5f && Mathf.Abs(tip.x) < .6f,
                        "rod points forward and up for body " + body + ": " + tip
                    );
                    var palm = avatar.transform.InverseTransformPoint(held.position);
                    Check(palm.y > .7f && palm.y < 1.6f, "grip is at hand height");
                    var hookVertices = mesh.vertices.Skip(mesh.vertexCount - 96).ToArray();
                    var hookCenter = Vector3.zero;
                    foreach (var vertex in hookVertices)
                        hookCenter += vertex / hookVertices.Length;
                    var hook =
                        avatar.transform.InverseTransformPoint(held.TransformPoint(hookCenter))
                        - palm;
                    Check(
                        hook.z > .5f && Mathf.Abs(hook.x) < .6f,
                        "hook hangs ahead of hand, away from body: " + hook
                    );
                    float length =
                        Mathf.Max(mesh.bounds.size.x, mesh.bounds.size.y, mesh.bounds.size.z)
                        * Mathf.Abs(held.lossyScale.x / avatar.transform.lossyScale.x);
                    Check(length > 1 && length < 1.3f, "moderate rod size: " + length);

                    var bounds = held.GetComponent<MeshRenderer>().bounds;
                    foreach (var skin in avatar.GetComponentsInChildren<SkinnedMeshRenderer>())
                        bounds.Encapsulate(skin.bounds);
                    camera.orthographicSize = bounds.size.y * .62f;
                    camera.transform.position =
                        bounds.center + new Vector3(5, 1.4f, 7).normalized * 12;
                    camera.transform.LookAt(bounds.center);
                    camera.Render();
                    RenderTexture.active = rt;
                    sheet.ReadPixels(new Rect(0, 0, 640, 720), body * 640, 0);
                    RenderTexture.active = null;
                    avatar.State(0, "fishing_rod", false, fishing: true);
                    Check(
                        held.GetComponent<MeshFilter>().sharedMesh.name == "Fishing rod cast",
                        "stowed hook hides during cast"
                    );
                }
                sheet.Apply();
                File.WriteAllBytes("Temp/fishing-rod-preview.png", sheet.EncodeToPNG());
            }
            finally
            {
                RenderSettings.fog = fog;
                RenderTexture.active = null;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(sheet);
            }
        }

        static void RenderTextures(VoxelWorld world)
        {
            var preview = new Texture2D(7 * 128, 2 * 128, TextureFormat.RGBA32, false);
            var bg = new Color32(41, 48, 55, 255);
            var pixels = new Color[preview.width * preview.height];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = bg;
            preview.SetPixels(pixels);
            for (int i = 0; i < world.Content.Fishing.fish.Length; i++)
            {
                int tile = world.Content.Items[world.Content.Fishing.fish[i].item].tile;
                int sx = tile % world.Content.Atlas.columns * 8,
                    sy = tile / world.Content.Atlas.columns * 8;
                for (int y = 0; y < 8; y++)
                for (int x = 0; x < 8; x++)
                {
                    var color = world.AtlasTexture.GetPixel(sx + x, sy + y);
                    if (color.a < .1f)
                        continue;
                    for (int py = 0; py < 12; py++)
                    for (int px = 0; px < 12; px++)
                        preview.SetPixel(
                            i % 7 * 128 + 16 + x * 12 + px,
                            (1 - i / 7) * 128 + 16 + y * 12 + py,
                            color
                        );
                }
            }
            preview.Apply();
            File.WriteAllBytes("Temp/fishing-textures.png", preview.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(preview);
        }
    }
}
