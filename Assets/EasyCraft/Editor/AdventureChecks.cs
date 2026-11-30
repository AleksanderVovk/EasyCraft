using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace EasyCraft.Editor
{
    public static class AdventureChecks
    {
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        static void Check(bool value, string name)
        {
            if (!value)
                throw new Exception("Adventure: " + name);
        }

        static void Set(object target, string name, object value) =>
            target
                .GetType()
                .GetField("<" + name + ">k__BackingField", Private)
                .SetValue(target, value);

        static object Call(object target, string name, params object[] args) =>
            target.GetType().GetMethod(name, Private).Invoke(target, args);

        public static void Run()
        {
            var c = ContentRegistry.Load();
            Check(!c.Dragon.spawnEnabled && !c.Dragon.generateDungeon, "dragon remains disabled");
            foreach (var phase in c.OneBlock.phases)
                for (int n = phase.start; n < phase.start + 100; n++)
                {
                    var b = c.Blocks[OneBlockMode.Block(c, 42, n)];
                    Check(b.waterLevel < 0 && !b.lava, "mineable phase blocks");
                }
            Check(
                c.Items["tusk_blade"].damage < c.Items["ruby_sword"].damage
                    && c.Items["tusk_blade"].attackSeconds < c.Animations.swing.duration,
                "fast tusk blade"
            );
            float mammoth = c
                .Items.Values.Where(i => i.armorStyle == "mammoth_hide")
                .Sum(i => i.armorProtection);
            Check(
                mammoth > 0
                    && mammoth
                        < c.Items.Values.Where(i =>
                                i.id.StartsWith("iron_") && !string.IsNullOrEmpty(i.armorSlot)
                            )
                            .Sum(i => i.armorProtection),
                "mammoth vs iron armor"
            );
            string temp = "Temp/AdventureChecks/" + Guid.NewGuid().ToString("N");
            Directory.CreateDirectory(temp);
            var survival = new WorldLibrary(temp + "/Survival", temp + "/absent.json");
            var one = new WorldLibrary(temp + "/OneBlock", temp + "/absent.json", true);
            survival.Create("Survival A");
            survival.Create("Survival B");
            one.Create("One A");
            one.Create("One B");
            Check(
                survival.Worlds.Count == 2
                    && one.Worlds.Count == 2
                    && one.Get(1).oneBlock
                    && !survival.Get(1).oneBlock
                    && survival.SavePath(1) != one.SavePath(1),
                "two independent saves per mode"
            );
            one.Delete(1);
            Check(
                one.Worlds.Count == 1
                    && survival.Worlds.Count == 2
                    && one.Create("Replacement").id == 1,
                "independent deletion/recreation"
            );
            var root = new GameObject("Adventure QA");
            var existingWorlds = UnityEngine.Object.FindObjectsByType<VoxelWorld>(
                FindObjectsSortMode.None
            );
            foreach (var existing in existingWorlds)
                existing.gameObject.SetActive(false);
            try
            {
                var game = root.AddComponent<EasyCraftGame>();
                game.enabled = false;
                var world = new GameObject("OneBlock QA World").AddComponent<VoxelWorld>();
                world.transform.SetParent(root.transform);
                world.Initialize(c, 1729, TerrainGenerator.CurrentVersion, true);
                world.enabled = false;
                Set(game, "World", world);
                world.EnsureChunk(Vector2Int.zero);
                Check(
                    world.Sample(OneBlockMode.Anchor) == c.BlockId("grass")
                        && world.Sample(OneBlockMode.Anchor + Vector3Int.down) == 0
                        && world.Sample(new Vector3Int(12, 10, 12)) == 0,
                    "void and infinite block"
                );
                var player = new GameObject("QA player").AddComponent<PlayerController>();
                player.transform.SetParent(root.transform);
                player.Initialize(world, new Inventory(c), new Vector3(.5f, 90, -3), null);
                player.enabled = false;
                Set(game, "Player", player);
                var sound = root.AddComponent<SoundService>();
                sound.Initialize(player);
                Set(game, "Audio", sound);
                var drops = root.AddComponent<DroppedItemSystem>();
                drops.Initialize(player, null);
                drops.enabled = false;
                Set(game, "Drops", drops);
                var nav = root.AddComponent<MobNavigation>();
                nav.Initialize(world);
                nav.enabled = false;
                Set(game, "Navigation", nav);
                var storage = root.AddComponent<StorageService>();
                storage.Initialize(game, null);
                storage.enabled = false;
                Set(game, "Storage", storage);
                var spawner = root.AddComponent<MobSpawner>();
                spawner.World = world;
                spawner.Player = player;
                spawner.enabled = false;
                Set(game, "Spawner", spawner);
                var mode = root.AddComponent<OneBlockMode>();
                mode.Initialize(game, 0);
                for (int n = 1; n <= 50; n++)
                {
                    Check(world.SetBlock(OneBlockMode.Anchor, "air"), "break one block " + n);
                    Check(
                        world.Sample(OneBlockMode.Anchor) != 0 && mode.Mined == n,
                        "regeneration " + n
                    );
                }
                Check(
                    c.Block(world.Sample(OneBlockMode.Anchor)).storageSlots > 0
                        && storage.GetOrCreate(OneBlockMode.Anchor).Count("apple") == 3,
                    "phase chest is filled immediately"
                );
                var fishing = root.AddComponent<FishingSystem>();
                fishing.Initialize(game, null);
                fishing.enabled = false;
                Set(game, "Fishing", fishing);
                player.Inventory.Add("fishing_net", 1);
                var water = new Vector3Int(3, 88, 0);
                world.SetBlock(water, "water");
                Check(
                    fishing.PlaceNet(water) && player.Inventory.Count("fishing_net") == 0,
                    "net placement consumes one item"
                );
                var deadlines = fishing.Snapshot();
                Check(deadlines.Count == 1, "net registered");
                deadlines[0].due = 1;
                Call(fishing, "TickNets");
                Check(
                    storage.GetOrCreate(water + Vector3Int.up).Slots.Sum(s => s.count) == 1
                        && fishing.Snapshot()[0].due > DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                    "net catches fish and reschedules"
                );
                int caught = player.Inventory.Count("fish_perch");
                Call(fishing, "FlyFish", "fish_perch", (Vector3)water);
                fishing.CollectPending();
                fishing.CollectPending();
                Check(
                    player.Inventory.Count("fish_perch") == caught + 1,
                    "catch awarded exactly once"
                );
                var stateField = typeof(FishingSystem).GetField("state", Private);
                var timerField = typeof(FishingSystem).GetField("timer", Private);
                typeof(FishingSystem)
                    .GetField("fish", Private)
                    .SetValue(fishing, c.Fishing.fish[0]);
                typeof(FishingSystem).GetField("fishPhase", Private).SetValue(fishing, 0f);
                stateField.SetValue(fishing, 3);
                Set(fishing, "Progress", .4f);
                Set(fishing, "BarPosition", .4f);
                for (int frame = 1; frame < 3000 && fishing.Active; frame++)
                {
                    timerField.SetValue(fishing, frame * .02f);
                    float velocity = (float)
                        typeof(FishingSystem).GetField("barVelocity", Private).GetValue(fishing);
                    float desired =
                        .5f
                        + Mathf.Sin(frame * .02f * (1 + c.Fishing.fish[0].difficulty)) * .32f
                        + Mathf.Sin(frame * .02f * 2.7f) * .1f;
                    Call(
                        fishing,
                        "StepMinigame",
                        .02f,
                        desired > fishing.BarPosition + velocity * .18f
                    );
                }
                Check(!fishing.Active && fishing.Progress >= 1, "fishing minigame can be won");
                fishing.CollectPending();
                stateField.SetValue(fishing, 3);
                Set(fishing, "Progress", .4f);
                Set(fishing, "BarPosition", .4f);
                int beforeFailed = player.Inventory.Count("fish_perch");
                for (int frame = 1; frame < 3000 && fishing.Active; frame++)
                {
                    timerField.SetValue(fishing, frame * .02f);
                    Call(fishing, "StepMinigame", .02f, false);
                }
                Check(
                    !fishing.Active
                        && fishing.Progress < 1
                        && player.Inventory.Count("fish_perch") == beforeFailed,
                    "failed fishing grants no fish"
                );
                player.Armor.Inventory.Slots[1] = new ItemStack { item = "eagle_cloak", count = 1 };
                player.Armor.Inventory.SignalChanged();
                typeof(PlayerController).GetField("verticalSpeed", Private).SetValue(player, -25f);
                Call(player, "ApplyAirTalismans", false, false, Vector3.zero, .02f);
                Check(
                    (float)
                        typeof(PlayerController).GetField("verticalSpeed", Private).GetValue(player)
                        >= -2.5f,
                    "eagle glide works even without movement input"
                );
                var save = new SaveService(Path.GetFullPath(temp + "/game.json"));
                save.Save(world, player);
                var restored = save.Load();
                Check(
                    restored.oneBlock
                        && restored.oneBlockMined == 50
                        && restored.fishingNets.Count == 1,
                    "OneBlock progress and net deadlines persist"
                );
                var restoredWorld = new GameObject("Restored world").AddComponent<VoxelWorld>();
                restoredWorld.transform.SetParent(root.transform);
                restoredWorld.Initialize(
                    c,
                    restored.seed,
                    restored.generationVersion,
                    restored.oneBlock,
                    restored.oneBlockMined
                );
                restoredWorld.enabled = false;
                foreach (var edit in restored.edits)
                    restoredWorld.RestoreEdit(new Vector3Int(edit.x, edit.y, edit.z), edit.block);
                Check(
                    restoredWorld.Sample(OneBlockMode.Anchor) == world.Sample(OneBlockMode.Anchor),
                    "restored infinite block"
                );
                world.SetBlock(water + Vector3Int.up, "air");
                Check(fishing.Snapshot().Count == 0, "breaking net removes timer");
                Check(
                    c.Fishing.fish.Count(f => !f.lava) == 10
                        && c.Fishing.fish.Select(f => f.item).Distinct().Count() == 14
                        && c.Fishing.fish.Select(f => c.Items[f.item].heal).Distinct().Count() > 4,
                    "ten distinct food fish"
                );
                var rolled = new System.Collections.Generic.HashSet<string>();
                for (int i = 0; i < 10000; i++)
                    rolled.Add(fishing.Roll().item);
                Check(rolled.Count == 10, "all fish obtainable");
                string[] ids =
                {
                    "boar",
                    "mammoth",
                    "eagle",
                    "cave_gnome",
                    "skeleton_miner",
                    "lion",
                };
                for (int i = 0; i < ids.Length; i++)
                {
                    var mob = (MobActor)Call(
                        spawner,
                        "Spawn",
                        c.Mobs[ids[i]],
                        new Vector3(i * 8, 110, 12)
                    );
                    mob.enabled = false;
                    var skin = mob.GetComponentInChildren<SkinnedMeshRenderer>();
                    Check(
                        skin && skin.sharedMesh.vertexCount >= 400 && skin.bones.Length >= 7,
                        "rigged model " + ids[i]
                    );
                    Check(
                        mob.GetComponentsInChildren<BoxCollider>().Length >= 2,
                        "hitboxes " + ids[i]
                    );
                    foreach (
                        string cue in new[]
                        {
                            mob.Definition.ambientCue,
                            mob.Definition.hurtCue,
                            mob.Definition.attackCue,
                        }
                    )
                    {
                        var definition = c.Sounds.cues.First(s => s.id == cue);
                        foreach (string clip in definition.clips)
                        {
                            var audio = Resources.Load<AudioClip>("Audio/" + clip);
                            Check(audio && audio.length > .1f, "downloaded audio " + clip);
                        }
                    }
                    if (ids[i] == "cave_gnome" || ids[i] == "skeleton_miner")
                        Check(
                            mob.transform.Find("Mob Model/Arm 5/Miner pickaxe"),
                            "held pickaxe " + ids[i]
                        );
                    if (ids[i] == "mammoth")
                        Check(
                            skin.localBounds.Contains(skin.sharedMesh.bounds.max)
                                && skin.sharedMesh.bounds.size.y > 3,
                            "large mammoth bounds"
                        );
                    if (ids[i] == "lion")
                        Check(
                            mob.Definition.loot.Length == 0
                                && string.IsNullOrEmpty(mob.Definition.dropItem),
                            "lion has no loot"
                        );
                    if (ids[i] == "boar")
                    {
                        Call(
                            mob,
                            "HitWith",
                            c.Items["eagle_dagger"],
                            Vector3.zero,
                            default(Fusion.PlayerRef)
                        );
                        Check(
                            (float)typeof(MobActor).GetField("verticalSpeed", Private).GetValue(mob)
                                >= 8,
                            "dagger launches enemies"
                        );
                    }
                }
                var tusk = c.Mobs["mammoth"].loot.First(l => l.item == "mammoth_tusk");
                Check(Mathf.Abs(tusk.chance - .15f) < .001f, "15 percent tusk drop");
                RenderModels(spawner, ids);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                foreach (var existing in existingWorlds)
                    if (existing)
                        existing.gameObject.SetActive(true);
            }
            LocalizationChecks.Run();
            WebContentPreparation.Prepare();
            Debug.Log(
                "ADVENTURE_CHECKS_PASS: separate 2+2 world slots, regeneration/chests, save roundtrip, fishing net/catch conservation, all ten fish, six rigs/hitboxes, licensed sounds, equipment, loot and launch."
            );
        }

        static void RenderModels(MobSpawner spawner, string[] ids)
        {
            var sheet = new Texture2D(1440, 720, TextureFormat.RGB24, false);
            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;
            var rt = new RenderTexture(480, 360, 24);
            rt.Create();
            var go = new GameObject("QA camera");
            var camera = go.AddComponent<Camera>();
            camera.targetTexture = rt;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(39, 45, 53, 255);
            camera.orthographic = true;
            camera.nearClipPlane = .05f;
            camera.farClipPlane = 100;
            try
            {
                for (int i = 0; i < ids.Length; i++)
                {
                    var actor = spawner
                        .GetComponentsInChildren<MobActor>()
                        .First(a => a.Definition.id == ids[i]);
                    var renderer = actor.GetComponentInChildren<SkinnedMeshRenderer>();
                    var bounds = renderer.bounds;
                    camera.orthographicSize = Mathf.Max(
                        .9f,
                        Mathf.Max(bounds.size.y, bounds.size.z) * .58f
                    );
                    var center = bounds.center;
                    camera.transform.position = center + new Vector3(5, 2.5f, 7).normalized * 12;
                    camera.transform.LookAt(center);
                    camera.Render();
                    RenderTexture.active = rt;
                    sheet.ReadPixels(new Rect(0, 0, 480, 360), (i % 3) * 480, (1 - i / 3) * 360);
                    RenderTexture.active = null;
                }
                sheet.Apply();
                File.WriteAllBytes("Temp/adventure-mobs.png", sheet.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = null;
                RenderSettings.fog = fog;
                UnityEngine.Object.DestroyImmediate(go);
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(sheet);
            }
        }
    }
}
