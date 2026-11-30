using System;
using System.Collections.Generic;
using System.IO;

namespace EasyCraft
{
    [Serializable]
    public sealed class ShopReward
    {
        public string item;
        public int count = 1;
    }

    [Serializable]
    public sealed class ShopPack
    {
        public string productId,
            name;
        public int referencePriceRub;
        public ShopReward[] rewards;
    }

    [Serializable]
    public sealed class ShopCatalog
    {
        public bool enabled = true,
            editorTestPurchases;
        public float rotationSeconds = 60;
        public string googlePlayPublicKey = "";
        public ShopPack[] packs = Array.Empty<ShopPack>();

        public ShopPack Find(string id) => Array.Find(packs, p => p.productId == id);

        public void Validate(ContentRegistry content)
        {
            if (rotationSeconds < 10 || rotationSeconds > 3600 || packs == null)
                throw new InvalidDataException("Invalid shop settings");
            var ids = new HashSet<string>();
            foreach (var pack in packs)
            {
                if (
                    pack == null
                    || string.IsNullOrWhiteSpace(pack.productId)
                    || !ids.Add(pack.productId)
                    || string.IsNullOrWhiteSpace(pack.name)
                    || pack.referencePriceRub <= 0
                    || pack.rewards == null
                    || pack.rewards.Length == 0
                    || pack.rewards.Length > 12
                )
                    throw new InvalidDataException("Invalid shop pack");
                foreach (var reward in pack.rewards)
                    if (
                        reward == null
                        || !content.Items.TryGetValue(reward.item ?? "", out var item)
                        || reward.count <= 0
                        || reward.count > item.maxStack
                    )
                        throw new InvalidDataException("Invalid shop reward: " + reward?.item);
            }
        }
    }
}
