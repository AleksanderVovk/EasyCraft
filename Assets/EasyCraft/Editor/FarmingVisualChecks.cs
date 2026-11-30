using System;
using System.IO;
using UnityEngine;

namespace EasyCraft.Editor
{
    public static class FarmingVisualChecks
    {
        public static void Run(string output = null)
        {
            var root = new GameObject("Crop rendering QA");
            Mesh mesh = null;
            Material material = null;
            RenderTexture rt = null;
            Texture2D capture = null;
            var previous = RenderTexture.active;
            bool fog = RenderSettings.fog;
            try
            {
                var c = ContentRegistry.Load();
                var w = root.AddComponent<VoxelWorld>();
                w.Initialize(c, c.Settings.seed);
                w.EnsureChunk(Vector2Int.zero);
                int y = c.Settings.worldHeight - 2;
                for (int stage = 0; stage < 8; stage++)
                {
                    var p = new Vector3Int(1 + stage * 2, y, 8);
                    w.SetNetworkBlock(p + Vector3Int.down, "dirt");
                    w.SetNetworkBlock(p, "millet_crop_" + stage);
                }
                mesh = GrassMeshBuilder.Build(w, Vector2Int.zero, out _, false);
                material = new Material(Resources.Load<Shader>("Grass"))
                {
                    mainTexture = w.AtlasTexture,
                };
                material.SetFloat("_GrassPatchFade", 1);
                material.SetVector("_GrassWind", Vector4.zero);
                material.SetVector("_GrassBend", Vector4.zero);
                var patch = new GameObject("Crop stages", typeof(MeshFilter), typeof(MeshRenderer));
                patch.transform.SetParent(root.transform);
                patch.layer = 29;
                patch.GetComponent<MeshFilter>().sharedMesh = mesh;
                patch.GetComponent<MeshRenderer>().sharedMaterial = material;
                var cameraObject = new GameObject("Crop preview camera");
                cameraObject.transform.SetParent(root.transform);
                var cam = cameraObject.AddComponent<Camera>();
                cam.transform.position = new Vector3(8.5f, y + .45f, 4);
                cam.transform.rotation = Quaternion.identity;
                cam.orthographic = true;
                cam.orthographicSize = 1.05f;
                cam.aspect = 8;
                cam.nearClipPlane = .05f;
                cam.farClipPlane = 10;
                cam.cullingMask = 1 << 29;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(.04f, .055f, .08f, 1);
                rt = new RenderTexture(1600, 200, 24, RenderTextureFormat.ARGB32);
                rt.Create();
                cam.targetTexture = rt;
                RenderSettings.fog = false;
                cam.Render();
                RenderTexture.active = rt;
                capture = new Texture2D(1600, 200, TextureFormat.RGB24, false);
                capture.ReadPixels(new Rect(0, 0, 1600, 200), 0, 0);
                capture.Apply();
                var pixels = capture.GetPixels();
                int green = 0,
                    gold = 0;
                for (int stage = 0; stage < 8; stage++)
                {
                    float center = cam.WorldToViewportPoint(
                        new Vector3(1.5f + 2 * stage, y + .4f, 8.5f)
                    ).x;
                    int left = Mathf.Max(0, Mathf.RoundToInt(center * 1600) - 45),
                        right = Mathf.Min(1599, Mathf.RoundToInt(center * 1600) + 45);
                    int colored = 0,
                        white = 0;
                    for (int py = 0; py < 200; py++)
                    for (int px = left; px <= right; px++)
                    {
                        Color p = pixels[py * 1600 + px];
                        float max = Mathf.Max(p.r, Mathf.Max(p.g, p.b)),
                            min = Mathf.Min(p.r, Mathf.Min(p.g, p.b));
                        if (max > .15f && max - min > .07f)
                            colored++;
                        if (max > .4f && max - min < .04f)
                            white++;
                        if (stage == 0 && p.g > p.r * 1.15f && p.g > p.b * 1.3f && p.g > .15f)
                            green++;
                        if (
                            stage == 7
                            && p.r > p.b * 1.3f
                            && p.g > p.b * 1.3f
                            && p.r >= p.g * .9f
                            && p.r > .2f
                        )
                            gold++;
                    }
                    if (colored < 20 || white > colored * .05f)
                        throw new Exception(
                            "Crop stage "
                                + stage
                                + " rendered without atlas color: colored="
                                + colored
                                + ", white="
                                + white
                        );
                }
                if (green < 20 || gold < 20)
                    throw new Exception("Missing green seedlings or golden mature crop");
                if (output != null)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(output));
                    File.WriteAllBytes(output, capture.EncodeToPNG());
                }
                Debug.Log(
                    "FARMING_RENDER_PASS: all 8 stages retain atlas colors; green sprouts and golden mature grain rendered with the real grass shader."
                );
                cam.targetTexture = null;
            }
            finally
            {
                RenderSettings.fog = fog;
                RenderTexture.active = previous;
                UnityEngine.Object.DestroyImmediate(root);
                if (mesh)
                    UnityEngine.Object.DestroyImmediate(mesh);
                if (material)
                    UnityEngine.Object.DestroyImmediate(material);
                if (capture)
                    UnityEngine.Object.DestroyImmediate(capture);
                if (rt)
                {
                    rt.Release();
                    UnityEngine.Object.DestroyImmediate(rt);
                }
            }
        }
    }
}
