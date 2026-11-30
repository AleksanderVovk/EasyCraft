using System.Collections.Generic;
using UnityEngine;

namespace EasyCraft
{
    public sealed partial class ExplorerAvatar : MonoBehaviour
    {
        public static readonly string[] SkinNames =
        {
            "Тень",
            "Лесной следопыт",
            "Северный странник",
            "Багровый страж",
            "Рассветный искатель",
        };
        public static readonly string[] GirlSkinNames =
        {
            "Тень",
            "Лесная следопытка",
            "Северная странница",
            "Багровая стражница",
            "Рассветная искательница",
        };
        public static int SelectedBody =>
            Mathf.Clamp(PlayerPrefs.GetInt("EasyCraft.Body", 0), 0, 1);
        public static string SkinKey => SelectedBody == 0 ? "EasyCraft.Skin" : "EasyCraft.GirlSkin";
        public static int SelectedSkin => Mathf.Clamp(PlayerPrefs.GetInt(SkinKey, 0), 0, 4);
        public static string SelectedSkinName =>
            GameText.Get((SelectedBody == 0 ? SkinNames : GirlSkinNames)[SelectedSkin]);
        public int BodyIndex { get; private set; } = -1;
        GameObject model;
        float modelScale = 1;
        Vector3 standingModelPosition;
        float sitBlend;
        StunStars stars;
        bool stunned,
            merchant;
        Quaternion modelRestRotation;
        bool seated,
            riding;
        VoxelWorld voxelWorld;
        GameObject fire;
        bool eating;
        float eatBlend,
            biteKick;
        int heldBites;
        CapsuleCollider peerHitbox;
        internal Fusion.PlayerRef Peer { get; private set; }
        internal string PeerName { get; private set; }
        public int SkinIndex { get; private set; } = -1;
        readonly Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
        readonly Dictionary<string, Quaternion> rest = new Dictionary<string, Quaternion>();
        readonly Dictionary<string, Vector3> axes = new Dictionary<string, Vector3>();
        readonly Dictionary<(string Id, int Bites), Mesh> items =
            new Dictionary<(string, int), Mesh>();
        ContentRegistry content;
        Texture2D atlas;
        Material itemMaterial;
        SkinnedMeshRenderer skin;
        Transform held,
            nameplate;
        MeshFilter heldFilter;
        MeshRenderer heldRenderer;
        Camera observer;
        string equipped;
        float phase,
            speed,
            blend,
            capeLift,
            swing = 1;
        Quaternion grip;
        Vector3 palm;
        float handScale;
        bool holdingTool;
        ArmorModel armor;
        static readonly int Blink = Shader.PropertyToID("_Blink");
        MaterialPropertyBlock skinProperties;
        float nextBlink,
            blinkAmount;

        public void Initialize(
            VoxelWorld world,
            string displayName = null,
            Camera observer = null,
            bool previewLighting = false,
            bool merchant = false
        )
        {
            this.merchant = merchant;
            voxelWorld = world;
            this.observer = observer;
            content = world.Content;
            atlas = world.AtlasTexture;
            held = new GameObject("Held Item").transform;
            heldFilter = held.gameObject.AddComponent<MeshFilter>();
            heldRenderer = held.gameObject.AddComponent<MeshRenderer>();
            itemMaterial = new Material(Resources.Load<Shader>("VoxelAtlas"))
            {
                mainTexture = atlas,
            };
            heldRenderer.sharedMaterial = itemMaterial;
            heldRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            heldRenderer.enabled = false;
            if (!merchant)
                armor = new ArmorModel(transform, content, atlas, itemMaterial);
            if (previewLighting)
            {
                skinProperties = new MaterialPropertyBlock();
                skinProperties.SetFloat("_PreviewLighting", 1);
                armor?.Preview(skinProperties);
            }
            SetBody(merchant ? 0 : SelectedBody);
            if (!merchant)
                SetSkin(SelectedSkin);
            if (!string.IsNullOrEmpty(displayName))
            {
                nameplate = new GameObject("Player Name", typeof(RectTransform)).transform;
                nameplate.SetParent(transform, false);
                nameplate.localPosition = Vector3.up * 2.16f;
                var label = nameplate.gameObject.AddComponent<TMPro.TextMeshPro>();
                label.font = Resources.Load<TMPro.TMP_FontAsset>("EasyCraftFont");
                label.text = displayName.Length > 24 ? displayName.Substring(0, 24) : displayName;
                label.richText = false;
                label.fontSize = 2.3f;
                label.alignment = TMPro.TextAlignmentOptions.Center;
                label.color = new Color32(247, 229, 191, 255);
                label.rectTransform.sizeDelta = new Vector2(4, .4f);
                label.outlineWidth = .12f;
                label.outlineColor = new Color32(20, 30, 34, 255);
            }
        }

