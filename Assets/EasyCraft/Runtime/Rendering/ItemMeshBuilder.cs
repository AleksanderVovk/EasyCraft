using System.Collections.Generic;
using UnityEngine;

namespace EasyCraft
{
    /// <summary>Builds watertight silhouettes directly from the actual atlas alpha, including edited PNGs.</summary>
    public static partial class ItemMeshBuilder
    {
        sealed class Builder
        {
            readonly List<Vector3> vertices = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<Color> colors = new List<Color>();
            readonly List<int> triangles = new List<int>();

            public void Quad(
                Vector3 a,
                Vector3 b,
                Vector3 c,
                Vector3 d,
                Vector2 texel,
                float light
            ) => Quad(a, b, c, d, new Rect(texel.x, texel.y, 0, 0), light);

            public void Quad(
                Vector3 a,
                Vector3 b,
                Vector3 c,
                Vector3 d,
                Rect r,
                float light,
                bool triangle = false
            )
            {
                int i = vertices.Count;
                vertices.Add(a);
                vertices.Add(b);
                vertices.Add(c);
                triangles.Add(i);
                triangles.Add(i + 1);
                triangles.Add(i + 2);
                uv.Add(new Vector2(r.xMin, r.yMin));
                uv.Add(new Vector2(r.xMax, r.yMin));
                uv.Add(new Vector2(triangle ? r.center.x : r.xMax, r.yMax));
                if (!triangle)
                {
                    vertices.Add(d);
                    triangles.Add(i);
                    triangles.Add(i + 2);
                    triangles.Add(i + 3);
                    uv.Add(new Vector2(r.xMin, r.yMax));
                }
                for (int n = i; n < vertices.Count; n++)
                    colors.Add(new Color(light, light, light, 1));
            }

