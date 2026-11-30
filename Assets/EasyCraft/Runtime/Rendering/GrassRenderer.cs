using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace EasyCraft
{
    /// <summary>One mesh per chunk, one shared material, no per-blade objects, physics or CPU animation.</summary>
    public sealed class GrassRenderer : MonoBehaviour
    {
        sealed class Patch
        {
            public VoxelChunk Chunk;
            public GameObject Object;
            public Mesh Mesh;
            public MeshRenderer Renderer;
            public MaterialPropertyBlock Properties;
            public int Count;
        }

        const int TrailCount = 6;
        readonly Dictionary<Vector2Int, Patch> patches = new Dictionary<Vector2Int, Patch>();
        readonly Queue<Vector2Int> queue = new Queue<Vector2Int>();
        readonly HashSet<Vector2Int> queued = new HashSet<Vector2Int>();
        readonly Vector4[] trail = new Vector4[TrailCount];
        readonly float[] strengths = new float[TrailCount];
        static readonly int TrailId = Shader.PropertyToID("_GrassTrail"),
            StrengthId = Shader.PropertyToID("_GrassTrailStrength");
        static readonly int PlayerId = Shader.PropertyToID("_GrassPlayer"),
            ClockId = Shader.PropertyToID("_GrassClock");
        static readonly int FadeId = Shader.PropertyToID("_GrassPatchFade");
        VoxelWorld world;
        PlayerController player;
        GrassSettings settings;
        Material material;
        Vector3 previous;
        float nextTrail,
            nextCull;
        int trailIndex;
        public int PatchCount => patches.Count;
        public int Clumps { get; private set; }
        public int VisiblePatches { get; private set; }
        public int Pending => queue.Count;

        public void Initialize(VoxelWorld world, PlayerController player)
        {
            this.world = world;
            this.player = player;
            settings = world.Content.Grass;
            previous = player.transform.position;
            material = new Material(Resources.Load<Shader>("Grass"))
            {
                mainTexture = world.AtlasTexture,
            };
            material.SetVector(
                "_GrassWind",
                new Vector4(
                    settings.wind,
                    settings.windSpeed,
                    settings.fadeStart,
                    settings.distance
                )
            );
            material.SetVector(
                "_GrassBend",
                new Vector4(
                    1 / (settings.bendRadius * settings.bendRadius),
                    1 / settings.recoverySeconds,
                    settings.bendStrength,
                    1.1f
                )
            );
            for (int i = 0; i < TrailCount; i++)
                trail[i] = new Vector4(0, -10000, 0, -10000);
            world.ChunkLoaded += Loaded;
            world.ChunkUnloaded += Unloaded;
            world.BlockReplaced += Changed;
            foreach (var chunk in world.Loaded)
                Loaded(chunk);
        }

        void Loaded(VoxelChunk chunk)
        {
            patches.Add(chunk.Coordinate, new Patch { Chunk = chunk });
            Enqueue(chunk.Coordinate);
        }

        void Enqueue(Vector2Int key)
        {
            if (queued.Add(key))
                queue.Enqueue(key);
        }

        void Changed(Vector3Int p, ushort before, ushort after)
        {
            if (!world.Content.Block(before).vegetation && !world.Content.Block(after).vegetation)
                return;
            Enqueue(world.ChunkAt(p));
        }

        static void Dispose(Patch patch)
        {
            if (patch.Object)
                Destroy(patch.Object);
            if (patch.Mesh)
                Destroy(patch.Mesh);
        }

        void Unloaded(Vector2Int key)
        {
            if (!patches.TryGetValue(key, out var patch))
                return;
            Clumps -= patch.Count;
            Dispose(patch);
            patches.Remove(key);
        }

        void Rebuild(Vector2Int key)
        {
            if (!patches.TryGetValue(key, out var patch) || !patch.Chunk)
                return;
            if (!patch.Object)
            {
                patch.Object = new GameObject("Grass Patch");
                patch.Object.transform.SetParent(patch.Chunk.transform, false);
                patch.Object.AddComponent<MeshFilter>();
                patch.Renderer = patch.Object.AddComponent<MeshRenderer>();
                patch.Renderer.sharedMaterial = material;
                patch.Properties = new MaterialPropertyBlock();
                patch.Renderer.shadowCastingMode = ShadowCastingMode.Off;
                patch.Renderer.receiveShadows = false;
                patch.Renderer.lightProbeUsage = LightProbeUsage.Off;
                patch.Renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
            Clumps -= patch.Count;
            if (patch.Mesh)
                Destroy(patch.Mesh);
            patch.Mesh = GrassMeshBuilder.Build(world, key, out patch.Count);
            Clumps += patch.Count;
            patch.Object.GetComponent<MeshFilter>().sharedMesh = patch.Mesh;
            Cull(patch);
        }

        void Cull(Patch patch)
        {
            if (!patch.Renderer)
                return;
            int size = world.Content.Settings.chunkSize;
            Vector3 p = player.transform.position;
            var key = patch.Chunk.Coordinate;
            float dx = p.x - Mathf.Clamp(p.x, key.x * size, (key.x + 1) * size),
                dz = p.z - Mathf.Clamp(p.z, key.y * size, (key.y + 1) * size);
            float squared = dx * dx + dz * dz,
                far = settings.distance * settings.distance,
                near = settings.fadeStart * settings.fadeStart;
            patch.Renderer.enabled = patch.Count > 0 && squared < far;
            patch.Properties.SetFloat(
                FadeId,
                Mathf.Clamp01((far - squared) / Mathf.Max(.01f, far - near))
            );
            patch.Renderer.SetPropertyBlock(patch.Properties);
        }

        void Update()
        {
            if (!player || !material)
                return;
            Vector3 position = player.transform.position,
                delta = position - previous;
            previous = position;
            float speed =
                new Vector2(delta.x, delta.z).magnitude / Mathf.Max(Time.deltaTime, .0001f);
            if (delta.sqrMagnitude > 16)
            {
                System.Array.Clear(strengths, 0, strengths.Length);
                speed = 0;
            }
            float power = player.MenuOpen ? 0 : Mathf.Clamp01(speed / 5);
            Shader.SetGlobalVector(
                PlayerId,
                new Vector4(position.x, position.y, position.z, power)
            );
            Shader.SetGlobalFloat(ClockId, Time.time);
            if (power > .05f && Time.time >= nextTrail)
            {
                nextTrail = Time.time + .09f;
                trail[trailIndex] = new Vector4(position.x, position.y, position.z, Time.time);
                strengths[trailIndex] = power;
                trailIndex = (trailIndex + 1) % TrailCount;
            }
            Shader.SetGlobalVectorArray(TrailId, trail);
            Shader.SetGlobalFloatArray(StrengthId, strengths);
            // At most one grass mesh generation per frame. Loaded terrain takes priority.
            if (queue.Count > 0 && Time.frameCount % 2 == 0)
            {
                var key = queue.Dequeue();
                queued.Remove(key);
                Rebuild(key);
            }
            if (Time.time >= nextCull)
            {
                nextCull = Time.time + .2f;
                VisiblePatches = 0;
                foreach (var patch in patches.Values)
                {
                    Cull(patch);
                    if (patch.Renderer && patch.Renderer.enabled)
                        VisiblePatches++;
                }
            }
        }

        void OnDestroy()
        {
            if (world)
            {
                world.ChunkLoaded -= Loaded;
                world.ChunkUnloaded -= Unloaded;
                world.BlockReplaced -= Changed;
            }
            foreach (var patch in patches.Values)
                Dispose(patch);
            if (material)
                Destroy(material);
            Shader.SetGlobalVector(PlayerId, Vector4.zero);
            System.Array.Clear(strengths, 0, strengths.Length);
            Shader.SetGlobalFloatArray(StrengthId, strengths);
        }
    }
}