        internal void EnablePeerTarget(Fusion.PlayerRef peer, string name)
        {
            Peer = peer;
            PeerName = string.IsNullOrWhiteSpace(name)
                ? GameText.Get("Игрок")
                : name.Substring(0, Mathf.Min(24, name.Length));
            var target = new GameObject("Player hitbox");
            target.layer = 2;
            target.transform.SetParent(transform, false);
            peerHitbox = target.AddComponent<CapsuleCollider>();
            peerHitbox.isTrigger = true;
            peerHitbox.radius = .31f;
            UpdatePeerHitbox();
        }

        void UpdatePeerHitbox()
        {
            if (!peerHitbox)
                return;
            peerHitbox.height = seated
                ? PlayerController.SittingHitboxHeight
                : PlayerController.CollisionHeight;
            peerHitbox.center = Vector3.up * (peerHitbox.height * .5f);
        }

        public void SetBody(int index)
        {
            index = Mathf.Clamp(index, 0, 1);
            if (index == BodyIndex)
                return;
            BodyIndex = index;
            if (held)
                held.SetParent(transform, true);
            if (model)
            {
                model.SetActive(false);
                Destroy(model);
            }
            bones.Clear();
            rest.Clear();
            axes.Clear();
            model = Instantiate(
                Resources.Load<GameObject>(
                    merchant ? "Characters/Merchant"
                    : index == 0 ? "Characters/ShadowExplorer"
                    : "Characters/GirlExplorer"
                ),
                transform,
                false
            );
            var animator = model.GetComponent<Animator>();
            if (animator)
                animator.enabled = false;
            skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
            // Measure rest geometry in avatar space rather than the padded culling bounds.
            var matrix = transform.worldToLocalMatrix * skin.transform.localToWorldMatrix;
            float low = float.PositiveInfinity,
                high = float.NegativeInfinity;
            var vertices = skin.sharedMesh.vertices;
            foreach (var vertex in vertices)
            {
                float y = matrix.MultiplyPoint3x4(vertex).y;
                low = Mathf.Min(low, y);
                high = Mathf.Max(high, y);
            }
            modelScale = PlayerController.VisualHeight / (high - low);
            model.transform.localScale *= modelScale;
            model.transform.localPosition -= Vector3.up * (low * modelScale);
            standingModelPosition = model.transform.localPosition;
            modelRestRotation = model.transform.localRotation;
            foreach (var t in model.GetComponentsInChildren<Transform>())
            {
                bones[t.name] = t;
                rest[t.name] = t.localRotation;
                axes[t.name] = Quaternion.Inverse(t.rotation) * transform.right;
            }
            if (gameObject.layer != 0)
                foreach (var node in model.GetComponentsInChildren<Transform>())
                    node.gameObject.layer = gameObject.layer;
            nextBlink = Time.unscaledTime + Random.Range(1.2f, 4.8f);
            blinkAmount = 0;
            if (skinProperties != null)
            {
                skinProperties.SetFloat(Blink, 0);
                skin.SetPropertyBlock(skinProperties);
            }
            armor?.Bind(bones, index == 1);
            System.Array.Clear(beltMounts, 0, beltMounts.Length);
            SetTalismans(beltItems);
            if (held)
            {
                AttachGrip(vertices);
                if (heldRenderer.enabled)
                    ApplyGrip(content.Items[equipped], items[(equipped, 0)]);
            }
            if (!merchant)
            {
                int previous = SkinIndex;
                SkinIndex = -1;
                SetSkin(Mathf.Max(0, previous));
            }
        }

