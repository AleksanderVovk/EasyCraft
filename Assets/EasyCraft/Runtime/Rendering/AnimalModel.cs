using System.Collections.Generic;
using UnityEngine;

namespace EasyCraft
{
    /// <summary>Shared skinned mesh and query-only hitboxes for voxel creatures.</summary>
    public sealed partial class AnimalModel : MonoBehaviour
    {
        sealed class Shared
        {
            public Mesh Mesh,
                Weapon;
            public Bounds Body,
                Head;
            public int Users;
        }

        static readonly Dictionary<string, Shared> meshes = new Dictionary<string, Shared>();
        static Material material;
        static int users;
        static readonly int HitFlash = Shader.PropertyToID("_HitFlash");
        const int HitboxLayer = 2; // Ignore Raycast unless explicitly included.
        internal const int HitboxMask = 1 << HitboxLayer;
        const float ImpactDuration = .24f,
            FallDuration = .32f;
        const int LeftArm = 4,
            RightArm = 5,
            LeftWrist = 7,
            RightWrist = 8;
        static readonly Vector3 OrcWristOffset = new Vector3(0, -.49f, .047f);
        Transform[] bones;
        Vector3[] rest;
        Transform weaponGrip;
        LineRenderer bowString;
        string key;
        Vector3 previous;
        float phase;
        SkinnedMeshRenderer skin;
        MaterialPropertyBlock hitProperties;
        BoxCollider bodyHitbox,
            headHitbox;
        BoxCollider leftArmHitbox,
            rightArmHitbox;
        float impactAt = float.NegativeInfinity,
            deathAt = float.NegativeInfinity;
        float horseGaitSpeed,
            merchantSwordUntil;
        ExplorerAvatar merchantAvatar;
        DragonVisual dragonVisual;
        float attackAt = float.NegativeInfinity,
            attackLength = 1;
        StunStars stars;
        bool stunned,
            swaying;
        bool flashing,
            falling,
            dead,
            humanoid,
            skeleton,
            horse,
            orc,
            chief,
            archer;
        float orcScale = 1,
            slamAt = float.NegativeInfinity;