            public Mesh Finish(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(vertices);
                mesh.SetTriangles(triangles, 0);
                // Shared atlas shader must never treat held items, cracks or debris as world voxels.
                var anchors = new List<Vector4>(vertices.Count);
                for (int i = 0; i < vertices.Count; i++)
                    anchors.Add(Vector4.zero);
                mesh.SetUVs(1, anchors);
                mesh.SetUVs(0, uv);
                mesh.SetColors(colors);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        public static Mesh Extrude(
            Texture2D atlas,
            AtlasDefinition definition,
            ItemDefinition item,
            float depth,
            int bites = 0
        )
        {
            if (item.id == "fishing_rod")
                return FishingRod(atlas, definition, item, bites == 0);
            if (IsSolidWeapon(item))
                return SolidWeapon(atlas, definition, item);
            int sx = item.tile % definition.columns * 8,
                sy = item.tile / definition.columns * 8;
            var pixels = atlas.GetPixels(sx, sy, 8, 8);
            if (bites > 0)
                CutBites(pixels, bites);
            bool Solid(int x, int y) =>
                x >= 0 && x < 8 && y >= 0 && y < 8 && pixels[x + y * 8].a > .3f;
            var m = new Builder();
            float front = -depth * .5f,
                back = depth * .5f;
            for (int y = 0; y < 8; y++)
            for (int x = 0; x < 8; x++)
            {
                if (!Solid(x, y))
                    continue;
                float x0 = (x - item.grip.x) / 8,
                    x1 = x0 + .125f,
                    y0 = (y - item.grip.y) / 8,
                    y1 = y0 + .125f;
                Vector2 uv = new Vector2(
                    (sx + x + .5f) / atlas.width,
                    (sy + y + .5f) / atlas.height
                );
                m.Quad(
                    new Vector3(x1, y0, front),
                    new Vector3(x0, y0, front),
                    new Vector3(x0, y1, front),
                    new Vector3(x1, y1, front),
                    uv,
                    1
                );
                m.Quad(
                    new Vector3(x0, y0, back),
                    new Vector3(x1, y0, back),
                    new Vector3(x1, y1, back),
                    new Vector3(x0, y1, back),
                    uv,
                    .9f
                );
                if (!Solid(x - 1, y))
                    m.Quad(
                        new Vector3(x0, y0, front),
                        new Vector3(x0, y0, back),
                        new Vector3(x0, y1, back),
                        new Vector3(x0, y1, front),
                        uv,
                        .55f
                    );
                if (!Solid(x + 1, y))
                    m.Quad(
                        new Vector3(x1, y0, back),
                        new Vector3(x1, y0, front),
                        new Vector3(x1, y1, front),
                        new Vector3(x1, y1, back),
                        uv,
                        .72f
                    );
                if (!Solid(x, y + 1))
                    m.Quad(
                        new Vector3(x0, y1, back),
                        new Vector3(x1, y1, back),
                        new Vector3(x1, y1, front),
                        new Vector3(x0, y1, front),
                        uv,
                        .95f
                    );
                if (!Solid(x, y - 1))
                    m.Quad(
                        new Vector3(x0, y0, front),
                        new Vector3(x1, y0, front),
                        new Vector3(x1, y0, back),
                        new Vector3(x0, y0, back),
                        uv,
                        .5f
                    );
            }
            return m.Finish(item.id + " extruded 8x8");
        }

        static void CutBites(Color[] pixels, int bites)
        {
            int minX = 8,
                minY = 8,
                maxX = -1,
                maxY = -1;
            for (int y = 0; y < 8; y++)
            for (int x = 0; x < 8; x++)
            {
                if (pixels[x + y * 8].a <= .3f)
                    continue;
                minX = Mathf.Min(minX, x);
                minY = Mathf.Min(minY, y);
                maxX = Mathf.Max(maxX, x);
                maxY = Mathf.Max(maxY, y);
            }
            if (maxX < minX)
                return;
            for (int y = minY; y <= maxY; y++)
            for (int x = minX; x <= maxX; x++)
            {
                var point = new Vector2(
                    (x - minX + .5f) / (maxX - minX + 1),
                    (y - minY + .5f) / (maxY - minY + 1)
                );
                if (
                    (point - new Vector2(.92f, .78f)).sqrMagnitude < .36f * .36f
                    || bites >= 2 && (point - new Vector2(.07f, .70f)).sqrMagnitude < .30f * .30f
                    || bites >= 3 && (point - new Vector2(.94f, .41f)).sqrMagnitude < .34f * .34f
                )
                    pixels[x + y * 8].a = 0;
            }
        }

        public static Mesh Block(
            BlockDefinition block,
            AtlasDefinition atlas,
            int textureWidth,
            int textureHeight
        )
        {
            if (block.IsFishTrap)
            {
                var trap = new Builder();
                foreach (var face in FishTrapShape.Visual(block))
                {
                    var rect = AtlasBuilder.UV(atlas, face.Tile);
                    float ix = .5f / textureWidth,
                        iy = .5f / textureHeight;
                    trap.Quad(
                        face.A - Vector3.one * .5f,
                        face.B - Vector3.one * .5f,
                        face.C - Vector3.one * .5f,
                        face.D - Vector3.one * .5f,
                        new Rect(
                            rect.x + ix,
                            rect.y + iy,
                            rect.width - ix * 2,
                            rect.height - iy * 2
                        ),
                        face.Side == 2 ? 1 : .82f
                    );
                }
                return trap.Finish("Wooden fish trap");
            }
            if (block.IsFence)
                return Fence(
                    block,
                    atlas,
                    textureWidth,
                    textureHeight,
                    0,
                    new Vector3(.5f, FenceShape.Height * .5f, .5f)
                );
            if (block.IsDecor)
                return Decor(block, atlas, textureWidth, textureHeight, false);
            var m = new Builder();
            Rect UV(int face)
            {
                Rect r = AtlasBuilder.UV(atlas, block.Tile(face));
                float x = .5f / textureWidth,
                    y = .5f / textureHeight;
                return new Rect(r.x + x, r.y + y, r.width - x * 2, r.height - y * 2);
            }
            var a = (block.partial ? block.shapeMin : Vector3.zero) - Vector3.one * .5f;
            var b = (block.partial ? block.shapeMax : Vector3.one) - Vector3.one * .5f;
            m.Quad(
                new Vector3(b.x, a.y, b.z),
                new Vector3(b.x, a.y, a.z),
                new Vector3(b.x, b.y, a.z),
                new Vector3(b.x, b.y, b.z),
                UV(0),
                .8f
            );
            m.Quad(
                new Vector3(a.x, a.y, a.z),
                new Vector3(a.x, a.y, b.z),
                new Vector3(a.x, b.y, b.z),
                new Vector3(a.x, b.y, a.z),
                UV(1),
                .7f
            );
            m.Quad(
                new Vector3(a.x, b.y, b.z),
                new Vector3(b.x, b.y, b.z),
                new Vector3(b.x, b.y, a.z),
                new Vector3(a.x, b.y, a.z),
                UV(2),
                1
            );
            m.Quad(
                new Vector3(a.x, a.y, a.z),
                new Vector3(b.x, a.y, a.z),
                new Vector3(b.x, a.y, b.z),
                new Vector3(a.x, a.y, b.z),
                UV(3),
                .55f
            );
            m.Quad(
                new Vector3(a.x, a.y, b.z),
                new Vector3(b.x, a.y, b.z),
                new Vector3(b.x, b.y, b.z),
                new Vector3(a.x, b.y, b.z),
                UV(4),
                .9f
            );
            m.Quad(
                new Vector3(b.x, a.y, a.z),
                new Vector3(a.x, a.y, a.z),
                new Vector3(a.x, b.y, a.z),
                new Vector3(b.x, b.y, a.z),
                UV(5),
                .85f
            );
            return m.Finish(block.id + " cube");
        }

        internal static Mesh Decor(
            BlockDefinition block,
            AtlasDefinition atlas,
            int width,
            int height,
            bool crack
        )
        {
            var mesh = new Builder();
            bool rug = block.decor == "rug";
            foreach (var part in DecorShape.Parts(block))
            {
                var rect = AtlasBuilder.UV(atlas, crack ? 0 : part.Tile);
                float ix = .5f / width,
                    iy = .5f / height;
                var uv = new Rect(
                    rect.x + ix,
                    rect.y + iy,
                    rect.width - 2 * ix,
                    rect.height - 2 * iy
                );
                var min = part.Bounds.min - Vector3.one * .5f;
                var size = part.Bounds.size;
                // Held rugs show the entire motif on a folded swatch.
                if (rug && !crack)
                {
                    min.y = -.075f;
                    size.y = .15f;
                }
                if (rug && crack)
                    min.y += .005f;
                for (int f = rug && crack ? 2 : 0; f < (rug && crack ? 3 : 6); f++)
                {
                    var corners = VoxelChunk.Faces[f];
                    Vector3 Point(int i) => min + Vector3.Scale(corners[i], size);
                    mesh.Quad(
                        Point(0),
                        Point(1),
                        Point(2),
                        Point(3),
                        uv,
                        f == 2 ? 1
                            : f == 3 ? .55f
                            : f < 2 ? .78f
                            : .88f
                    );
                }
            }
            if (block.decor == "campfire" && !crack)
            {
                var uv = FlameVisual.UV(atlas, block.decorTile, width, height);
                foreach (var tongue in FlameVisual.CampTongues)
                {
                    var pivot = Vector3.one * .5f;
                    var a = tongue.Corner(0) - pivot;
                    var b = tongue.Corner(1) - pivot;
                    var c = tongue.Corner(2) - pivot;
                    var d = tongue.Corner(3) - pivot;
                    mesh.Quad(a, b, c, d, uv, 1);
                    mesh.Quad(b, a, d, c, uv, 1);
                }
            }
            return mesh.Finish(block.id);
        }

        internal static Mesh Fence(
            BlockDefinition block,
            AtlasDefinition atlas,
            int width,
            int height,
            int mask,
            Vector3 pivot
        )
        {
            var mesh = new Builder();
            float x = .5f / width,
                y = .5f / height;
            foreach (var face in FenceShape.Visual(mask))
            {
                var r = AtlasBuilder.UV(atlas, block.Tile(face.Side));
                var uv = new Rect(r.x + x, r.y + y, r.width - x * 2, r.height - y * 2);
                float light =
                    face.Side == 2 ? 1
                    : face.Side == 3 ? .55f
                    : face.Side < 2 ? .78f
                    : .88f;
                mesh.Quad(
                    face.A - pivot,
                    face.B - pivot,
                    face.C - pivot,
                    face.D - pivot,
                    uv,
                    light,
                    face.Triangle
                );
            }
            return mesh.Finish(block.id);
        }
    }
}
