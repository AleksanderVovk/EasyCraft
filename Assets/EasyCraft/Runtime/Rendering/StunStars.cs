using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace EasyCraft
{
    /// <summary>Three orbiting pixel stars in one shared mesh, with no colliders or particle allocations.</summary>
    internal sealed class StunStars : MonoBehaviour
    {
        static Mesh mesh;
        static Material material;
        static int users;
        float height;
        internal static float Sway => Mathf.Sin(Time.unscaledTime * 10f) * 9f;

        internal static void Show(ref StunStars effect, Transform owner, float height, bool active)
        {
            if (!effect)
            {
                if (!active)
                    return;
                if (!mesh)
                {
                    mesh = Build();
                    material = new Material(Resources.Load<Shader>("Animal"));
                }
                var root = new GameObject("Stun stars", typeof(MeshFilter), typeof(MeshRenderer));
                root.transform.SetParent(owner, false);
                root.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = root.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                root.transform.localPosition = Vector3.up * (height + .19f);
                effect = root.AddComponent<StunStars>();
                users++;
            }
            effect.height = height;
            if (effect.gameObject.activeSelf != active)
                effect.gameObject.SetActive(active);
        }

        void LateUpdate()
        {
            float time = Time.unscaledTime;
            transform.localPosition = Vector3.up * (height + .19f + Mathf.Sin(time * 5) * .055f);
            transform.localRotation = Quaternion.Euler(0, time * 145, 0);
        }

        static Mesh Build()
        {
            var vertices = new List<Vector3>(27);
            var triangles = new List<int>(144);
            var colors = new List<Color32>(27);
            for (int i = 0; i < 3; i++)
            {
                var yaw = Quaternion.Euler(0, i * 120, 0);
                var center = yaw * new Vector3(0, i == 1 ? .11f : 0, .31f);
                int start = vertices.Count;
                vertices.Add(center);
                colors.Add(new Color32(255, 247, 175, 255));
                for (int j = 0; j < 8; j++)
                {
                    float angle = j * Mathf.PI / 4;
                    float size = j % 2 == 0 ? .105f : .039f;
                    vertices.Add(
                        center
                            + yaw * new Vector3(Mathf.Sin(angle) * size, Mathf.Cos(angle) * size, 0)
                    );
                    colors.Add(new Color32(255, 186, 51, 255));
                    int a = start + 1 + j,
                        b = start + 1 + (j + 1) % 8;
                    triangles.Add(start);
                    triangles.Add(a);
                    triangles.Add(b);
                    triangles.Add(start);
                    triangles.Add(b);
                    triangles.Add(a);
                }
            }
            var result = new Mesh { name = "Orbiting stun stars" };
            result.SetVertices(vertices);
            result.SetColors(colors);
            result.SetTriangles(triangles, 0);
            var normals = new Vector3[vertices.Count];
            for (int i = 0; i < normals.Length; i++)
                normals[i] = Vector3.up;
            result.normals = normals;
            result.RecalculateBounds();
            return result;
        }

        void OnDestroy()
        {
            if (--users != 0)
                return;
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
            mesh = null;
            material = null;
        }
    }
}
