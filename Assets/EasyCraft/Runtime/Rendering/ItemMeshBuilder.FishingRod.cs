using UnityEngine;

namespace EasyCraft
{
    public static partial class ItemMeshBuilder
    {
        internal static readonly Vector3 RodTip = new Vector3(.55f, .9f, 0);

        static Mesh FishingRod(
            Texture2D atlas,
            AtlasDefinition definition,
            ItemDefinition item,
            bool rig
        )
        {
            var mesh = new Builder();
            Vector2 Texel(int x, int row) =>
                new Vector2(
                    (item.tile % definition.columns * 8 + x + .5f) / atlas.width,
                    (item.tile / definition.columns * 8 + 7 - row + .5f) / atlas.height
                );
            var wood = Texel(3, 3);
            var dark = Texel(0, 7);
            var steel = Texel(6, 6);
            var stringColor = Texel(7, 4);
            void Beam(Vector3 from, Vector3 to, float width, Vector2 uv)
            {
                var center = (from + to) * .5f;
                var rotation = Quaternion.FromToRotation(Vector3.up, to - from);
                var size = new Vector3(width, Vector3.Distance(from, to) + width * .2f, width);
                Vector3 V(int face, int corner) =>
                    center
                    + rotation
                        * Vector3.Scale(VoxelChunk.Faces[face][corner] - Vector3.one * .5f, size);
                for (int face = 0; face < 6; face++)
                    mesh.Quad(
                        V(face, 0),
                        V(face, 1),
                        V(face, 2),
                        V(face, 3),
                        uv,
                        face == 2 ? 1 : .8f
                    );
            }
            Beam(new Vector3(-.08f, -.14f, 0), new Vector3(.18f, .28f, 0), .075f, dark);
            Beam(new Vector3(.04f, .04f, 0), RodTip, .045f, wood);
            for (int i = 1; i <= 3; i++)
            {
                var point = Vector3.Lerp(Vector3.zero, RodTip, i / 3f);
                Beam(point + Vector3.back * .035f, point + Vector3.forward * .035f, .025f, steel);
            }
            Beam(new Vector3(.07f, .09f, -.06f), new Vector3(.07f, .09f, .06f), .105f, steel);
            if (rig)
            {
                var shaft = RodTip.normalized;
                var side = new Vector3(shaft.y, -shaft.x, 0);
                var down = (-shaft * .55f + side * .835f).normalized;
                var outward = (shaft * .835f + side * .55f).normalized;
                var eye = RodTip + down * .35f;
                Beam(RodTip, eye, .009f, stringColor);
                var bend = eye + down * .13f;
                var toe = bend + outward * .075f;
                var point = toe - down * .065f;
                Beam(eye, bend, .023f, steel);
                Beam(bend, toe, .023f, steel);
                Beam(toe, point, .023f, steel);
                Beam(point, point - outward * .018f - down * .015f, .018f, steel);
            }
            return mesh.Finish(rig ? "Fishing rod with line and J hook" : "Fishing rod cast");
        }
    }
}