        public void Initialize(MobDefinition def, VoxelWorld world = null)
        {
            if (def.IsDragon)
            {
                dragonVisual = gameObject.AddComponent<DragonVisual>();
                dragonVisual.Initialize();
                return;
            }
            chief = def.model == "orc_chief";
            archer = def.model == "orc_archer";
            orc = chief || archer || def.model == "orc";
            if (def.IsMerchant)
            {
                merchantAvatar = gameObject.AddComponent<ExplorerAvatar>();
                merchantAvatar.Initialize(world, merchant: true);
                previous = transform.position;
                return;
            }
            crocodile = def.IsCrocodile;
            crab = def.IsCrab;
            wolf = def.IsWolf;
            flyingBird = def.IsFlyingBird;
            bones = new Transform[
                orc || crocodile || crab ? 9
                : wolf ? 8
                : 7
            ];
            rest = new Vector3[bones.Length];
            bool sheep = def.model == "sheep";
            float body = sheep ? .82f : .65f,
                head = sheep ? 1.0f : .77f,
                leg = sheep ? .58f : .49f;
            rest[0] = new Vector3(0, body, 0);
            rest[1] = new Vector3(0, head, .66f);
            rest[2] = new Vector3(-.27f, leg, .36f);
            rest[3] = new Vector3(.27f, leg, .36f);
            rest[4] = new Vector3(-.27f, leg, -.36f);
            rest[5] = new Vector3(.27f, leg, -.36f);
            rest[6] = new Vector3(0, body, -.63f);
            orcScale = chief ? 1.35f : 1.05f;
            humanoid = def.model == "zombie" || def.model == "skeleton" || orc;
            miner = def.model == "cave_gnome" || def.model == "skeleton_miner";
            humanoid |= miner;
            skeleton = def.model == "skeleton" || def.model == "skeleton_miner";
            horse = def.model == "horse";
            if (horse)
            {
                rest[0] = new Vector3(0, 1.04f, 0);
                rest[1] = new Vector3(0, 1.55f, .68f);
                for (int i = 2; i <= 5; i++)
                    rest[i] = new Vector3(i % 2 == 0 ? -.22f : .22f, .83f, i < 4 ? .49f : -.52f);
                rest[6] = new Vector3(0, 1.23f, -.72f);
            }
            if (def.model == "cow" || def.model == "bear")
            {
                bool bear = def.model == "bear";
                rest[0] = new Vector3(0, bear ? .97f : .96f, 0);
                rest[1] = new Vector3(0, bear ? 1.12f : 1.20f, .74f);
                for (int i = 2; i <= 5; i++)
                    rest[i] = new Vector3(
                        i % 2 == 0 ? -.31f : .31f,
                        bear ? .55f : .67f,
                        i < 4 ? .43f : -.43f
                    );
                rest[6] = new Vector3(0, 1, -.72f);
            }
            if (def.model == "chicken")
            {
                rest[0] = new Vector3(0, .40f, 0);
                rest[1] = new Vector3(0, .65f, .24f);
                rest[2] = new Vector3(-.11f, .23f, 0);
                rest[3] = new Vector3(.11f, .23f, 0);
                rest[4] = new Vector3(-.21f, .44f, 0);
                rest[5] = new Vector3(.21f, .44f, 0);
                rest[6] = new Vector3(0, .45f, -.23f);
            }
            if (humanoid)
            {
                rest[0] = new Vector3(0, 1.04f, 0);
                rest[1] = new Vector3(0, 1.59f, .035f);
                rest[2] = new Vector3(-.125f, .76f, 0);
                rest[3] = new Vector3(.125f, .76f, 0);
                rest[4] = new Vector3(-.31f, 1.34f, 0);
                rest[5] = new Vector3(.31f, 1.34f, 0);
                rest[6] = new Vector3(.14f, .88f, -.145f);
            }
            if (orc)
            {
                rest[4].x = -.38f;
                rest[5].x = .38f;
                for (int i = 0; i < 7; i++)
                    rest[i] *= orcScale;
                rest[LeftWrist] = rest[LeftArm] + OrcWristOffset * orcScale;
                rest[RightWrist] = rest[RightArm] + OrcWristOffset * orcScale;
            }
            if (wolf)
                SetWolfRest();
            if (crab)
                SetCrabRest(def.model == "crab_king");
            if (flyingBird)
                SetBirdRest(def.IsCrow || def.IsEagle);
            if (crocodile)
            {
                crocodileWorld = world;
                SetCrocodileRest();
            }
            SetAdventureRest(def);
            for (int i = 0; i < 7; i++)
            {
                bones[i] = new GameObject(
                    i == 0 ? "Body"
                    : i == 1 ? "Head"
                    : i == 6 ? (humanoid ? "Coat flap" : "Tail")
                    : humanoid && i >= 4 ? "Arm " + i
                    : "Leg " + i
                ).transform;
                bones[i].SetParent(transform, false);
                bones[i].localPosition = rest[i];
            }
            if (orc)
            {
                MakeJoint(LeftWrist, LeftArm, "Left wrist");
                MakeJoint(RightWrist, RightArm, "Right wrist");
            }
            if (crocodile)
            {
                MakeJoint(CrocodileJaw, 1, "Lower jaw");
                MakeJoint(CrocodileTailTip, 6, "Tail tip");
            }
            if (wolf)
                MakeJoint(WolfJaw, 1, "Lower jaw");
            if (crab)
            {
                MakeJoint(7, 0, "Left claw");
                MakeJoint(8, 0, "Right claw");
            }
            key = def.id + def.bodyColor + def.detailColor;
            if (!meshes.TryGetValue(key, out var shared))
            {
                var bind = new Matrix4x4[bones.Length];
                for (int i = 0; i < bones.Length; i++)
                    bind[i] = bones[i].worldToLocalMatrix * transform.localToWorldMatrix;
                shared = new Shared();
                shared.Mesh = Build(def, bind, rest, out shared.Body, out shared.Head);
                meshes.Add(key, shared);
            }
            if (miner && world)
            {
                if (!shared.Weapon)
                    shared.Weapon = ItemMeshBuilder.Extrude(
                        world.AtlasTexture,
                        world.Content.Atlas,
                        world.Content.Items[def.weapon ?? "iron_pickaxe"],
                        .08f
                    );
                var grip = new GameObject(
                    "Miner pickaxe",
                    typeof(MeshFilter),
                    typeof(MeshRenderer)
                );
                grip.transform.SetParent(bones[5], false);
                grip.transform.localPosition = new Vector3(0, -.36f, .09f);
                grip.transform.localScale = Vector3.one * (def.model == "cave_gnome" ? .55f : .73f);
                grip.transform.localRotation = Quaternion.Euler(45, 0, -22);
                grip.GetComponent<MeshFilter>().sharedMesh = shared.Weapon;
                grip.GetComponent<MeshRenderer>().sharedMaterial = world.BlockMaterial;
            }
            shared.Users++;
            if (!material)
                material = new Material(Resources.Load<Shader>("Animal"));
            users++;
            if (orc && world)
            {
                if (!shared.Weapon)
                {
                    var item = world.Content.Items[
                        archer ? "bow"
                        : chief ? "orc_mace"
                        : "bone_spear"
                    ];
                    shared.Weapon = archer
                        ? ItemMeshBuilder.BuildOrcBow(world.AtlasTexture, world.Content.Atlas, item)
                        : ItemMeshBuilder.Extrude(
                            world.AtlasTexture,
                            world.Content.Atlas,
                            item,
                            .1f
                        );
                }
                var grip = new GameObject("Weapon grip", typeof(MeshFilter), typeof(MeshRenderer));
                weaponGrip = grip.transform;
                weaponGrip.SetParent(bones[archer ? LeftWrist : RightWrist], false);
                weaponGrip.localScale = Vector3.one * (chief ? .95f : 1.03f);
                grip.GetComponent<MeshFilter>().sharedMesh = shared.Weapon;
                var weaponRenderer = grip.GetComponent<MeshRenderer>();
                weaponRenderer.sharedMaterial = world.BlockMaterial;
                weaponRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                weaponRenderer.receiveShadows = false;
                if (archer)
                {
                    var stringObject = new GameObject("Bowstring");
                    stringObject.transform.SetParent(weaponGrip, false);
                    bowString = stringObject.AddComponent<LineRenderer>();
                    bowString.sharedMaterial = material;
                    bowString.useWorldSpace = false;
                    bowString.positionCount = 3;
                    bowString.startWidth = bowString.endWidth = .015f;
                    bowString.startColor = bowString.endColor = new Color32(218, 207, 172, 255);
                    bowString.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    bowString.receiveShadows = false;
                    bowString.SetPosition(0, new Vector3(0, .57f, -.22f));
                    bowString.SetPosition(2, new Vector3(0, -.57f, -.22f));
                }
            }
            if (orc)
                PoseOrc(0, 0, 0);
            skin = gameObject.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh = shared.Mesh;
            skin.bones = bones;
            skin.rootBone = transform;
            skin.sharedMaterial = material;
            skin.localBounds = new Bounds(Vector3.up * .65f, new Vector3(1.4f, 1.6f, 2));
            skin.updateWhenOffscreen = false;
            if (orc)
                skin.localBounds = new Bounds(
                    Vector3.up * 1.25f * orcScale,
                    new Vector3(2.5f, 3.6f, 3.6f) * orcScale
                );
            else if (humanoid)
                skin.localBounds = new Bounds(Vector3.up * .94f, new Vector3(1.5f, 2.3f, 1.75f));
            else if (crocodile)
                skin.localBounds = new Bounds(
                    Vector3.up * .32f + Vector3.back * .28f,
                    new Vector3(1.9f, 1.5f, 4f)
                );
            else if (flyingBird)
                skin.localBounds = new Bounds(
                    new Vector3(0, .33f, -.05f),
                    new Vector3(1.95f, 1.9f, 1.55f)
                );
            else if (wolf)
                skin.localBounds = new Bounds(Vector3.up * .72f, new Vector3(1.20f, 1.65f, 2.55f));
            else if (horse)
                skin.localBounds = new Bounds(Vector3.up, new Vector3(1.6f, 2.3f, 2.85f));
            else if (def.model == "cow" || def.model == "bear")
                skin.localBounds = new Bounds(Vector3.up * .8f, new Vector3(1.55f, 1.9f, 2.55f));
            if (def.model == "mammoth" || def.model == "lion" || def.model == "boar" || def.IsEagle)
            {
                var bounds = shared.Mesh.bounds;
                bounds.Expand(.8f);
                skin.localBounds = bounds;
            }
            previous = transform.position;
            phase = Random.value * Mathf.PI * 2;
        }

        void MakeJoint(int index, int parent, string name)
        {
            var joint = new GameObject(name).transform;
            joint.SetParent(bones[parent], false);
            joint.localPosition = rest[index] - rest[parent];
            bones[index] = joint;
        }

        void AimWrist(int wrist, int arm, Quaternion orientation)
        {
            bones[wrist].localRotation = Quaternion.Inverse(bones[arm].localRotation) * orientation;
        }

