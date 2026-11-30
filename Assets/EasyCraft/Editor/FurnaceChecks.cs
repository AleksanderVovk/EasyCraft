using System;
using System.Linq;
using UnityEngine;

namespace EasyCraft.Editor
{
    public static class FurnaceChecks
    {
        static void Check(bool b, string message)
        {
            if (!b)
                throw new Exception("Furnace check: " + message);
        }

        public static void Run()
        {
            var c = ContentRegistry.Load();
            foreach (var fuel in c.Furnaces.fuels)
            {
                var inv = New(c);
                inv.Slots[0] = new ItemStack { item = "iron_ore", count = 64 };
                inv.Slots[1] = new ItemStack { item = fuel.item, count = 1 };
                var state = new FurnaceState();
                for (int i = 0; i < Mathf.RoundToInt(fuel.seconds * 10); i++)
                    state.Tick(inv, c.Furnaces, c, .1f);
                Check(
                    inv.Slots[2].count == Mathf.FloorToInt((fuel.seconds + .001f) / 10),
                    fuel.item + " smelt yield " + inv.Slots[2].count
                );
                Check(inv.Slots[1].Empty, "fuel consumed once");
                Check(inv.Slots[0].count + inv.Slots[2].count == 64, "raw conservation");
            }
            var blocked = New(c);
            blocked.Slots[0] = new ItemStack { item = "iron_ore", count = 3 };
            blocked.Slots[1] = new ItemStack { item = "coal", count = 1 };
            blocked.Slots[2] = new ItemStack
            {
                item = "iron_ingot",
                count = c.Items["iron_ingot"].maxStack,
            };
            new FurnaceState().Tick(blocked, c.Furnaces, c, 20);
            Check(blocked.Slots[1].count == 1, "blocked output must not ignite new fuel");
            var partial = New(c);
            partial.Slots[0] = new ItemStack { item = "iron_ore", count = 3 };
            partial.Slots[1] = new ItemStack { item = "stick", count = 1 };
            var s = new FurnaceState();
            s.Tick(partial, c.Furnaces, c, 5);
            Check(s.progress == 5 && partial.Slots[2].Empty, "half fuel work");
            var saved = JsonUtility.FromJson<FurnaceState>(JsonUtility.ToJson(s));
            partial.Slots[1] = new ItemStack { item = "stick", count = 1 };
            saved.Tick(partial, c.Furnaces, c, 5);
            Check(partial.Slots[2].count == 1, "resume saved partial progress");
            var p = new Inventory(c);
            p.Add("iron_ore", 10);
            p.Add("coal", 2);
            p.Add("dirt", 5);
            var f = New(c);
            var view = p.OpenWindow(f);
            view.QuickMove(0);
            view.QuickMove(1);
            view.QuickMove(2);
            Check(
                f.Slots[0].item == "iron_ore" && f.Slots[1].item == "coal" && f.Slots[2].Empty,
                "shift routes input/fuel and rejects dirt"
            );
            p.Add("iron_ingot", 1);
            int ingot = Array.FindIndex(p.Slots, x => x.item == "iron_ingot");
            view.SyncWindow();
            view.Click(ingot);
            view.Click(29);
            view.Distribute(new[] { 29 }, false);
            Check(
                f.Slots[2].Empty && view.Cursor.item == "iron_ingot",
                "output rejects insertion and drag"
            );
            view.ReturnCursor();
            f.Slots[2] = new ItemStack { item = "iron_ingot", count = 3 };
            f.SignalChanged();
            view.QuickMove(29);
            Check(f.Slots[2].Empty && p.Count("iron_ingot") == 4, "output extraction");
            view.CloseWindow();
            Check(!c.Recipes.Any(r => r.id == "smelt_iron"), "instant crafting smelt removed");
            Check(c.Blocks["furnace"].storageSlots == 3, "furnace slot count");
            Debug.Log(
                "FURNACE_CHECKS_PASS fuel yields, blocked output, saved progress, slot routing, extraction"
            );
        }

        static Inventory New(ContentRegistry c)
        {
            var f = new Inventory(c, 3);
            f.InsertFilter = (slot, id) =>
                slot == 0
                    ? FurnaceState.Recipe(c.Furnaces, id) != null
                    : slot == 1 && FurnaceState.Fuel(c.Furnaces, id) > 0;
            return f;
        }
    }
}
