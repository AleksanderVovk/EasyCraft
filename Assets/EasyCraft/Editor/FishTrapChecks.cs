using System;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.Localization.Settings;

namespace EasyCraft.Editor
{
    public static class FishTrapChecks
    {
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        static void Check(bool value, string message)
        {
            if (!value)
                throw new Exception("Fish trap: " + message);
        }

        static void Set(object o, string name, object value) =>
            o.GetType().GetField("<" + name + ">k__BackingField", Private).SetValue(o, value);

        static object Call(object o, string name, params object[] args) =>
            o.GetType().GetMethod(name, Private).Invoke(o, args);

        public static void Run()
        {
            var content = ContentRegistry.Load();
            var root = new GameObject("Fish trap QA");
            var existing = UnityEngine.Object.FindObjectsByType<VoxelWorld>(
                FindObjectsSortMode.None
            );
            foreach (var w in existing)
                w.gameObject.SetActive(false);
            var oldLocale = LocalizationSettings.SelectedLocale;
            try
            {
                var game = root.AddComponent<EasyCraftGame>();
                game.enabled = false;
                var world = new GameObject("QA world").AddComponent<VoxelWorld>();
                world.transform.SetParent(root.transform);
                world.Initialize(content, 321, TerrainGenerator.CurrentVersion, true);
                world.enabled = false;
                world.EnsureChunk(Vector2Int.zero);
                Set(game, "World", world);
                var player = new GameObject("QA player").AddComponent<PlayerController>();
                player.transform.SetParent(root.transform);
                player.Initialize(world, new Inventory(content), new Vector3(.5f, 90, -3), null);
                player.enabled = false;
                Set(game, "Player", player);
                var audio = root.AddComponent<SoundService>();
                audio.Initialize(player);
                audio.enabled = false;
                Set(game, "Audio", audio);
                var drops = root.AddComponent<DroppedItemSystem>();
                drops.Initialize(player, null);
                drops.enabled = false;
                Set(game, "Drops", drops);
                var storage = root.AddComponent<StorageService>();
                storage.Initialize(game, null);
                storage.enabled = false;
                Set(game, "Storage", storage);
                var effects = root.AddComponent<BlockEffects>();
                effects.Initialize(player);
                effects.enabled = false;
                Set(game, "BlockEffects", effects);
                var fishing = root.AddComponent<FishingSystem>();
                fishing.Initialize(game, null);
                fishing.enabled = false;
                Set(game, "Fishing", fishing);
                player.Inventory.Add("fishing_net", 1);
                var water = new Vector3Int(3, 88, 0);
                var cell = water + Vector3Int.up;
                world.SetBlock(water, "water");
                Check(fishing.PlaceNet(water), "place cage above water");
                var trap = content.Block(world.Sample(cell));
                Check(
                    trap.IsFishTrap && trap.storageSlots == 6 && trap.solid,
                    "solid cage with six slots"
                );
                var inv = storage.GetOrCreate(cell);
                Check(
                    inv.Slots.Length == 6
                        && inv.CanInsert(0, "fish_perch")
                        && !inv.CanInsert(0, "apple"),
                    "fish-only slots"
                );
                world.Loaded.First().Rebuild();
                Physics.SyncTransforms();
                var aim = (Vector3)cell + new Vector3(.5f, .43f, .5f);
                Check(
                    Physics.Raycast(aim + Vector3.back * 3, Vector3.forward, out var hit, 4)
                        && hit.collider.GetComponent<VoxelChunk>(),
                    "cage can be targeted for opening"
                );
                fishing.Snapshot()[0].due = 1;
                Call(fishing, "TickNets");
                Check(
                    inv.Slots.Sum(s => s.count) == 1
                        && inv.Slots.First(s => !s.Empty).fishWeightGrams > 0,
                    "weighted catch"
                );
                var particles = (System.Collections.IList)
                    typeof(BlockEffects).GetField("particles", Private).GetValue(effects);
                int active = 0;
                foreach (var p in particles)
                {
                    float life = (float)p.GetType().GetField("Remaining").GetValue(p);
                    if (life <= 0)
                        continue;
                    active++;
                    var transform = (Transform)p.GetType().GetField("Transform").GetValue(p);
                    var velocity = (Vector3)p.GetType().GetField("Velocity").GetValue(p);
                    Check(
                        (
                            transform.position - ((Vector3)cell + new Vector3(.5f, .1f, .5f))
                        ).sqrMagnitude < 1
                            && velocity.y > 0,
                        "upward droplets at trap"
                    );
                }
                Check(active == 14, "pooled water splash");
                Check(
                    audio
                        .GetComponentsInChildren<AudioSource>()
                        .Any(s =>
                            (
                                s.transform.position - ((Vector3)cell + new Vector3(.5f, .15f, .5f))
                            ).sqrMagnitude < .001f
                        ),
                    "positional water sound"
                );
                Check(
                    storage.Open(cell) && storage.OpenInventory == inv,
                    "right-click storage route opens trap"
                );
                player.Inventory.Add("apple", 3);
                player.Inventory.Add("fish_perch", 1, fishWeightGrams: 2345);
                var view = player.Inventory.OpenWindow(inv);
                view.QuickMove(1);
                view.QuickMove(0);
                view.CloseWindow();
                Check(
                    player.Inventory.Count("apple") == 3
                        && player.Inventory.Count("fish_perch") == 0
                        && inv.Slots.Any(s => s.fishWeightGrams == 2345),
                    "drag/shift storage filter and weight"
                );
                var hud = new GameObject("QA HUD").AddComponent<GameHud>();
                hud.transform.SetParent(root.transform);
                hud.Initialize(player);
                hud.enabled = false;
                Call(hud, "SyncStorage");
                var grid = (RectTransform)
                    typeof(GameHud).GetField("storageGrid", Private).GetValue(hud);
                Check(
                    grid.GetComponent<UnityEngine.UI.GridLayoutGroup>().constraintCount == 6
                        && grid.rect.height >= 48,
                    "six-slot row has nonzero layout height"
                );
                storage.Close();
                player.SetMenu(false);
                var old = new ItemStack[9];
                for (int i = 0; i < 8; i++)
                    old[i] = new ItemStack
                    {
                        item = "fish_perch",
                        count = 1,
                        fishWeightGrams = (i + 1) * 111,
                    };
                old[8] = new ItemStack { item = "apple", count = 3 };
                var migrated = root.AddComponent<StorageService>();
                migrated.Initialize(
                    game,
                    new System.Collections.Generic.List<StorageData>
                    {
                        new StorageData
                        {
                            x = cell.x,
                            y = cell.y,
                            z = cell.z,
                            items = old,
                        },
                    }
                );
                migrated.enabled = false;
                Check(
                    migrated.GetOrCreate(cell).Slots.Length == 6
                        && migrated.GetOrCreate(cell).Slots.Sum(s => s.count)
                            + drops.Snapshot().Sum(d => d.count)
                            == 11,
                    "legacy nine slots migrate without loss"
                );
                Check(
                    drops.Snapshot().Any(d => d.fishWeightGrams == 777)
                        && drops.Snapshot().Any(d => d.fishWeightGrams == 888)
                        && drops.Snapshot().Any(d => d.item == "apple" && d.count == 3),
                    "overflow retains weights and items"
                );
                var species = fishing.Definition("fish_mackerel");
                Call(fishing, "AnnounceCatch", species, 2342);
                Call(fishing, "AnnounceCatch", species, 2400);
                Set(fishing, "LastCatchTime", Time.unscaledTime - .5f);
                foreach (string code in new[] { "ru", "en", "tr" })
                {
                    LocalizationSettings.SelectedLocale =
                        LocalizationSettings.AvailableLocales.GetLocale(code);
                    Call(hud, "UpdateFishingHud");
                    var card = (RectTransform)
                        typeof(GameHud).GetField("catchCard", Private).GetValue(hud);
                    var name = (TextMeshProUGUI)
                        typeof(GameHud).GetField("catchName", Private).GetValue(hud);
                    Check(card.sizeDelta.x == 290 && card.sizeDelta.y == 66, "compact catch card");
                    name.ForceMeshUpdate(true);
                    Check(
                        name.text.Contains("(")
                            && name.text.EndsWith(")")
                            && !name.text.Contains("\n")
                            && name.textInfo.lineCount == 1,
                        "trophy suffix fits one line in " + code
                    );
                    string tooltip = (string)Call(hud, "ItemTooltip", "fish_mackerel", 0, 2400);
                    Check(
                        tooltip.Split('\n')[0].EndsWith(")")
                            && !tooltip.Contains("\n" + GameText.Get("Трофей")),
                        "trophy follows fish name in tooltip"
                    );
                }
                LocalizationSettings.SelectedLocale =
                    LocalizationSettings.AvailableLocales.GetLocale("ru");
                Call(hud, "UpdateFishingHud");
                RenderCard(hud, root);
                RenderTrap(world, root);
            }
            finally
            {
                LocalizationSettings.SelectedLocale = oldLocale;
                UnityEngine.Object.DestroyImmediate(root);
                foreach (var w in existing)
                    if (w)
                        w.gameObject.SetActive(true);
            }
            WebContentPreparation.Prepare();
            Debug.Log(
                "FISH_TRAP_CHECKS_PASS: modeled cage/collider, six fish-only slots, weighted catches, water particles/audio, legacy overflow conservation, compact localized trophy card and tooltip."
            );
        }

