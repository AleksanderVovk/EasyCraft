using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EasyCraft.Editor
{
    sealed class HandGripPreview : IDisposable
    {
        readonly ContentRegistry content;
        readonly Scene scene;
        readonly List<Mesh> armMeshes = new List<Mesh>(3);
        readonly Camera camera;
        readonly Transform rig,
            wrist,
            hand,
            sleeve,
            cuff;
        readonly MeshFilter model;
        readonly Material itemMaterial;
        readonly RenderTexture target;
        Mesh itemMesh;
        string loadedItem;

        public Texture2D Atlas { get; }
        public RenderTexture Texture => target;

        public HandGripPreview(ContentRegistry content)
        {
            this.content = content;
            scene = EditorSceneManager.NewPreviewScene();
            Atlas = AtlasBuilder.Build(content.Atlas);
            try
            {
                string atlasPath = Path.Combine(content.Root, "atlas_8x8.png");
                if (File.Exists(atlasPath))
                {
                    if (
                        !Atlas.LoadImage(File.ReadAllBytes(atlasPath))
                        || Atlas.width != content.Atlas.columns * 8
                        || Atlas.height != content.Atlas.rows * 8
                    )
                        throw new InvalidDataException(
                            "Размер игрового атласа не соответствует atlas.json."
                        );
                }

                var cameraObject = Create("Grip preview camera", typeof(Camera));
                camera = cameraObject.GetComponent<Camera>();
                camera.enabled = false;
                camera.scene = scene;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color32(33, 43, 52, 255);
                camera.cullingMask = 1 << HeldItemView.ViewLayer;
                camera.nearClipPlane = .025f;
                camera.farClipPlane = 3f;
                camera.allowHDR = false;
                camera.allowMSAA = false;
                target = new RenderTexture(960, 540, 24, RenderTextureFormat.ARGB32)
                {
                    name = "Hand grip preview",
                };
                target.Create();
                camera.targetTexture = target;
                rig = Create("Hand rig").transform;
                wrist = Create("Wrist grip").transform;
                wrist.SetParent(rig, false);
                model = Create("Item", typeof(MeshFilter), typeof(MeshRenderer))
                    .GetComponent<MeshFilter>();
                model.transform.SetParent(wrist, false);
                itemMaterial = new Material(Resources.Load<Shader>("HeldItem"))
                {
                    mainTexture = Atlas,
                };
                itemMaterial.SetFloat("_PreviewLighting", 1);
                model.GetComponent<MeshRenderer>().sharedMaterial = itemMaterial;
                var skin = Resources.Load<Material>(
                    "Characters/Skin" + ExplorerAvatar.SelectedSkin
                );
                var lighting = new MaterialPropertyBlock();
                lighting.SetFloat("_PreviewLighting", 1);
                hand = MakeArm("Hand", 2, skin, lighting);
                sleeve = MakeArm("Sleeve", 5, skin, lighting);
                cuff = MakeArm("Cuff", 4, skin, lighting);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        GameObject Create(string name, params Type[] components)
        {
            var obj = EditorUtility.CreateGameObjectWithHideFlags(
                name,
                HideFlags.HideAndDontSave,
                components
            );
            SceneManager.MoveGameObjectToScene(obj, scene);
            obj.layer = HeldItemView.ViewLayer;
            return obj;
        }

        Transform MakeArm(
            string name,
            int paletteSlot,
            Material skin,
            MaterialPropertyBlock lighting
        )
        {
            var obj = Create(name, typeof(MeshFilter), typeof(MeshRenderer));
            obj.transform.SetParent(wrist, false);
            var mesh = HeldItemView.BuildArmMesh(content, Atlas, name, paletteSlot, out var scale);
            armMeshes.Add(mesh);
            obj.transform.localScale = scale;
            obj.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = obj.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = skin;
            renderer.SetPropertyBlock(lighting);
            return obj.transform;
        }

        public void Render(ItemDefinition item, HeldGrip settings, bool side)
        {
            if (loadedItem != item.id)
            {
                var next = HeldItemView.BuildHeldMesh(content, Atlas, item);
                if (itemMesh)
                    UnityEngine.Object.DestroyImmediate(itemMesh);
                model.sharedMesh = itemMesh = next;
                loadedItem = item.id;
            }
            rig.localPosition = HeldItemView.BasePose(content, item).position;
            HeldItemView.ApplyGrip(
                wrist,
                model.transform,
                hand,
                sleeve,
                cuff,
                content,
                item,
                settings
            );

            camera.fieldOfView = HeldItemView.CameraFieldOfView;
            camera.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            if (side)
            {
                Vector3 center = wrist.position + new Vector3(0, -.09f, 0);
                camera.transform.position = center + new Vector3(-1.05f, .41f, -.65f);
                camera.transform.rotation = Quaternion.LookRotation(
                    center - camera.transform.position
                );
                camera.fieldOfView = 42;
            }
            camera.Render();
        }

        public void Dispose()
        {
            if (camera)
                camera.targetTexture = null;
            if (scene.IsValid())
                EditorSceneManager.ClosePreviewScene(scene);
            if (itemMesh)
                UnityEngine.Object.DestroyImmediate(itemMesh);
            foreach (var mesh in armMeshes)
                if (mesh)
                    UnityEngine.Object.DestroyImmediate(mesh);
            if (itemMaterial)
                UnityEngine.Object.DestroyImmediate(itemMaterial);
            if (Atlas)
                UnityEngine.Object.DestroyImmediate(Atlas);
            if (target)
            {
                target.Release();
                UnityEngine.Object.DestroyImmediate(target);
            }
        }
    }
}