        public void SetSkin(int index)
        {
            index = Mathf.Clamp(index, 0, 4);
            if (index == SkinIndex)
                return;
            SkinIndex = index;
            if (skin)
                skin.sharedMaterial = Resources.Load<Material>("Characters/Skin" + index);
        }

        internal void SetImpactFlash(float strength)
        {
            skinProperties ??= new MaterialPropertyBlock();
            skinProperties.SetFloat("_HitFlash", strength);
            skin.SetPropertyBlock(skinProperties);
        }

        internal bool SetArmor(string[] items) => armor.Set(items);

        internal void SetBurning(bool active) =>
            FlameVisual.Set(ref fire, voxelWorld, transform, active, .62f, seated ? 1.55f : 2f);

        internal void SetStunned(bool active)
        {
            stunned = active;
            StunStars.Show(
                ref stars,
                transform,
                seated ? 1.43f : PlayerController.VisualHeight,
                active
            );
        }

        public void State(
            float movement,
            string item,
            bool strike,
            bool sitting = false,
            int bites = 0,
            bool eatingNow = false,
            bool horseback = false,
            bool fishing = false
        )
        {
            riding = horseback;
            if (seated != sitting)
            {
                seated = sitting;
                UpdatePeerHitbox();
            }
            speed = Mathf.Clamp(movement, 0, 12);
            if (strike)
                swing = 0;
            eating =
                eatingNow
                && !string.IsNullOrEmpty(item)
                && content.Items.TryGetValue(item, out var food)
                && food.heal > 0;
            bites =
                item == "fishing_rod" && fishing ? 1
                : eating ? Mathf.Clamp(bites, 0, PlayerController.FoodBiteCount)
                : 0;
            bool changed = equipped != item;
            if (eating && !changed && bites > heldBites)
                biteKick = 1;
            if (!changed && heldBites == bites)
                return;
            equipped = item;
            heldBites = bites;
            heldRenderer.enabled = !string.IsNullOrEmpty(item) && content.Items.ContainsKey(item);
            holdingTool = false;
            if (!heldRenderer.enabled)
                return;
            var definition = content.Items[item];
            if (changed)
            {
                heldRenderer.sharedMaterial =
                    voxelWorld && content.IsTransparentItem(definition)
                        ? voxelWorld.GlassMaterial
                        : itemMaterial;
                ApplyGrip(definition, HeldMesh(definition, 0));
            }
            heldFilter.sharedMesh = HeldMesh(definition, bites);
        }

        internal Vector3 FishingTip => held.TransformPoint(ItemMeshBuilder.RodTip);

        internal void CancelSwing() => swing = 1;

        Mesh HeldMesh(ItemDefinition item, int bites)
        {
            var key = (item.id, bites);
            if (items.TryGetValue(key, out var mesh))
                return mesh;
            bool cube =
                item.heal <= 0
                && !string.IsNullOrEmpty(item.placeBlock)
                && !content.Blocks[item.placeBlock].vegetation;
            mesh = cube
                ? ItemMeshBuilder.Block(
                    content.Blocks[item.placeBlock],
                    content.Atlas,
                    atlas.width,
                    atlas.height
                )
                : ItemMeshBuilder.Extrude(atlas, content.Atlas, item, .1f, bites);
            items.Add(key, mesh);
            return mesh;
        }

