using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Localization.Settings;

namespace EasyCraft.Editor
{
    public static class ShopChecks
    {
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        static void Check(bool value, string message)
        {
            if (!value)
                throw new Exception("Shop: " + message);
        }

        static void Set(object o, string property, object value) =>
            o.GetType().GetField("<" + property + ">k__BackingField", Private).SetValue(o, value);

        static object Call(object o, string method, params object[] args) =>
            o.GetType().GetMethod(method, Private).Invoke(o, args);

        static T Field<T>(object o, string name) =>
            (T)o.GetType().GetField(name, Private).GetValue(o);

        [MenuItem("EasyCraft/Check Shop")]
        public static void Run()
        {
            if (EditorApplication.isPlaying)
                throw new Exception("Stop Play before shop checks");
            var content = ContentRegistry.Load();
            Check(
                content.Shop.packs.Length == 4 && content.Shop.rotationSeconds == 60,
                "four packs, minute rotation"
            );
            var path = Path.Combine(
                Path.GetTempPath(),
                "EasyCraft-shop-" + Guid.NewGuid().ToString("N")
            );
            Directory.CreateDirectory(path);
            try
            {
                Delivery(content, path);
                Ui(content);
            }
            finally
            {
                Directory.Delete(path, true);
            }
            Debug.Log(
                "SHOP_CHECKS_PASS: atomic bundles, full inventory, durable grant before confirmation, rollback, duplicate and cross-world recovery, four localized cards and responsive panel."
            );
        }

        static void Delivery(ContentRegistry content, string path)
        {
            var pack = content.Shop.packs[0];
            var inventory = new Inventory(content);
            var ids = new List<string>();
            string world = Path.Combine(path, "world.json"),
                journal = Path.Combine(path, "purchases.json");
            int saves = 0;
            Action save = () =>
            {
                saves++;
                File.WriteAllText(
                    world,
                    JsonUtility.ToJson(
                        new SaveData
                        {
                            purchaseTransactions = new List<string>(ids),
                            inventory = inventory.Slots,
                        }
                    )
                );
            };
            var delivery = new PurchaseDelivery(journal);
            Check(
                delivery.TryDeliver("tx-1", pack, inventory, ids, world, save, out _),
                "first grant"
            );
            Check(
                saves == 1
                    && ids.SequenceEqual(new[] { "tx-1" })
                    && pack.rewards.All(r => inventory.Count(r.item) == r.count),
                "saved complete reward"
            );
            Check(
                new PurchaseDelivery(journal).TryDeliver(
                    "tx-1",
                    pack,
                    inventory,
                    ids,
                    world,
                    save,
                    out _
                )
                    && saves == 1,
                "duplicate after restart is not granted or saved again"
            );
            var other = new Inventory(content);
            Check(
                new PurchaseDelivery(journal).TryDeliver(
                    "tx-1",
                    pack,
                    other,
                    new List<string>(),
                    Path.Combine(path, "other.json"),
                    () => throw new Exception("must not save"),
                    out _
                ) && other.Slots.All(s => s.Empty),
                "no cross-world duplicate"
            );
            var failing = new Inventory(content);
            failing.Add("apple", 3);
            var failedIds = new List<string>();
            try
            {
                delivery.TryDeliver(
                    "tx-fail",
                    pack,
                    failing,
                    failedIds,
                    world,
                    () => throw new IOException("QA save failure"),
                    out _
                );
                throw new Exception("save failure swallowed");
            }
            catch (IOException) { }
            Check(
                failing.Count("apple") == 3
                    && failedIds.Count == 0
                    && pack.rewards.All(r => failing.Count(r.item) == 0),
                "rollback clears newly filled slots"
            );
            Check(
                delivery.TryDeliver(
                    "tx-fail",
                    pack,
                    failing,
                    failedIds,
                    world,
                    () =>
                        File.WriteAllText(
                            world,
                            JsonUtility.ToJson(new SaveData { purchaseTransactions = failedIds })
                        ),
                    out _
                ),
                "save failure retry"
            );
            var full = new Inventory(content);
            foreach (var slot in full.Slots)
            {
                slot.item = "apple";
                slot.count = 99;
            }
            full.Slots[0] = new ItemStack();
            var fullIds = new List<string>();
            Check(
                !delivery.TryDeliver("tx-full", pack, full, fullIds, world, save, out _)
                    && full.Slots[0].Empty
                    && fullIds.Count == 0,
                "not enough room leaves entire bundle pending"
            );
            for (int i = 0; i < 5; i++)
                full.Slots[i] = new ItemStack();
            Check(
                delivery.TryDeliver(
                    "tx-full",
                    pack,
                    full,
                    fullIds,
                    world,
                    () =>
                        File.WriteAllText(
                            world,
                            JsonUtility.ToJson(new SaveData { purchaseTransactions = fullIds })
                        ),
                    out _
                ),
                "pending bundle after space is freed"
            );
            // Simulate process termination after the world write but before the journal commit.
            var crashJournal = Path.Combine(path, "crash.json");
            File.WriteAllText(
                crashJournal,
                "{\"records\":["
                    + JsonUtility.ToJson(
                        new PurchaseRecord
                        {
                            transaction = "tx-full",
                            product = pack.productId,
                            worldPath = world,
                            delivered = false,
                        }
                    )
                    + "]}"
            );
            Check(
                new PurchaseDelivery(crashJournal).TryDeliver(
                    "tx-full",
                    pack,
                    other,
                    new List<string>(),
                    Path.Combine(path, "other.json"),
                    () => throw new Exception("crash recovery must not grant"),
                    out _
                ) && other.Slots.All(s => s.Empty),
                "crash window recovered from original world receipt"
            );
            var waitingJournal = Path.Combine(path, "waiting.json");
            var waiting = new PurchaseDelivery(waitingJournal);
            foreach (var slot in full.Slots)
            {
                slot.item = "apple";
                slot.count = 99;
            }
            Check(
                !waiting.TryDeliver("tx-wait", pack, full, new List<string>(), world, save, out _),
                "reserve full world"
            );
            Check(
                !new PurchaseDelivery(waitingJournal).TryDeliver(
                    "tx-wait",
                    pack,
                    other,
                    new List<string>(),
                    Path.Combine(path, "other.json"),
                    save,
                    out _
                ),
                "pending reward remains bound to original world"
            );
            File.WriteAllText(Path.Combine(path, "bad.json"), "broken");
            try
            {
                new PurchaseDelivery(Path.Combine(path, "bad.json"));
                throw new Exception("journal corruption accepted");
            }
            catch (ArgumentException) { }
        }

