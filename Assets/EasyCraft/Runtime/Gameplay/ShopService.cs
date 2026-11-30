using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Purchasing;
using UnityEngine.Purchasing.Security;

namespace EasyCraft
{
    /// <summary>Unity IAP 5 Google Play bridge. Unsupported builds never open a fake checkout.</summary>
    public sealed class ShopService : MonoBehaviour
    {
        EasyCraftGame game;
        StoreController store;
        PurchaseDelivery delivery;
        CrossPlatformValidator validator;
        readonly Dictionary<string, PendingOrder> pending = new Dictionary<string, PendingOrder>();
        readonly HashSet<string> confirming = new HashSet<string>();
        public readonly List<string> Granted = new List<string>();
        public ShopCatalog Catalog { get; private set; }
        public bool Busy { get; private set; }
        public bool ProductsReady { get; private set; }
        public string Status { get; private set; } = "Подключение магазина…";
        public bool IsTest =>
            Application.isEditor && Catalog != null && Catalog.editorTestPurchases;
        public event Action Changed;

        public void Initialize(EasyCraftGame game, SaveData save)
        {
            this.game = game;
            Catalog = game.World.Content.Shop;
            if (save?.purchaseTransactions != null)
                Granted.AddRange(save.purchaseTransactions);
            if (!Catalog.enabled)
                return;
            Connect();
        }

        void Report(string value)
        {
            Status = value;
            Changed?.Invoke();
        }

        async void Connect()
        {
            try
            {
                delivery = new PurchaseDelivery();
                if (Application.isEditor)
                {
                    if (!IsTest)
                    {
                        Report("Тестовые покупки выключены");
                        return;
                    }
                }
                else if (Application.platform == RuntimePlatform.Android)
                {
                    if (string.IsNullOrWhiteSpace(Catalog.googlePlayPublicKey))
                    {
                        Report("Магазин ещё не настроен");
                        return;
                    }
                    validator = new CrossPlatformValidator(
                        Convert.FromBase64String(Catalog.googlePlayPublicKey),
                        Application.identifier
                    );
                }
                else
                {
                    Report("Покупки недоступны на этой платформе");
                    return;
                }
                store = UnityIAPServices.StoreController();
                store.OnStoreConnected += Connected;
                store.OnStoreDisconnected += Disconnected;
                store.OnProductsFetched += ProductsFetched;
                store.OnProductsFetchFailed += ProductsFailed;
                store.OnPurchasePending += PurchasePending;
                store.OnPurchaseConfirmed += PurchaseConfirmed;
                store.OnPurchaseFailed += PurchaseFailed;
                store.OnPurchaseDeferred += PurchaseDeferred;
                store.OnPurchasesFetched += PurchasesFetched;
                store.OnPurchasesFetchFailed += PurchasesFailed;
                store.OnAuthAccountChanged += AccountChanged;
                store.ProcessPendingOrdersOnPurchasesFetched(true);
                await store.Connect();
            }
            catch (Exception e)
            {
                Debug.LogWarning("EasyCraft shop initialization: " + e.Message);
                Report("Магазин недоступен. Попробуйте позже");
            }
        }

        void Connected() =>
            store.FetchProducts(
                Catalog
                    .packs.Select(p => new ProductDefinition(p.productId, ProductType.Consumable))
                    .ToList()
            );

        void Disconnected(StoreConnectionFailureDescription failure)
        {
            ProductsReady = false;
            Busy = false;
            Report("Нет соединения с магазином");
        }

        void ProductsFetched(List<Product> products)
        {
            ProductsReady = true;
            Report(IsTest ? "Тестовый магазин — деньги не списываются" : "");
            store.FetchPurchases();
        }

        void ProductsFailed(ProductFetchFailed failure)
        {
            ProductsReady = false;
            Report("Не удалось загрузить цены");
        }

        void PurchasesFetched(Orders orders)
        {
            Changed?.Invoke();
        }

        void PurchasesFailed(PurchasesFetchFailureDescription failure) =>
            Report("Не удалось проверить ожидающие покупки");

        void AccountChanged()
        {
            ProductsReady = false;
            Busy = false;
            Connected();
        }

        public string Price(ShopPack pack) =>
            IsTest ? pack.referencePriceRub + " ₽"
            : ProductsReady ? store?.GetProductById(pack.productId)?.metadata?.localizedPriceString
            : null;

        public bool CanBuy(ShopPack pack) =>
            pack != null
            && ProductsReady
            && !Busy
            && pending.Count == 0
            && game
            && game.IsReady
            && store.GetProductById(pack.productId)?.availableToPurchase == true
            && game.Player.Inventory.CanAddBundle(pack.rewards);

