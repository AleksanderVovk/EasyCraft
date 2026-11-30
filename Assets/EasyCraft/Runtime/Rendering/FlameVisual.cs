using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace EasyCraft
{
    internal static class FlameVisual
    {
        internal const int Frames = 4;
        internal const int EntityStart = 176;
        const int CampStart = 180,
            EmberTile = 184;

        internal readonly struct Tongue
        {
            readonly Vector3 baseCenter,
                span;
            readonly float height;
            internal readonly float Phase;

            internal Tongue(
                float x,
                float y,
                float z,
                float alongX,
                float alongZ,
                float height,
                float phase
            )
            {
                baseCenter = new Vector3(x, y, z);
                span = new Vector3(alongX, 0, alongZ);
                this.height = height;
                Phase = phase;
            }

            internal Vector3 Corner(int i) =>
                baseCenter + (i == 0 || i == 3 ? -span : span) + Vector3.up * (i >= 2 ? height : 0);
        }

        internal static readonly Tongue[] CampTongues =
        {
            new Tongue(.50f, .15f, .50f, .31f, .16f, .69f, 0),
            new Tongue(.50f, .14f, .50f, -.15f, .31f, .64f, 1.7f),
            new Tongue(.29f, .13f, .44f, .16f, -.085f, .43f, 3.1f),
            new Tongue(.67f, .13f, .61f, .12f, .13f, .49f, 2.4f),
        };

        static readonly Tongue[] EntityTongues =
        {
            new Tongue(-.31f, .04f, .28f, .25f, .13f, .58f, 0),
            new Tongue(.26f, .11f, .36f, -.11f, .25f, .53f, 1.7f),
            new Tongue(.37f, .32f, -.11f, .14f, .22f, .52f, 3.1f),
            new Tongue(-.31f, .30f, -.23f, .20f, -.15f, .57f, .8f),
            new Tongue(.03f, .06f, -.36f, .29f, .05f, .53f, 2.5f),
            new Tongue(.03f, .30f, .37f, .21f, -.11f, .41f, 1.1f),
        };

        static readonly Tongue[] CampEmbers =
        {
            new Tongue(.32f, .45f, .42f, .11f, .025f, .20f, .15f),
            new Tongue(.58f, .49f, .37f, .10f, -.045f, .20f, .63f),
            new Tongue(.64f, .38f, .63f, .08f, .06f, .16f, .87f),
        };

        internal static int EntityTile(AtlasDefinition atlas)
        {
            foreach (var entry in atlas.tiles)
                if (entry.id == "entity_fire_0")
                    return entry.index;
            return 168;
        }

        internal static Rect UV(AtlasDefinition atlas, int tile, int width, int height)
        {
            var rect = AtlasBuilder.UV(atlas, tile);
            float x = .5f / width,
                y = .5f / height;
            return new Rect(rect.x + x, rect.y + y, rect.width - 2 * x, rect.height - 2 * y);
        }

        internal static void Set(
            ref GameObject view,
            VoxelWorld world,
            Transform parent,
            bool active,
            float width,
            float height
        )
        {
            if (!view)
            {
                if (!active)
                    return;
                view = new GameObject("Entity flames", typeof(MeshFilter), typeof(MeshRenderer));
                view.transform.SetParent(parent, false);
                view.GetComponent<MeshFilter>().sharedMesh = world.FlameMesh;
                var renderer = view.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = world.BlockMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            if (active)
                view.transform.localScale = new Vector3(width + .20f, height * .85f, width + .20f);
            if (view.activeSelf != active)
                view.SetActive(active);
        }

        internal static void AppendCampfire(
            VoxelWorld world,
            Vector3Int cell,
            Vector3Int local,
            int tile,
            List<Vector3> vertices,
            List<int> triangles,
            List<Vector2> uv,
            List<Color> colors,
            List<Vector4> metadata
        )
        {
            var atlas = world.Content.Atlas;
            int width = world.AtlasTexture.width,
                height = world.AtlasTexture.height;
            float phase = (world.Generator.Hash(cell.x, cell.z) % 997) * .013f;
            bool animated = tile == CampStart;
            var rect = UV(atlas, tile, width, height);
            foreach (var tongue in CampTongues)
                Append(
                    tongue,
                    local,
                    rect,
                    new Vector4(animated ? 8f / width : 0, tongue.Phase + phase, 0, -2),
                    vertices,
                    triangles,
                    uv,
                    colors,
                    metadata
                );
            if (!animated)
                return;
            var emberRect = UV(atlas, EmberTile, width, height);
            foreach (var ember in CampEmbers)
                Append(
                    ember,
                    local,
                    emberRect,
                    new Vector4(ember.Phase + phase, .76f, 0, -3),
                    vertices,
                    triangles,
                    uv,
                    colors,
                    metadata
                );
        }

        static void Append(
            Tongue tongue,
            Vector3 offset,
            Rect rect,
            Vector4 data,
            List<Vector3> vertices,
            List<int> triangles,
            List<Vector2> uv,
            List<Color> colors,
            List<Vector4> metadata
        )
        {
            int first = vertices.Count;
            for (int i = 0; i < 4; i++)
            {
                vertices.Add(offset + tongue.Corner(i));
                uv.Add(
                    new Vector2(
                        i == 0 || i == 3 ? rect.xMin : rect.xMax,
                        i < 2 ? rect.yMin : rect.yMax
                    )
                );
                colors.Add(Color.white);
                var effect = data;
                if (effect.w == -2)
                    effect.z = i < 2 ? 0 : 1;
                metadata.Add(effect);
            }
            for (int side = 0; side < 2; side++)
            {
                triangles.Add(first);
                triangles.Add(first + (side == 0 ? 1 : 2));
                triangles.Add(first + (side == 0 ? 2 : 1));
                triangles.Add(first);
                triangles.Add(first + (side == 0 ? 2 : 3));
                triangles.Add(first + (side == 0 ? 3 : 2));
            }
        }

        internal static Mesh Build(VoxelWorld world)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            var uv = new List<Vector2>();
            var colors = new List<Color>();
            var metadata = new List<Vector4>();
            int tile = EntityTile(world.Content.Atlas);
            int width = world.AtlasTexture.width,
                height = world.AtlasTexture.height;
            var rect = UV(world.Content.Atlas, tile, width, height);
            foreach (var tongue in EntityTongues)
                Append(
                    tongue,
                    Vector3.zero,
                    rect,
                    new Vector4(tile == EntityStart ? 8f / width : 0, tongue.Phase, 0, -2),
                    vertices,
                    triangles,
                    uv,
                    colors,
                    metadata
                );
            var mesh = new Mesh { name = "Shared entity flames" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.SetUVs(0, uv);
            mesh.SetUVs(1, metadata);
            mesh.SetColors(colors);
            mesh.RecalculateBounds();
            var bounds = mesh.bounds;
            bounds.Expand(.15f);
            mesh.bounds = bounds;
            return mesh;
        }
    }
}
