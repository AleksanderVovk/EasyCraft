using UnityEngine;

namespace EasyCraft
{
    public static partial class ItemMeshBuilder
    {
        internal static bool IsSolidWeapon(ItemDefinition item) =>
            item.id == "bone_spear" || item.id == "orc_mace";

        internal static Mesh BuildOrcBow(
            Texture2D atlas,
            AtlasDefinition definition,
            ItemDefinition item
        )
        {
            var mesh = new Builder();
            Vector2 Texel(int x, int row) =>
                new Vector2(
                    (item.tile % definition.columns * 8 + x + .5f) / atlas.width,
                    (item.tile / definition.columns * 8 + 7 - row + .5f) / atlas.height
                );

            var wood = Texel(2, 2);
            var binding = Texel(0, 5);
            void Limb(Vector3 from, Vector3 to, float width, float depth, Vector2 uv)
            {
                var center = (from + to) * .5f;
                var rotation = Quaternion.FromToRotation(Vector3.up, to - from);
                var size = new Vector3(width, Vector3.Distance(from, to) + .018f, depth);
                Vector3 Corner(int face, int corner) =>
                    center
                    + rotation
                        * Vector3.Scale(VoxelChunk.Faces[face][corner] - Vector3.one * .5f, size);
                for (int face = 0; face < 6; face++)
                    mesh.Quad(
                        Corner(face, 0),
                        Corner(face, 1),
                        Corner(face, 2),
                        Corner(face, 3),
                        uv,
                        face == 2 ? 1
                            : face == 3 ? .67f
                            : .84f
                    );
            }

            Limb(Vector3.down * .125f, Vector3.up * .125f, .083f, .092f, binding);
            for (int side = -1; side <= 1; side += 2)
            {
                var shoulder = new Vector3(0, side * .29f, .065f);
                var bend = new Vector3(0, side * .48f, -.037f);
                var tip = new Vector3(0, side * .57f, -.22f);
                Limb(Vector3.up * (side * .105f), shoulder, .062f, .079f, wood);
                Limb(shoulder, bend, .052f, .069f, wood);
                Limb(bend, tip, .043f, .054f, wood);
            }
            return mesh.Finish("Orc bow");
        }

        // +Y points toward the head. The origin is the middle of the hand grip.
        static Mesh SolidWeapon(Texture2D atlas, AtlasDefinition definition, ItemDefinition item)
        {
            bool spear = item.id == "bone_spear";
            var mesh = new Builder();
            Vector2 Texel(int x, int row) =>
                new Vector2(
                    (item.tile % definition.columns * 8 + x + .5f) / atlas.width,
                    (item.tile / definition.columns * 8 + 7 - row + .5f) / atlas.height
                );
            Vector2 shaft = Texel(3, 4),
                binding = Texel(2, 6),
                dark = Texel(4, 3);
            Vector2 iron = spear ? Texel(6, 1) : Texel(5, 2);
            Vector2 edge = spear ? Texel(7, 1) : Texel(6, 2);

            Vector3 Ring(int i, int sides, float y, float width, float depth)
            {
                float angle = (i + (sides == 4 ? 0 : .5f)) * Mathf.PI * 2 / sides;
                return new Vector3(Mathf.Sin(angle) * width, y, Mathf.Cos(angle) * depth);
            }

            void Segment(
                int sides,
                float low,
                float high,
                Vector2 start,
                Vector2 end,
                Vector2 uv,
                bool caps = false
            )
            {
                for (int i = 0; i < sides; i++)
                {
                    var a = Ring(i, sides, low, start.x, start.y);
                    var b = Ring(i + 1, sides, low, start.x, start.y);
                    var c = Ring(i + 1, sides, high, end.x, end.y);
                    var d = Ring(i, sides, high, end.x, end.y);
                    float shade = .75f + .22f * Mathf.Cos(i * Mathf.PI * 2 / sides - .5f);
                    mesh.Quad(a, b, c, d, uv, shade);
                    if (!caps)
                        continue;
                    mesh.Quad(
                        Vector3.up * low,
                        b,
                        a,
                        default,
                        new Rect(uv, Vector2.zero),
                        .68f,
                        true
                    );
                    mesh.Quad(
                        Vector3.up * high,
                        d,
                        c,
                        default,
                        new Rect(uv, Vector2.zero),
                        1,
                        true
                    );
                }
            }

            void Band(float bottom, float height, float radius, Vector2 uv) =>
                Segment(
                    6,
                    bottom,
                    bottom + height,
                    Vector2.one * radius,
                    Vector2.one * radius,
                    uv,
                    true
                );

            float shaftTop = spear ? .76f : .52f;
            Segment(6, -.19f, shaftTop, Vector2.one * .035f, Vector2.one * .027f, shaft, true);
            Band(-.195f, .054f, .043f, iron);
            for (int i = 0; i < 5; i++)
                Band(-.12f + i * .042f, .023f, .042f, i % 2 == 0 ? binding : dark);
            if (spear)
            {
                Band(.66f, .12f, .041f, binding);
                Segment(
                    4,
                    .75f,
                    .88f,
                    new Vector2(.04f, .032f),
                    new Vector2(.095f, .042f),
                    iron,
                    true
                );
                Segment(
                    4,
                    .88f,
                    1.18f,
                    new Vector2(.095f, .042f),
                    new Vector2(.003f, .003f),
                    edge,
                    true
                );
            }
            else
            {
                Band(.43f, .11f, .049f, binding);
                Segment(6, .48f, .56f, Vector2.one * .066f, Vector2.one * .115f, dark, true);
                Segment(6, .56f, .78f, Vector2.one * .115f, Vector2.one * .115f, iron, true);
                Segment(6, .78f, .86f, Vector2.one * .115f, Vector2.one * .063f, iron, true);
                for (int i = 0; i < 6; i++)
                {
                    float angle = (i + 1) * Mathf.PI / 3;
                    var outward = new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle));
                    var across = Vector3.Cross(Vector3.up, outward) * .04f;
                    var center = Vector3.up * .67f + outward * .092f;
                    var peak = center + outward * .09f;
                    var a = center + Vector3.up * .052f;
                    var b = center + across;
                    var c = center - Vector3.up * .052f;
                    var d = center - across;
                    var uv = new Rect(edge, Vector2.zero);
                    mesh.Quad(a, b, peak, default, uv, 1, true);
                    mesh.Quad(b, c, peak, default, uv, .82f, true);
                    mesh.Quad(c, d, peak, default, uv, .69f, true);
                    mesh.Quad(d, a, peak, default, uv, .91f, true);
                }
                Band(.85f, .026f, .062f, edge);
            }
            return mesh.Finish(item.id + " solid 3D");
        }
    }
}
