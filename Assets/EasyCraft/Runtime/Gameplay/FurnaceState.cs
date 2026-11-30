using System;
using UnityEngine;

namespace EasyCraft
{
    [Serializable]
    public sealed class FurnaceState
    {
        public float burn,
            totalBurn,
            progress;
        public string input;

        public FurnaceState Copy() =>
            new FurnaceState
            {
                burn = burn,
                totalBurn = totalBurn,
                progress = progress,
                input = input,
            };

        public static SmeltDefinition Recipe(FurnaceSettings settings, string id)
        {
            foreach (var r in settings.recipes)
                if (r.input == id)
                    return r;
            return null;
        }

        public static float Fuel(FurnaceSettings settings, string id)
        {
            foreach (var f in settings.fuels)
                if (f.item == id)
                    return f.seconds;
            return 0;
        }

        public void Tick(Inventory inv, FurnaceSettings settings, ContentRegistry content, float dt)
        {
            while (dt > .00001f)
            {
                var raw = inv.Slots[0];
                var fuel = inv.Slots[1];
                var output = inv.Slots[2];
                var recipe = raw.Empty ? null : Recipe(settings, raw.item);
                if (recipe == null || input != raw.item)
                {
                    progress = 0;
                    input = recipe == null ? null : raw.item;
                }
                bool can =
                    recipe != null
                    && (output.Empty || output.item == recipe.result)
                    && output.count + (recipe?.count ?? 0)
                        <= (recipe == null ? 0 : content.Items[recipe.result].maxStack);
                if (burn <= .00001f)
                {
                    burn = 0;
                    float duration = fuel.Empty ? 0 : Fuel(settings, fuel.item);
                    if (!can || duration <= 0)
                        break;
                    burn = totalBurn = duration;
                    if (--fuel.count == 0)
                        fuel.item = null;
                }
                float step = Mathf.Min(dt, burn);
                if (can)
                    step = Mathf.Min(step, Mathf.Max(.00001f, recipe.seconds - progress));
                burn = Mathf.Max(0, burn - step);
                dt -= step;
                if (!can)
                    continue;
                progress += step;
                if (progress + .0005f >= recipe.seconds)
                {
                    progress = 0;
                    if (--raw.count == 0)
                        raw.item = null;
                    output.item = recipe.result;
                    output.count += recipe.count;
                }
            }
        }
    }
}