        public void Buy(ShopPack pack)
        {
            if (!CanBuy(pack))
                return;
            Busy = true;
            Report("Ожидаем подтверждение покупки…");
            try
            {
                store.PurchaseProduct(pack.productId);
            }
            catch (Exception e)
            {
                Busy = false;
                Debug.LogWarning("EasyCraft shop checkout: " + e.Message);
                Report("Покупка не завершена");
            }
        }

        bool Validate(PendingOrder order, ShopPack pack)
        {
            var cart = order.CartOrdered.Items().ToList();
            if (
                cart.Count != 1
                || cart[0].Quantity != 1
                || cart[0].Product.definition.id != pack.productId
                || string.IsNullOrWhiteSpace(order.Info.TransactionID)
            )
                return false;
            if (IsTest)
                return true;
            return validator != null
                && validator
                    .Validate(order.Info.Receipt)
                    .Any(r =>
                        r.productID == pack.productId && r.transactionID == order.Info.TransactionID
                    );
        }

        void PurchasePending(PendingOrder order)
        {
            try
            {
                var pack = Catalog.Find(
                    order.CartOrdered.Items().FirstOrDefault()?.Product.definition.id
                );
                if (pack == null || !Validate(order, pack))
                {
                    Busy = false;
                    Report("Не удалось проверить покупку. Награда ожидает проверки");
                    return;
                }
                pending[order.Info.TransactionID] = order;
                TryDeliverPending();
            }
            catch (Exception e)
            {
                Busy = false;
                Debug.LogWarning("EasyCraft receipt validation: " + e.Message);
                Report("Не удалось проверить покупку. Награда ожидает проверки");
            }
        }

        void TryDeliverPending()
        {
            if (
                !game
                || !game.IsReady
                || game.Player.MenuOpen && game.Player.Inventory.Cursor?.Empty == false
            )
                return;
            foreach (var pair in pending.ToArray())
            {
                if (confirming.Contains(pair.Key))
                    continue;
                try
                {
                    var pack = Catalog.Find(
                        pair.Value.CartOrdered.Items().First().Product.definition.id
                    );
                    if (
                        !delivery.TryDeliver(
                            pair.Key,
                            pack,
                            game.Player.Inventory,
                            Granted,
                            game.Saves.Path,
                            () => game.Saves.Save(game.World, game.Player),
                            out var reason
                        )
                    )
                    {
                        Busy = false;
                        Report(reason);
                        continue;
                    }
                    confirming.Add(pair.Key);
                    store.ConfirmPurchase(pair.Value);
                    Busy = false;
                    Report("Набор добавлен в инвентарь");
                }
                catch (Exception e)
                {
                    confirming.Remove(pair.Key);
                    Busy = false;
                    Debug.LogWarning("EasyCraft purchase delivery: " + e.Message);
                    Report("Не удалось сохранить набор. Повторим выдачу");
                }
            }
        }

        float nextRetry;

        void Update()
        {
            if (pending.Count > 0 && Time.unscaledTime >= nextRetry)
            {
                nextRetry = Time.unscaledTime + 2;
                TryDeliverPending();
            }
        }

        void PurchaseConfirmed(Order order)
        {
            confirming.Remove(order.Info.TransactionID);
            if (order is FailedOrder)
            {
                Busy = false;
                Report("Набор сохранён. Подтверждение магазина будет повторено");
                return;
            }
            pending.Remove(order.Info.TransactionID);
            Busy = false;
            Changed?.Invoke();
        }

        void PurchaseFailed(FailedOrder order)
        {
            Busy = false;
            Report(
                order.FailureReason == PurchaseFailureReason.UserCancelled
                    ? "Покупка отменена"
                    : "Покупка не завершена"
            );
        }

        void PurchaseDeferred(DeferredOrder order)
        {
            Busy = false;
            Report("Покупка ожидает одобрения");
        }

        void OnDestroy()
        {
            if (store == null)
                return;
            store.OnStoreConnected -= Connected;
            store.OnStoreDisconnected -= Disconnected;
            store.OnProductsFetched -= ProductsFetched;
            store.OnProductsFetchFailed -= ProductsFailed;
            store.OnPurchasePending -= PurchasePending;
            store.OnPurchaseConfirmed -= PurchaseConfirmed;
            store.OnPurchaseFailed -= PurchaseFailed;
            store.OnPurchaseDeferred -= PurchaseDeferred;
            store.OnPurchasesFetched -= PurchasesFetched;
            store.OnPurchasesFetchFailed -= PurchasesFailed;
            store.OnAuthAccountChanged -= AccountChanged;
        }
    }
}
