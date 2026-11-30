using System.Collections.Generic;
using UnityEngine;

namespace EasyCraft
{
    public sealed class BlockEffects : MonoBehaviour
    {
        sealed class Debris
        {
            public Transform Transform;
            public Vector3 Velocity;
            public float Remaining,
                Size;
        }

        PlayerController player;
        BlockHitReaction reaction;
        GameObject cracks;
        Mesh crackMesh,
            wateringDropMesh,
            cloudMesh;
        MeshFilter crackFilter;
        readonly Mesh[] fenceCrackMeshes = new Mesh[FenceShape.VariantCount];
        readonly Dictionary<(string Shape, int Facing, int Part), Mesh> decorCrackMeshes =
            new Dictionary<(string, int, int), Mesh>();
        Material crackMaterial;
        readonly List<Texture2D> crackTextures = new List<Texture2D>();
        readonly List<Debris> particles = new List<Debris>();
        readonly Dictionary<string, Mesh> debrisMeshes = new Dictionary<string, Mesh>();
        public int CrackStage { get; private set; } = -1;

        public void Initialize(PlayerController player)
        {
            this.player = player;
            reaction = player.GetComponentInParent<EasyCraftGame>().BlockReaction;
            player.ActionPerformed += OnAction;
            cracks = new GameObject("Block Damage Overlay");
            cracks.transform.SetParent(transform);
            cracks.transform.localScale = Vector3.one * 1.006f;
            crackMaterial = new Material(Resources.Load<Shader>("BlockDamage"));
            crackMesh = ItemMeshBuilder.Block(
                new BlockDefinition { id = "cracks", sideTile = 0 },
                new AtlasDefinition
                {
                    columns = 1,
                    rows = 1,
                    tileSize = 8,
                },
                8,
                8
            );
            crackFilter = cracks.AddComponent<MeshFilter>();
            crackFilter.sharedMesh = crackMesh;
            var renderer = cracks.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = crackMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            cracks.SetActive(false);
            var breaking = player.World.Content.Animations.breaking;
            ColorUtility.TryParseHtmlString(breaking.color, out var crackColor);
            for (int stage = 0; stage < breaking.stages.Length; stage++)
            {
                var texture = new Texture2D(8, 8, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp,
                    name = "Cracks " + stage,
                };
                var pixels = new Color[64];
                for (int y = 0; y < 8; y++)
                for (int x = 0; x < 8; x++)
                {
                    pixels[x + y * 8] =
                        breaking.stages[stage].pixels[7 - y][x] == '#' ? crackColor : Color.clear;
                }
                texture.SetPixels(pixels);
                texture.Apply();
                crackTextures.Add(texture);
            }
            for (int i = 0; i < 48; i++)
            {
                var obj = new GameObject("Block Fragment");
                obj.transform.SetParent(transform);
                obj.AddComponent<MeshFilter>();
                var renderer2 = obj.AddComponent<MeshRenderer>();
                renderer2.sharedMaterial = player.World.BlockMaterial;
                renderer2.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                obj.SetActive(false);
                particles.Add(new Debris { Transform = obj.transform });
            }
        }

        void OnAction(PlayerAction action)
        {
            if (action.Type == PlayerActionType.Break)
                Burst(Vector3Int.RoundToInt(action.Position), action.Block);
        }

        public void Burst(Vector3Int blockPosition, string id)
        {
            int fragmentCount = player.World.Content.Animations.breaking.fragments;
            var block = player.World.Content.Blocks[id];
            if (block.vegetation || block.aquatic)
                fragmentCount = Mathf.Min(fragmentCount, 4);
            if (block.IsEgg)
                fragmentCount = Mathf.Min(fragmentCount, 9);
            if (fragmentCount == 0)
                return;
            if (!debrisMeshes.TryGetValue(id, out var mesh))
            {
                var world = player.World;
                var fragment =
                    block.aquatic
                        ? new BlockDefinition
                        {
                            id = "Aquatic fragment",
                            sideTile = block.aquaticTile,
                        }
                    : block.IsEgg
                        ? new BlockDefinition
                        {
                            id = "eggshell fragment",
                            sideTile = block.sideTile,
                        }
                    : block;
                mesh = ItemMeshBuilder.Block(
                    fragment,
                    world.Content.Atlas,
                    world.AtlasTexture.width,
                    world.AtlasTexture.height
                );
                debrisMeshes.Add(id, mesh);
            }
            int emitted = 0;
            foreach (var p in particles)
            {
                if (p.Remaining > 0)
                    continue;
                p.Size = Random.Range(.045f, .10f);
                p.Remaining = player.World.Content.Animations.debrisLifetime;
                var center = block.IsEgg ? new Vector3(.5f, .18f, .5f) : Vector3.one * .5f;
                p.Transform.position =
                    (Vector3)blockPosition
                    + center
                    + Random.insideUnitSphere * (block.IsEgg ? .15f : .35f);
                p.Transform.localScale = Vector3.one * p.Size;
                p.Transform.GetComponent<MeshFilter>().sharedMesh = mesh;
                p.Transform.gameObject.SetActive(true);
                p.Velocity = Random.insideUnitSphere * 2 + Vector3.up * 2;
                if (++emitted == fragmentCount)
                    break;
            }
        }