        void AttachGrip(Vector3[] vertices)
        {
            var hand = bones["Hand.R"];
            held.SetParent(hand, false);
            grip = Quaternion.Inverse(hand.rotation) * transform.rotation;
            handScale = Mathf.Abs(hand.lossyScale.x / transform.lossyScale.x);
            int index = System.Array.IndexOf(skin.bones, hand);
            var weights = skin.sharedMesh.boneWeights;
            var toHand = hand.worldToLocalMatrix * skin.transform.localToWorldMatrix;
            var bounds = new Bounds();
            bool found = false;
            for (int i = 0; i < weights.Length; i++)
            {
                if (weights[i].boneIndex0 != index || weights[i].weight0 < .5f)
                    continue;
                var point = toHand.MultiplyPoint3x4(vertices[i]);
                if (found)
                    bounds.Encapsulate(point);
                else
                {
                    bounds = new Bounds(point, Vector3.zero);
                    found = true;
                }
            }
            palm = found ? bounds.center : grip * (Vector3.down * (.055f / handScale));
        }

        void ApplyGrip(ItemDefinition item, Mesh mesh)
        {
            bool fishingRod = item.id == "fishing_rod";
            holdingTool = fishingRod || !string.IsNullOrEmpty(item.tool);
            bool block =
                item.heal <= 0
                && !string.IsNullOrEmpty(item.placeBlock)
                && !content.Blocks[item.placeBlock].vegetation;
            float size =
                fishingRod ? 1.15f
                : item.tool == "spear" ? .92f
                : item.tool == "sword" || item.tool == "mace" ? .60f
                : holdingTool ? .49f
                : block ? .26f
                : .23f;
            var bounds = mesh.bounds;
            float longest = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
            float scale = size / (Mathf.Max(.01f, longest) * handScale);
            held.localScale = Vector3.one * scale;
            if (fishingRod)
            {
                held.localPosition = palm;
                // Fix the roll too: the hanging rig belongs ahead of the fist, away from the torso.
                held.localRotation =
                    grip
                    * Quaternion.LookRotation(Vector3.left, new Vector3(0, .55f, .835f))
                    * Quaternion.FromToRotation(ItemMeshBuilder.RodTip.normalized, Vector3.up);
            }
            else if (holdingTool)
            {
                // The atlas grip is the handle pivot. Lean the corrected shaft forward from the fist.
                held.localRotation = ItemMeshBuilder.IsSolidWeapon(item)
                    ? grip * Quaternion.Euler(item.id == "bone_spear" ? 64 : 48, 0, -9)
                    : grip * Quaternion.Euler(122, 0, 0) * Quaternion.Euler(item.heldRotation);
                held.localPosition = palm;
            }
            else
            {
                held.localRotation = grip * Quaternion.Euler(0, -25, 0);
                held.localPosition =
                    palm
                    + grip * (new Vector3(0, -.015f, .13f) / handScale)
                    - held.localRotation * (bounds.center * scale);
            }
        }

        void Pose(string bone, float angle)
        {
            bones[bone].localRotation = rest[bone] * Quaternion.AngleAxis(angle, axes[bone]);
        }

        void UpdateBlink(float now)
        {
            float elapsed = now - nextBlink;
            if (elapsed < 0)
                return;
            const float close = .065f,
                reopen = .085f,
                hold = .025f;
            float amount;
            if (elapsed >= close + hold + reopen)
            {
                nextBlink = now + Random.Range(2.4f, 5.6f);
                amount = 0;
            }
            else
            {
                float progress =
                    elapsed < close
                        ? elapsed / close
                        : 1 - Mathf.InverseLerp(close + hold, close + hold + reopen, elapsed);
                amount = Mathf.SmoothStep(0, 1, progress);
            }

            if (amount == blinkAmount)
                return;
            blinkAmount = amount;
            skinProperties ??= new MaterialPropertyBlock();
            skinProperties.SetFloat(Blink, amount);
            skin.SetPropertyBlock(skinProperties);
        }

