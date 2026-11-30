using UnityEngine;

namespace EasyCraft
{
    public sealed partial class PlayerController
    {
        internal const int TradePaymentSlots = 2;
        Inventory tradePayment;
        bool tradeReturnPending,
            tradeInventoryChanged;
        internal Inventory TradeInventory { get; private set; }
        internal RecipeDefinition TradeOffer { get; private set; }
        internal ItemStack[] TradePayment => tradePayment.Slots;

        void InitializeTrade(ItemStack[] saved)
        {
            tradePayment = new Inventory(World.Content, TradePaymentSlots);
            tradePayment.Restore(saved);
            tradePayment.InsertFilter = (slot, item) =>
                TradeOffer != null
                && slot < TradeOffer.ingredients.Length
                && TradeOffer.ingredients[slot].Accepts(item);
            TradeInventory = Inventory.OpenWindow(tradePayment);
            Inventory.Changed += () => tradeInventoryChanged = true;
            ReturnTradePayment();
        }

        bool OpenTrade(MobActor merchant)
        {
            if (!CanTradeWith(merchant) || World.Content.Trades.Length == 0)
                return false;
            TradingMerchant = merchant;
            SelectTrade(World.Content.Trades[0]);
            SetMenu(true);
            return true;
        }

        internal bool SelectTrade(RecipeDefinition offer)
        {
            if (
                !CanTradeWith(TradingMerchant)
                || System.Array.IndexOf(World.Content.Trades, offer) < 0
            )
                return false;
            if (TradeOffer == offer)
                return true;
            if (!ReturnTradePayment())
                return false;
            TradeOffer = offer;
            return true;
        }

        internal bool Trade() =>
            MenuOpen && CanTradeWith(TradingMerchant) && TradeInventory.TakeTrade(TradeOffer);

        void CloseTrade()
        {
            if (TradingMerchant is null)
                return;
            TradingMerchant = null;
            TradeOffer = null;
            Inventory.ReturnCursor();
            if (!ReturnTradePayment())
                Notify(GameText.Get("Оплата вернётся, когда в рюкзаке будет место"));
        }

        bool ReturnTradePayment()
        {
            TradeInventory.SyncWindow();
            for (int i = 0; i < tradePayment.Slots.Length; i++)
                TradeInventory.QuickMove(Inventory.SlotCount + i);
            tradeInventoryChanged = false;
            tradeReturnPending = System.Array.Exists(tradePayment.Slots, stack => !stack.Empty);
            return !tradeReturnPending;
        }

        internal void CallMerchant()
        {
            if (!AdminMenuOpen || !CanUseAdmin)
                return;
            if (game.Spawner && game.Spawner.CallMerchant(transform.position))
                SetAdminMenu(false);
            else
                Notify(GameText.Get("Торговцу нужно свободное место поблизости"));
        }
    }
}
