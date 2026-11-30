using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace EasyCraft
{
    [Serializable]
    public sealed class FishDefinition
    {
        public string item;
        public int weight = 1;
        public float difficulty = .5f;
        public bool lava;
        public int minGrams = 100,
            commonGrams = 1000,
            maxGrams = 5000;
    }

    [Serializable]
    public sealed class FishingSettings
    {
        public FishDefinition[] fish;
        public float minWait = 3,
            maxWait = 8,
            netMinSeconds = 35,
            netMaxSeconds = 90;
    }

    [Serializable]
    public sealed class FishingNetData
    {
        public Vector3Int cell;
        public long due;
    }

    [DefaultExecutionOrder(40)]
    public sealed partial class FishingSystem : MonoBehaviour
    {
        EasyCraftGame game;
        FishingSettings settings;
        readonly Dictionary<Vector3Int, FishingNetData> nets =
            new Dictionary<Vector3Int, FishingNetData>();
        readonly Dictionary<string, Mesh> fishMeshes = new Dictionary<string, Mesh>();
        readonly List<Vector3Int> remove = new List<Vector3Int>();
        ThirdPersonView thirdPerson;
        LineRenderer line;
        GameObject bobber,
            catchView;
        Mesh bobberMesh;
        Material markerMaterial;
        Vector3 origin,
            landing,
            catchOrigin;
        float timer,
            wait,
            fishPhase,
            barVelocity,
            elapsed,
            flightTime;
        int state;
        FishDefinition fish;
        string flyingFish;
        bool inputHeld,
            castLava;
        int hookedGrams,
            flyingGrams;
        float nextNetTick;
        public bool Minigame => state == 3;
        public bool Active => state != 0;
        public float FishPosition { get; private set; }
        public float BarPosition { get; private set; }
        public float Progress { get; private set; }
        public string FishItem => fish?.item;
        bool Authority =>
            !game.Online || game.GetComponent<FusionSession>().Runner.IsSharedModeMasterClient;

        public void Hold(bool value) => inputHeld = value;

        public void Initialize(
            EasyCraftGame owner,
            List<FishingNetData> saved,
            List<FishingRecord> savedRecords = null
        )
        {
            game = owner;
            settings = owner.World.Content.Fishing;
            game.World.BlockReplaced += Changed;
            if (saved != null)
                foreach (var data in saved)
                    if (data != null)
                        nets[data.cell] = data;
            RestoreRecords(savedRecords);
        }

        public List<FishingNetData> Snapshot() => new List<FishingNetData>(nets.Values);

        public FishDefinition Roll(bool lava = false)
        {
            int total = 0;
            foreach (var f in settings.fish)
                if (f.lava == lava)
                    total += f.weight;
            if (total <= 0)
                throw new InvalidOperationException("No fish for liquid");
            int roll = UnityEngine.Random.Range(0, total);
            foreach (var f in settings.fish)
                if (f.lava == lava)
                {
                    roll -= f.weight;
                    if (roll < 0)
                        return f;
                }
            throw new InvalidOperationException("Invalid fish weights");
        }

        void Changed(Vector3Int cell, ushort before, ushort after)
        {
            if (game.World.Content.Block(after).id == "fishing_net")
                nets[cell] = new FishingNetData { cell = cell, due = NextNet() };
            else if (game.World.Content.Block(before).id == "fishing_net")
                nets.Remove(cell);
        }

        long NextNet() =>
            DateTimeOffset.UtcNow.ToUnixTimeSeconds()
            + UnityEngine.Random.Range(
                (int)settings.netMinSeconds,
                (int)settings.netMaxSeconds + 1
            );

        public bool PlaceNet(Vector3Int water)
        {
            var world = game.World;
            var cell = water + Vector3Int.up;
            if (
                (
                    (Vector3)water + Vector3.one * .5f - game.Player.View.transform.position
                ).sqrMagnitude > Mathf.Pow(world.Content.Settings.reach + 1, 2)
            )
                return false;
            if (
                !FluidService.IsWater(world.Content.Block(world.Sample(water)))
                || world.Sample(cell) != 0
                || !world.IsLoaded(cell)
                || game.Player.HeldItem?.id != "fishing_net"
            )
                return false;
            var eye = game.Player.View.transform.position;
            var center = (Vector3)cell + new Vector3(.5f, .06f, .5f);
            if (
                Physics.Linecast(
                    eye,
                    center,
                    out var wall,
                    ~((1 << 31) | AnimalModel.HitboxMask),
                    QueryTriggerInteraction.Ignore
                )
                && wall.collider.GetComponent<VoxelChunk>()
                && Vector3.Distance(wall.point, center) > .2f
            )
                return false;
            if (
                PlayerController.PlacementBlocked(
                    world,
                    cell,
                    world.Content.Blocks["fishing_net"],
                    .025f
                )
            )
                return false;
            if (game.Online)
            {
                game.GetComponent<FusionSession>().RequestPlace(cell, "fishing_net");
                return true;
            }
            if (!world.SetBlock(cell, "fishing_net"))
                return false;
            game.Player.Inventory.RemoveAt(game.Player.SelectedSlot);
            return true;
        }

        public void Cast(Ray ray)
        {
            if (Active)
            {
                Cancel();
                return;
            }
            var world = game.World;
            if (!FluidService.Raycast(world, ray, 18, out var cell))
                return;
            var liquid = world.Content.Block(world.Sample(cell));
            if (!FluidService.IsWater(liquid) && !liquid.lava)
                return;
            castLava = liquid.lava;
            hookedGrams = 0;
            landing =
                (Vector3)cell
                + new Vector3(
                    .5f,
                    FluidService.Height(world, cell, world.Content.Block(world.Sample(cell))),
                    .5f
                );
            if (
                Physics.Linecast(
                    ray.origin,
                    landing,
                    out var hit,
                    ~((1 << 31) | AnimalModel.HitboxMask),
                    QueryTriggerInteraction.Ignore
                )
                && hit.collider.GetComponent<VoxelChunk>()
                && Vector3.Distance(hit.point, landing) > .3f
            )
                return;
            origin = LineOrigin();
            timer = elapsed = 0;
            state = 1;
            inputHeld = false;
            if (!bobber)
            {
                var b = new DragonVisual.Builder();
                b.Box(Vector3.zero, Vector3.one * .14f, new Color32(225, 62, 44, 255));
                b.Box(Vector3.up * .05f, new Vector3(.15f, .05f, .15f), Color.white);
                var steel = new Color32(184, 195, 205, 255);
                b.Box(new Vector3(0, -.15f, 0), new Vector3(.025f, .22f, .025f), steel);
                b.Box(new Vector3(-.045f, -.26f, 0), new Vector3(.09f, .025f, .025f), steel);
                b.Box(new Vector3(-.09f, -.22f, 0), new Vector3(.025f, .08f, .025f), steel);
                bobberMesh = b.Finish("Fishing float");
                bobber = new GameObject("Fishing float", typeof(MeshFilter), typeof(MeshRenderer));
                bobber.transform.SetParent(transform);
                bobber.GetComponent<MeshFilter>().sharedMesh = bobberMesh;
                markerMaterial = new Material(Resources.Load<Shader>("Animal"));
                bobber.GetComponent<MeshRenderer>().sharedMaterial = markerMaterial;
                line = new GameObject("Fishing line").AddComponent<LineRenderer>();
                line.transform.SetParent(transform);
                line.sharedMaterial = new Material(Resources.Load<Shader>("Selection"));
                line.sharedMaterial.color = new Color(.7f, .64f, .5f);
                line.widthMultiplier = .013f;
                line.positionCount = 9;
            }
            bobber.SetActive(true);
            line.enabled = true;
            game.Hand?.Play(world.Content.Animations.place);
            game.Audio?.Play("swing", origin);
        }

        public void Cancel()
        {
            state = 0;
            inputHeld = false;
            if (bobber)
                bobber.SetActive(false);
            if (line)
                line.enabled = false;
        }

        void Update()
        {
            if (!game.Player)
                return;
            if (
                Authority
                && Time.unscaledTime >= nextNetTick
                && (
                    !game.Player.MenuOpen
                    || game.Online
                    || game.Storage.OpenInventory != null
                        && game.World.Content.Block(
                            game.World.Sample(game.Storage.OpenCell)
                        ).IsFishTrap
                )
            )
            {
                nextNetTick = Time.unscaledTime + 1;
                TickNets();
            }
            TickCatchFlight();
            if (!Active)
                return;
            if (
                game.Player.MenuOpen
                || game.Player.HeldItem?.id != "fishing_rod"
                || !Application.isFocused
            )
            {
                Cancel();
                return;
            }
            timer += Time.deltaTime;
            elapsed += Time.deltaTime;
            if (state == 1)
            {
                float t = Mathf.Clamp01(timer / .5f);
                bobber.transform.position =
                    Vector3.Lerp(origin, landing, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 2);
                if (t >= 1)
                {
                    state = 2;
                    timer = 0;
                    wait = UnityEngine.Random.Range(settings.minWait, settings.maxWait);
                    game.Audio?.Play(castLava ? "campfire_crackle" : "water_pour", landing);
                }
            }
            else if (state == 2)
            {
                if (!LiquidAtHook())
                {
                    Cancel();
                    return;
                }
                bobber.transform.position = landing + Vector3.up * (Mathf.Sin(elapsed * 3) * .045f);
                if (timer >= wait)
                {
                    state = 3;
                    timer = 0;
                    fish = Roll(castLava);
                    hookedGrams = FishWeights.Roll(fish);
                    Progress = .4f;
                    BarPosition = .4f;
                    barVelocity = 0;
                    fishPhase = UnityEngine.Random.value * 10;
                    game.Audio?.Play("pickup", landing);
                }
            }
            else if (state == 3)
            {
                StepMinigame(
                    Mathf.Min(Time.deltaTime, .05f),
                    inputHeld
                        || PlayerInput.UseHeld
                        || PlayerInput.Mine
                        || PlayerInput.Held(Key.Space)
                );
            }
        }

        bool LiquidAtHook()
        {
            var block = game.World.Content.Block(
                game.World.Sample(Vector3Int.FloorToInt(landing - Vector3.up * .08f))
            );
            return castLava ? block.lava : FluidService.IsWater(block);
        }

        Vector3 LineOrigin()
        {
            if (!thirdPerson)
                thirdPerson = game.GetComponentInChildren<ThirdPersonView>();
            if (thirdPerson && thirdPerson.Active)
                return thirdPerson.FishingTip;
            if (game.Hand && game.Hand.Model && game.Hand.VisibleItem == "fishing_rod")
            {
                var viewport = game.Hand.HandCamera.WorldToViewportPoint(
                    game.Hand.Model.TransformPoint(ItemMeshBuilder.RodTip)
                );
                return game.Player.View.ViewportToWorldPoint(
                    new Vector3(viewport.x, viewport.y, Mathf.Max(.15f, viewport.z))
                );
            }
            return game.Player.View.transform.position
                + game.Player.View.transform.forward * .45f
                + game.Player.View.transform.right * .23f;
        }

        void LateUpdate()
        {
            if (!Active || !line || !bobber)
                return;
            Vector3 start = LineOrigin(),
                end = bobber.transform.TransformPoint(new Vector3(0, -.12f, 0));
            float sag = state == 3 ? .035f : Mathf.Min(.7f, Vector3.Distance(start, end) * .035f);
            for (int i = 0; i < 9; i++)
            {
                float t = i / 8f;
                line.SetPosition(
                    i,
                    Vector3.Lerp(start, end, t) + Vector3.down * (Mathf.Sin(t * Mathf.PI) * sag)
                );
            }
        }

        void StepMinigame(float dt, bool held)
        {
            barVelocity = Mathf.Clamp(barVelocity + (held ? 2.8f : -2.5f) * dt, -.85f, .85f);
            BarPosition = Mathf.Clamp(BarPosition + barVelocity * dt, .13f, .87f);
            if (BarPosition == .13f || BarPosition == .87f)
                barVelocity *= .35f;
            FishPosition =
                .5f
                + Mathf.Sin(
                    timer * (1 + fish.difficulty + FishWeights.Size(fish, hookedGrams) * .3f)
                        + fishPhase
                ) * .32f
                + Mathf.Sin(timer * 2.7f + fishPhase) * .1f;
            bool inside = Mathf.Abs(FishPosition - BarPosition) < .15f;
            Progress = Mathf.Clamp01(Progress + (inside ? .24f : -.14f) * dt);
            if (Progress >= 1)
            {
                FlyFish(fish.item, landing);
                Cancel();
            }
            else if (Progress <= 0 || timer > 35)
                Cancel();
        }

        void TickNets()
        {
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            remove.Clear();
            foreach (var pair in nets)
            {
                var net = pair.Value;
                if (!game.World.IsLoaded(net.cell))
                    continue;
                if (game.World.Content.Block(game.World.Sample(net.cell)).id != "fishing_net")
                {
                    remove.Add(net.cell);
                    continue;
                }
                if (
                    now < net.due
                    || !FluidService.IsWater(
                        game.World.Content.Block(game.World.Sample(net.cell + Vector3Int.down))
                    )
                )
                    continue;
                var caught = Roll();
                if (
                    game
                        .Storage.GetOrCreate(net.cell)
                        .Add(caught.item, 1, fishWeightGrams: FishWeights.Roll(caught))
                )
                {
                    net.due = NextNet();
                    PlayNetCatch(net.cell);
                    if (game.Online)
                        game.GetComponent<FusionSession>().BroadcastNetCatch(net.cell);
                }
                else
                    net.due = now + 5;
            }
            foreach (var cell in remove)
                nets.Remove(cell);
        }

        internal void PlayNetCatch(Vector3Int cell)
        {
            if (
                !game.World.IsLoaded(cell)
                || ((Vector3)cell - game.Player.transform.position).sqrMagnitude > 24 * 24
                || !game.World.Content.Block(game.World.Sample(cell)).IsFishTrap
            )
                return;
            game.BlockEffects?.TrapSplash(cell);
            game.Audio?.Play("water_pour", (Vector3)cell + new Vector3(.5f, .15f, .5f));
        }

        void FlyFish(string item, Vector3 from)
        {
            var definition = Definition(item);
            int grams = hookedGrams > 0 ? hookedGrams : FishWeights.Roll(definition);
            hookedGrams = 0;
            AnnounceCatch(definition, grams);
            if (flyingFish != null)
            {
                game.Drops.Spawn(item, 1, from, Vector3.up * 2, fishWeightGrams: grams);
                return;
            }
            flyingGrams = grams;
            flyingFish = item;
            catchOrigin = from;
            flightTime = 0;
            if (!catchView)
            {
                catchView = new GameObject("Caught fish", typeof(MeshFilter), typeof(MeshRenderer));
                catchView.transform.SetParent(transform);
                catchView.GetComponent<MeshRenderer>().sharedMaterial = game.World.BlockMaterial;
            }
            if (!fishMeshes.TryGetValue(item, out var mesh))
            {
                mesh = ItemMeshBuilder.Extrude(
                    game.World.AtlasTexture,
                    game.World.Content.Atlas,
                    game.World.Content.Items[item],
                    .08f
                );
                fishMeshes[item] = mesh;
            }
            catchView.GetComponent<MeshFilter>().sharedMesh = mesh;
            catchView.transform.localScale =
                Vector3.one * Mathf.Lerp(.55f, 1.35f, FishWeights.Size(definition, grams));
            catchView.SetActive(true);
        }

        void TickCatchFlight()
        {
            if (flyingFish == null)
                return;
            flightTime += Time.deltaTime;
            float t = Mathf.Clamp01(flightTime / .8f);
            catchView.transform.position =
                Vector3.Lerp(catchOrigin, game.Player.transform.position + Vector3.up, t)
                + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 2);
            catchView.transform.Rotate(0, 180 * Time.deltaTime, 0);
            if (t < 1)
                return;
            CollectPending();
        }

        public void CollectPending()
        {
            if (flyingFish == null)
                return;
            if (!game.Player.Inventory.Add(flyingFish, 1, fishWeightGrams: flyingGrams))
                game.Drops.Spawn(
                    flyingFish,
                    1,
                    game.Player.transform.position + Vector3.up,
                    Vector3.zero,
                    fishWeightGrams: flyingGrams
                );
            game.Audio?.Play("pickup", game.Player.transform.position);
            flyingFish = null;
            if (catchView)
                catchView.SetActive(false);
        }

        void OnDestroy()
        {
            if (game && game.World)
                game.World.BlockReplaced -= Changed;
            if (flyingFish != null && game && game.Drops)
                game.Drops.Spawn(
                    flyingFish,
                    1,
                    catchOrigin,
                    Vector3.zero,
                    fishWeightGrams: flyingGrams
                );
            if (bobberMesh)
                Destroy(bobberMesh);
            if (markerMaterial)
                Destroy(markerMaterial);
            if (line && line.sharedMaterial)
                Destroy(line.sharedMaterial);
            foreach (var mesh in fishMeshes.Values)
                if (mesh)
                    Destroy(mesh);
        }
    }
}