        static void RenderCard(GameHud hud, GameObject root)
        {
            var card = (RectTransform)typeof(GameHud).GetField("catchCard", Private).GetValue(hud);
            foreach (Transform child in hud.transform)
                child.gameObject.SetActive(child == card);
            void Layer(Transform t)
            {
                t.gameObject.layer = 29;
                foreach (Transform child in t)
                    Layer(child);
            }
            Layer(hud.transform);
            var go = new GameObject("UI QA camera");
            go.transform.SetParent(root.transform);
            var camera = go.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(38, 44, 49, 255);
            camera.cullingMask = 1 << 29;
            camera.nearClipPlane = .01f;
            camera.farClipPlane = 10;
            var canvas = hud.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1;
            var rt = new RenderTexture(1280, 720, 24);
            rt.Create();
            camera.targetTexture = rt;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            var texture = new Texture2D(340, 110, TextureFormat.RGB24, false);
            RenderTexture.active = rt;
            texture.ReadPixels(new Rect(470, 550, 340, 110), 0, 0);
            texture.Apply();
            File.WriteAllBytes("Temp/fish-catch-card.png", texture.EncodeToPNG());
            RenderTexture.active = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(texture);
        }

        static void RenderTrap(VoxelWorld world, GameObject root)
        {
            var mesh = ItemMeshBuilder.Block(
                world.Content.Blocks["fishing_net"],
                world.Content.Atlas,
                world.AtlasTexture.width,
                world.AtlasTexture.height
            );
            Check(mesh.vertexCount > 300, "detailed frame and net model");
            var obj = new GameObject("Trap preview", typeof(MeshFilter), typeof(MeshRenderer));
            obj.transform.SetParent(root.transform);
            obj.transform.position = new Vector3(0, 250, 0);
            obj.GetComponent<MeshFilter>().sharedMesh = mesh;
            var material = new Material(Resources.Load<Shader>("VoxelAtlas"))
            {
                mainTexture = world.AtlasTexture,
            };
            obj.GetComponent<MeshRenderer>().sharedMaterial = material;
            var go = new GameObject("Trap preview camera");
            go.transform.SetParent(root.transform);
            var camera = go.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(38, 44, 49, 255);
            camera.orthographic = true;
            camera.orthographicSize = .77f;
            camera.nearClipPlane = .01f;
            camera.farClipPlane = 20;
            camera.transform.position = obj.transform.position + new Vector3(3, 2.3f, 3);
            camera.transform.LookAt(obj.transform.position + Vector3.down * .07f);
            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;
            var rt = new RenderTexture(512, 512, 24);
            rt.Create();
            camera.targetTexture = rt;
            camera.Render();
            var texture = new Texture2D(512, 512, TextureFormat.RGB24, false);
            RenderTexture.active = rt;
            texture.ReadPixels(new Rect(0, 0, 512, 512), 0, 0);
            texture.Apply();
            File.WriteAllBytes("Temp/fish-trap-preview.png", texture.EncodeToPNG());
            RenderTexture.active = null;
            RenderSettings.fog = fog;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(texture);
            UnityEngine.Object.DestroyImmediate(material);
            UnityEngine.Object.DestroyImmediate(mesh);
        }
    }
}