        internal void WateringSplash(Vector3Int cell) =>
            EmitWater((Vector3)cell + new Vector3(.5f, .91f, .5f), false);

        internal void TrapSplash(Vector3Int cell) =>
            EmitWater((Vector3)cell + new Vector3(.5f, .10f, .5f), true);

        void EmitWater(Vector3 center, bool upwards)
        {
            var world = player.World;
            if (!wateringDropMesh)
            {
                var water = world.Content.Blocks[world.Content.Settings.water];
                var drop = new BlockDefinition
                {
                    id = "Watering droplet",
                    sideTile = water.sideTile,
                };
                wateringDropMesh = ItemMeshBuilder.Block(
                    drop,
                    world.Content.Atlas,
                    world.AtlasTexture.width,
                    world.AtlasTexture.height
                );
            }

            int emitted = 0;
            foreach (var particle in particles)
            {
                if (particle.Remaining > 0)
                    continue;
                var offset = Random.insideUnitCircle * (upwards ? .39f : .24f);
                particle.Transform.position =
                    center + new Vector3(offset.x, Random.Range(-.16f, .17f), offset.y);
                particle.Size = Random.Range(.033f, .068f);
                particle.Remaining = upwards ? Random.Range(.32f, .48f) : Random.Range(.21f, .32f);
                particle.Transform.localScale = Vector3.one * particle.Size;
                particle.Velocity = new Vector3(
                    offset.x * 2.6f,
                    upwards ? Random.Range(1.4f, 2.4f) : Random.Range(-1.2f, -.4f),
                    offset.y * 2.6f
                );
                particle.Transform.GetComponent<MeshFilter>().sharedMesh = wateringDropMesh;
                particle.Transform.gameObject.SetActive(true);
                if (++emitted >= 14)
                    break;
            }
        }

        internal void CloudPuff(Vector3 feet)
        {
            var world = player.World;
            if (!cloudMesh)
            {
                var tile = System.Array.Find(world.Content.Atlas.tiles, t => t.id == "cloud_puff");
                if (tile == null)
                    return;
                cloudMesh = ItemMeshBuilder.Block(
                    new BlockDefinition { id = "cloud_puff", sideTile = tile.index },
                    world.Content.Atlas,
                    world.AtlasTexture.width,
                    world.AtlasTexture.height
                );
            }
            int count = 0;
            foreach (var p in particles)
            {
                if (p.Remaining > 0)
                    continue;
                Vector2 spread = Random.insideUnitCircle * .31f;
                p.Transform.position = feet + new Vector3(spread.x, .08f, spread.y);
                p.Size = Random.Range(.12f, .23f);
                p.Remaining = Random.Range(.28f, .45f);
                p.Velocity = new Vector3(spread.x * 3, -Random.Range(.6f, 1.6f), spread.y * 3);
                p.Transform.GetComponent<MeshFilter>().sharedMesh = cloudMesh;
                p.Transform.gameObject.SetActive(true);
                if (++count >= 12)
                    break;
            }
        }