        static void Ui(ContentRegistry content)
        {
            var root = new GameObject("Shop QA");
            var oldLocale = LocalizationSettings.SelectedLocale;
            try
            {
                var game = root.AddComponent<EasyCraftGame>();
                game.enabled = false;
                var world = new GameObject("QA world").AddComponent<VoxelWorld>();
                world.transform.SetParent(root.transform);
                world.Initialize(content, 321, TerrainGenerator.CurrentVersion, true);
                world.enabled = false;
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
                var hud = new GameObject("QA HUD").AddComponent<GameHud>();
                hud.transform.SetParent(root.transform);
                hud.Initialize(player);
                hud.enabled = false;
                var card = Field<RectTransform>(hud, "offerCard");
                Check(card && card.sizeDelta == new Vector2(430, 110), "compact banner");
                Check(
                    hud.GetComponent<UnityEngine.UI.GraphicRaycaster>()
                        && UnityEngine.Object.FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>(),
                    "interactive canvas"
                );
                var button = card.GetComponentsInChildren<UnityEngine.UI.Button>().First();
                button.onClick.Invoke();
                Check(player.ShopOpen && player.MenuOpen, "banner opens shop and frees cursor");
                Check(
                    !Field<UnityEngine.UI.Button>(hud, "shopBuy").interactable,
                    "checkout disabled without store prices"
                );
                foreach (string code in new[] { "ru", "en", "tr" })
                {
                    LocalizationSettings.SelectedLocale =
                        LocalizationSettings.AvailableLocales.GetLocale(code);
                    for (int i = 0; i < 4; i++)
                    {
                        Call(hud, "SelectShopPack", i);
                        Canvas.ForceUpdateCanvases();
                        foreach (
                            var label in Field<RectTransform>(hud, "shopPanel")
                                .GetComponentsInChildren<TextMeshProUGUI>()
                        )
                        {
                            label.ForceMeshUpdate(true);
                            Check(
                                !label.isTextOverflowing,
                                "text fits: " + code + " " + label.text
                            );
                        }
                    }
                }
                LocalizationSettings.SelectedLocale =
                    LocalizationSettings.AvailableLocales.GetLocale("ru");
                Call(hud, "CloseShop");
                Call(hud, "UpdateShop");
                hud.GetType().GetField("offerElapsed", Private).SetValue(hud, 0f);
                hud.GetType().GetField("offerTransition", Private).SetValue(hud, -1f);
                Call(hud, "AdvanceOffer", 59.9f, 1f);
                Check(Field<int>(hud, "offerIndex") == 0, "no early offer change");
                Call(hud, "AdvanceOffer", .33f, 1f);
                Check(Field<int>(hud, "offerIndex") == 1, "offer changes after one minute");
                Call(hud, "AdvanceOffer", .2f, 1f);
                Call(hud, "HideOffer");
                Check(
                    !Field<CanvasGroup>(hud, "offerGroup").blocksRaycasts,
                    "hidden offer does not catch clicks"
                );
                Call(hud, "AdvanceOffer", 60f, 1f);
                Check(
                    Field<int>(hud, "offerIndex") == 2 && !Field<bool>(hud, "offerHidden"),
                    "next minute reveals next pack"
                );
                Call(hud, "AdvanceOffer", .5f, 1f);
                var hover = Field<ShopPointer>(hud, "offerPointer");
                var oldLock = Cursor.lockState;
                Cursor.lockState = CursorLockMode.None;
                Set(hover, "Hovered", true);
                float elapsed = Field<float>(hud, "offerElapsed");
                Call(hud, "UpdateShop");
                Check(Field<float>(hud, "offerElapsed") == elapsed, "hover pauses rotation");
                Set(hover, "Hovered", false);
                Cursor.lockState = oldLock;
                Check(
                    Field<RectTransform>(hud, "settingsButton").anchoredPosition.y <= -138
                        && Field<RectTransform>(hud, "horseButton").anchoredPosition.y <= -198,
                    "utilities below banner"
                );
                hud.GetType().GetField("offerIndex", Private).SetValue(hud, 0);
                Call(hud, "RefreshOffer");
                Render(hud, root, false, 1280, 720, "ShopOffers.png");
                Call(hud, "OpenShop", 3);
                Render(hud, root, true, 1280, 720, "ShopPack.png");
                Render(hud, root, true, 720, 1280, "ShopPortrait.png");
                player.SetMenu(false);
                Call(hud, "UpdateShop");
                Check(
                    !Field<GameObject>(hud, "shopRoot").activeSelf,
                    "escape/menu close dismisses shop"
                );
            }
            finally
            {
                LocalizationSettings.SelectedLocale = oldLocale;
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        static void Render(
            GameHud hud,
            GameObject root,
            bool modal,
            int width,
            int height,
            string filename
        )
        {
            var card = Field<RectTransform>(hud, "offerCard");
            var overlay = Field<GameObject>(hud, "shopRoot");
            foreach (Transform child in hud.transform)
                child.gameObject.SetActive(child == card || child.gameObject == overlay && modal);
            if (modal)
                card.gameObject.SetActive(false);
            void Layer(Transform t)
            {
                t.gameObject.layer = 29;
                foreach (Transform child in t)
                    Layer(child);
            }
            Layer(hud.transform);
            var go = new GameObject("Shop preview camera");
            go.transform.SetParent(root.transform);
            var camera = go.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(80, 148, 177, 255);
            camera.cullingMask = 1 << 29;
            camera.nearClipPlane = .01f;
            camera.farClipPlane = 10;
            var canvas = hud.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1;
            var rt = new RenderTexture(width, height, 24);
            rt.Create();
            camera.targetTexture = rt;
            Canvas.ForceUpdateCanvases();
            Call(hud, "UpdateShop");
            Canvas.ForceUpdateCanvases();
            camera.Render();
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            RenderTexture.active = rt;
            texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            texture.Apply();
            Directory.CreateDirectory("Previews");
            File.WriteAllBytes("Previews/" + filename, texture.EncodeToPNG());
            if (!modal)
            {
                var crop = new Texture2D(470, 146, TextureFormat.RGB24, false);
                crop.ReadPixels(new Rect(width - 470, height - 146, 470, 146), 0, 0);
                crop.Apply();
                File.WriteAllBytes("Previews/ShopBanner.png", crop.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(crop);
            }
            RenderTexture.active = previous;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(texture);
        }
    }
}