        void PoseOrc(float stride, float strike, float lift)
        {
            if (archer)
            {
                var left = Quaternion.FromToRotation(
                    Vector3.down,
                    new Vector3(-.105f, 1.39f, .50f) * orcScale - rest[LeftArm]
                );
                var right = Quaternion.FromToRotation(
                    Vector3.down,
                    new Vector3(-.055f, 1.43f, .06f) * orcScale - rest[RightArm]
                );
                bones[LeftArm].localRotation = Quaternion.Slerp(
                    Quaternion.Euler(-55 + stride * 12, 0, -10),
                    left,
                    strike
                );
                bones[RightArm].localRotation = Quaternion.Slerp(
                    Quaternion.Euler(-12 - stride * 18, 0, 10),
                    right,
                    strike
                );
                AimWrist(LeftWrist, LeftArm, Quaternion.Euler(0, 0, -28 * (1 - strike)));
                if (bowString)
                {
                    var hand = weaponGrip.InverseTransformPoint(bones[RightWrist].position);
                    hand.x = Mathf.Clamp(hand.x, -.15f, .15f);
                    hand.y = Mathf.Clamp(hand.y, -.11f, .11f);
                    hand.z = Mathf.Clamp(hand.z, -.52f, -.22f);
                    bowString.SetPosition(1, Vector3.Lerp(new Vector3(0, 0, -.22f), hand, strike));
                }
                return;
            }

            bones[LeftArm].localRotation = Quaternion.Euler(-13 + stride * 21 - lift * 105, 0, -12);
            bones[RightArm].localRotation = Quaternion.Euler(
                -26 - stride * 13 - strike * (chief ? 91 : 66) - lift * 128,
                chief ? strike * 25 : 0,
                12
            );
            Vector3 shaft = chief
                ? Vector3.Slerp(
                    new Vector3(-.19f, .83f, .53f),
                    new Vector3(-.22f, -.48f, 1),
                    strike
                )
                : Vector3.Slerp(new Vector3(.12f, .30f, 1), new Vector3(.04f, -.03f, 1), strike);
            if (lift > 0)
                shaft = Vector3.Slerp(shaft, new Vector3(.11f, .95f, -.4f), lift);
            AimWrist(RightWrist, RightArm, Quaternion.FromToRotation(Vector3.up, shaft));
        }

        internal void CreateHitboxes()
        {
            if (dragonVisual)
            {
                dragonVisual.CreateHitboxes();
                return;
            }
            if (merchantAvatar)
            {
                bodyHitbox = CreateHitbox(
                    "Body hitbox",
                    transform,
                    new Bounds(Vector3.up * .72f, new Vector3(.64f, 1.44f, .44f))
                );
                headHitbox = CreateHitbox(
                    "Head hitbox",
                    transform,
                    new Bounds(Vector3.up * 1.67f, new Vector3(.52f, .54f, .46f))
                );
                return;
            }
            var shared = meshes[key];
            bodyHitbox = CreateHitbox("Body hitbox", transform, shared.Body);
            headHitbox = CreateHitbox("Head hitbox", bones[1], shared.Head);
            if (humanoid)
            {
                var arm = orc
                    ? new Bounds(
                        new Vector3(0, -.23f, 0) * orcScale,
                        new Vector3(.33f, .65f, .35f) * orcScale
                    )
                    : new Bounds(new Vector3(0, -.22f, .015f), new Vector3(.23f, .64f, .24f));
                leftArmHitbox = CreateHitbox("Left arm hitbox", bones[4], arm);
                rightArmHitbox = CreateHitbox("Right arm hitbox", bones[5], arm);
            }
            else if (flyingBird)
            {
                var wing = new Bounds(new Vector3(.32f, 0, -.11f), new Vector3(.72f, .13f, .37f));
                rightArmHitbox = CreateHitbox("Right wing hitbox", bones[5], wing);
                wing.center = new Vector3(-.32f, 0, -.11f);
                leftArmHitbox = CreateHitbox("Left wing hitbox", bones[4], wing);
            }
        }

        static BoxCollider CreateHitbox(string name, Transform parent, Bounds bounds)
        {
            var hitbox = new GameObject(name).AddComponent<BoxCollider>();
            hitbox.gameObject.layer = HitboxLayer;
            hitbox.transform.SetParent(parent, false);
            hitbox.isTrigger = true;
            hitbox.center = bounds.center;
            hitbox.size = bounds.size;
            return hitbox;
        }

        public void PlayImpact()
        {
            if (dragonVisual)
            {
                dragonVisual.Impact();
                return;
            }
            impactAt = Time.time;
            flashing = true;
            SetFlash(1);
        }

        internal void SetStunned(bool active, float height)
        {
            if (active && !stunned)
            {
                attackAt = slamAt = wolfHowlAt = float.NegativeInfinity;
                if (merchantAvatar)
                    merchantAvatar.CancelSwing();
            }
            stunned = active;
            StunStars.Show(ref stars, transform, height, active);
        }

        public void PlayDeath()
        {
            if (dragonVisual)
            {
                dragonVisual.Die();
                return;
            }
            if (dead)
                return;
            dead = true;
            SetStunned(false, 0);
            if (bodyHitbox)
                bodyHitbox.enabled = false;
            if (headHitbox)
                headHitbox.enabled = false;
            if (leftArmHitbox)
                leftArmHitbox.enabled = false;
            if (rightArmHitbox)
                rightArmHitbox.enabled = false;
            falling = true;
            deathAt = Time.time;
        }

        public void PlayAttack(float length)
        {
            if (dragonVisual)
                return;
            if (stunned)
                return;
            attackAt = Time.time;
            wolfHowlAt = float.NegativeInfinity;
            attackLength = length;
            if (!merchantAvatar)
                return;
            merchantSwordUntil = Time.time + 3;
            merchantAvatar.State(0, "stone_sword", true);
        }

        internal void PlaySlam()
        {
            if (!stunned)
                slamAt = Time.time;
        }

        internal void FinishSlam() => slamAt = float.NegativeInfinity;

        void SetFlash(float strength)
        {
            if (merchantAvatar)
            {
                merchantAvatar.SetImpactFlash(strength);
                return;
            }
            hitProperties ??= new MaterialPropertyBlock();
            hitProperties.SetFloat(HitFlash, strength);
            skin.SetPropertyBlock(hitProperties);
        }