        void LateUpdate()
        {
            if (!skin)
                return;
            UpdateBlink(Time.unscaledTime);
            float dt = Time.deltaTime;
            blend = Mathf.MoveTowards(blend, Mathf.Clamp01(speed / 2), dt * 6);
            phase += speed * dt * 2.5f;
            swing = Mathf.Min(1, swing + dt / .42f);
            float hit = Mathf.Sin(swing * Mathf.PI);
            float walk = Mathf.Sin(phase) * blend;
            Pose("Thigh.L", walk * 24);
            Pose("Thigh.R", -walk * 24);
            Pose("Shin.L", Mathf.Max(0, -walk) * 28);
            Pose("Shin.R", Mathf.Max(0, walk) * 28);
            Pose("Arm.L", -walk * 15 - 4);
            Pose("Arm.R", walk * 12 - 8 - hit * 92);
            Pose("Forearm.L", -4);
            Pose("Forearm.R", -6 - hit * 12);
            Pose("Head", Mathf.Sin(Time.time * 1.4f) * .7f);
            Pose("Chest", hit * 4);
            if (!merchant)
            {
                float lift = Mathf.InverseLerp(0, 8, speed);
                capeLift = Mathf.MoveTowards(capeLift, lift, dt * 3.5f);
                // Positive pitch around the avatar's right axis lifts the hem behind the legs.
                Pose("Cape", 10 + 24 * capeLift + Mathf.Sin(Time.time * 2) * 1.5f + walk * 2);
            }
            sitBlend = Mathf.MoveTowards(sitBlend, seated ? 1 : 0, dt * 4.5f);
            float sit = Mathf.SmoothStep(0, 1, sitBlend);
            model.transform.localPosition = standingModelPosition - Vector3.up * (.36f * sit);
            model.transform.localRotation =
                modelRestRotation * Quaternion.Euler(0, 0, stunned ? StunStars.Sway : 0);
            if (sit > 0)
            {
                Pose("Thigh.L", Mathf.Lerp(walk * 24, -83, sit));
                Pose("Thigh.R", Mathf.Lerp(-walk * 24, -83, sit));
                Pose("Shin.L", Mathf.Lerp(Mathf.Max(0, -walk) * 28, 82, sit));
                Pose("Shin.R", Mathf.Lerp(Mathf.Max(0, walk) * 28, 82, sit));
                Pose("Arm.L", Mathf.Lerp(-walk * 15 - 4, -16, sit));
                Pose("Arm.R", Mathf.Lerp(walk * 12 - 8 - hit * 92, -16, sit));
            }
            if (riding && sit > 0)
            {
                RidingLeg("Thigh.L", walk * 24, -25, sit);
                RidingLeg("Thigh.R", -walk * 24, 25, sit);
                Pose("Shin.L", Mathf.Lerp(Mathf.Max(0, -walk) * 28, 44, sit));
                Pose("Shin.R", Mathf.Lerp(Mathf.Max(0, walk) * 28, 44, sit));
                model.transform.localPosition += Vector3.up * (Mathf.Abs(walk) * .034f);
            }
            eatBlend = Mathf.MoveTowards(eatBlend, eating ? 1 : 0, dt * 8);
            biteKick = Mathf.MoveTowards(biteKick, 0, dt * 8);
            if (eatBlend > 0)
            {
                float lift = Mathf.SmoothStep(0, 1, eatBlend);
                Pose("Arm.R", Mathf.Lerp(walk * 12 - 8 - hit * 92, -62 - biteKick * 5, lift));
                Pose("Forearm.R", Mathf.Lerp(-6 - hit * 12, -70 - biteKick * 9, lift));
            }
            // Wrist follow-through keeps the fixed grip pointing forward as the arm rises.
            Pose("Hand.R", holdingTool ? hit * 64 * (1 - sit) : 0);
            if (nameplate && observer)
                nameplate.rotation = observer.transform.rotation;
        }

        void RidingLeg(string bone, float walk, float spread, float sit)
        {
            Pose(bone, Mathf.Lerp(walk, -43, sit));
            var joint = bones[bone];
            joint.localRotation =
                Quaternion.AngleAxis(
                    spread * sit,
                    joint.parent.InverseTransformDirection(transform.forward)
                ) * joint.localRotation;
        }

        void OnDestroy()
        {
            armor?.Dispose();
            foreach (var mesh in items.Values)
                Destroy(mesh);
            if (itemMaterial)
                Destroy(itemMaterial);
        }
    }
}
