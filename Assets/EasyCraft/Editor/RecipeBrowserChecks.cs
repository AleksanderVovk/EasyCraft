using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace EasyCraft.Editor
{
    public static class RecipeBrowserChecks
    {
        static void Check(bool ok, string message)
        {
            if (!ok)
                throw new Exception("Recipe browser check: " + message);
        }

        public static void Run()
        {
            var c = ContentRegistry.Load();
            var inventory = new Inventory(c);
            var browser = new RecipeBrowser(c);
            var list = new List<RecipeDefinition>();
            browser.UpdateAvailability(inventory);
            browser.Filter("all", "", false, list);
            Check(list.Count == c.Recipes.Length, "all recipes present");
            browser.Filter("all", "", true, list);
            Check(list.Count == 0, "empty inventory available filter");
            browser.Filter("tools", "", false, list);
            Check(
                list.Count == c.Recipes.Count(r => RecipeBrowser.InferCategory(c, r) == "tools")
                    && list.Any(r => r.result == "bucket")
                    && list.Any(r => r.result == "watering_can")
                    && list.All(r => c.Items[r.result].tool != "sword"),
                "tool category"
            );
            browser.Filter("all", "  КИРКА  ", false, list);
            Check(
                list.Count == 5 && list.All(r => r.result.EndsWith("pickaxe")),
                "case insensitive search"
            );
            browser.Filter("all", "железная кирка", false, list);
            Check(list.Count == 1 && list[0].result == "iron_pickaxe", "multiword search");
            browser.Filter("food", "кирка", false, list);
            Check(list.Count == 0, "combined category and search");
            browser.Filter("all", "несуществующий рецепт", false, list);
            Check(list.Count == 0, "empty search state");
            browser.Filter("all", "булыжник", false, list);
            Check(
                list.Any(r => r.id == "stone_pickaxe")
                    && list.Any(r => r.id == "furnace_cobblestone"),
                "ingredient search"
            );
            inventory.Add("oak_log", 1);
            browser.UpdateAvailability(inventory);
            browser.Filter("all", "", false, list);
            Check(list[0].id == "planks" && browser.CanCraft(list[0]), "available recipes first");
            browser.Filter("all", "", true, list);
            Check(list.Count == 1 && list[0].id == "planks", "exact available set");
            Check(inventory.Craft(list[0]), "craft filtered recipe");
            browser.UpdateAvailability(inventory);
            browser.Filter("all", "", true, list);
            Check(
                list.Any(r => r.id == "sticks") && !list.Any(r => r.id == "planks"),
                "availability updates after craft"
            );
            c.Recipes[0].displayName = "Берёзовые доски";
            var folded = new RecipeBrowser(c);
            folded.UpdateAvailability(inventory);
            folded.Filter("all", "березовые", false, list);
            Check(list.Any(r => r.id == "planks"), "yo letter normalized");
            var r0 = new RecipeDefinition { result = "wood_pickaxe" };
            Check(RecipeBrowser.InferCategory(c, r0) == "tools", "new recipes infer category");
            var mixed = new Inventory(c);
            mixed.Add("pine_log", 1);
            var pine = c.Recipes.Single(r => r.id == "pine_planks");
            Check(
                mixed.Craft(pine)
                    && mixed.Count("pine_planks") == 4
                    && mixed.Count("oak_planks") == 0,
                "pine logs make pine planks"
            );
            mixed.Add("oak_planks", 3);
            Check(
                !c.Recipes.Any(r => r.result == "workbench"),
                "workbench is absent from crafting"
            );
            var crate = c.Recipes.Single(r => r.id == "wooden_crate");
            Check(
                !mixed.Craft(crate)
                    && mixed.Count("pine_planks") == 4
                    && mixed.Count("oak_planks") == 3,
                "insufficient mixed planks are preserved"
            );
            mixed.Add("oak_planks", 1);
            browser.UpdateAvailability(mixed);
            browser.Filter("home", "еловые доски", true, list);
            Check(
                list.Contains(crate)
                    && mixed.Craft(crate)
                    && mixed.Count("pine_planks") == 0
                    && mixed.Count("oak_planks") == 0,
                "alternative search, availability and mixed plank consumption"
            );
            Debug.Log(
                "RECIPE_BROWSER_PASS: categories, case/yo/multiword and ingredient search, empty state, availability, craft refresh, stable available-first order."
            );
        }
    }
}
