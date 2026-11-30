using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace EasyCraft
{
    [Serializable]
    public sealed class DroppedItemData
    {
        public string item;
        public int count,
            meter,
            fishWeightGrams;
        public Vector3 position;
        public int networkId;
    }

    /// <summary>Shared meshes/material, no per-item Update, collider or Rigidbody. Unloaded drops sleep.</summary>
    public sealed class DroppedItemSystem : MonoBehaviour
    {
        sealed class Drop
        {
            public DroppedItemData Data;
            public Transform Root,
                Visual;
            public Vector3 Velocity;
            public float PickupAt;
            public bool Grounded;
        }

        readonly List<Drop> drops = new List<Drop>();
        readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        PlayerController player;
        EasyCraftGame game;
        VoxelWorld world;
        Material material;
        float nextPickup,
            nextPickupSound;
        FusionSession session;
        int nextNetworkId;
        bool applyingNetwork;
        bool Remote => session && session.Connected && !session.Runner.IsSharedModeMasterClient;
        public int Count => drops.Count;

        public void Initialize(PlayerController player, List<DroppedItemData> saved)
        {
            this.player = player;
            world = player.World;
            game = player.GetComponentInParent<EasyCraftGame>();
            session = game && game.Online ? game.GetComponent<FusionSession>() : null;
            material = new Material(Resources.Load<Shader>("VoxelAtlas"))
            {
                mainTexture = world.AtlasTexture,
            };
            if (saved != null)
                foreach (var data in saved)
                {
                    if (
                        data == null
                        || data.count <= 0
                        || !world.Content.Items.ContainsKey(data.item)
                    )
                        continue;
                    Spawn(
                        data.item,
                        data.count,
                        data.position,
                        Vector3.zero,
                        data.meter,
                        data.fishWeightGrams
                    );
                }
        }

        public List<DroppedItemData> Snapshot()
        {
            var result = new List<DroppedItemData>();
            foreach (var d in drops)
                result.Add(
                    new DroppedItemData
                    {
                        item = d.Data.item,
                        count = d.Data.count,
                        meter = d.Data.meter,
                        fishWeightGrams = d.Data.fishWeightGrams,
                        position = d.Data.position,
                        networkId = d.Data.networkId,
                    }
                );
            return result;
        }

        public bool Throw(string id, int count, int meter = 0, int fishWeightGrams = 0)
        {
            if (session && !session.Connected)
            {
                player.Notify(GameText.Get("Нет соединения с комнатой"));
                return false;
            }
            if (count <= 0 || !world.Content.Items.ContainsKey(id))
                return false;
            // Start inside the player's clear volume. Voxel sweeps stop the throw at walls.
            Vector3 start = player.transform.position + Vector3.up * 1.35f;
            Spawn(
                id,
                count,
                start,
                player.View.transform.forward * 3.4f + Vector3.up * 1.6f,
                meter,
                fishWeightGrams,
                1.1f
            );
            return true;
        }

        public void Spawn(
            string id,
            int count,
            Vector3 position,
            Vector3 velocity,
            int meter = 0,
            int fishWeightGrams = 0,
            float pickupDelay = .15f
        )
        {
            // The renewable block already exists again when its loot is spawned.
            // Start above it, with no sideways throw into the surrounding void.
            if (
                pickupDelay <= .15f
                && world.Generator.IsOneBlock
                && Vector3Int.FloorToInt(position) == OneBlockMode.Anchor
            )
            {
                position = (Vector3)OneBlockMode.Anchor + new Vector3(.5f, 1.22f, .5f);
                velocity = Vector3.up * 1.8f;
            }
            if (Remote && !applyingNetwork)
            {
                session.RequestDrop(
                    id,
                    count,
                    position,
                    velocity,
                    meter,
                    fishWeightGrams,
                    pickupDelay
                );
                return;
            }
            pickupDelay = Mathf.Clamp(pickupDelay, .15f, 1.1f);
            var definition = world.Content.Items[id];
            foreach (var old in drops)
            {
                if (applyingNetwork)
                    break;
                if (
                    old.Data.item != id
                    || old.Data.fishWeightGrams != definition.NormalizeFishWeight(fishWeightGrams)
                    || definition.meterCapacity > 0
                    || old.Data.count + count > definition.maxStack
                    || (old.Data.position - position).sqrMagnitude > .36f
                )
                    continue;
                // Normal loot must not postpone pickup of an existing pile.
                // Keep a separate pile for a deliberate throw so its grace period stays local.
                if (pickupDelay > .15f)
                    continue;
                old.Data.count += count;
                return;
            }
            if (!meshes.TryGetValue(id, out var mesh))
            {
                bool cube =
                    !string.IsNullOrEmpty(definition.placeBlock)
                    && !world.Content.Blocks[definition.placeBlock].vegetation;
                mesh = cube
                    ? ItemMeshBuilder.Block(
                        world.Content.Blocks[definition.placeBlock],
                        world.Content.Atlas,
                        world.AtlasTexture.width,
                        world.AtlasTexture.height
                    )
                    : ItemMeshBuilder.Extrude(
                        world.AtlasTexture,
                        world.Content.Atlas,
                        definition,
                        .1f
                    );
                meshes.Add(id, mesh);
            }
            var root = new GameObject("Dropped " + id).transform;
            root.SetParent(transform, false);
            root.position = position;
            var visual = new GameObject("Item Model").transform;
            visual.SetParent(root, false);
            visual.localScale = Vector3.one * .32f;
            // Extruded models use the hand grip as pivot; recenter their bounds for world display.
            var model = new GameObject("Mesh").transform;
            model.SetParent(visual, false);
            model.localPosition = -mesh.bounds.center;
            model.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = model.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = world.Content.IsTransparentItem(definition)
                ? world.GlassMaterial
                : material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            drops.Add(
                new Drop
                {
                    Data = new DroppedItemData
                    {
                        item = id,
                        count = count,
                        meter = definition.NormalizeMeter(meter),
                        fishWeightGrams = definition.NormalizeFishWeight(fishWeightGrams),
                        position = position,
                        networkId = ++nextNetworkId,
                    },
                    Root = root,
                    Visual = visual,
                    Velocity = velocity,
                    PickupAt = Time.time + pickupDelay,
                }
            );
        }

        public void ApplyNetwork(List<DroppedItemData> data)
        {
            if (data == null)
                return;
            applyingNetwork = true;
            try
            {
                foreach (var entry in data)
                {
                    var found = drops.Find(d => d.Data.networkId == entry.networkId);
                    if (found == null)
                    {
                        Spawn(
                            entry.item,
                            entry.count,
                            entry.position,
                            Vector3.zero,
                            entry.meter,
                            entry.fishWeightGrams
                        );
                        found = drops[drops.Count - 1];
                        found.Data.networkId = entry.networkId;
                    }
                    found.Data.position = entry.position;
                    found.Data.count = entry.count;
                    found.Data.meter = entry.meter;
                    found.Data.fishWeightGrams = entry.fishWeightGrams;
                    found.Grounded = true;
                    found.Velocity = Vector3.zero;
                    nextNetworkId = Mathf.Max(nextNetworkId, entry.networkId);
                }
                for (int i = drops.Count - 1; i >= 0; i--)
                    if (!data.Exists(e => e.networkId == drops[i].Data.networkId))
                    {
                        Destroy(drops[i].Root.gameObject);
                        drops.RemoveAt(i);
                    }
            }
            finally
            {
                applyingNetwork = false;
            }
        }

        public int TakeNetwork(
            int id,
            int count,
            Vector3 collector,
            out string item,
            out int meter
        ) => TakeNetwork(id, count, collector, out item, out meter, out _);

        public int TakeNetwork(
            int id,
            int count,
            Vector3 collector,
            out string item,
            out int meter,
            out int fishWeightGrams
        )
        {
            meter = 0;
            fishWeightGrams = 0;
            item = null;
            if (count <= 0)
                return 0;
            var drop = drops.Find(d => d.Data.networkId == id);
            if (
                drop == null
                || Time.time < drop.PickupAt
                || (drop.Data.position - collector).sqrMagnitude > 9
                || !world.Content.Items[drop.Data.item].fireproof
                    && LavaHazard.Touches(world, drop.Data.position, .06f, .12f)
            )
                return 0;
            Vector3 body = collector + Vector3.up * .9f,
                delta = drop.Data.position - body;
            if (
                Physics.Raycast(
                    body,
                    delta.normalized,
                    delta.magnitude,
                    ~0,
                    QueryTriggerInteraction.Ignore
                )
            )
                return 0;
            item = drop.Data.item;
            meter = drop.Data.meter;
            fishWeightGrams = drop.Data.fishWeightGrams;
            int taken = Mathf.Min(
                count,
                Mathf.Min(drop.Data.count, world.Content.Items[item].maxStack)
            );
            drop.Data.count -= taken;
            if (drop.Data.count <= 0)
            {
                Destroy(drop.Root.gameObject);
                drops.Remove(drop);
            }
            return taken;
        }

        bool Solid(Vector3 position)
        {
            const float r = .13f;
            for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
            for (int z = -1; z <= 1; z += 2)
                if (
                    world
                        .Content.Block(
                            world.Sample(Vector3Int.FloorToInt(position + new Vector3(x, y, z) * r))
                        )
                        .solid
                )
                    return true;
            return false;
        }

        void Update()
        {
            if (!player)
                return;
            if (session && !session.Connected)
                return;
            float dt = Mathf.Min(Time.deltaTime, .05f);
            bool pickup = Time.time >= nextPickup;
            if (pickup)
                nextPickup = Time.time + .08f;
            for (int i = drops.Count - 1; i >= 0; i--)
            {
                var d = drops[i];
                bool loaded = world.IsLoaded(d.Data.position);
                float distance = (d.Data.position - player.transform.position).sqrMagnitude;
                d.Root.gameObject.SetActive(loaded && distance < 48 * 48);
                if (!loaded)
                    continue;
                // Recover older saved drops trapped inside the regenerated block as well.
                if (
                    !Remote
                    && world.Generator.IsOneBlock
                    && Vector3Int.FloorToInt(d.Data.position) == OneBlockMode.Anchor
                )
                {
                    d.Data.position = (Vector3)OneBlockMode.Anchor + new Vector3(.5f, 1.22f, .5f);
                    d.Velocity = Vector3.up * 1.8f;
                    d.Grounded = false;
                }
                if (
                    !Remote
                    && Time.time >= d.PickupAt
                    && TryMagnet(d.Data.position, out var magnetTarget)
                )
                {
                    d.Grounded = false;
                    d.Velocity = Vector3.ClampMagnitude((magnetTarget - d.Data.position) * 5f, 9f);
                }
                if (!Remote && d.Grounded && !Solid(d.Data.position - Vector3.up * .04f))
                    d.Grounded = false;
                if (!Remote && !d.Grounded)
                {
                    d.Velocity.y = Mathf.Max(-15, d.Velocity.y - 18 * dt);
                    int steps = Mathf.Max(1, Mathf.CeilToInt(d.Velocity.magnitude * dt / .1f));
                    for (int step = 0; step < steps; step++)
                    for (int axis = 0; axis < 3; axis++)
                    {
                        Vector3 next = d.Data.position;
                        next[axis] += d.Velocity[axis] * dt / steps;
                        if (Solid(next))
                        {
                            if (axis == 1 && d.Velocity.y < 0)
                            {
                                d.Grounded = true;
                                d.Velocity = Vector3.zero;
                            }
                            else
                                d.Velocity[axis] = 0;
                        }
                        else
                            d.Data.position = next;
                    }
                }
                if (
                    !Remote
                    && !world.Content.Items[d.Data.item].fireproof
                    && LavaHazard.Touches(world, d.Data.position, .06f, .12f)
                )
                {
                    Destroy(d.Root.gameObject);
                    drops.RemoveAt(i);
                    continue;
                }
                // Recover void drops instead of silently deleting their contents.
                if (d.Data.position.y < -8)
                {
                    d.Data.position = player.SpawnPoint + Vector3.up;
                    d.Velocity = Vector3.zero;
                }
                d.Root.position = d.Data.position;
                d.Visual.localPosition =
                    Vector3.up * (.07f + Mathf.Sin(Time.time * 2.5f + i) * .035f);
                d.Visual.localRotation = Quaternion.Euler(0, Time.time * 45 + i * 37, 0);
                if (!pickup || player.MenuOpen || Time.time < d.PickupAt || distance > 2.5f * 2.5f)
                    continue;
                Vector3 body = player.transform.position + Vector3.up * .9f;
                Vector3 delta = d.Data.position - body;
                if (
                    delta.sqrMagnitude > 2.2f * 2.2f
                    || Physics.Raycast(
                        body,
                        delta.normalized,
                        delta.magnitude,
                        ~0,
                        QueryTriggerInteraction.Ignore
                    )
                )
                    continue;
                if (Remote)
                {
                    int capacity = 0;
                    int max = world.Content.Items[d.Data.item].maxStack;
                    foreach (var s in player.Inventory.Slots)
                        if (s.Empty)
                            capacity += max;
                        else if (
                            s.item == d.Data.item
                            && s.fishWeightGrams == d.Data.fishWeightGrams
                        )
                            capacity += max - s.count;
                    if (capacity > 0)
                        session.RequestPickup(d.Data.networkId, Mathf.Min(capacity, d.Data.count));
                    continue;
                }
                d.Data.count -= Collect(
                    d.Data.item,
                    d.Data.count,
                    d.Data.meter,
                    d.Data.fishWeightGrams
                );
                if (d.Data.count <= 0)
                {
                    Destroy(d.Root.gameObject);
                    drops.RemoveAt(i);
                }
            }
        }

        bool TryMagnet(Vector3 point, out Vector3 target)
        {
            target = player.transform.position + Vector3.up * .8f;
            float distance = (target - point).sqrMagnitude;
            float limit = TalismanRules.MagnetRange * TalismanRules.MagnetRange;
            float best =
                !player.MenuOpen && distance < limit && player.HasTalisman(TalismanRules.Magnet)
                    ? distance
                    : limit;
            if (session && session.Connected)
                session.FindMagnetTarget(point, ref target, ref best);
            return best < limit
                && !Physics.Linecast(point, target, ~(1 << 31), QueryTriggerInteraction.Ignore);
        }

        internal int Collect(string id, int count, int meter = 0, int fishWeightGrams = 0)
        {
            int added = player.Inventory.AddPartial(id, count, meter, fishWeightGrams);
            if (added > 0 && Time.unscaledTime >= nextPickupSound)
            {
                game?.Audio?.Play("pickup");
                nextPickupSound = Time.unscaledTime + .07f;
            }
            return added;
        }

        void OnDestroy()
        {
            foreach (var mesh in meshes.Values)
                if (mesh)
                    Destroy(mesh);
            if (material)
                Destroy(material);
        }
    }
}