        void LateUpdate()
        {
            if (dragonVisual)
                return;
            Vector3 delta = transform.position - previous;
            previous = transform.position;
            if (!merchantAvatar && (!skin || !skin.isVisible))
                return;
            float recoil = 0;
            if (flashing)
            {
                float progress = Mathf.Clamp01((Time.time - impactAt) / ImpactDuration);
                SetFlash(1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.18f, 1, progress)));
                recoil = Mathf.Sin(progress * Mathf.PI) * 14;
                flashing = progress < 1;
                if (!dead)
                    transform.localRotation = Quaternion.Euler(recoil, 0, 0);
            }
            if (falling)
            {
                float progress = Mathf.Clamp01((Time.time - deathAt) / FallDuration);
                float tilt = Mathf.SmoothStep(0, 1, progress);
                transform.localRotation = Quaternion.Euler(recoil, 0, 88 * tilt);
                transform.localPosition = Vector3.up * (.44f * tilt);
                falling = progress < 1;
            }
            if (dead)
            {
                if (merchantAvatar)
                    merchantAvatar.State(0, null, false);
                return;
            }
            if (stunned)
            {
                transform.localRotation = Quaternion.Euler(recoil, 0, StunStars.Sway);
                swaying = true;
            }
            else if (swaying)
            {
                transform.localRotation = Quaternion.Euler(recoil, 0, 0);
                swaying = false;
            }
            float speed =
                new Vector2(delta.x, delta.z).magnitude / Mathf.Max(.001f, Time.deltaTime);
            float amount = Mathf.Clamp01(speed / 1.2f);
            if (merchantAvatar)
            {
                merchantAvatar.State(
                    stunned || flashing ? 0 : speed,
                    Time.time < merchantSwordUntil ? "stone_sword" : null,
                    false
                );
                return;
            }
            if (flyingBird)
            {
                PoseBird(delta, recoil);
                return;
            }
            if (!horse)
                phase += speed * (key.StartsWith("mammoth") ? 3.3f : 7) * Time.deltaTime;
            if (stunned)
                amount = 0;
            else if (flashing)
                amount *= .15f;
            if (crab)
            {
                PoseCrab(amount);
                return;
            }
            if (humanoid)
            {
                float stride = Mathf.Sin(phase * .78f) * amount;
                float strike = Mathf.Sin(
                    Mathf.Clamp01((Time.time - attackAt) / attackLength) * Mathf.PI
                );
                bones[2].localRotation = Quaternion.Euler(stride * 27, 0, 0);
                bones[3].localRotation = Quaternion.Euler(-stride * 25, 0, 0);
                bones[4].localRotation = Quaternion.Euler(
                    skeleton ? -24 - strike * 65 : -46 + stride * 7 - strike * 43,
                    0,
                    -7
                );
                bones[5].localRotation = Quaternion.Euler(
                    skeleton ? -14 - strike * 65 : -58 - stride * 8 - strike * 40,
                    skeleton ? -strike * 27 : 0,
                    7
                );
                if (miner)
                {
                    bones[4].localRotation = Quaternion.Euler(stride * 21, 0, -5);
                    bones[5].localRotation = Quaternion.Euler(
                        -12 - stride * 15 - strike * 95,
                        0,
                        5
                    );
                }
                float rise = Mathf.Abs(stride) * .025f;
                bones[0].localPosition = rest[0] + Vector3.up * rise;
                bones[1].localPosition = rest[1] + Vector3.up * rise;
                bones[1].localRotation = Quaternion.Euler(
                    4 + strike * 9,
                    Mathf.Sin(phase * .2f) * 3,
                    -4
                );
                if (orc)
                {
                    float slam = Time.time - slamAt;
                    float lift =
                        slam < 1.6f
                            ? Mathf.SmoothStep(0, 1, Mathf.Clamp01(slam / .40f))
                                * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.82f, 1.12f, slam)))
                            : 0;
                    PoseOrc(stride, strike, lift);
                    if (lift > .01f)
                    {
                        bones[2].localRotation = Quaternion.Euler(lift * 23, 0, 0);
                        bones[3].localRotation = Quaternion.Euler(lift * 21, 0, 0);
                    }
                }
                bones[6].localRotation = Quaternion.Euler(stride * 7, 0, 0);
                return;
            }
            if (crocodile)
            {
                PoseCrocodile(speed, amount);
                return;
            }
            if (wolf)
            {
                PoseWolf(amount);
                return;
            }
            if (horse)
            {
                horseGaitSpeed = Mathf.Lerp(
                    horseGaitSpeed,
                    speed,
                    1 - Mathf.Exp(-9 * Time.deltaTime)
                );
                float gallop = Mathf.InverseLerp(2, 7, horseGaitSpeed);
                amount = Mathf.Clamp01(horseGaitSpeed / 1.45f) * (flashing ? .15f : 1f);
                float stridesPerSecond = Mathf.Min(horseGaitSpeed * .42f, 2.25f);
                phase = Mathf.Repeat(
                    phase + stridesPerSecond * 2 * Mathf.PI * Time.deltaTime,
                    2 * Mathf.PI
                );
                for (int i = 2; i < 6; i++)
                {
                    float trot = (i == 2 || i == 5) ? 0 : Mathf.PI;
                    float run = i < 4 ? 0 : 2.6f;
                    bones[i].localRotation = Quaternion.Euler(
                        Mathf.Sin(phase + Mathf.Lerp(trot, run, gallop) + (i % 2) * gallop * .45f)
                            * Mathf.Lerp(22, 43, gallop)
                            * amount,
                        0,
                        0
                    );
                }
                float rise = (.5f + .5f * Mathf.Sin(phase)) * .06f * amount;
                bones[0].localPosition = rest[0] + Vector3.up * rise;
                bones[1].localPosition = rest[1] + Vector3.up * rise;
                bones[1].localRotation = Quaternion.Euler(
                    Mathf.Sin(phase) * 8 * amount + Mathf.Sin(Time.time) * 2,
                    0,
                    0
                );
                // Horses face +Z. Positive pitch lifts the hanging tail toward the rear.
                bones[6].localRotation = Quaternion.Euler(
                    10 + gallop * 28,
                    0,
                    Mathf.Sin(Time.time * 4) * 9
                );
                return;
            }
            for (int i = 2; i < 6; i++)
                bones[i].localRotation = Quaternion.Euler(
                    Mathf.Sin(phase + ((i == 2 || i == 5) ? 0 : Mathf.PI)) * 28 * amount,
                    0,
                    0
                );
            float bob = Mathf.Abs(Mathf.Sin(phase)) * .012f * amount;
            bones[0].localPosition = rest[0] + Vector3.up * bob;
            bones[1].localPosition = rest[1] + Vector3.up * bob;
            bones[1].localRotation = Quaternion.Euler(
                Mathf.Sin(Time.time * 1.3f) * 2
                    + Mathf.Sin(Mathf.Clamp01((Time.time - attackAt) / attackLength) * Mathf.PI)
                        * 32,
                Mathf.Sin(Time.time * .65f + phase * .04f) * 7,
                0
            );
            bones[6].localRotation = Quaternion.Euler(0, 0, Mathf.Sin(Time.time * 3) * 8);
        }

        static Mesh Build(
            MobDefinition d,
            Matrix4x4[] bind,
            Vector3[] rest,
            out Bounds bodyBounds,
            out Bounds headBounds
        )
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var c = new List<Color>();
            var w = new List<BoneWeight>();
            var t = new List<int>();
            ColorUtility.TryParseHtmlString(d.bodyColor, out var main);
            ColorUtility.TryParseHtmlString(d.detailColor, out var detail);
            bool sheep = d.model == "sheep";
            Color dark = new Color32(40, 34, 38, 255),
                white = new Color32(255, 245, 221, 255);
            Vector3[] normals =
            {
                Vector3.right,
                Vector3.left,
                Vector3.up,
                Vector3.down,
                Vector3.forward,
                Vector3.back,
            };
            void Box(Vector3 center, Vector3 size, Color color, int bone, float tilt = 0)
            {
                var q = Quaternion.Euler(0, 0, tilt);
                foreach (var normal in normals)
                {
                    Vector3 a =
                        normal == Vector3.up || normal == Vector3.down ? Vector3.right : Vector3.up;
                    Vector3 b = Vector3.Cross(normal, a);
                    int start = v.Count;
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
                        v.Add(
                            center
                                + q
                                    * Vector3.Scale(
                                        normal * .5f + a * uv.x * .5f + b * uv.y * .5f,
                                        size
                                    )
                        );
                        n.Add(q * normal);
                        c.Add(color);
                        w.Add(new BoneWeight { boneIndex0 = bone, weight0 = 1 });
                    }
                    t.AddRange(new[] { start, start + 2, start + 1, start, start + 3, start + 2 });
                }
            }
            bool zombie = d.model == "zombie" || d.model == "cave_gnome";
            bool skeleton = d.model == "skeleton" || d.model == "skeleton_miner",
                chicken = d.model == "chicken",
                bear = d.model == "bear",
                cow = d.model == "cow";
            bool archer = d.model == "orc_archer";
            bool orc = d.model == "orc" || d.model == "orc_chief" || archer;
            if (
                d.model == "boar"
                || d.model == "mammoth"
                || d.model == "lion"
                || d.model == "cave_gnome"
            )
                BuildAdventure(Box, rest, d, main, detail);
            else if (d.IsCrab)
                BuildCrab(Box, rest, main, detail, d.model == "crab_king");
            else if (d.IsCrocodile)
                BuildCrocodile(Box, rest, main, detail);
            else if (d.IsWolf)
                BuildWolf(Box, rest, main, detail);
            else if (d.IsSeagull)
                BuildSeagull(Box, rest, main, detail);
            else if (d.IsEagle)
                BuildEagle(Box, rest, main, detail);
            else if (d.IsCrow)
                BuildCrow(Box, rest, main, detail);
            else if (orc)
            {
                bool chief = d.model == "orc_chief";
                float scale = chief ? 1.35f : 1.05f;
                Color hide = new Color32(89, 62, 44, 255),
                    iron = new Color32(109, 113, 118, 255),
                    bronze = new Color32(178, 130, 70, 255),
                    amber = new Color32(248, 172, 62, 255);
                void Piece(
                    int bone,
                    float x,
                    float y,
                    float z,
                    float sx,
                    float sy,
                    float sz,
                    Color color,
                    float tilt = 0
                ) =>
                    Box(
                        rest[bone] + new Vector3(x, y, z) * scale,
                        new Vector3(sx, sy, sz) * scale,
                        color,
                        bone,
                        tilt
                    );

                Piece(0, 0, .015f, 0, .57f, .60f, .38f, main * .86f);
                Piece(0, .03f, -.06f, .085f, .47f, .49f, .27f, detail);
                Piece(0, .00f, -.27f, .018f, .59f, .12f, .41f, hide);
                Piece(0, .02f, -.27f, .233f, .15f, .09f, .035f, bronze);
                Piece(0, -.07f, .015f, .224f, .115f, .59f, .035f, hide, 32);
                Piece(6, 0, -.065f, 0, .23f, .25f, .055f, detail * .84f, -8);
                if (archer)
                {
                    Piece(0, .17f, .13f, -.24f, .18f, .57f, .16f, hide, -17);
                    for (int i = 0; i < 3; i++)
                    {
                        Piece(
                            0,
                            .205f + i * .041f,
                            .48f + i * .037f,
                            -.24f,
                            .027f,
                            .24f,
                            .027f,
                            bronze,
                            -17
                        );
                        Piece(
                            0,
                            .235f + i * .041f,
                            .57f + i * .037f,
                            -.24f,
                            .048f,
                            .092f,
                            .041f,
                            white * .8f,
                            -17
                        );
                    }
                }
                Piece(1, 0, .015f, 0, .49f, .395f, .41f, main);
                Piece(1, 0, -.128f, .072f, .435f, .19f, .38f, main * .77f);
                Piece(1, 0, -.098f, .258f, .29f, .055f, .035f, dark);
                Piece(1, 0, -.025f, .239f, .18f, .103f, .12f, main * .94f);
                Piece(1, 0, .218f, -.03f, chief ? .48f : .20f, .125f, .33f, dark);
                for (int side = -1; side <= 1; side += 2)
                {
                    Piece(1, side * .276f, .01f, -.01f, .145f, .155f, .12f, main * .89f, side * 24);
                    Piece(1, side * .111f, .043f, .211f, .109f, .063f, .033f, dark, side * 12);
                    Piece(1, side * .112f, .035f, .232f, .045f, .027f, .015f, amber, side * 12);
                    Piece(1, side * .144f, -.085f, .244f, .052f, .12f, .055f, white, side * 16);
                    if (chief)
                    {
                        Piece(1, side * .244f, .252f, -.015f, .09f, .12f, .09f, iron, side * 14);
                        Piece(
                            1,
                            side * .270f,
                            .324f,
                            -.015f,
                            .055f,
                            .086f,
                            .067f,
                            white,
                            side * 23
                        );
                    }
                }
                for (int i = 2; i <= 3; i++)
                {
                    Piece(i, 0, -.24f, 0, .23f, .53f, .27f, detail * .68f);
                    Piece(i, 0, -.638f, .044f, .255f, .21f, .36f, hide * .75f);
                }
                for (int i = 4; i <= 5; i++)
                {
                    Piece(i, 0, -.23f, 0, .25f, .55f, .27f, main);
                    Piece(
                        i,
                        0,
                        -.03f,
                        .005f,
                        chief ? .365f : .275f,
                        .23f,
                        .345f,
                        chief ? iron : hide
                    );
                    Piece(i, 0, -.38f, .006f, .26f, .10f, .29f, hide);
                    Piece(i + 3, 0, 0, 0, .22f, .16f, .23f, main);
                    if (chief)
                        Piece(i, 0, .11f, 0, .105f, .11f, .105f, white);
                }
            }
            else if (skeleton)
            {
                Box(rest[1], new Vector3(.43f, .37f, .37f), main, 1);
                Box(
                    rest[1] + new Vector3(0, -.195f, .03f),
                    new Vector3(.33f, .09f, .31f),
                    detail,
                    1
                );
                for (int side = -1; side <= 1; side += 2)
                    Box(
                        rest[1] + new Vector3(side * .115f, .015f, .191f),
                        new Vector3(.113f, .104f, .025f),
                        dark,
                        1,
                        side * 7
                    );
                Box(
                    rest[1] + new Vector3(0, -.067f, .191f),
                    new Vector3(.058f, .07f, .027f),
                    dark,
                    1
                );
                for (int tooth = -2; tooth <= 2; tooth++)
                    Box(
                        rest[1] + new Vector3(tooth * .049f, -.15f, .197f),
                        new Vector3(.035f, .045f, .042f),
                        white,
                        1
                    );
                Box(rest[0], new Vector3(.105f, .58f, .13f), detail, 0);
                for (int rib = 0; rib < 4; rib++)
                {
                    float y = .98f + rib * .093f;
                    Box(
                        new Vector3(0, y, .022f),
                        new Vector3(.34f + rib * .018f, .047f, .25f),
                        main,
                        0
                    );
                }
                Box(new Vector3(0, .765f, 0), new Vector3(.36f, .13f, .23f), main, 0);
                for (int i = 2; i <= 5; i++)
                {
                    float length = i < 4 ? .68f : .51f;
                    Box(
                        rest[i] + Vector3.down * (length * .5f),
                        new Vector3(.11f, length, .13f),
                        main,
                        i
                    );
                    Box(
                        rest[i] + Vector3.down * (length * .56f),
                        new Vector3(.14f, .12f, .16f),
                        detail,
                        i
                    );
                    Box(
                        rest[i] + new Vector3(0, -length, .034f),
                        new Vector3(.145f, .10f, .18f),
                        main,
                        i
                    );
                }
                if (d.ranged)
                {
                    Color wood = new Color32(135, 82, 49, 255);
                    var grip = rest[4] + new Vector3(-.045f, -.49f, .10f);
                    Box(grip, new Vector3(.08f, .27f, .07f), wood, 4);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Box(
                            grip + new Vector3(.042f, side * .185f, 0),
                            new Vector3(.065f, .17f, .065f),
                            wood,
                            4,
                            -side * 25
                        );
                        Box(
                            grip + new Vector3(.105f, side * .289f, 0),
                            new Vector3(.055f, .10f, .06f),
                            wood,
                            4,
                            -side * 35
                        );
                    }
                    Box(grip + new Vector3(.131f, 0, 0), new Vector3(.017f, .63f, .018f), white, 4);
                }
            }
            else if (chicken)
            {
                Color beak = new Color32(239, 161, 56, 255);
                Box(rest[0], new Vector3(.41f, .37f, .54f), main, 0);
                Box(rest[1], new Vector3(.28f, .28f, .27f), main, 1);
                Box(
                    rest[1] + new Vector3(0, .163f, -.02f),
                    new Vector3(.08f, .11f, .20f),
                    detail,
                    1
                );
                Box(
                    rest[1] + new Vector3(0, -.013f, .185f),
                    new Vector3(.15f, .093f, .13f),
                    beak,
                    1
                );
                Box(
                    rest[1] + new Vector3(0, -.108f, .133f),
                    new Vector3(.09f, .10f, .062f),
                    detail,
                    1
                );
                for (int i = 2; i < 4; i++)
                {
                    float sign = i == 2 ? -1 : 1;
                    Box(
                        rest[1] + new Vector3(sign * .102f, .036f, .139f),
                        new Vector3(.055f, .065f, .02f),
                        dark,
                        1
                    );
                    Box(rest[i] + Vector3.down * .095f, new Vector3(.058f, .20f, .069f), beak, i);
                    Box(
                        rest[i] + new Vector3(0, -.19f, .047f),
                        new Vector3(.12f, .05f, .15f),
                        beak,
                        i
                    );
                    Box(rest[i + 2], new Vector3(.09f, .23f, .37f), white, i + 2);
                }
                Box(
                    rest[6] + new Vector3(0, .078f, -.03f),
                    new Vector3(.28f, .24f, .14f),
                    white,
                    6
                );
            }
            else if (d.model == "horse")
            {
                Box(rest[0] + Vector3.up * .03f, new Vector3(.60f, .54f, 1.43f), main, 0);
                Box(rest[0] + new Vector3(0, .07f, -.45f), new Vector3(.64f, .51f, .51f), main, 0);
                Box(new Vector3(0, 1.38f, .48f), new Vector3(.36f, .74f, .46f), main, 0);
                Box(new Vector3(0, 1.47f, .28f), new Vector3(.20f, .57f, .19f), detail, 0);
                Box(rest[1], new Vector3(.39f, .48f, .51f), main, 1);
                Box(
                    rest[1] + new Vector3(0, -.19f, .35f),
                    new Vector3(.30f, .29f, .43f),
                    main * .84f,
                    1
                );
                Box(
                    rest[1] + new Vector3(0, -.236f, .54f),
                    new Vector3(.32f, .23f, .17f),
                    Color.Lerp(main, dark, .36f),
                    1
                );
                Box(
                    rest[1] + new Vector3(0, .223f, .018f),
                    new Vector3(.31f, .105f, .36f),
                    detail,
                    1
                );
                if (d.id != "horse_black")
                    Box(
                        rest[1] + new Vector3(0, .027f, .262f),
                        new Vector3(.108f, .26f, .025f),
                        white,
                        1
                    );
                for (int side = -1; side <= 1; side += 2)
                {
                    Box(
                        rest[1] + new Vector3(side * .14f, .32f, -.08f),
                        new Vector3(.095f, .25f, .12f),
                        main,
                        1,
                        -side * 12
                    );
                    Box(
                        rest[1] + new Vector3(side * .196f, .03f, .15f),
                        new Vector3(.027f, .088f, .09f),
                        dark,
                        1
                    );
                    Box(
                        rest[1] + new Vector3(side * .21f, .052f, .171f),
                        new Vector3(.012f, .024f, .025f),
                        white,
                        1
                    );
                }
                if (d.id == "horse_pinto")
                {
                    Box(
                        rest[0] + new Vector3(-.305f, -.06f, .04f),
                        new Vector3(.025f, .35f, .46f),
                        white,
                        0
                    );
                    Box(
                        rest[0] + new Vector3(.325f, .12f, -.40f),
                        new Vector3(.025f, .29f, .31f),
                        white,
                        0
                    );
                    Box(
                        rest[0] + new Vector3(.14f, .305f, -.29f),
                        new Vector3(.28f, .019f, .58f),
                        white,
                        0
                    );
                }
                for (int i = 2; i < 6; i++)
                {
                    Box(
                        rest[i] + Vector3.down * .225f,
                        new Vector3(.17f, .49f, .21f),
                        main * .91f,
                        i
                    );
                    Box(
                        rest[i] + Vector3.down * .57f,
                        new Vector3(.12f, .32f, .15f),
                        i == 2 ? Color.Lerp(main, white, .5f) : detail,
                        i
                    );
                    Box(
                        new Vector3(rest[i].x, .068f, rest[i].z + .025f),
                        new Vector3(.18f, .136f, .21f),
                        dark,
                        i
                    );
                }
                Box(
                    rest[6] + new Vector3(0, -.055f, -.035f),
                    new Vector3(.16f, .18f, .14f),
                    detail,
                    6
                );
                Box(
                    rest[6] + new Vector3(0, -.25f, -.115f),
                    new Vector3(.155f, .48f, .16f),
                    detail,
                    6
                );
                Box(
                    rest[6] + new Vector3(.020f, -.53f, -.135f),
                    new Vector3(.125f, .19f, .13f),
                    detail,
                    6
                );
            }
            else if (cow || bear)
            {
                Box(rest[0], new Vector3(bear ? 1.02f : .82f, bear ? .78f : .65f, 1.39f), main, 0);
                Box(rest[1], new Vector3(bear ? .67f : .55f, bear ? .54f : .49f, .53f), main, 1);
                Box(
                    rest[1] + new Vector3(0, -.112f, .32f),
                    new Vector3(bear ? .43f : .43f, .24f, .21f),
                    detail,
                    1
                );
                for (int side = -1; side <= 1; side += 2)
                {
                    Box(
                        rest[1] + new Vector3(side * .15f, .078f, .27f),
                        new Vector3(.078f, .073f, .025f),
                        dark,
                        1
                    );
                    Box(
                        rest[1] + new Vector3(side * .12f, -.085f, .436f),
                        new Vector3(.065f, .048f, .025f),
                        dark,
                        1
                    );
                    Box(
                        rest[1] + new Vector3(side * .31f, bear ? .24f : .12f, -.055f),
                        new Vector3(.20f, bear ? .20f : .10f, .17f),
                        main * .83f,
                        1
                    );
                    if (cow)
                        Box(
                            rest[1] + new Vector3(side * .255f, .24f, -.10f),
                            new Vector3(.097f, .21f, .12f),
                            white,
                            1,
                            -side * 22
                        );
                }
                if (cow)
                {
                    Box(
                        rest[0] + new Vector3(-.416f, .055f, .25f),
                        new Vector3(.025f, .42f, .45f),
                        detail,
                        0
                    );
                    Box(
                        rest[0] + new Vector3(.416f, -.06f, -.28f),
                        new Vector3(.025f, .39f, .50f),
                        detail,
                        0
                    );
                    Box(
                        rest[0] + new Vector3(.16f, .335f, -.18f),
                        new Vector3(.43f, .028f, .58f),
                        detail,
                        0
                    );
                    Box(
                        rest[0] + new Vector3(0, -.34f, -.43f),
                        new Vector3(.34f, .18f, .35f),
                        new Color32(207, 142, 140, 255),
                        0
                    );
                }
                else
                    Box(
                        rest[1] + new Vector3(0, -.025f, .429f),
                        new Vector3(.18f, .11f, .045f),
                        dark,
                        1
                    );
                for (int i = 2; i < 6; i++)
                {
                    Box(
                        rest[i] + Vector3.down * (rest[i].y * .45f),
                        new Vector3(bear ? .29f : .19f, rest[i].y * .9f, bear ? .32f : .22f),
                        main * .82f,
                        i
                    );
                    Box(
                        new Vector3(rest[i].x, .075f, rest[i].z + .043f),
                        new Vector3(bear ? .32f : .21f, .15f, bear ? .37f : .24f),
                        dark,
                        i
                    );
                }
                Box(
                    rest[6] + new Vector3(0, -.10f, -.025f),
                    new Vector3(bear ? .23f : .10f, bear ? .16f : .33f, .15f),
                    main * .83f,
                    6
                );
            }
            else if (zombie)
            {
                Color coat = new Color32(62, 77, 89, 255),
                    seam = new Color32(93, 110, 119, 255),
                    boots = new Color32(39, 36, 43, 255);
                Color rust = new Color32(135, 78, 49, 255),
                    amber = new Color32(245, 184, 79, 255);
                Box(rest[0], new Vector3(.46f, .55f, .31f), coat, 0);
                Box(new Vector3(.045f, 1.30f, .065f), new Vector3(.40f, .13f, .26f), rust, 0);
                Box(
                    new Vector3(.10f, 1.19f, .177f),
                    new Vector3(.12f, .22f, .043f),
                    rust * .86f,
                    0,
                    10
                );
                Box(new Vector3(-.146f, 1.075f, .163f), new Vector3(.083f, .14f, .017f), seam, 0);
                Box(new Vector3(0, .83f, .025f), new Vector3(.47f, .09f, .33f), boots, 0);
                Box(new Vector3(.044f, .833f, .201f), new Vector3(.098f, .078f, .027f), rust, 0);
                Box(rest[1], new Vector3(.46f, .46f, .415f), main, 1);
                Box(
                    rest[1] + new Vector3(-.045f, .188f, -.039f),
                    new Vector3(.41f, .117f, .36f),
                    detail,
                    1
                );
                Box(
                    rest[1] + new Vector3(-.166f, .103f, .074f),
                    new Vector3(.119f, .095f, .27f),
                    detail * .85f,
                    1
                );
                Box(
                    rest[1] + new Vector3(-.121f, .026f, .211f),
                    new Vector3(.125f, .085f, .017f),
                    dark,
                    1,
                    5
                );
                Box(
                    rest[1] + new Vector3(.114f, .043f, .211f),
                    new Vector3(.127f, .083f, .017f),
                    dark,
                    1,
                    -9
                );
                Box(
                    rest[1] + new Vector3(-.101f, .026f, .225f),
                    new Vector3(.047f, .041f, .014f),
                    amber * .87f,
                    1
                );
                Box(
                    rest[1] + new Vector3(.093f, .047f, .225f),
                    new Vector3(.043f, .044f, .014f),
                    amber,
                    1
                );
                Box(
                    rest[1] + new Vector3(.055f, -.116f, .214f),
                    new Vector3(.208f, .052f, .021f),
                    detail * .63f,
                    1,
                    -4
                );
                Box(
                    rest[1] + new Vector3(.109f, -.106f, .229f),
                    new Vector3(.052f, .027f, .011f),
                    white * .82f,
                    1
                );
                Box(
                    rest[1] + new Vector3(-.226f, -.076f, -.014f),
                    new Vector3(.040f, .129f, .09f),
                    detail,
                    1
                );
                for (int i = 2; i <= 3; i++)
                {
                    Box(
                        rest[i] + Vector3.down * .275f,
                        new Vector3(.215f, .58f, .239f),
                        i == 2 ? coat * .73f : coat * .64f,
                        i
                    );
                    Box(
                        rest[i] + new Vector3(0, -.654f, .04f),
                        new Vector3(.235f, .205f, .328f),
                        boots,
                        i
                    );
                }
                for (int i = 4; i <= 5; i++)
                {
                    float length = i == 4 ? .31f : .23f;
                    Box(
                        rest[i] + Vector3.down * (length * .5f),
                        new Vector3(.172f, length, .237f),
                        i == 4 ? coat : seam,
                        i
                    );
                    Box(
                        rest[i] + new Vector3(0, -(length + .53f) * .5f, .01f),
                        new Vector3(.146f, .53f - length, .19f),
                        i == 4 ? main : main * .87f,
                        i
                    );
                    Box(
                        rest[i] + new Vector3(.012f, -.495f, .07f),
                        new Vector3(.101f, .061f, .10f),
                        detail,
                        i
                    );
                }
                Box(
                    rest[6] + Vector3.down * .071f,
                    new Vector3(.17f, .235f, .051f),
                    coat * .8f,
                    6,
                    -7
                );
            }
            else
            {
                Box(rest[0], new Vector3(sheep ? .86f : .75f, sheep ? .70f : .48f, 1.12f), main, 0);
                Box(
                    rest[1],
                    new Vector3(sheep ? .46f : .53f, .43f, .47f),
                    sheep ? detail : main,
                    1
                );
                Box(
                    rest[1] + new Vector3(0, -.085f, .29f),
                    new Vector3(.34f, .19f, .17f),
                    sheep ? detail * .85f : detail,
                    1
                );
                for (int side = -1; side <= 1; side += 2)
                {
                    Box(
                        rest[1] + new Vector3(side * .11f, -.085f, .385f),
                        new Vector3(.055f, .055f, .015f),
                        dark,
                        1
                    );
                    Box(
                        rest[1] + new Vector3(side * .17f, .085f, .243f),
                        new Vector3(.11f, .105f, .022f),
                        white,
                        1
                    );
                    Box(
                        rest[1] + new Vector3(side * .175f, .08f, .258f),
                        new Vector3(.052f, .073f, .012f),
                        dark,
                        1
                    );
                    Box(
                        rest[1]
                            + new Vector3(side * (sheep ? .31f : .23f), sheep ? .06f : .26f, .015f),
                        sheep ? new Vector3(.24f, .09f, .17f) : new Vector3(.17f, .24f, .12f),
                        detail,
                        1,
                        side * (sheep ? 12 : 18)
                    );
                    if (!sheep)
                        Box(
                            rest[1] + new Vector3(side * .23f, .27f, -.05f),
                            new Vector3(.08f, .12f, .025f),
                            main * 1.08f,
                            1,
                            side * 18
                        );
                }
                for (int i = 2; i < 6; i++)
                {
                    Box(
                        rest[i] + Vector3.down * (rest[i].y * .5f),
                        new Vector3(.20f, rest[i].y, .23f),
                        sheep ? detail : main * .88f,
                        i
                    );
                    Box(
                        new Vector3(rest[i].x, .055f, rest[i].z),
                        new Vector3(.215f, .11f, .245f),
                        sheep ? dark : detail * .6f,
                        i
                    );
                }
                Box(
                    rest[6],
                    new Vector3(.16f, sheep ? .23f : .11f, .22f),
                    sheep ? main : detail,
                    6
                );
                if (sheep)
                {
                    Box(rest[1] + Vector3.up * .22f, new Vector3(.54f, .21f, .5f), main, 1);
                    for (int x = -1; x <= 1; x += 2)
                    for (int z = -1; z <= 1; z++)
                        Box(
                            new Vector3(x * .21f, 1.18f, z * .33f),
                            new Vector3(.43f, .18f, .39f),
                            Color.Lerp(main, white, (z + 2) * .1f),
                            0
                        );
                    for (int side = -1; side <= 1; side += 2)
                        Box(
                            new Vector3(side * .43f, .78f, -.15f),
                            new Vector3(.12f, .32f, .7f),
                            main * .94f,
                            0
                        );
                }
                else
                    Box(
                        rest[6] + new Vector3(.07f, .06f, -.08f),
                        new Vector3(.11f, .1f, .1f),
                        detail,
                        6
                    );
            }
            if (d.model == "cave_gnome" || d.model == "skeleton_miner")
                MinerHat(Box, rest[1], d.model == "cave_gnome");
            bodyBounds = new Bounds(rest[0], Vector3.zero);
            headBounds = new Bounds(Vector3.zero, Vector3.zero);
            for (int i = 0; i < v.Count; i++)
            {
                if (
                    w[i].boneIndex0 == 1
                    || d.IsCrocodile && w[i].boneIndex0 == CrocodileJaw
                    || d.IsWolf && w[i].boneIndex0 == WolfJaw
                )
                    headBounds.Encapsulate(v[i] - rest[1]);
                else if (
                    !(zombie || skeleton || orc || d.IsFlyingBird)
                    || w[i].boneIndex0 < LeftArm
                    || w[i].boneIndex0 == 6
                )
                    bodyBounds.Encapsulate(v[i]);
            }
            // Slight tolerance for aiming and the moving legs and tail.
            bodyBounds.Expand(new Vector3(.10f, .08f, .12f));
            headBounds.Expand(.08f);
            var mesh = new Mesh { name = d.id + " rigged model" };
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetColors(c);
            mesh.SetTriangles(t, 0);
            mesh.boneWeights = w.ToArray();
            mesh.bindposes = bind;
            mesh.RecalculateBounds();
            return mesh;
        }

        static void Release(Object o)
        {
            if (Application.isPlaying)
                Destroy(o);
            else
                DestroyImmediate(o);
        }

        void OnDestroy()
        {
            if (key != null && meshes.TryGetValue(key, out var shared) && --shared.Users == 0)
            {
                Release(shared.Mesh);
                if (shared.Weapon)
                    Release(shared.Weapon);
                meshes.Remove(key);
            }
            if (key != null && --users == 0 && material)
            {
                Release(material);
                material = null;
            }
        }
    }
}
