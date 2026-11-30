using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace EasyCraft.Editor
{
    public static class ShadowAvatarImport
    {
        public static void BuildGirl() =>
            BuildVariant("GirlExplorer", "GirlMesh", Resources.Load<Material>("Characters/Skin0"));

        public static void BuildMerchant()
        {
            const string folder = "Assets/EasyCraft/Resources/Characters/";
            var palette = AssetDatabase.LoadAssetAtPath<Texture2D>(
                folder + "MerchantPalette.asset"
            );
            if (!palette)
            {
                palette = new Texture2D(16, 1, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp,
                };
                AssetDatabase.CreateAsset(palette, folder + "MerchantPalette.asset");
            }
            string[] colors =
            {
                "48312C",
                "684638",
                "C6906C",
                "AD7557",
                "344C47",
                "B39A72",
                "375848",
                "5A7654",
                "704A33",
                "DEA95E",
                "F5E9D4",
                "576A48",
                "201916",
                "773E35",
                "352C27",
                "352C27",
            };
            for (int i = 0; i < colors.Length; i++)
            {
                ColorUtility.TryParseHtmlString("#" + colors[i], out var color);
                palette.SetPixel(i, 0, color);
            }
            palette.Apply();
            EditorUtility.SetDirty(palette);
            var material = AssetDatabase.LoadAssetAtPath<Material>(folder + "MerchantSkin.mat");
            if (!material)
            {
                material = new Material(Shader.Find("EasyCraft/Avatar"));
                AssetDatabase.CreateAsset(material, folder + "MerchantSkin.mat");
            }
            material.mainTexture = palette;
            EditorUtility.SetDirty(material);
            BuildVariant("Merchant", "MerchantMesh", material);
        }

        static void BuildVariant(string modelName, string meshName, Material material)
        {
            string path = "Assets/EasyCraft/Art/Characters/" + modelName + ".fbx";
            AssetDatabase.Refresh();
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            importer.isReadable = true;
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.importAnimation = false;
            importer.SaveAndReimport();
            var root = UnityEngine.Object.Instantiate(
                AssetDatabase.LoadAssetAtPath<GameObject>(path)
            );
            root.name = modelName;
            try
            {
                var renderer = root.GetComponentInChildren<SkinnedMeshRenderer>();
                var mesh = UnityEngine.Object.Instantiate(renderer.sharedMesh);
                mesh.name = modelName + " optimized skin";
                string[] keys =
                {
                    "hair",
                    "hair2",
                    "skin",
                    "skin2",
                    "cloth",
                    "sleeve",
                    "accent",
                    "accent2",
                    "leather",
                    "metal",
                    "white",
                    "iris",
                    "pupil",
                    "mouth",
                    "boot",
                };
                var uv = new Vector2[mesh.vertexCount];
                var tris = new List<int>();
                for (int i = 0; i < mesh.subMeshCount; i++)
                {
                    int k = Array.IndexOf(keys, renderer.sharedMaterials[i].name);
                    if (k < 0)
                        throw new Exception(
                            "Unknown character material: " + renderer.sharedMaterials[i].name
                        );
                    var indices = mesh.GetTriangles(i);
                    foreach (int v in indices)
                        uv[v] = new Vector2((k + .5f) / 16, .1f);
                    tris.AddRange(indices);
                }
                mesh.uv = uv;
                mesh.subMeshCount = 1;
                mesh.SetTriangles(tris, 0);
                BakeEyelids(mesh, renderer, root.transform);
                const string folder = "Assets/EasyCraft/Resources/Characters/";
                var existing = AssetDatabase.LoadAssetAtPath<Mesh>(folder + meshName + ".asset");
                if (existing)
                {
                    EditorUtility.CopySerialized(mesh, existing);
                    UnityEngine.Object.DestroyImmediate(mesh);
                    mesh = existing;
                }
                else
                    AssetDatabase.CreateAsset(mesh, folder + meshName + ".asset");
                renderer.sharedMesh = mesh;
                renderer.sharedMaterials = new[] { material };
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.quality = SkinQuality.Bone1;
                renderer.updateWhenOffscreen = false;
                var animator = root.GetComponent<Animator>();
                if (animator)
                    UnityEngine.Object.DestroyImmediate(animator);
                PrefabUtility.SaveAsPrefabAsset(root, folder + modelName + ".prefab");
                AssetDatabase.SaveAssets();
                Debug.Log(modelName + " imported. Vertices=" + mesh.vertexCount);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        static void BakeEyelids(Mesh mesh, SkinnedMeshRenderer renderer, Transform root)
        {
            var vertices = mesh.vertices;
            var palette = mesh.uv;
            var weights = mesh.boneWeights;
            int head = Array.FindIndex(renderer.bones, bone => bone.name == "Head");
            var toAvatar = root.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
            var eyelids = new Vector2[vertices.Length];
            float bottom = float.PositiveInfinity,
                top = float.NegativeInfinity;
            for (int i = 0; i < vertices.Length; i++)
            {
                int color = Mathf.FloorToInt(palette[i].x * 16);
                // Only the white, iris and pupil on the head take part in a blink.
                if (weights[i].boneIndex0 != head || color < 10 || color > 12)
                    continue;
                float height = toAvatar.MultiplyPoint3x4(vertices[i]).y;
                eyelids[i] = new Vector2(height, 1);
                bottom = Mathf.Min(bottom, height);
                top = Mathf.Max(top, height);
            }
            if (!(top > bottom))
                throw new InvalidOperationException("No eye geometry in " + mesh.name);
            for (int i = 0; i < eyelids.Length; i++)
                if (eyelids[i].y == 1)
                    eyelids[i].x = Mathf.InverseLerp(bottom, top, eyelids[i].x);
            mesh.uv2 = eyelids;
        }

        public static void Build()
        {
            const string source = "Assets/EasyCraft/Art/Characters/ShadowExplorer.fbx";
            var importer = (ModelImporter)AssetImporter.GetAtPath(source);
            importer.isReadable = true;
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.importAnimation = false;
            importer.SaveAndReimport();
            var root = UnityEngine.Object.Instantiate(
                AssetDatabase.LoadAssetAtPath<GameObject>(source)
            );
            root.name = "ShadowExplorer";
            var renderer = root.GetComponentInChildren<SkinnedMeshRenderer>();
            var original = renderer.sharedMesh;
            var mesh = UnityEngine.Object.Instantiate(original);
            mesh.name = "ShadowExplorer optimized skin";
            string[] names = new string[renderer.sharedMaterials.Length];
            for (int i = 0; i < names.Length; i++)
                names[i] = renderer.sharedMaterials[i].name;
            string[] keys =
            {
                "hair",
                "hair2",
                "skin",
                "skin2",
                "cloth",
                "sleeve",
                "accent",
                "accent2",
                "leather",
                "metal",
                "white",
                "iris",
                "pupil",
                "mouth",
                "boot",
            };
            string[] baseHex =
            {
                "291F29",
                "352536",
                "E8B397",
                "DBA087",
                "211E29",
                "9B899F",
                "592372",
                "6C3088",
                "674237",
                "A89BAF",
                "EDE0E7",
                "994FC0",
                "190F24",
                "81524D",
                "302329",
            };
            var variants = new Dictionary<string, string>[]
            {
                new Dictionary<string, string>(),
                new Dictionary<string, string>
                {
                    { "accent", "264E3D" },
                    { "accent2", "3F6A48" },
                    { "hair", "583929" },
                    { "hair2", "735035" },
                    { "iris", "5F9861" },
                    { "sleeve", "C2B598" },
                    { "cloth", "293830" },
                },
                new Dictionary<string, string>
                {
                    { "accent", "28607D" },
                    { "accent2", "4085A0" },
                    { "hair", "BAC4D0" },
                    { "hair2", "D0D8DE" },
                    { "iris", "4AA9CD" },
                    { "sleeve", "B2C5D0" },
                    { "cloth", "253449" },
                },
                new Dictionary<string, string>
                {
                    { "accent", "912F35" },
                    { "accent2", "B54540" },
                    { "hair", "452B25" },
                    { "hair2", "64422E" },
                    { "iris", "C99843" },
                    { "sleeve", "BC9F8C" },
                    { "cloth", "39292A" },
                },
                new Dictionary<string, string>
                {
                    { "accent", "B58B3D" },
                    { "accent2", "D0AD5D" },
                    { "hair", "24252D" },
                    { "hair2", "3F4149" },
                    { "iris", "529F9B" },
                    { "sleeve", "D5CCBB" },
                    { "cloth", "374C55" },
                },
            };
            var tex = new Texture2D(16, 5, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            for (int s = 0; s < 5; s++)
            for (int c = 0; c < 16; c++)
            {
                int k = Math.Min(c, 14);
                ColorUtility.TryParseHtmlString(
                    "#" + (variants[s].TryGetValue(keys[k], out var h) ? h : baseHex[k]),
                    out var color
                );
                tex.SetPixel(c, s, color);
            }
            tex.Apply();
            var uv = new Vector2[mesh.vertexCount];
            var tris = new List<int>();
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                int k = Array.IndexOf(keys, names[sub]);
                if (k < 0)
                    throw new Exception("Unknown model material: " + names[sub]);
                var indices = mesh.GetTriangles(sub);
                foreach (int v in indices)
                    uv[v] = new Vector2((k + .5f) / 16, .1f);
                tris.AddRange(indices);
            }
            mesh.uv = uv;
            mesh.subMeshCount = 1;
            mesh.SetTriangles(tris, 0);
            BakeEyelids(mesh, renderer, root.transform);
            const string folder = "Assets/EasyCraft/Resources/Characters";
            System.IO.Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
            foreach (string file in new[] { "ShadowMesh.asset", "ShadowPalette.asset" })
                AssetDatabase.DeleteAsset(folder + "/" + file);
            AssetDatabase.CreateAsset(mesh, folder + "/ShadowMesh.asset");
            AssetDatabase.CreateAsset(tex, folder + "/ShadowPalette.asset");
            for (int i = 0; i < 5; i++)
            {
                string path = folder + "/Skin" + i + ".mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!m)
                {
                    m = new Material(Shader.Find("EasyCraft/Avatar"));
                    AssetDatabase.CreateAsset(m, path);
                }
                m.shader = Shader.Find("EasyCraft/Avatar");
                m.mainTexture = tex;
                m.SetFloat("_SkinRow", i * .2f);
            }
            renderer.sharedMesh = mesh;
            renderer.sharedMaterials = new[]
            {
                AssetDatabase.LoadAssetAtPath<Material>(folder + "/Skin0.mat"),
            };
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.quality = SkinQuality.Bone1;
            renderer.updateWhenOffscreen = false;
            PrefabUtility.SaveAsPrefabAsset(root, folder + "/ShadowExplorer.prefab");
            UnityEngine.Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            Debug.Log("SHADOW_IMPORT_OK vertices=" + mesh.vertexCount + " bounds=" + mesh.bounds);
        }
    }
}
