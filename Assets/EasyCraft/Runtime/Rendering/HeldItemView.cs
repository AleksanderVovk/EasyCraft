using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace EasyCraft
{
    /// <summary>A dedicated URP overlay prevents the hand from clipping through nearby terrain.</summary>
    public sealed class HeldItemView : MonoBehaviour
    {
        public const int ViewLayer = 30;
        public const float CameraFieldOfView = 65;
        public Transform Model { get; private set; }
        public Transform Grip { get; private set; }
        public float MotionTime { get; private set; }
        public string VisibleItem { get; private set; }
        public Camera HandCamera { get; private set; }
        PlayerController player;
        AnimationSettings settings;
        Material material,
            glassMaterial;
        MeshFilter filter;
        MeshRenderer meshRenderer;
        Transform hand,
            sleeve,
            cuff;
        int armSkin = -1;
        readonly Dictionary<(string Id, int Bites), Mesh> meshes =
            new Dictionary<(string, int), Mesh>();
        int visibleBites;
        int RenderBites =>
            player.HeldItem?.id == "fishing_rod"
            && player.GetComponentInParent<EasyCraftGame>().Fishing.Active
                ? 1
                : player.FoodBites;
        HandMotion motion;
        float started,
            bobPhase,
            eatBlend;
        Vector2 sway;

        public void Initialize(PlayerController player)
        {
            this.player = player;
            settings = player.World.Content.Animations;
            transform.SetParent(player.View.transform, false);
            gameObject.layer = ViewLayer;
            var cameraObject = new GameObject("Hand Overlay Camera");
            cameraObject.transform.SetParent(player.View.transform, false);
            HandCamera = cameraObject.AddComponent<Camera>();
            HandCamera.fieldOfView = CameraFieldOfView;
            HandCamera.nearClipPlane = .025f;
            HandCamera.farClipPlane = 3;
            HandCamera.cullingMask = 1 << ViewLayer;
            HandCamera.allowHDR = false;
            HandCamera.allowMSAA = false;
            var data = HandCamera.GetUniversalAdditionalCameraData();
            data.renderType = CameraRenderType.Overlay;
            data.renderPostProcessing = false;
            player.View.cullingMask &= ~(1 << ViewLayer);
            player.View.GetUniversalAdditionalCameraData().cameraStack.Add(HandCamera);
            Grip = new GameObject("Wrist Grip").transform;
            Grip.SetParent(transform, false);
            Grip.gameObject.layer = ViewLayer;
            Model = new GameObject("Held Model").transform;
            Model.SetParent(Grip, false);
            Model.gameObject.layer = ViewLayer;
            filter = Model.gameObject.AddComponent<MeshFilter>();
            meshRenderer = Model.gameObject.AddComponent<MeshRenderer>();
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            material = new Material(Resources.Load<Shader>("HeldItem"))
            {
                mainTexture = player.World.AtlasTexture,
            };
            meshRenderer.sharedMaterial = material;
            // Use the same palette slots as both approved character models.
            hand = CreateArmPart("Hand", 2);
            sleeve = CreateArmPart("Sleeve", 5);
            cuff = CreateArmPart("Cuff", 4);
            RefreshSkin();
            player.ActionPerformed += OnAction;
            Refresh();
            gameObject.AddComponent<FoodCrumbs>().Initialize(player, this);
        }

        Transform CreateArmPart(string name, int paletteSlot)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(Grip, false);
            obj.layer = ViewLayer;
            var world = player.World;
            var mesh = BuildArmMesh(
                world.Content,
                world.AtlasTexture,
                name,
                paletteSlot,
                out var scale
            );
            obj.transform.localScale = scale;
            meshes.Add(("__" + name, 0), mesh);
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return obj.transform;
        }

        public void RefreshSkin()
        {
            int index = ExplorerAvatar.SelectedSkin;
            if (armSkin == index)
                return;
            var appearance = Resources.Load<Material>("Characters/Skin" + index);
            if (!appearance)
                throw new System.InvalidOperationException(
                    "Missing character skin material: " + index
                );
            hand.GetComponent<MeshRenderer>().sharedMaterial = appearance;
            sleeve.GetComponent<MeshRenderer>().sharedMaterial = appearance;
            cuff.GetComponent<MeshRenderer>().sharedMaterial = appearance;
            armSkin = index;
        }

        void OnAction(PlayerAction action)
        {
            switch (action.Type)
            {
                case PlayerActionType.Swing:
                    Play(settings.swing);
                    break;
                case PlayerActionType.Place:
                    Play(settings.place);
                    break;
                case PlayerActionType.Equip:
                    Refresh();
                    Play(settings.equip);
                    break;
            }
        }

        public void Play(HandMotion clip)
        {
            motion = clip;
            started = Time.time;
        }

        void Refresh()
        {
            var item = player.HeldItem;
            string id = item?.id ?? "";
            VisibleItem = id;
            visibleBites = RenderBites;
            if (item == null)
            {
                meshRenderer.enabled = false;
                return;
            }
            var key = (id, visibleBites);
            if (!meshes.TryGetValue(key, out var mesh))
            {
                var world = player.World;
                mesh = BuildHeldMesh(world.Content, world.AtlasTexture, item, visibleBites);
                meshes.Add(key, mesh);
            }
            meshRenderer.sharedMaterial = player.World.Content.IsTransparentItem(item)
                ? (glassMaterial ??= VoxelWorld.CreateTransparentMaterial(material))
                : material;
            meshRenderer.enabled = true;
            filter.sharedMesh = mesh;
        }

        public static void Evaluate(
            HandMotion motion,
            float t,
            out Vector3 position,
            out Vector3 rotation
        )
        {
            var keys = motion.keys;
            t = Mathf.Clamp01(t);
            for (int i = 1; i < keys.Length; i++)
            {
                if (t > keys[i].time)
                    continue;
                float f = Mathf.InverseLerp(keys[i - 1].time, keys[i].time, t);
                f = f * f * (3 - 2 * f);
                position = Vector3.Lerp(keys[i - 1].position, keys[i].position, f);
                rotation = Vector3.Lerp(keys[i - 1].rotation, keys[i].rotation, f);
                return;
            }
            position = keys[keys.Length - 1].position;
            rotation = keys[keys.Length - 1].rotation;
        }

        void LateUpdate()
        {
            if (!player)
                return;
            RefreshSkin();
            if (VisibleItem != (player.HeldItem?.id ?? ""))
            {
                Refresh();
                Play(settings.equip);
            }
            else if (visibleBites != RenderBites)
                Refresh();
            meshRenderer.enabled = player.HeldItem != null && !player.MenuOpen;
            Vector3 translation = Vector3.zero,
                rotation = Vector3.zero;
            if (motion != null)
            {
                MotionTime = Mathf.Clamp01((Time.time - started) / motion.duration);
                Evaluate(motion, MotionTime, out translation, out rotation);
                if (MotionTime >= 1)
                    motion = null;
            }
            eatBlend = Mathf.MoveTowards(
                eatBlend,
                player.IsEating ? 1 : 0,
                Time.deltaTime * (player.IsEating ? 8 : 6)
            );
            if (player.MenuOpen)
                eatBlend = 0;
            float eating = Mathf.SmoothStep(0, 1, eatBlend);
            if (eating > 0)
            {
                float phase = Mathf.Repeat(
                    player.FoodProgress * (PlayerController.FoodBiteCount + 1),
                    1
                );
                float nibble = Mathf.Sin(phase * Mathf.PI);
                nibble *= nibble;
                Vector3 mouth =
                    new Vector3(-.18f, .105f, -.13f) + new Vector3(-.027f, .046f, -.045f) * nibble;
                Vector3 tilt = new Vector3(-8, -20, -8) + new Vector3(-7, 4, -5) * nibble;
                translation = Vector3.Lerp(translation, mouth, eating);
                rotation = Vector3.Lerp(rotation, tilt, eating);
            }
            if (!player.MenuOpen && player.GetComponent<CharacterController>().isGrounded)
                bobPhase += player.PlanarSpeed * settings.bobFrequency * Time.deltaTime / 5;
            float moving = Mathf.Clamp01(player.PlanarSpeed / 5);
            Vector3 bob =
                new Vector3(
                    Mathf.Cos(bobPhase) * settings.bobAmount,
                    Mathf.Sin(bobPhase * 2) * settings.bobAmount,
                    0
                ) * moving;
            Vector2 desired = player.MenuOpen
                ? Vector2.zero
                : Vector2.ClampMagnitude(PlayerInput.Look, 30) * settings.sway;
            sway = Vector2.Lerp(sway, desired, 1 - Mathf.Exp(-12 * Time.deltaTime));
            ApplyPose(translation, rotation, bob * (1 - eating), sway * (1 - eating));
        }

        void ApplyPose(Vector3 translation, Vector3 rotation, Vector3 bob, Vector2 sway)
        {
            var item = player.HeldItem;
            var content = player.World.Content;
            var pose = BasePose(content, item);
            transform.localPosition =
                pose.position + translation + bob + new Vector3(-sway.x, -sway.y, 0);
            transform.localRotation = Quaternion.Euler(rotation);
            ApplyGrip(
                Grip,
                Model,
                hand,
                sleeve,
                cuff,
                content,
                item,
                content.FirstPersonGrip(item)
            );
            hand.gameObject.SetActive(!player.MenuOpen);
            sleeve.gameObject.SetActive(!player.MenuOpen);
            cuff.gameObject.SetActive(!player.MenuOpen);
        }

        void OnDestroy()
        {
            if (player)
            {
                player.ActionPerformed -= OnAction;
                if (HandCamera)
                    player.View.GetUniversalAdditionalCameraData().cameraStack.Remove(HandCamera);
            }
            if (HandCamera)
                Destroy(HandCamera.gameObject);
            foreach (var mesh in meshes.Values)
                if (mesh)
                    Destroy(mesh);
            if (material)
                Destroy(material);
            if (glassMaterial)
                Destroy(glassMaterial);
        }

        public static bool IsCube(ContentRegistry content, ItemDefinition item) =>
            item != null
            && item.heal <= 0
            && !string.IsNullOrEmpty(item.placeBlock)
            && !content.Blocks[item.placeBlock].vegetation;

        public static HandPose BasePose(ContentRegistry content, ItemDefinition item) =>
            item == null ? content.Animations.empty : content.Animations.block;

        public static Mesh BuildHeldMesh(
            ContentRegistry content,
            Texture2D atlas,
            ItemDefinition item,
            int bites = 0
        ) =>
            IsCube(content, item)
                ? ItemMeshBuilder.Block(
                    content.Blocks[item.placeBlock],
                    content.Atlas,
                    atlas.width,
                    atlas.height
                )
                : ItemMeshBuilder.Extrude(
                    atlas,
                    content.Atlas,
                    item,
                    content.Animations.pixelDepth,
                    bites
                );

        public static Mesh BuildArmMesh(
            ContentRegistry content,
            Texture2D atlas,
            string name,
            int paletteSlot,
            out Vector3 scale
        )
        {
            scale = paletteSlot switch
            {
                2 => new Vector3(.13f, .21f, .14f),
                5 => new Vector3(.145f, .185f, .155f),
                _ => new Vector3(.145f, .065f, .155f),
            };
            var mesh = ItemMeshBuilder.Block(
                new BlockDefinition { id = name, sideTile = 0 },
                content.Atlas,
                atlas.width,
                atlas.height
            );
            var uv = new Vector2[mesh.vertexCount];
            for (int i = 0; i < uv.Length; i++)
                uv[i] = new Vector2((paletteSlot + .5f) / 16, .1f);
            mesh.uv = uv;
            return mesh;
        }

        public static void ApplyGrip(
            Transform wrist,
            Transform model,
            Transform hand,
            Transform sleeve,
            Transform cuff,
            ContentRegistry content,
            ItemDefinition item,
            HeldGrip grip
        )
        {
            bool moveItemWithPalm = item != null && !IsCube(content, item);
            var pose = BasePose(content, item);
            var itemPalm = new Vector3(0, -.04f, .035f);
            var blockPalm = new Vector3(-.05f, -.20f, .015f);
            hand.localPosition = item != null ? blockPalm : itemPalm;
            wrist.localRotation = Quaternion.Euler(pose.rotation);
            // Flat items and weapons have their own model pivot. Move it with the palm.
            model.localPosition =
                grip.position + (moveItemWithPalm ? blockPalm - itemPalm : Vector3.zero);
            model.localRotation = Quaternion.Euler(grip.rotation);
            model.localScale =
                Vector3.one
                * ((moveItemWithPalm ? content.Animations.item.scale : pose.scale) * grip.scale);
            sleeve.localPosition = hand.localPosition + new Vector3(0, -.2525f, .03f);
            cuff.localPosition = hand.localPosition + new Vector3(0, -.1325f, .03f);
            hand.localRotation =
                sleeve.localRotation =
                cuff.localRotation =
                    Quaternion.Euler(-8, 0, 6);
        }
    }
}
