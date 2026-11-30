using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace EasyCraft
{
    /// <summary>Voxel plates in normalized avatar space, rigidly bound to the matching animated bones.</summary>
    internal sealed class ArmorModel
    {
        static readonly string[] JointNames =
        {
            "Head",
            "Chest",
            "Arm.L",
            "Arm.R",
            "Thigh.L",
            "Thigh.R",
            "Shin.L",
            "Shin.R",
            "Foot.L",
            "Foot.R",
        };
        static readonly Vector2[] Corners =
        {
            Vector2.zero,
            Vector2.right,
            Vector2.one,
            Vector2.up,
        };
        static readonly float[] FaceLight = { .82f, .70f, 1, .53f, .94f, .73f };
        readonly ItemDefinition[] pieces = new ItemDefinition[ArmorEquipment.Count];
        readonly SkinnedMeshRenderer renderer;
        readonly ContentRegistry content;
        readonly Texture2D atlas;
        readonly Matrix4x4[] bindposes = new Matrix4x4[JointNames.Length];
        Mesh mesh;
        bool girl;

        internal ArmorModel(
            Transform avatar,
            ContentRegistry content,
            Texture2D atlas,
            Material material
        )
        {
            this.content = content;
            this.atlas = atlas;
            var root = new GameObject("Equipped Armor");
            root.layer = avatar.gameObject.layer;
            root.transform.SetParent(avatar, false);
            renderer = root.AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.rootBone = avatar;
            renderer.localBounds = new Bounds(Vector3.up, new Vector3(1.7f, 2.6f, 1.5f));
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
        }

        internal void Bind(Dictionary<string, Transform> skeleton, bool girl)
        {
            this.girl = girl;
            var joints = new Transform[JointNames.Length];
            var matrix = renderer.transform.localToWorldMatrix;
            for (int i = 0; i < JointNames.Length; i++)
            {
                joints[i] = skeleton[JointNames[i]];
                bindposes[i] = joints[i].worldToLocalMatrix * matrix;
            }
            renderer.bones = joints;
            Rebuild();
        }

        internal bool Set(string[] ids)
        {
            bool changed = false;
            for (int slot = 0; slot < pieces.Length; slot++)
            {
                string id = ids != null && slot < ids.Length ? ids[slot] : null;
                ItemDefinition item = null;
                if (
                    !string.IsNullOrEmpty(id)
                    && content.Items.TryGetValue(id, out var known)
                    && ArmorEquipment.Slot(known.armorSlot) == slot
                )
                    item = known;
                if (pieces[slot] == item)
                    continue;
                pieces[slot] = item;
                changed = true;
            }
            if (changed)
                Rebuild();
            return changed;
        }

        internal void Preview(MaterialPropertyBlock properties) =>
            renderer.SetPropertyBlock(properties);

        void Rebuild()
        {
            ReleaseMesh();
            if (System.Array.TrueForAll(pieces, item => item == null))
            {
                renderer.enabled = false;
                return;
            }

            var vertices = new List<Vector3>(512);
            var uv = new List<Vector2>(512);
            var weights = new List<BoneWeight>(512);
            var colors = new List<Color32>(512);
            var triangles = new List<int>(768);
            void Box(
                int bone,
                ItemDefinition piece,
                bool trim,
                float x,
                float y,
                float z,
                float right,
                float top,
                float back
            )
            {
                int tile = trim && piece.armorTrimTile >= 0 ? piece.armorTrimTile : piece.armorTile;
                BoxTile(bone, tile, x, y, z, right, top, back);
            }
            void BoxTile(
                int bone,
                int tile,
                float x,
                float y,
                float z,
                float right,
                float top,
                float back
            )
            {
                var rect = AtlasBuilder.UV(content.Atlas, tile);
                float ix = .5f / atlas.width,
                    iy = .5f / atlas.height;
                var min = new Vector3(x, y, z);
                var size = new Vector3(right - x, top - y, back - z);
                for (int face = 0; face < 6; face++)
                {
                    int start = vertices.Count;
                    var light = Color.white * FaceLight[face];
                    light.a = 1;
                    for (int corner = 0; corner < 4; corner++)
                    {
                        vertices.Add(min + Vector3.Scale(VoxelChunk.Faces[face][corner], size));
                        uv.Add(
                            new Vector2(
                                Mathf.Lerp(rect.xMin + ix, rect.xMax - ix, Corners[corner].x),
                                Mathf.Lerp(rect.yMin + iy, rect.yMax - iy, Corners[corner].y)
                            )
                        );
                        weights.Add(new BoneWeight { boneIndex0 = bone, weight0 = 1 });
                        colors.Add(light);
                    }
                    triangles.Add(start);
                    triangles.Add(start + 1);
                    triangles.Add(start + 2);
                    triangles.Add(start);
                    triangles.Add(start + 2);
                    triangles.Add(start + 3);
                }
            }

            for (int slot = 0; slot < pieces.Length; slot++)
                if (UsesHideShape(pieces[slot]))
                    BearArmorShape.Build(slot, pieces[slot], girl, BoxTile);

            if (pieces[0] != null && !UsesHideShape(pieces[0]))
            {
                // Open helmet. The rear is short so the longer hairstyle can hang freely.
                var item = pieces[0];
                float front = girl ? .267f : .241f;
                Box(0, item, false, -.278f, 1.925f, -.230f, .278f, 2.023f, front);
                Box(0, item, true, -.288f, 1.890f, front - .044f, .288f, 1.946f, front + .027f);
                Box(0, item, false, -.289f, 1.737f, -.159f, -.246f, 1.944f, front + .004f);
                Box(0, item, false, .246f, 1.737f, -.159f, .289f, 1.944f, front + .004f);
                Box(0, item, true, -.091f, 1.969f, -.197f, .091f, 2.039f, .181f);
            }
            if (pieces[1] != null && !UsesHideShape(pieces[1]))
            {
                var item = pieces[1];
                // Front plating and separate shoulder guards leave the scarf and cape mobile.
                Box(1, item, true, -.221f, 1.000f, .125f, .221f, 1.333f, .223f);
                Box(1, item, false, -.207f, 1.137f, .210f, .207f, 1.344f, .258f);
                Box(1, item, false, -.169f, 1.016f, .216f, .169f, 1.142f, .251f);
                Box(1, item, true, -.040f, 1.231f, .249f, .040f, 1.307f, .274f);
                Box(2, item, true, -.397f, 1.252f, -.131f, -.230f, 1.391f, .137f);
                Box(3, item, true, .230f, 1.252f, -.131f, .397f, 1.391f, .137f);
                Box(2, item, false, -.410f, 1.255f, -.107f, -.371f, 1.350f, .111f);
                Box(3, item, false, .371f, 1.255f, -.107f, .410f, 1.350f, .111f);
            }
            for (int side = 0; side < 2; side++)
            {
                float x = side == 0 ? -.119f : .119f;
                if (pieces[2] != null && !UsesHideShape(pieces[2]))
                {
                    var item = pieces[2];
                    Box(4 + side, item, false, x - .097f, .604f, .096f, x + .097f, .817f, .159f);
                    Box(4 + side, item, true, x - .104f, .773f, .104f, x + .104f, .827f, .172f);
                    Box(6 + side, item, true, x - .088f, .483f, .106f, x + .088f, .565f, .165f);
                    Box(6 + side, item, false, x - .079f, .279f, .105f, x + .079f, .492f, .149f);
                }
                if (pieces[3] != null && !UsesHideShape(pieces[3]))
                {
                    var item = pieces[3];
                    Box(8 + side, item, true, x - .114f, .000f, -.129f, x + .114f, .042f, .197f);
                    Box(8 + side, item, false, x - .113f, .040f, .108f, x + .113f, .111f, .196f);
                    Box(8 + side, item, false, x - .113f, .040f, -.132f, x - .082f, .137f, .126f);
                    Box(8 + side, item, false, x + .082f, .040f, -.132f, x + .113f, .137f, .126f);
                    Box(6 + side, item, true, x - .110f, .179f, -.129f, x + .110f, .246f, .137f);
                }
            }
            for (int slot = 0; slot < pieces.Length; slot++)
                if (pieces[slot]?.armorStyle == "dragon_scales")
                    DragonArmorShape.Build(slot, pieces[slot], BoxTile);
            for (int slot = 0; slot < pieces.Length; slot++)
                if (pieces[slot]?.armorStyle == "crab_shell")
                    CrabArmorShape.Build(slot, pieces[slot], BoxTile);
            mesh = new Mesh { name = "Explorer armor" };
            if (pieces[1]?.armorStyle == "eagle_wings")
                AdventureArmorShape.Eagle(pieces[1], BoxTile);
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.SetUVs(0, uv);
            mesh.SetColors(colors);
            mesh.bindposes = bindposes;
            mesh.boneWeights = weights.ToArray();
            mesh.RecalculateBounds();
            renderer.sharedMesh = mesh;
            renderer.enabled = true;
        }

        static bool UsesHideShape(ItemDefinition item) =>
            item?.armorStyle == "bear_hide"
            || item?.armorStyle == "orc_leather"
            || item?.armorStyle == "wolf_hide"
            || item?.armorStyle == "mammoth_hide";

        void ReleaseMesh()
        {
            if (renderer)
                renderer.sharedMesh = null;
            if (mesh)
            {
                if (Application.isPlaying)
                    Object.Destroy(mesh);
                else
                    Object.DestroyImmediate(mesh);
            }
            mesh = null;
        }

        internal void Dispose() => ReleaseMesh();
    }
}
