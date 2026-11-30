using UnityEngine;

namespace EasyCraft
{
    public static class WorldBounds
    {
        public const int Size = 2048,
            Min = -1024,
            Max = 1024;

        public static bool Contains(int x, int z) => x >= Min && x < Max && z >= Min && z < Max;

        public static bool Contains(Vector3Int p) => Contains(p.x, p.z);

        public static bool Fits(Vector3 p, float radius = .3f) =>
            p.x - radius >= Min
            && p.x + radius <= Max
            && p.z - radius >= Min
            && p.z + radius <= Max;

        public static Vector3 Clamp(Vector3 p, float radius = .32f) =>
            new Vector3(
                Mathf.Clamp(p.x, Min + radius, Max - radius),
                p.y,
                Mathf.Clamp(p.z, Min + radius, Max - radius)
            );

        public static bool Chunk(Vector2Int key, int size) =>
            key.x * size < Max
            && (key.x + 1) * size > Min
            && key.y * size < Max
            && (key.y + 1) * size > Min;

        public static void CreateWalls(Transform parent, int height)
        {
            float y = height * .5f;
            var visual = parent.gameObject.AddComponent<WorldBoundaryVisual>();
            visual.Initialize(height);
            for (int i = 0; i < 4; i++)
            {
                var wall = new GameObject("World Boundary " + i);
                wall.transform.SetParent(parent, false);
                wall.transform.localPosition =
                    i < 2
                        ? new Vector3(i == 0 ? Min - .5f : Max + .5f, y, 0)
                        : new Vector3(0, y, i == 2 ? Min - .5f : Max + .5f);
                var collider = wall.AddComponent<BoxCollider>();
                collider.size =
                    i < 2
                        ? new Vector3(1, height + 256, Size + 2)
                        : new Vector3(Size + 2, height + 256, 1);
                visual.Add(wall.transform, i, height);
            }
        }
    }

    public sealed class WorldBoundaryVisual : MonoBehaviour
    {
        Mesh mesh;
        Material material;
        readonly MeshRenderer[] renderers = new MeshRenderer[4];
        VoxelWorld world;
        float next;

        public void Initialize(int height)
        {
            world = GetComponent<VoxelWorld>();
            material = new Material(Resources.Load<Shader>("WorldBorder"));
            mesh = new Mesh { name = "World border quad" };
            mesh.vertices = new[]
            {
                new Vector3(-.5f, -.5f, 0),
                new Vector3(.5f, -.5f, 0),
                new Vector3(.5f, .5f, 0),
                new Vector3(-.5f, .5f, 0),
            };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
        }

        public void Add(Transform parent, int side, int height)
        {
            var face = new GameObject("Boundary grid");
            face.transform.SetParent(parent, false);
            face.transform.localPosition =
                side < 2
                    ? new Vector3(side == 0 ? .501f : -.501f, 0, 0)
                    : new Vector3(0, 0, side == 2 ? .501f : -.501f);
            face.transform.localRotation = Quaternion.Euler(0, side < 2 ? 90 : 0, 0);
            face.transform.localScale = new Vector3(WorldBounds.Size, height + 256, 1);
            face.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = face.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.enabled = false;
            renderers[side] = r;
        }

        void Update()
        {
            if (Time.unscaledTime < next)
                return;
            next = Time.unscaledTime + .2f;
            Vector3 p = world.Follow ? world.Follow.position : Vector3.zero;
            for (int i = 0; i < 4; i++)
            {
                float distance =
                    i == 0 ? p.x - WorldBounds.Min
                    : i == 1 ? WorldBounds.Max - p.x
                    : i == 2 ? p.z - WorldBounds.Min
                    : WorldBounds.Max - p.z;
                renderers[i].enabled = world.Follow && distance < 34;
            }
        }

        void OnDestroy()
        {
            if (Application.isPlaying)
            {
                Destroy(mesh);
                Destroy(material);
            }
            else
            {
                DestroyImmediate(mesh);
                DestroyImmediate(material);
            }
        }
    }
}