        internal void GroundImpact(
            Vector3 origin,
            float radius,
            int budget = 24,
            float strength = 1
        )
        {
            float distance = Vector3.Distance(player.transform.position, origin);
            if (distance > radius + 16)
                return;
            player.ShakeGround(.115f * strength * Mathf.Clamp01(1 - distance / (radius + 10)));
            if (distance > radius + 12)
                return;

            var world = player.World;
            int emitted = 0;
            foreach (var particle in particles)
            {
                if (particle.Remaining > 0)
                    continue;
                float angle = emitted * 2.39996f;
                Vector3 direction = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                var point = origin + direction * Random.Range(.2f, radius * .9f);
                var cell = Vector3Int.FloorToInt(point + Vector3.up * .1f);
                for (
                    int fall = 0;
                    fall < 3 && !world.Content.Block(world.Sample(cell)).solid;
                    fall++
                )
                    cell += Vector3Int.down;
                var ground = world.Content.Block(world.Sample(cell));
                string id = ground.solid && !ground.partial ? ground.id : "dirt";
                if (!debrisMeshes.TryGetValue(id, out var mesh))
                {
                    mesh = ItemMeshBuilder.Block(
                        world.Content.Blocks[id],
                        world.Content.Atlas,
                        world.AtlasTexture.width,
                        world.AtlasTexture.height
                    );
                    debrisMeshes.Add(id, mesh);
                }
                point.y = ground.solid ? cell.y + 1.04f : origin.y + .03f;
                particle.Transform.position = point;
                particle.Size = Random.Range(.065f, .16f) * Mathf.Sqrt(strength);
                particle.Remaining = Random.Range(.32f, .68f);
                particle.Velocity =
                    direction * Random.Range(1.4f, 4.0f) + Vector3.up * Random.Range(1.5f, 4.3f);
                particle.Transform.localScale = Vector3.one * particle.Size;
                particle.Transform.GetComponent<MeshFilter>().sharedMesh = mesh;
                particle.Transform.gameObject.SetActive(true);
                if (++emitted >= budget)
                    break;
            }
        }

        void LateUpdate()
        {
            if (!player)
                return;
            bool show =
                player.HasBlockTarget
                && player.MiningProgress > 0
                && !player.MenuOpen
                && !player.World.Content.Block(player.World.Sample(player.TargetBlock)).vegetation;
            cracks.SetActive(show);
            CrackStage = show
                ? Mathf.Clamp(
                    (int)(player.MiningProgress * crackTextures.Count),
                    0,
                    crackTextures.Count - 1
                )
                : -1;
            if (show)
            {
                var world = player.World;
                var block = world.Content.Block(world.Sample(player.TargetBlock));
                crackFilter.sharedMesh = crackMesh;
                if (block.IsFence)
                {
                    int mask = FenceShape.Resolve(world, player.TargetBlock, block);
                    if (!fenceCrackMeshes[mask])
                        fenceCrackMeshes[mask] = ItemMeshBuilder.Fence(
                            new BlockDefinition { id = "Fence cracks" },
                            new AtlasDefinition
                            {
                                columns = 1,
                                rows = 1,
                                tileSize = 8,
                            },
                            8,
                            8,
                            mask,
                            Vector3.one * .5f
                        );
                    crackFilter.sharedMesh = fenceCrackMeshes[mask];
                }
                else if (block.IsDecor)
                {
                    var key = (
                        block.decor,
                        block.decor == "rug" ? 0 : block.facing,
                        block.decor == "sofa" ? block.part : 0
                    );
                    if (!decorCrackMeshes.TryGetValue(key, out var mesh))
                    {
                        mesh = ItemMeshBuilder.Decor(
                            block,
                            new AtlasDefinition
                            {
                                columns = 1,
                                rows = 1,
                                tileSize = 8,
                            },
                            8,
                            8,
                            true
                        );
                        decorCrackMeshes.Add(key, mesh);
                    }
                    crackFilter.sharedMesh = mesh;
                }
                reaction.ApplyOverlay(cracks.transform, player.TargetBlock, 1.006f);
                crackMaterial.mainTexture = crackTextures[CrackStage];
            }
            foreach (var p in particles)
            {
                if (p.Remaining <= 0)
                    continue;
                p.Remaining -= Time.deltaTime;
                if (p.Remaining <= 0)
                {
                    p.Transform.gameObject.SetActive(false);
                    continue;
                }
                p.Velocity += Vector3.down * 12 * Time.deltaTime;
                p.Transform.position += p.Velocity * Time.deltaTime;
                p.Transform.Rotate(new Vector3(145, 210, 100) * Time.deltaTime);
                p.Transform.localScale = Vector3.one * p.Size * Mathf.Clamp01(p.Remaining / .16f);
            }
        }

        void OnDestroy()
        {
            if (player)
                player.ActionPerformed -= OnAction;
            if (crackMaterial)
                Destroy(crackMaterial);
            if (crackMesh)
                Destroy(crackMesh);
            if (wateringDropMesh)
                Destroy(wateringDropMesh);
            if (cloudMesh)
                Destroy(cloudMesh);
            foreach (var mesh in fenceCrackMeshes)
                if (mesh)
                    Destroy(mesh);
            foreach (var mesh in decorCrackMeshes.Values)
                if (mesh)
                    Destroy(mesh);
            foreach (var texture in crackTextures)
                Destroy(texture);
            foreach (var mesh in debrisMeshes.Values)
                Destroy(mesh);
        }
    }
}
