using System.Collections.Generic;
using UnityEngine;

namespace EasyCraft
{
    internal static class AquaticMeshBuilder
    {
        internal static Mesh Build(VoxelWorld world, VoxelChunk chunk, out int count)
        {
            count = 0;
            var a = world.Content.Fluids.aquaticPlants;
            if (!a.enabled || chunk.AquaticCells.Count == 0)
                return null;
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var anchors = new List<Vector4>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            var offset = new Vector3(
                chunk.Coordinate.x * world.Content.Settings.chunkSize,
                0,
                chunk.Coordinate.y * world.Content.Settings.chunkSize
            );
            foreach (var cell in chunk.AquaticCells)
            {
                if (count >= a.maxPerChunk)
                    break;
                var b = world.Content.Block(world.Sample(cell));
                if (!b.aquatic)
                    continue;
                uint hash = world.Generator.Hash(cell.x + 1931, cell.z - 7387);
                float yaw = (hash & 255) / 255f * Mathf.PI;
                var root =
                    (Vector3)cell
                    + new Vector3(
                        .5f + (((hash >> 8) & 15) / 15f - .5f) * .25f,
                        .015f,
                        .5f + (((hash >> 12) & 15) / 15f - .5f) * .25f
                    );
                int cards = b.id == "water_rosette_teal" ? 3 : 2;
                float width = b.id == "water_rosette_teal" ? .83f : .73f;
                float height = b.aquaticHeight * (.85f + ((hash >> 20) & 15) / 15f * .15f);
                var r = AtlasBuilder.UV(world.Content.Atlas, b.aquaticTile);
                float ix = .5f / world.AtlasTexture.width,
                    iy = .5f / world.AtlasTexture.height;
                for (int card = 0; card < cards; card++)
                {
                    float angle = yaw + card * Mathf.PI / cards;
                    var side = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * width * .5f;
                    int start = vertices.Count;
                    vertices.Add(root - side - offset);
                    vertices.Add(root + side - offset);
                    vertices.Add(root + side + Vector3.up * height - offset);
                    vertices.Add(root - side + Vector3.up * height - offset);
                    uv.Add(new Vector2(r.xMin + ix, r.yMin + iy));
                    uv.Add(new Vector2(r.xMax - ix, r.yMin + iy));
                    uv.Add(new Vector2(r.xMax - ix, r.yMax - iy));
                    uv.Add(new Vector2(r.xMin + ix, r.yMax - iy));
                    for (int i = 0; i < 4; i++)
                    {
                        anchors.Add(new Vector4(root.x, root.y, root.z, 0));
                        float shade = i < 2 ? .66f : .94f;
                        colors.Add(new Color(shade, shade, shade, 1));
                    }
                    triangles.Add(start);
                    triangles.Add(start + 1);
                    triangles.Add(start + 2);
                    triangles.Add(start);
                    triangles.Add(start + 2);
                    triangles.Add(start + 3);
                }
                count++;
            }
            if (count == 0)
                return null;
            var mesh = new Mesh { name = "Batched aquatic plants" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.SetUVs(0, uv);
            mesh.SetUVs(1, anchors);
            mesh.SetColors(colors);
            mesh.RecalculateBounds();
            var bounds = mesh.bounds;
            bounds.Expand(.16f);
            mesh.bounds = bounds;
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
