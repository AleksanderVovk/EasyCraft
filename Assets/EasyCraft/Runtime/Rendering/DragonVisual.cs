using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace EasyCraft
{
    /// <summary>A single skinned mesh; all three necks, jaws, limbs, wings and tail joints animate independently.</summary>
    public sealed class DragonVisual : MonoBehaviour
    {
        readonly Transform[] joints = new Transform[16];
        readonly Vector3[] rest = new Vector3[16];
        readonly List<BoxCollider> hitboxes = new List<BoxCollider>();
        SkinnedMeshRenderer skin;
        Material material;
        Mesh mesh;
        MaterialPropertyBlock properties;
        DragonBoss boss;
        float flashAt = -100,
            deathAt = -100;
        bool dead;

        internal void Initialize()
        {
            rest[0] = new Vector3(0, 2, 0);
            rest[1] = new Vector3(-1.35f, 2.55f, 1.35f);
            rest[2] = new Vector3(0, 2.9f, 1.65f);
            rest[3] = new Vector3(1.35f, 2.55f, 1.35f);
            for (int h = 1; h <= 3; h++)
                rest[h + 3] = rest[h] + new Vector3(0, .55f, 1.6f);
            rest[7] = new Vector3(-1.5f, 1.45f, 1.3f);
            rest[8] = new Vector3(1.5f, 1.45f, 1.3f);
            rest[9] = new Vector3(-1.4f, 1.2f, -1.8f);
            rest[10] = new Vector3(1.4f, 1.2f, -1.8f);
            rest[11] = new Vector3(0, 1.35f, -2.5f);
            rest[12] = new Vector3(0, 1.2f, -4.2f);
            rest[13] = new Vector3(0, .95f, -5.7f);
            rest[14] = new Vector3(-1.6f, 2.7f, -.5f);
            rest[15] = new Vector3(1.6f, 2.7f, -.5f);
            for (int i = 0; i < joints.Length; i++)
            {
                int parent =
                    i >= 4 && i <= 6 ? i - 3
                    : i == 12 ? 11
                    : i == 13 ? 12
                    : i == 0 ? -1
                    : 0;
                var bone = new GameObject(
                    i >= 1 && i <= 3 ? "Head " + i
                    : i >= 4 && i <= 6 ? "Jaw " + (i - 3)
                    : "Dragon joint " + i
                ).transform;
                bone.SetParent(parent < 0 ? transform : joints[parent], false);
                bone.localPosition = rest[i] - (parent < 0 ? Vector3.zero : rest[parent]);
                joints[i] = bone;
            }
            var b = new Builder();
            Color scales = new Color32(65, 39, 73, 255),
                ridge = new Color32(108, 57, 119, 255),
                dark = new Color32(32, 24, 38, 255),
                horn = new Color32(183, 157, 112, 255),
                scar = new Color32(141, 91, 83, 255);
            void Box(
                int bone,
                Vector3 center,
                Vector3 size,
                Color color,
                float x = 0,
                float y = 0,
                float z = 0
            ) => b.Box(center, size, color, bone, Quaternion.Euler(x, y, z));
            b.BlockBody(new Vector3(0, 2, -.25f), new Vector3(3.2f, 2.2f, 5), scales, 0);
            b.BlockBody(
                new Vector3(0, 2.35f, 1.15f),
                new Vector3(3.35f, 1.9f, 2.1f),
                scales * 1.12f,
                0
            );
            for (int i = 0; i < 6; i++)
                Box(
                    0,
                    new Vector3(0, 1.08f, -1.9f + i * .68f),
                    new Vector3(1.75f, .24f, .58f),
                    Color.Lerp(dark, horn, .32f + i * .035f),
                    -7
                );
            for (int i = 0; i < 7; i++)
            {
                Box(
                    0,
                    new Vector3(0, 3.16f - i * .035f, 1.6f - i * .65f),
                    new Vector3(.29f, .65f - i * .04f, .45f),
                    i % 2 == 0 ? horn : ridge,
                    28
                );
                for (int s = -1; s <= 1; s += 2)
                    Box(
                        0,
                        new Vector3(s * 1.61f, 2.1f, -1.7f + i * .54f),
                        new Vector3(.13f, .54f, .44f),
                        i % 3 == 0 ? dark : ridge,
                        0,
                        0,
                        s * 8
                    );
            }
            for (int h = 1; h <= 3; h++)
            {
                var p = rest[h];
                b.BlockChain(
                    new[]
                    {
                        p + new Vector3(0, -.3f, -.25f),
                        p + new Vector3(0, .35f, .35f),
                        p + new Vector3(0, .9f, 1.1f),
                    },
                    new[] { .64f, .51f, .43f },
                    scales,
                    h
                );
                b.BlockBody(
                    p + new Vector3(0, 1.02f, 1.25f),
                    new Vector3(1.08f, 1.05f, 1.48f),
                    scales * 1.12f,
                    h
                );
                b.BlockBody(
                    p + new Vector3(0, .74f, 1.95f),
                    new Vector3(.94f, .55f, 1.12f),
                    scales,
                    h
                );
                Box(h, p + new Vector3(0, .5f, 2.04f), new Vector3(.85f, .12f, .85f), dark);
                Box(
                    h + 3,
                    p + new Vector3(0, .36f, 2.05f),
                    new Vector3(.8f, .24f, .9f),
                    scales * .85f
                );
                for (int s = -1; s <= 1; s += 2)
                {
                    Box(
                        h,
                        p + new Vector3(s * .5f, 1.12f, 1.57f),
                        new Vector3(.12f, .23f, .4f),
                        dark
                    );
                    Box(
                        h,
                        p + new Vector3(s * .567f, 1.1f, 1.58f),
                        new Vector3(.025f, .105f, .23f),
                        new Color32(250, 174, 46, 255)
                    );
                    Box(
                        h,
                        p + new Vector3(s * .59f, 1.1f, 1.6f),
                        new Vector3(.026f, .115f, .047f),
                        dark
                    );
                    Box(
                        h,
                        p + new Vector3(s * .46f, 1.29f, 1.57f),
                        new Vector3(.21f, .17f, .57f),
                        ridge,
                        0,
                        0,
                        -s * 16
                    );
                    Box(
                        h,
                        p + new Vector3(s * .39f, 1.67f, .97f),
                        new Vector3(.26f, .71f, .27f),
                        horn,
                        -22,
                        0,
                        -s * 25
                    );
                    Box(
                        h,
                        p + new Vector3(s * .56f, 2.03f, .75f),
                        new Vector3(.15f, .38f, .18f),
                        horn * .8f,
                        -34,
                        0,
                        -s * 35
                    );
                    Box(
                        h,
                        p + new Vector3(s * .22f, .93f, 2.38f),
                        new Vector3(.15f, .09f, .07f),
                        dark
                    );
                    for (int tooth = 0; tooth < 3; tooth++)
                    {
                        Box(
                            h,
                            p + new Vector3(s * .37f, .43f, 1.8f + tooth * .25f),
                            new Vector3(.11f, .23f, .11f),
                            horn
                        );
                        Box(
                            h + 3,
                            p + new Vector3(s * .32f, .53f, 1.9f + tooth * .2f),
                            new Vector3(.09f, .16f, .09f),
                            horn
                        );
                    }
                }
                // Old wounds cross the brow and cheek; the three faces have different scars.
                Box(
                    h,
                    p + new Vector3((h == 3 ? -1 : 1) * .55f, 1.08f, 1.17f),
                    new Vector3(.04f, .55f, .085f),
                    scar,
                    0,
                    0,
                    h * 12
                );
            }
            for (int leg = 7; leg <= 10; leg++)
            {
                var p = rest[leg];
                float s = p.x < 0 ? -1 : 1;
                b.BlockChain(
                    new[]
                    {
                        p + Vector3.up * .35f,
                        p + new Vector3(s * .15f, -.35f, -.16f),
                        new Vector3(p.x, .32f, p.z + .26f),
                    },
                    new[] { .52f, .38f, .26f },
                    scales,
                    leg
                );
                b.BlockBody(
                    new Vector3(p.x, .24f, p.z + .43f),
                    new Vector3(.88f, .46f, 1.2f),
                    scales,
                    leg
                );
                for (int claw = -1; claw <= 1; claw++)
                    Box(
                        leg,
                        new Vector3(p.x + claw * .25f, .15f, p.z + 1.06f),
                        new Vector3(.16f, .2f, .43f),
                        horn,
                        -12
                    );
                if (leg <= 8)
                {
                    // Heavy, rusted cuffs and broken links hang outside the front legs.
                    Box(
                        leg,
                        p + new Vector3(s * .12f, -.45f, 0),
                        new Vector3(.9f, .22f, .92f),
                        dark
                    );
                    for (int link = 0; link < 4; link++)
                    {
                        var q = p + new Vector3(s * (.61f + link * .09f), -.4f - link * .23f, .1f);
                        Box(leg, q + Vector3.right * .09f, new Vector3(.07f, .23f, .08f), scar);
                        Box(leg, q - Vector3.right * .09f, new Vector3(.07f, .23f, .08f), scar);
                        Box(leg, q + Vector3.up * .115f, new Vector3(.23f, .06f, .08f), scar);
                        Box(leg, q - Vector3.up * .115f, new Vector3(.23f, .06f, .08f), scar);
                    }
                }
            }
            for (int tail = 11; tail <= 13; tail++)
            {
                float width = 1.25f - (tail - 11) * .36f;
                b.BlockChain(
                    new[]
                    {
                        rest[tail],
                        rest[tail] + new Vector3(0, -.08f, -.8f),
                        rest[tail] + new Vector3(0, -.16f, -1.65f),
                    },
                    new[] { width * .53f, width * .39f, tail == 13 ? .025f : width * .27f },
                    scales,
                    tail
                );
                Box(
                    tail,
                    rest[tail] + new Vector3(0, .47f, -.5f),
                    new Vector3(.25f, .51f, .36f),
                    horn,
                    35
                );
            }
            for (int side = 0; side < 2; side++)
            {
                int bone = 14 + side;
                float s = side == 0 ? -1 : 1;
                var shoulder = rest[bone];
                var elbow = new Vector3(s * 2.5f, 4.1f, -.8f);
                var tip = new Vector3(s * 4.4f, 3.2f, -2.7f);
                var lower = new Vector3(s * 2.4f, 1.65f, -2.65f);
                var middle = new Vector3(s * 3.2f, 2.3f, -2.85f);
                for (int panel = 0; panel < 5; panel++)
                {
                    float t = (panel + .5f) / 5;
                    float x = Mathf.Lerp(shoulder.x, tip.x, t);
                    float height = Mathf.Lerp(2.2f, .5f, t);
                    float top = Mathf.Lerp(4.0f, 3.2f, t);
                    Box(
                        bone,
                        new Vector3(x, top - height * .5f, -1.5f - t * .85f),
                        new Vector3(.52f, height, .13f),
                        panel % 2 == 0 ? dark : scales
                    );
                }
                b.BlockChain(
                    new[] { shoulder, elbow, tip },
                    new[] { .23f, .16f, .035f },
                    ridge,
                    bone
                );
                b.BlockChain(new[] { elbow, middle }, new[] { .10f, .025f }, ridge, bone);
                b.BlockChain(new[] { elbow, lower }, new[] { .10f, .025f }, ridge, bone);
            }
            mesh = b.Finish("Three-headed captive dragon");
            var binds = new Matrix4x4[joints.Length];
            for (int i = 0; i < binds.Length; i++)
                binds[i] = joints[i].worldToLocalMatrix * transform.localToWorldMatrix;
            mesh.bindposes = binds;
            skin = gameObject.AddComponent<SkinnedMeshRenderer>();
            material = new Material(Resources.Load<Shader>("Animal"));
            skin.sharedMaterial = material;
            skin.sharedMesh = mesh;
            skin.bones = joints;
            skin.rootBone = joints[0];
            skin.localBounds = new Bounds(new Vector3(0, 2, -1), new Vector3(12, 8, 17));
            skin.shadowCastingMode = ShadowCastingMode.Off;
            skin.receiveShadows = false;
            properties = new MaterialPropertyBlock();
        }

        internal void Bind(DragonBoss owner) => boss = owner;

        internal Vector3 Mouth(int head) =>
            joints[1 + head].TransformPoint(new Vector3(0, .62f, 2.5f));

        internal void CreateHitboxes()
        {
            void Hit(Transform parent, Vector3 center, Vector3 size)
            {
                var box = new GameObject("Dragon hitbox").AddComponent<BoxCollider>();
                box.transform.SetParent(parent, false);
                box.gameObject.layer = 2;
                box.isTrigger = true;
                box.center = center;
                box.size = size;
                hitboxes.Add(box);
            }
            Hit(joints[0], new Vector3(0, 0, -.1f), new Vector3(3.6f, 2.5f, 4.8f));
            for (int h = 1; h <= 3; h++)
                Hit(joints[h], new Vector3(0, .84f, 1.4f), new Vector3(1.2f, 1.3f, 2.3f));
            for (int t = 11; t <= 13; t++)
                Hit(joints[t], new Vector3(0, 0, -.6f), new Vector3(1, .9f, 1.8f));
        }

        internal void Impact() => flashAt = Time.time;

        internal void Die()
        {
            dead = true;
            deathAt = Time.time;
            foreach (var box in hitboxes)
                box.enabled = false;
        }

        void LateUpdate()
        {
            if (!skin)
                return;
            float flash = Mathf.Clamp01(1 - (Time.time - flashAt) / .24f);
            properties.SetFloat("_HitFlash", flash);
            skin.SetPropertyBlock(properties);
            if (!skin.isVisible && !dead)
                return;
            float t = Time.time,
                progress = boss ? boss.Progress : 0;
            int phase = boss ? boss.Phase : 0;
            float motion = boss ? boss.Motion : 0;
            transform.localRotation = Quaternion.Euler(
                0,
                phase == 3 ? Mathf.SmoothStep(0, 360, Mathf.InverseLerp(.3f, .85f, progress)) : 0,
                dead ? Mathf.SmoothStep(0, 66, (t - deathAt) / .6f) : 0
            );
            joints[0].localPosition =
                rest[0]
                + Vector3.up
                    * (
                        Mathf.Sin(t * 1.1f) * .045f
                        + (phase == 2 ? Mathf.Sin(progress * Mathf.PI) * .32f : 0)
                    );
            for (int h = 1; h <= 3; h++)
            {
                float bite = phase == 4 ? Mathf.Sin(progress * Mathf.PI) : 0;
                float breath = phase == 1 ? Mathf.InverseLerp(.05f, .28f, progress) : 0;
                var desired = Quaternion.Euler(
                    2 * Mathf.Sin(t * .8f + h) + bite * 27 - breath * 9,
                    Mathf.Sin(t * .42f + h) * 6,
                    (h - 2) * -5
                );
                if (breath > 0)
                {
                    var direction = boss.BreathDirection(h - 1);
                    if (direction.sqrMagnitude > .01f)
                    {
                        var local = joints[h]
                            .parent.InverseTransformDirection(direction.normalized);
                        float yaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                        float pitch =
                            -Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude)
                            * Mathf.Rad2Deg;
                        desired = Quaternion.Euler(
                            Mathf.Clamp(pitch, -60, 65),
                            Mathf.Clamp(yaw, -110, 110),
                            0
                        );
                    }
                }
                joints[h].localRotation = Quaternion.Slerp(
                    joints[h].localRotation,
                    desired,
                    1 - Mathf.Exp(-12 * Time.deltaTime)
                );
                joints[h + 3].localRotation = Quaternion.Euler(
                    bite * 38 + breath * 29 + Mathf.Sin(t + h) * 2,
                    0,
                    0
                );
            }
            for (int leg = 7; leg <= 10; leg++)
                joints[leg].localRotation = Quaternion.Euler(
                    Mathf.Sin(t * 3 + (leg % 2) * Mathf.PI) * motion * 13
                        - (phase == 2 && leg == 7 ? Mathf.Sin(progress * Mathf.PI) * 36 : 0),
                    0,
                    0
                );
            for (int tail = 11; tail <= 13; tail++)
                joints[tail].localRotation = Quaternion.Euler(
                    0,
                    Mathf.Sin(t * 1.2f - tail * .6f) * 7,
                    0
                );
            for (int wing = 14; wing <= 15; wing++)
                joints[wing].localRotation = Quaternion.Euler(
                    0,
                    0,
                    (wing == 14 ? -1 : 1) * (Mathf.Sin(t * .7f) * 2 + (phase == 1 ? 9 : 0))
                );
        }

        void OnDestroy()
        {
            if (mesh)
                Destroy(mesh);
            if (material)
                Destroy(material);
        }

        internal sealed class Builder
        {
            void Vertex(Vector3 p, Color color, int bone)
            {
                vertices.Add(p);
                colors.Add(color);
                weights.Add(new BoneWeight { boneIndex0 = bone, weight0 = 1 });
            }

            internal void Triangle(Vector3 a, Vector3 b, Vector3 c, Color color, int bone)
            {
                int start = vertices.Count;
                Vertex(a, color, bone);
                Vertex(b, color, bone);
                Vertex(c, color, bone);
                triangles.AddRange(
                    new[] { start, start + 1, start + 2, start + 2, start + 1, start }
                );
            }

            internal void BlockBody(Vector3 center, Vector3 size, Color color, int bone)
            {
                // Stepped cuboids retain the voxel silhouette without a single oversized torso box.
                Box(center, new Vector3(size.x, size.y * .82f, size.z * .62f), color, bone);
                Box(
                    center + Vector3.forward * size.z * .33f,
                    new Vector3(size.x * .82f, size.y * .72f, size.z * .32f),
                    color * 1.04f,
                    bone
                );
                Box(
                    center - Vector3.forward * size.z * .33f,
                    new Vector3(size.x * .74f, size.y * .70f, size.z * .32f),
                    color * .94f,
                    bone
                );
                Box(
                    center + Vector3.up * size.y * .38f,
                    new Vector3(size.x * .72f, size.y * .24f, size.z * .70f),
                    color * 1.06f,
                    bone
                );
            }

            internal void BlockChain(Vector3[] points, float[] radii, Color color, int bone)
            {
                for (int r = 0; r < points.Length - 1; r++)
                {
                    var delta = points[r + 1] - points[r];
                    var rotation = Quaternion.FromToRotation(Vector3.forward, delta.normalized);
                    for (int segment = 0; segment < 3; segment++)
                    {
                        float t = (segment + .5f) / 3;
                        float radius = Mathf.Lerp(radii[r], radii[r + 1], t);
                        Box(
                            Vector3.Lerp(points[r], points[r + 1], t),
                            new Vector3(radius * 2, radius * 2, delta.magnitude / 3 + .055f),
                            color,
                            bone,
                            rotation
                        );
                    }
                }
            }

            readonly List<Vector3> vertices = new List<Vector3>();
            readonly List<Color> colors = new List<Color>();
            readonly List<int> triangles = new List<int>();
            readonly List<BoneWeight> weights = new List<BoneWeight>();
            static readonly Vector3[] Normals =
            {
                Vector3.right,
                Vector3.left,
                Vector3.up,
                Vector3.down,
                Vector3.forward,
                Vector3.back,
            };

            internal void Box(
                Vector3 center,
                Vector3 size,
                Color color,
                int bone = 0,
                Quaternion? rotation = null
            )
            {
                var q = rotation ?? Quaternion.identity;
                foreach (var normal in Normals)
                {
                    var a = Mathf.Abs(normal.y) > .5f ? Vector3.right : Vector3.up;
                    var b = Vector3.Cross(normal, a);
                    int start = vertices.Count;
                    foreach (
                        var uv in new[]
                        {
                            new Vector2(-1, -1),
                            new Vector2(-1, 1),
                            new Vector2(1, 1),
                            new Vector2(1, -1),
                        }
                    )
                    {
                        vertices.Add(
                            center
                                + q
                                    * Vector3.Scale(
                                        normal * .5f + a * uv.x * .5f + b * uv.y * .5f,
                                        size
                                    )
                        );
                        colors.Add(color);
                        weights.Add(new BoneWeight { boneIndex0 = bone, weight0 = 1 });
                    }
                    triangles.AddRange(
                        new[] { start, start + 2, start + 1, start, start + 3, start + 2 }
                    );
                }
            }

            internal Mesh Finish(string name)
            {
                var result = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                result.SetVertices(vertices);
                result.SetColors(colors);
                result.SetTriangles(triangles, 0);
                result.boneWeights = weights.ToArray();
                result.RecalculateNormals();
                result.RecalculateBounds();
                return result;
            }
        }
    }
}
