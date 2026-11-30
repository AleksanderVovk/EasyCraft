using System;
using System.Collections.Generic;
using System.Text;

namespace EasyCraft
{
    public sealed class CraftCategory
    {
        public readonly string Id;
        readonly string name;
        public string Name => GameText.Get(name);
        public readonly string[] Icons;

        public CraftCategory(string id, string name, params string[] icons)
        {
            Id = id;
            this.name = name;
            Icons = icons;
        }
    }

    /// <summary>Indexes names once. Search and category changes reuse cached craftability.</summary>
    public sealed class RecipeBrowser
    {
        public static readonly CraftCategory[] Categories =
        {
            new CraftCategory("all", GameText.Get("Все")),
            new CraftCategory("tools", GameText.Get("Инструменты"), "wood_pickaxe"),
            new CraftCategory("weapons", GameText.Get("Оружие"), "stone_sword"),
            new CraftCategory("armor", GameText.Get("Броня"), "wood_chestplate"),
            new CraftCategory("blocks", GameText.Get("Блоки"), "cobblestone"),
            new CraftCategory("home", GameText.Get("Дом"), "wooden_crate"),
            new CraftCategory("decor", GameText.Get("Декор"), "wooden_chair"),
            new CraftCategory("food", GameText.Get("Еда"), "apple"),
            new CraftCategory("materials", GameText.Get("Материалы"), "stick"),
        };

        sealed class Entry
        {
            public RecipeDefinition Recipe;
            public string Category,
                Search;
            public bool Available,
                Materials;
        }

        readonly List<Entry> entries = new List<Entry>();
        readonly Dictionary<RecipeDefinition, Entry> lookup =
            new Dictionary<RecipeDefinition, Entry>();

        public static bool HasCategory(string id)
        {
            foreach (var c in Categories)
                if (c.Id == id && id != "all")
                    return true;
            return false;
        }

        public static string InferCategory(ContentRegistry c, RecipeDefinition r)
        {
            if (!string.IsNullOrEmpty(r.category))
                return r.category;
            var item = c.Items[r.result];
            if (ArmorEquipment.Slot(item.armorSlot) >= 0)
                return "armor";
            if (item.tool == "pickaxe" || item.tool == "axe" || item.tool == "shovel")
                return "tools";
            if (item.tool == "sword" || item.id.EndsWith("_sword", StringComparison.Ordinal))
                return "weapons";
            if (item.heal > 0)
                return "food";
            if (!string.IsNullOrEmpty(item.placeBlock))
            {
                var b = c.Blocks[item.placeBlock];
                if (b.IsDecor)
                    return "decor";
                if (
                    b.furnace
                    || b.storageSlots > 0
                    || !string.IsNullOrEmpty(b.furniture)
                    || b.id == "workbench"
                )
                    return "home";
                return "blocks";
            }
            return "materials";
        }

        static string Normalize(string s) => GameText.SearchKey(s);

        public RecipeBrowser(ContentRegistry c)
        {
            foreach (var recipe in c.Recipes)
            {
                var text = new StringBuilder(GameText.Get(recipe.displayName) ?? "");
                text.Append(' ').Append(GameText.Get(c.Items[recipe.result].displayName));
                foreach (var i in recipe.ingredients)
                {
                    text.Append(' ').Append(GameText.Get(c.Items[i.item].displayName));
                    foreach (var alternative in i.alternatives)
                        text.Append(' ').Append(GameText.Get(c.Items[alternative].displayName));
                }
                var entry = new Entry
                {
                    Recipe = recipe,
                    Category = InferCategory(c, recipe),
                    Search = Normalize(text.ToString()),
                };
                entries.Add(entry);
                lookup.Add(recipe, entry);
            }
        }

        public void UpdateAvailability(Inventory inventory)
        {
            foreach (var e in entries)
            {
                e.Materials = true;
                foreach (var i in e.Recipe.ingredients)
                    if (inventory.CountMatching(i) < i.count)
                    {
                        e.Materials = false;
                        break;
                    }
                e.Available = e.Materials && inventory.CanCraft(e.Recipe);
            }
        }

        public bool CanCraft(RecipeDefinition r) => lookup.TryGetValue(r, out var e) && e.Available;

        public bool HasMaterials(RecipeDefinition r) =>
            lookup.TryGetValue(r, out var e) && e.Materials;

        public void Filter(
            string category,
            string query,
            bool onlyAvailable,
            List<RecipeDefinition> result
        )
        {
            result.Clear();
            var words = Normalize(query).Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            for (int pass = 0; pass < (onlyAvailable ? 1 : 2); pass++)
                foreach (var e in entries)
                {
                    if (e.Available != (pass == 0) || category != "all" && e.Category != category)
                        continue;
                    bool match = true;
                    foreach (var word in words)
                        if (e.Search.IndexOf(word, StringComparison.Ordinal) < 0)
                        {
                            match = false;
                            break;
                        }
                    if (match)
                        result.Add(e.Recipe);
                }
        }
    }
}
