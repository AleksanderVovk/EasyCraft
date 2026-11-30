using UnityEngine;
using UnityEngine.InputSystem;

namespace EasyCraft
{
    [RequireComponent(typeof(CharacterController))]
    public sealed partial class PlayerController : MonoBehaviour
    {
        public const float VisualHeight = 2f;
        public const float CollisionHeight = 1.8f;
        public const float EyeHeight = 1.72f;
        internal const float SittingHitboxHeight = 1.42f;
        public const int FoodBiteCount = 3;

        public static void ConfigureCollider(CharacterController capsule)
        {
            capsule.height = CollisionHeight;
            capsule.radius = .3f;
            capsule.center = Vector3.up * (CollisionHeight * .5f);
            // A short step lets the capsule clear a block's lip after landing on it.
            // Keep it below the clearance under a two-block ceiling.
            capsule.skinWidth = .02f;
            capsule.stepOffset = .15f;
            capsule.minMoveDistance = 0;
        }

        public VoxelWorld World { get; private set; }
        public Inventory Inventory { get; private set; }
        public Camera View { get; private set; }
        internal ThirdPersonView ThirdPerson { private get; set; }
        bool Orbiting => ThirdPerson && ThirdPerson.Active;
        public int SelectedSlot { get; private set; }
        public float Health { get; private set; }
        public bool MenuOpen { get; private set; }
        public bool AdminMenuOpen { get; private set; }
        public bool SettingsOpen { get; private set; }
        public bool ShopOpen { get; internal set; }
        public LocalGameSettings Preferences { get; private set; }
        public bool Noclip { get; private set; }
        public bool InstantBreak { get; private set; }
        public bool IsSeated { get; private set; }
        internal MobActor TradingMerchant { get; private set; }
        public Vector3Int SeatCell { get; private set; }
        Vector3 beforeSeat;
        public Vector3 SavePosition =>
            IsRiding ? RidingSavePosition()
            : IsSeated ? beforeSeat
            : transform.position;
        EasyCraftGame game;
        FusionSession session;
        Vector3 preflightPosition;
        public bool CanUseAdmin =>
            game
            && (
                !game.Online
                || session && session.Connected && session.Runner.IsSharedModeMasterClient
            );
        public float MiningProgress { get; private set; }
        public string TargetName { get; private set; } = "";
        public Vector3 SpawnPoint { get; private set; }
        public bool HasBedSpawn { get; private set; }
        public Vector3Int BedSpawn { get; private set; }
        Vector3 defaultSpawn;
        public event System.Action<string> NotificationRaised;
        public event System.Action SaveRequested;
        public event System.Action<PlayerAction> ActionPerformed;
        public event System.Action<float, float> HealthChanged;
        public Vector3Int TargetBlock { get; private set; }
        public bool HasBlockTarget { get; private set; }
        public float PlanarSpeed { get; private set; }
        CharacterController controller;
        CapsuleCollider sittingHitbox;
        StunState stun;
        internal bool Stunned => stun.Active;
        float pitch,
            verticalSpeed,
            miningTime,
            attackTimer;
        float stepDistance;
        Vector3 hitPush;
        float hitControlUntil;
        ItemDefinition eatingItem;
        float eatingElapsed;
        public bool IsEating => eatingItem != null;
        public float FoodProgress =>
            IsEating ? Mathf.Clamp01(eatingElapsed / eatingItem.eatSeconds) : 0;
        public int FoodBites { get; private set; }
        Vector3Int miningTarget = new Vector3Int(int.MinValue, 0, 0);
        LineRenderer outline;
        Material outlineMaterial;
        public ItemDefinition HeldItem
        {
            get
            {
                var s = Inventory.Slots[SelectedSlot];
                return !s.Empty && World.Content.Items.TryGetValue(s.item, out var i) ? i : null;
            }
        }
        public ArmorEquipment Armor { get; private set; }

        public void Initialize(VoxelWorld world, Inventory inventory, Vector3 spawn, SaveData save)
        {
            game = GetComponentInParent<EasyCraftGame>();
            Preferences = new LocalGameSettings();
            if (game && game.Online)
                session = game.GetComponent<FusionSession>();
            World = world;
            Inventory = inventory;
            Armor = new ArmorEquipment(world.Content, save?.armor, save?.talismans);
            SpawnPoint = defaultSpawn = spawn;
            InitializeTrade(save?.tradePayment);
            HasBedSpawn = save != null && save.hasBedSpawn;
            BedSpawn = save != null ? save.bedSpawn : default;
            if (HasBedSpawn && FurnitureRules.BedSpawn(world, BedSpawn, out var bedPoint))
                SpawnPoint = bedPoint;
            gameObject.layer = 31;
            // A nominal two-block player with contact clearance fits beneath a roof at y + 2.
            controller = GetComponent<CharacterController>();
            ConfigureCollider(controller);
            controller.enabled = false;
            transform.position = spawn;
            Health = world.Content.Settings.playerHealth;
            if (save != null && save.air >= 0 && save.air <= MaxAir)
                Air = save.air;
            if (save != null)
                burning.Restore(save.burnSeconds);
            pitch = 12;
            if (save != null)
            {
                transform.position = save.playerPosition;
                transform.rotation = Quaternion.Euler(0, save.yaw, 0);
                pitch = Mathf.Clamp(save.pitch, -89, 89);
                Health = Mathf.Clamp(save.health, 1, world.Content.Settings.playerHealth);
                SelectedSlot = Mathf.Clamp(save.selectedSlot, 0, 8);
            }
            controller.enabled = true;
            sittingHitbox = gameObject.AddComponent<CapsuleCollider>();
            sittingHitbox.isTrigger = true;
            sittingHitbox.radius = controller.radius;
            sittingHitbox.height = SittingHitboxHeight;
            sittingHitbox.center = Vector3.up * (SittingHitboxHeight * .5f);
            sittingHitbox.enabled = false;
            var cameraObject = new GameObject("Player Camera");
            cameraObject.transform.SetParent(transform, false);
            cameraObject.transform.localPosition = new Vector3(0, EyeHeight, 0);
            View = cameraObject.AddComponent<Camera>();
            View.tag = "MainCamera";
            View.nearClipPlane = .05f;
            View.farClipPlane = 350;
            View.fieldOfView = 75;
            View.clearFlags = CameraClearFlags.SolidColor;
            View.backgroundColor = new Color(.54f, .74f, .86f);
            cameraObject.AddComponent<AudioListener>();
            var lineObject = new GameObject("Block Selection");
            lineObject.transform.SetParent(world.transform);
            outline = lineObject.AddComponent<LineRenderer>();
            outline.useWorldSpace = true;
            outline.widthMultiplier = .018f;
            outlineMaterial = new Material(Resources.Load<Shader>("Selection"));
            outlineMaterial.color = new Color(1, .85f, .35f);
            outline.sharedMaterial = outlineMaterial;
            outline.positionCount = 16;
            outline.enabled = false;
            SetMenu(false);
            ResetFallDistance();
        }

        public float Pitch => pitch;

        internal void TogglePerspective()
        {
            if (!MenuOpen)
                ThirdPerson?.Toggle();
        }

        public void Notify(string message) => NotificationRaised?.Invoke(GameText.Get(message));

        internal void ShakeGround(float strength) => ThirdPerson?.ShakeGround(strength);

        public void Select(int slot)
        {
            int next = Mathf.Clamp(slot, 0, 8);
            if (next == SelectedSlot)
                return;
            CancelEating();
            SelectedSlot = next;
            miningTime = 0;
            MiningProgress = 0;
            Emit(PlayerActionType.Equip, transform.position);
        }

        void Emit(
            PlayerActionType type,
            Vector3 position,
            string block = null,
            string item = null
        ) => ActionPerformed?.Invoke(new PlayerAction(type, position, block, item));

        public void SetMenu(bool open)
        {
            if (!open)
            {
                ShopOpen = false;
                AdminMenuOpen = false;
                SettingsOpen = false;
                CloseTrade();
            }
            bool changed = MenuOpen != open;
            MenuOpen = open;
            Cursor.lockState =
                open || PlayerInput.Mobile ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = open || PlayerInput.Mobile;
            if (changed && PlayerInput.Mobile)
                MobileInput.Clear();
            if (open)
            {
                CancelEating();
                miningTime = 0;
                MiningProgress = 0;
            }
            if (changed)
                Emit(
                    open ? PlayerActionType.MenuOpen : PlayerActionType.MenuClose,
                    transform.position
                );
        }

        public bool SetAdminMenu(bool open)
        {
            if (open && !CanUseAdmin)
                return false;
            if (open)
            {
                game.Storage?.Close();
                CloseTrade();
                SettingsOpen = false;
            }
            if (open)
                ShopOpen = false;
            AdminMenuOpen = open;
            SetMenu(open);
            return true;
        }

        public void SetSettingsMenu(bool open)
        {
            if (open)
            {
                game.Storage?.Close();
                CloseTrade();
                AdminMenuOpen = false;
            }
            if (open)
                ShopOpen = false;
            SettingsOpen = open;
            SetMenu(open);
        }

        public bool SetNoclip(bool enabled)
        {
            if (enabled && !CanUseAdmin)
                return false;
            if (enabled == Noclip)
                return true;
            if (enabled && IsSeated)
                StandUp();
            if (enabled && IsRiding)
                Dismount();
            Noclip = enabled;
            ResetFallDistance();
            verticalSpeed = 0;
            hitPush = Vector3.zero;
            hitControlUntil = 0;
            stepDistance = 0;
            if (enabled)
                preflightPosition = transform.position;
            else if (!CanExitFlight(transform.position))
                transform.position =
                    CanExitFlight(preflightPosition) ? preflightPosition
                    : CanExitFlight(SpawnPoint) ? SpawnPoint
                    : World.FindSpawn();
            controller.enabled = !enabled;
            return true;
        }

        bool CanExitFlight(Vector3 position) =>
            World.IsLoaded(position)
            && (
                position.y >= World.Content.Settings.worldHeight + .5f
                || FurnitureRules.FitsPlayer(World, position)
            );

        public bool SetInstantBreak(bool enabled)
        {
            if (enabled && !CanUseAdmin)
                return false;
            InstantBreak = enabled;
            miningTime = MiningProgress = 0;
            return true;
        }

        internal bool TeleportToStructure(bool camp)
        {
            if (
                !AdminMenuOpen
                || !CanUseAdmin
                || !World.TryStructureArrival(
                    transform.position,
                    camp,
                    out var destination,
                    out var facing
                )
            )
                return false;

            TeleportAdmin(destination, Quaternion.LookRotation(new Vector3(facing.x, 0, facing.y)));
            return true;
        }

        internal bool TeleportToBiome(string biomeId)
        {
            if (
                !AdminMenuOpen
                || !CanUseAdmin
                || !World.TryBiomeArrival(transform.position, biomeId, out var destination)
            )
                return false;

            TeleportAdmin(destination, transform.rotation);
            return true;
        }

        internal void TeleportToDragon()
        {
            if (!World.Content.Dragon.generateDungeon)
                return;
            if (!AdminMenuOpen || !CanUseAdmin)
                return;
            var home = World.ChunkAt(World.Generator.DragonHome);
            for (int z = -1; z <= 1; z++)
            for (int x = -1; x <= 1; x++)
                World.EnsureChunk(home + new Vector2Int(x, z));
            TeleportAdmin(World.Generator.DragonEntrance, Quaternion.identity);
            game.Spawner?.UpdateDragon(transform.position);
        }

        void TeleportAdmin(Vector3 destination, Quaternion rotation)
        {
            var center = World.ChunkAt(destination);
            for (int z = -1; z <= 1; z++)
            for (int x = -1; x <= 1; x++)
                World.EnsureChunk(center + new Vector2Int(x, z));
            if (IsSeated)
                StandUp();
            if (IsRiding)
                Dismount();
            controller.enabled = false;
            transform.SetPositionAndRotation(destination, rotation);
            ResetFallDistance();
            controller.enabled = !Noclip;
            if (Noclip)
                preflightPosition = destination;
            verticalSpeed = 0;
            hitPush = Vector3.zero;
            hitControlUntil = stepDistance = 0;
            pitch = 0;
            if (Orbiting)
                ThirdPerson.Rotate(transform.eulerAngles.y - ThirdPerson.Yaw);
            ThirdPerson?.ApplyCamera();
            SetAdminMenu(false);
        }

        internal bool CanTradeWith(MobActor merchant)
        {
            if (
                !World.Content.MerchantEnabled
                || !merchant
                || merchant.MerchantLeaving
                || merchant.Health <= 0
                || !merchant.Definition.IsMerchant
                || !World.IsLoaded(merchant.transform.position)
            )
                return false;
            float reach = World.Content.Settings.reach + 1;
            return (merchant.transform.position - transform.position).sqrMagnitude <= reach * reach;
        }

        public bool GrantItem(string id, int count) =>
            CanUseAdmin
            && !string.IsNullOrEmpty(id)
            && World.Content.Items.TryGetValue(id, out var item)
            && count > 0
            && count <= item.maxStack
            && Inventory.Add(id, count);

        public bool RestoreHealth()
        {
            if (!CanUseAdmin)
                return false;
            Heal(World.Content.Settings.playerHealth);
            return true;
        }

        public bool Heal(float amount)
        {
            float before = Health;
            if (!(amount > 0) || Health >= World.Content.Settings.playerHealth)
                return false;
            Health = Mathf.Min(Health + amount, World.Content.Settings.playerHealth);
            HealthChanged?.Invoke(before, Health);
            return true;
        }

        void CancelEating()
        {
            eatingItem = null;
            eatingElapsed = 0;
            FoodBites = 0;
        }

        bool AdvanceEating(float dt, bool hold)
        {
            if (!IsEating)
                return false;
            var item = eatingItem;
            if (!hold || HeldItem != item || Health >= World.Content.Settings.playerHealth)
            {
                CancelEating();
                return false;
            }
            eatingElapsed += dt;
            if (eatingElapsed >= item.eatSeconds)
            {
                CancelEating();
                float healing = item.healToFull ? World.Content.Settings.playerHealth : item.heal;
                if (Inventory.RemoveAt(SelectedSlot) && Heal(healing))
                    Emit(PlayerActionType.Eat, transform.position, item: item.id);
            }
            else
            {
                int bites = Mathf.Clamp(
                    Mathf.FloorToInt(FoodProgress * (FoodBiteCount + 1)),
                    0,
                    FoodBiteCount
                );
                if (bites > FoodBites)
                {
                    FoodBites = bites;
                    Emit(PlayerActionType.FoodBite, transform.position, item: item.id);
                }
            }
            miningTime = MiningProgress = 0;
            TargetName = "";
            HasBlockTarget = false;
            outline.enabled = false;
            return true;
        }

        internal void SetWorldTime(float phase)
        {
            if (AdminMenuOpen && CanUseAdmin && game.Sky)
                game.Sky.SetPhase(phase);
        }

        internal bool SitAt(Vector3Int cell)
        {
            var block = World.Content.Block(World.Sample(cell));
            if (SittingPose || Noclip || !block.IsSeat)
                return false;
            CancelEating();
            beforeSeat = transform.position;
            SeatCell = cell;
            IsSeated = true;
            ResetFallDistance();
            controller.enabled = false;
            sittingHitbox.enabled = true;
            miningTime = MiningProgress = 0;
            verticalSpeed = 0;
            transform.position = DecorRules.SeatPosition(cell);
            transform.rotation = Quaternion.Euler(0, block.facing * 90, 0);
            return true;
        }

        internal void StandUp(bool release = true)
        {
            if (!IsSeated)
                return;
            IsSeated = false;
            ResetFallDistance();
            sittingHitbox.enabled = false;
            if (release && session)
                session.ReleaseSeat();
            var front = transform.position + transform.forward;
            transform.position =
                CanExitFlight(front) ? front
                : CanExitFlight(beforeSeat) ? beforeSeat
                : World.FindSpawn();
            verticalSpeed = 0;
            controller.enabled = !Noclip;
        }

        void Update()
        {
            TickTalismans(Time.deltaTime);
            if (TradingMerchant is not null && !CanTradeWith(TradingMerchant))
                SetMenu(false);
            if (TradingMerchant is null && tradeReturnPending && tradeInventoryChanged)
                ReturnTradePayment();
            if (
                IsRiding
                && (
                    !ridingHorse
                    || ridingHorse.Health <= 0
                    || game.Online && (!session || !session.Connected)
                )
            )
                Dismount();
            if (
                IsSeated
                && (
                    !World.Content.Block(World.Sample(SeatCell)).IsSeat
                    || game.Online && (!session || !session.Connected)
                )
            )
                StandUp();
            if ((AdminMenuOpen || Noclip || InstantBreak) && !CanUseAdmin)
            {
                if (AdminMenuOpen)
                    SetAdminMenu(false);
                SetNoclip(false);
                SetInstantBreak(false);
            }
            if (Stunned)
            {
                StopGrapple();
                PlanarSpeed = 0;
                if (IsRiding)
                    UpdateRiding(false);
                else if (!IsSeated && !Noclip && World.IsLoaded(transform.position))
                    MovePhysical(Vector3.zero, false, Time.deltaTime);
                ThirdPerson?.ApplyCamera();
                return;
            }
            bool typing = false;
            if (MenuOpen && UnityEngine.EventSystems.EventSystem.current)
            {
                var selected = UnityEngine
                    .EventSystems
                    .EventSystem
                    .current
                    .currentSelectedGameObject;
                typing =
                    selected
                    && selected.TryGetComponent<TMPro.TMP_InputField>(out var input)
                    && input.isFocused;
            }
            if (!typing && PlayerInput.Press(Key.P))
                SetSettingsMenu(!SettingsOpen);
            else if (SettingsOpen)
            {
                if (PlayerInput.Press(Key.Escape))
                    SetSettingsMenu(false);
            }
            else if (PlayerInput.Press(Key.F4))
            {
                if (!SetAdminMenu(!AdminMenuOpen))
                    Notify(GameText.Get("Админ-панель доступна ведущему комнаты"));
            }
            else if (AdminMenuOpen)
            {
                if (PlayerInput.Press(Key.Escape))
                    SetAdminMenu(false);
            }
            else if (!typing && PlayerInput.Press(Key.E) || PlayerInput.Press(Key.Escape))
                SetMenu(!MenuOpen);
            if (PlayerInput.Press(Key.F5))
                SaveRequested?.Invoke();
            if (!typing && PlayerInput.Press(Key.H))
                CallPersonalHorse();
            PlanarSpeed = 0;
            if (MenuOpen || !PlayerInput.Mobile && Cursor.lockState != CursorLockMode.Locked)
            {
                StopGrapple();
                CancelEating();
                if (IsRiding)
                {
                    UpdateRiding(false);
                    return;
                }
                if (
                    !Noclip
                    && !IsSeated
                    && hitPush.sqrMagnitude > 0
                    && World.IsLoaded(transform.position)
                )
                    MovePhysical(Vector3.zero, false, Time.deltaTime);
                outline.enabled = false;
                HasBlockTarget = false;
                ThirdPerson?.ApplyCamera();
                return;
            }
            if (game.Fishing && game.Fishing.Minigame)
            {
                if (World.IsLoaded(transform.position) && !IsSeated && !IsRiding && !Noclip)
                    MovePhysical(Vector3.zero, false, Time.deltaTime);
                ThirdPerson?.ApplyCamera();
                return;
            }
            if (ThirdPerson && PlayerInput.Press(Key.F6))
                ThirdPerson.Toggle();
            for (int i = 0; i < 9; i++)
                if (PlayerInput.Press((Key)((int)Key.Digit1 + i)))
                    Select(i);
            if (PlayerInput.Scroll != 0)
                Select((SelectedSlot + (PlayerInput.Scroll > 0 ? 8 : 1)) % 9);
            var s = World.Content.Settings;
            Vector2 look = PlayerInput.Look * (s.mouseSensitivity * Preferences.CameraSensitivity);
            ApplyLook(look);
            if (IsRiding)
            {
                StopGrapple();
                ResetAirTalismans();
                UpdateRiding(true);
                ThirdPerson?.ApplyCamera();
                if (IsRiding)
                    Interact();
                return;
            }
            if (IsSeated)
            {
                StopGrapple();
                ResetAirTalismans();
                if (PlayerInput.Press(Key.Space) || PlayerInput.LeaveSeat)
                    StandUp();
                ThirdPerson?.ApplyCamera();
                if (IsSeated)
                    Interact();
                return;
            }
            var direction = MovementDirection(PlayerInput.Move);
            if (Orbiting && direction.sqrMagnitude > 0 && Time.time >= attackTimer)
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation,
                    Quaternion.LookRotation(direction),
                    900 * Time.deltaTime
                );
            if (Noclip)
            {
                StopGrapple();
                ResetAirTalismans();
                float lift =
                    (PlayerInput.Held(Key.Space) ? 1 : 0)
                    - (PlayerInput.Held(Key.LeftCtrl) ? 1 : 0);
                float speed = PlayerInput.Held(Key.LeftShift) ? 16 : 8;
                var next = WorldBounds.Clamp(
                    transform.position
                        + Vector3.ClampMagnitude(direction + Vector3.up * lift, 1)
                            * speed
                            * Time.deltaTime
                );
                next.y = Mathf.Clamp(next.y, 1, World.Content.Settings.worldHeight + 40);
                transform.position = next;
            }
            else if (MoveGrapple(Time.deltaTime))
            {
                ThirdPerson?.ApplyCamera();
                return;
            }
            else if (
                World.IsLoaded(transform.position)
                && (
                    hitPush.sqrMagnitude > 0
                    || World.IsLoaded(
                        WorldBounds.Clamp(
                            transform.position + (Orbiting ? direction : transform.forward) * 2
                        )
                    )
                )
            )
            {
                float speed = PlayerInput.Held(Key.LeftShift) ? s.sprintSpeed : s.walkSpeed;
                MovePhysical(direction * speed, true, Time.deltaTime);
            }
            if (transform.position.y < -15)
                Damage(s.playerHealth, bypassArmor: true, ignoreTalismans: true);
            ThirdPerson?.ApplyCamera();
            if (!AdvanceEating(Time.deltaTime, PlayerInput.UseHeld && !PlayerInput.Mine))
                Interact();
        }

        void MovePhysical(Vector3 motion, bool useInput, float dt)
        {
            var settings = World.Content.Settings;
            // Stay in swim mode until the feet clear the water surface.
            bool swimming =
                FluidService.ContainsWater(
                    World,
                    transform.position + Vector3.up * .10f,
                    out var waterCell,
                    out var waterSurface
                )
                || FluidService.ContainsLava(
                    World,
                    transform.position + Vector3.up * .10f,
                    out waterCell,
                    out waterSurface
                );
            bool stunned = Time.time < hitControlUntil;
            bool climbing =
                useInput
                && !stunned
                && (
                    DecorRules.OnLadder(World, transform.position + Vector3.up * .025f)
                    || DecorRules.OnLadder(World, transform.position + Vector3.up * 1.15f)
                );
            bool grounded = !swimming && !climbing && controller.isGrounded;
            if (grounded || swimming || climbing)
                ResetAirTalismans();
            if (grounded && verticalSpeed < 0)
                verticalSpeed = -2;
            if (!swimming || climbing)
                shoreJump = false;
            if (climbing)
            {
                bool up = PlayerInput.Held(Key.W) || PlayerInput.Held(Key.Space);
                bool down = PlayerInput.Held(Key.S) || PlayerInput.Held(Key.LeftCtrl);
                verticalSpeed =
                    up ? 3.1f
                    : down ? -2.6f
                    : 0;
                if (down)
                    motion *= .18f;
            }
            else if (swimming)
            {
                Swim(ref motion, waterCell, waterSurface, useInput, stunned, dt);
            }
            else
            {
                if (useInput && !stunned && grounded && PlayerInput.Press(Key.Space))
                {
                    verticalSpeed = Mathf.Sqrt(2 * settings.gravity * settings.jumpHeight);
                    Emit(PlayerActionType.Jump, transform.position);
                }
                if (
                    grounded
                    || !ApplyAirTalismans(
                        PlayerInput.Press(Key.Space),
                        useInput && !stunned,
                        motion,
                        dt
                    )
                )
                {
                    float gravity = verticalSpeed > 0 ? settings.gravity : settings.gravity * 1.35f;
                    verticalSpeed = Mathf.Max(-32, verticalSpeed - gravity * dt);
                }
            }
            if (stunned)
                motion *= .22f;
            motion += hitPush * (swimming ? .5f : 1);
            hitPush *= Mathf.Exp(-9 * dt);
            if (hitPush.sqrMagnitude < .018f)
                hitPush = Vector3.zero;
            Vector3 previous = transform.position;
            bool safeSlide =
                wallSlideContact && HasTalisman(TalismanRules.Claws) && verticalSpeed >= -4.5f;
            wallSlideContact = false;
            var contacts = controller.Move((motion + Vector3.up * verticalSpeed) * dt);
            if ((contacts & CollisionFlags.Above) != 0 && verticalSpeed > 0)
                verticalSpeed = 0;
            bool landed = !swimming && !climbing && (contacts & CollisionFlags.Below) != 0;
            if (landed)
                wallSlideContact = false;
            if (!WorldBounds.Fits(transform.position))
            {
                controller.enabled = false;
                transform.position = WorldBounds.Clamp(transform.position);
                controller.enabled = true;
            }
            Vector3 traveled = transform.position - previous;
            traveled.y = 0;
            PlanarSpeed = traveled.magnitude / Mathf.Max(.0001f, dt);
            if (useInput && !stunned && landed)
            {
                stepDistance += traveled.magnitude;
                if (stepDistance > 1.65f)
                {
                    stepDistance = 0;
                    var ground = World.Content.Block(
                        World.Sample(Vector3Int.FloorToInt(transform.position - Vector3.up * .1f))
                    );
                    Emit(PlayerActionType.Step, transform.position, ground.id);
                }
            }
            ResolveFall(previous, landed, swimming || climbing || safeSlide);
        }

        void ApplyLook(Vector2 look)
        {
            pitch = Mathf.Clamp(pitch - look.y, -89, 89);
            if (Orbiting)
                ThirdPerson.Rotate(look.x);
            else
            {
                transform.Rotate(0, look.x, 0);
                View.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
            }
        }

        Vector3 MovementDirection(Vector2 input)
        {
            var heading = Orbiting ? Quaternion.Euler(0, ThirdPerson.Yaw, 0) : transform.rotation;
            return heading * new Vector3(input.x, 0, input.y);
        }

        void StartSwing(Vector3 target)
        {
            if (Orbiting)
            {
                var direction = target - transform.position;
                direction.y = 0;
                if (direction.sqrMagnitude > .0001f)
                    transform.rotation = Quaternion.LookRotation(direction);
            }
            attackTimer =
                Time.time
                + (
                    HeldItem != null && HeldItem.attackSeconds > 0
                        ? HeldItem.attackSeconds
                        : World.Content.Animations.swing.duration
                );
            Emit(PlayerActionType.Swing, transform.position);
        }

        float nextBowShot;
        readonly RaycastHit[] ridingAimHits = new RaycastHit[24];

        bool RaycastAim(
            Ray ray,
            float distance,
            int mask,
            QueryTriggerInteraction triggers,
            out RaycastHit hit
        )
        {
            if (!IsRiding)
                return Physics.Raycast(ray, out hit, distance, mask, triggers);
            int count = Physics.RaycastNonAlloc(ray, ridingAimHits, distance, mask, triggers);
            hit = default;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var candidate = ridingAimHits[i];
                if (
                    candidate.distance >= nearest
                    || candidate.collider.GetComponentInParent<MobActor>() == ridingHorse
                )
                    continue;
                hit = candidate;
                nearest = candidate.distance;
            }
            return hit.collider != null;
        }

        void Interact()
        {
            MiningProgress = 0;
            TargetName = "";
            outline.enabled = false;
            HasBlockTarget = false;
            outlineMaterial.color = new Color(1, .85f, .35f);
            bool strike = PlayerInput.Attack && Time.time >= attackTimer;
            var ray = Orbiting
                ? ThirdPerson.AimRay
                : View.ViewportPointToRay(new Vector3(.5f, .5f));
            if (PlayerInput.Mobile && MobileInput.Aim && !PlayerInput.Use)
            {
                ray = View.ScreenPointToRay(MobileInput.AimPoint);
                if (Orbiting)
                {
                    float advance = Mathf.Max(
                        0,
                        Vector3.Dot(
                            transform.position + Vector3.up * EyeHeight - ray.origin,
                            ray.direction
                        )
                    );
                    ray = new Ray(ray.GetPoint(advance), ray.direction);
                }
            }
            if (PlayerInput.Use && HeldItem?.id == "fishing_rod")
            {
                game.Fishing.Cast(ray);
                return;
            }
            if (
                PlayerInput.Use
                && HeldItem?.id == "fishing_net"
                && FluidService.Raycast(World, ray, World.Content.Settings.reach, out var netWater)
            )
            {
                game.Fishing.PlaceNet(netWater);
                return;
            }
            if (PlayerInput.Use && HeldItem?.grappleHook == true)
            {
                CastGrapple(ray);
                return;
            }
            float reach = World.Content.Settings.reach;
            if (!Orbiting && !SittingPose)
                reach += Vector3.Distance(
                    View.transform.position,
                    transform.position + Vector3.up * EyeHeight
                );
            bool physicsHit = RaycastAim(
                ray,
                reach,
                ~(1 << 31),
                QueryTriggerInteraction.Ignore,
                out var hit
            );
            float targetDistance = physicsHit ? hit.distance : reach;
            Collider targetCollider = hit.collider;
            if (
                RaycastAim(
                    ray,
                    targetDistance,
                    AnimalModel.HitboxMask,
                    QueryTriggerInteraction.Collide,
                    out var hitbox
                )
            )
            {
                targetDistance = hitbox.distance;
                targetCollider = hitbox.collider;
            }
            bool grassHit = World.RaycastVegetation(
                ray,
                targetDistance,
                out var grassPosition,
                out var grassNormal
            );
            if (
                !PlayerInput.Mine
                && !grassHit
                && !Noclip
                && !IsRiding
                && !IsSeated
                && controller.isGrounded
                && (!targetCollider || targetCollider.GetComponent<VoxelChunk>())
                && HeldItem?.heal <= 0
                && !string.IsNullOrEmpty(HeldItem?.placeBlock)
            )
            {
                var heldBlock = World.Content.Blocks[HeldItem.placeBlock];
                if (
                    heldBlock.solid
                    && !heldBlock.partial
                    && !heldBlock.IsDecor
                    && !heldBlock.vegetation
                    && BridgePlacement.TryTarget(
                        World,
                        transform.position,
                        ray,
                        reach,
                        physicsHit ? hit.distance : float.PositiveInfinity,
                        out var bridgeCell,
                        out var bridgeFace
                    )
                    && !PlacementBlocked(World, bridgeCell, heldBlock, .02f)
                )
                {
                    miningTime = 0;
                    ShowOutline(bridgeCell);
                    outlineMaterial.color = new Color(.18f, .65f, 1);
                    if (PlayerInput.Use)
                        UseOnFace(bridgeCell, bridgeFace);
                    return;
                }
            }
            var mob = targetCollider ? targetCollider.GetComponentInParent<MobActor>() : null;
            if (
                mob
                && mob.Definition.IsMerchant
                && PlayerInput.Use
                && (!grassHit || World.Content.Block(World.Sample(grassPosition)).cropStage < 0)
                && OpenTrade(mob)
            )
                return;
            if (
                mob
                && mob.Definition.IsMount
                && mob.Health > 0
                && PlayerInput.Use
                && !Noclip
                && (!grassHit || World.Content.Block(World.Sample(grassPosition)).cropStage < 0)
            )
            {
                if (game.Online)
                    session.RequestMount(mob);
                else if (mob.TryMount(transform.position))
                {
                    if (!StartRiding(mob))
                        mob.ReleaseRider();
                }
                else
                    Notify(GameText.Get("Не удалось сесть на лошадь"));
                return;
            }
            if (PlayerInput.Use && HeldItem?.id == "bow")
            {
                FireBow(ray.direction);
                return;
            }
            if (
                PlayerInput.Use
                && HeldItem?.id == FarmingService.EmptyCan
                && FluidService.Raycast(World, ray, targetDistance, out var fillCell)
            )
            {
                UseWateringCan(fillCell);
                return;
            }
            if (
                PlayerInput.Use
                && HeldItem?.id == "bucket"
                && FluidService.Raycast(
                    World,
                    ray,
                    physicsHit ? hit.distance : reach,
                    out var liquidCell
                )
            )
            {
                if (strike)
                    StartSwing((Vector3)liquidCell + Vector3.one * .5f);
                UseBucket(liquidCell);
                return;
            }
            if (mob && PlayerInput.Use && HeldItem?.id == "bucket" && mob.Definition.milkable)
            {
                if (game.Online)
                    session.RequestMilk(mob.NetworkId);
                else if (mob.TryMilk(transform.position))
                    Inventory.ExchangeAt(SelectedSlot, "bucket", "milk_bucket");
                else
                    Notify(GameText.Get("У коровы пока нет молока"));
                return;
            }
            var peer =
                !mob && session && targetCollider
                    ? targetCollider.GetComponentInParent<ExplorerAvatar>()
                    : null;
            bool playerTarget = peer && peer.Peer != default;
            bool strikeThroughGrass =
                (mob || playerTarget)
                && strike
                && grassHit
                && World.Content.Block(World.Sample(grassPosition)).cropStage < 0;
            Vector3 aim =
                grassHit && !strikeThroughGrass
                    ? (Vector3)grassPosition + Vector3.one * .5f
                    : ray.GetPoint(targetDistance);
            if (strike)
                StartSwing(aim);
            if (!targetCollider && !grassHit)
            {
                miningTime = 0;
                if (PlayerInput.Use && HeldItem != null && HeldItem.heal > 0)
                    Use(Vector3Int.zero);
                return;
            }
            if (mob && (!grassHit || strikeThroughGrass))
            {
                TargetName = GameText.Get(mob.Definition.displayName);
                if (PlayerInput.Use && HeldItem != null && HeldItem.heal > 0)
                    Use(Vector3Int.zero);
                if (strike)
                    mob.HitWith(HeldItem, transform.position);
                miningTime = 0;
                return;
            }
            if (playerTarget && (!grassHit || strikeThroughGrass))
            {
                TargetName = peer.PeerName;
                if (PlayerInput.Use && HeldItem?.heal > 0)
                    Use(Vector3Int.zero);
                if (strike)
                    session.RequestPlayerHit(peer.Peer);
                miningTime = 0;
                return;
            }
            var chunk = physicsHit ? hit.collider.GetComponent<VoxelChunk>() : null;
            if (!grassHit && !chunk)
            {
                miningTime = 0;
                return;
            }
            Vector3Int target = grassHit ? grassPosition : chunk.HitCell(hit);
            var block = World.Content.Block(World.Sample(target));
            TargetName = GameText.Get(block.displayName);
            HasBlockTarget = true;
            TargetBlock = target;
            ShowOutline(target);
            if (PlayerInput.Use && block.IsSeat && !Noclip)
            {
                if (game.Online)
                    session.RequestSeat(target);
                else if (DecorRules.FindSeat(World, target, transform.position, null, out var seat))
                    SitAt(seat);
                else
                    Notify(GameText.Get("Нет свободного места"));
                return;
            }
            if (PlayerInput.Use && block.furniture == "bed")
            {
                SetBedSpawn(target);
                return;
            }
            if (PlayerInput.Use && block.furniture == "door")
            {
                var g = GetComponentInParent<EasyCraftGame>();
                if (g.Online)
                    g.GetComponent<FusionSession>().RequestDoor(target);
                else if (!FurnitureRules.Toggle(World, target))
                    Notify(GameText.Get("Нельзя закрыть дверь: проход занят"));
                return;
            }
            if (PlayerInput.Use && block.storageSlots > 0)
            {
                GetComponentInParent<EasyCraftGame>().Storage.Open(target);
                return;
            }
            if (PlayerInput.Mine)
            {
                if (!strike && Time.time >= attackTimer)
                {
                    strike = true;
                    StartSwing(aim);
                }
                if (strike && block.hardness >= 0)
                    Emit(PlayerActionType.DigHit, target, block.id);
                if (InstantBreak && block.hardness >= 0)
                {
                    if (strike)
                        CompleteMining(target);
                    return;
                }
                if (target != miningTarget)
                {
                    miningTime = 0;
                    miningTarget = target;
                }
                float power = block.MiningSpeed(HeldItem);
                bool canMine = power > 0;
                if (canMine)
                {
                    miningTime += Time.deltaTime * power;
                    MiningProgress = Mathf.Clamp01(miningTime / Mathf.Max(.05f, block.hardness));
                    if (MiningProgress >= 1)
                    {
                        CompleteMining(target);
                        miningTime = 0;
                        MiningProgress = 0;
                    }
                }
                else
                    miningTime = 0;
            }
            else
                miningTime = 0;
            if (PlayerInput.Use)
            {
                var face =
                    block.vegetation || block.aquatic
                        ? Vector3Int.zero
                        : Vector3Int.RoundToInt(hit.normal);
                UseOnFace(target + face, face);
            }
        }

        void FireBow(Vector3 direction)
        {
            if (Time.time < nextBowShot)
                return;
            nextBowShot = Time.time + ArrowService.ShotInterval;
            int ammo = System.Array.FindIndex(Inventory.Slots, stack =>
                stack.item == "arrow" && stack.count > 0
            );
            if (ammo < 0)
                return;
            if (game.Online)
            {
                if (!session.RequestBow(direction, ammo))
                    return;
            }
            else
            {
                if (!game.Arrows.FirePlayer(transform.position + Vector3.up * 1.49f, direction))
                    return;
                Inventory.RemoveAt(ammo);
            }
            StartSwing(transform.position + direction * 6);
        }

        void Use(Vector3Int position) => UseOnFace(position, Vector3Int.zero);

        void UseOnFace(Vector3Int position, Vector3Int face)
        {
            var item = HeldItem;
            if (item == null)
                return;
            if (FluidService.FilledBucket(item.id))
            {
                UseBucket(position);
                return;
            }
            if (item.id == FarmingService.FilledCan)
            {
                UseWateringCan(position);
                return;
            }
            if (item.heal > 0)
            {
                if (!IsEating && Health < World.Content.Settings.playerHealth)
                    eatingItem = item;
                return;
            }
            if (string.IsNullOrEmpty(item.placeBlock))
                return;
            var definition = World.Content.Blocks[item.placeBlock];
            if (item.id == "fishing_net")
            {
                game.Fishing.PlaceNet(position + Vector3Int.down);
                return;
            }
            if (definition.cropStage == 0)
            {
                if (game.Online)
                    session.RequestPlace(position, item.id);
                else if (FarmingService.Plant(World, position, definition))
                {
                    Inventory.RemoveAt(SelectedSlot);
                    Emit(PlayerActionType.Place, position, item.placeBlock);
                }
                else
                    Notify(GameText.Get("Семена нужно сажать на землю или дёрн"));
                return;
            }
            var old = World.Content.Block(World.Sample(position));
            if (old.solid || old.opaque)
                return;
            if (definition.IsEgg)
            {
                if (game.Online)
                    session.RequestPlace(position, item.id);
                else if (EggIncubation.Place(World, position))
                {
                    Inventory.RemoveAt(SelectedSlot);
                    Emit(PlayerActionType.Place, position, item.placeBlock);
                }
                else
                    Notify(GameText.Get("Яйцу нужна ровная опора и свободное место"));
                return;
            }
            if (definition.IsDecor)
            {
                if (game.Online)
                    session.RequestPlace(position, item.id, face);
                else if (
                    DecorRules.Place(
                        World,
                        position,
                        definition,
                        transform.eulerAngles.y,
                        face: face
                    )
                )
                {
                    Inventory.RemoveAt(SelectedSlot);
                    Emit(PlayerActionType.Place, position, item.placeBlock);
                }
                else
                    Notify(
                        definition.IsLadder
                            ? GameText.Get("Лестнице нужна стена")
                            : GameText.Get("Для декора нужны свободное место и ровная опора")
                    );
                return;
            }
            if (!string.IsNullOrEmpty(definition.furniture))
            {
                var g = GetComponentInParent<EasyCraftGame>();
                if (g.Online)
                {
                    g.GetComponent<FusionSession>().RequestPlace(position, item.id);
                    return;
                }
                if (
                    FurnitureRules.Place(
                        World,
                        position,
                        definition.furniture,
                        transform.eulerAngles.y
                    )
                )
                {
                    Inventory.RemoveAt(SelectedSlot);
                    Emit(PlayerActionType.Place, position, item.placeBlock);
                }
                else
                    Notify(GameText.Get("Нужны свободное место и опора"));
                return;
            }
            if (PlacementBlocked(World, position, definition, .02f))
                return;
            if (game.Online)
            {
                game.GetComponent<FusionSession>().RequestPlace(position, item.id);
                return;
            }
            string blockId = definition.furnace
                ? FurnaceBlock.PlacementId(position, transform.position, transform.eulerAngles.y)
                : item.placeBlock;
            if (World.SetBlock(position, blockId))
            {
                Inventory.RemoveAt(SelectedSlot);
                Emit(PlayerActionType.Place, position, blockId);
            }
        }

        internal static bool PlacementBlocked(
            VoxelWorld world,
            Vector3Int cell,
            BlockDefinition definition,
            float inset
        )
        {
            float height = FenceShape.PlacementHeight(world, cell, definition);
            var half = new Vector3(.5f, height * .5f, .5f);
            var center = (Vector3)cell + half;
            var extents = half - Vector3.one * inset;
            if (
                !definition.IsFence
                || !FenceShape.Joins(world, cell + Vector3Int.down, definition)
                || !world.TryGetChunk(world.ChunkAt(cell), out var chunk)
            )
                return Physics.CheckBox(
                    center,
                    extents,
                    Quaternion.identity,
                    ~0,
                    QueryTriggerInteraction.Ignore
                );

            // The previous tip occupies this cell until the chunk mesh is rebuilt.
            if (height > 1 && world.Content.Block(world.Sample(cell + Vector3Int.up)).solid)
                return true;
            var previousFenceMesh = chunk.GetComponent<MeshCollider>();
            foreach (
                var hit in Physics.OverlapBox(
                    center,
                    extents,
                    Quaternion.identity,
                    ~0,
                    QueryTriggerInteraction.Ignore
                )
            )
                if (hit != previousFenceMesh)
                    return true;
            return false;
        }

        bool CompleteMining(Vector3Int target)
        {
            var block = World.Content.Block(World.Sample(target));
            if (block.hardness < 0)
                return false;
            var game = GetComponentInParent<EasyCraftGame>();
            if (game.Online)
                return game.GetComponent<FusionSession>().RequestMine(target, HeldItem?.id);
            if (!World.SetBlock(target, block.aquatic ? World.Content.Settings.water : "air"))
                return false;
            FarmingService.DropLoot(game, target, block, HeldItem);
            Emit(PlayerActionType.Break, target, block.id);
            return true;
        }

        internal bool UseWateringCan(Vector3Int cell)
        {
            string item = HeldItem?.id;
            if (!FarmingService.IsWateringCan(item) || Inventory.Slots[SelectedSlot].count != 1)
                return false;
            if (game.Online)
                return session.RequestWateringCan(cell, item);
            int meter = Inventory.Slots[SelectedSlot].meter;
            string expected =
                item == FarmingService.EmptyCan ? FarmingService.FilledCan
                : HeldItem.MeterValue(meter) == 1 ? FarmingService.EmptyCan
                : FarmingService.FilledCan;
            if (
                !Inventory.CanInsert(SelectedSlot, expected)
                || !game.Farming.UseWateringCan(
                    cell,
                    item,
                    meter,
                    out var replacement,
                    out int remaining
                )
            )
                return false;
            if (!Inventory.ExchangeAt(SelectedSlot, item, replacement, remaining))
                return false;
            if (item == FarmingService.FilledCan)
                game.Farming.PlayWatering(cell);
            return true;
        }

        public bool UseBucket(Vector3Int cell)
        {
            var item = HeldItem;
            if (item == null || !FluidService.Bucket(item.id))
                return false;
            var game = GetComponentInParent<EasyCraftGame>();
            if (game.Online)
                return game.GetComponent<FusionSession>().RequestBucket(cell, item.id);
            if (Inventory.Slots[SelectedSlot].count != 1)
                return false;
            if (!game.Fluids.UseBucket(cell, item.id, out var replacement, out var liquid))
            {
                Notify(
                    item.id == "bucket" ? GameText.Get("Нужен источник воды или лавы")
                    : item.id == "lava_bucket" ? GameText.Get("Здесь нельзя вылить лаву")
                    : GameText.Get("Здесь нельзя вылить воду")
                );
                return false;
            }
            Inventory.ExchangeAt(SelectedSlot, item.id, replacement);
            Emit(PlayerActionType.Place, cell, liquid);
            return true;
        }

        public void NetworkAction(bool mining, Vector3Int cell, string block)
        {
            Emit(mining ? PlayerActionType.Break : PlayerActionType.Place, cell, block);
        }

        public bool SetBedSpawn(Vector3Int cell)
        {
            var block = World.Content.Block(World.Sample(cell));
            if (block.furniture != "bed" || !FurnitureRules.Pair(World, cell, block))
                return false;
            HasBedSpawn = true;
            BedSpawn = FurnitureRules.Base(cell, block);
            if (FurnitureRules.BedSpawn(World, BedSpawn, out var point))
                SpawnPoint = point;
            GetComponentInParent<EasyCraftGame>().Save();
            Notify(GameText.Get("Точка возрождения сохранена на кровати"));
            return true;
        }

        internal void LaunchUp(float power)
        {
            if (!(power > 0) || Noclip)
                return;
            if (IsSeated)
                StandUp();
            if (IsRiding)
                Dismount();
            verticalSpeed = Mathf.Max(verticalSpeed, power);
            hitControlUntil = Mathf.Max(hitControlUntil, Time.time + .14f);
        }

        public void Damage(
            float amount,
            Vector3? source = null,
            bool bypassArmor = false,
            float stunSeconds = 0,
            bool ignoreTalismans = false
        )
        {
            if (!(amount > 0) || float.IsInfinity(amount))
                return;
            CancelEating();
            Emit(PlayerActionType.Hurt, transform.position);
            float before = Health;
            float protection = ignoreTalismans || !HasTalisman(TalismanRules.Plate) ? 1f : .5f;
            Health = Mathf.Max(
                0,
                Health - amount * protection * (bypassArmor ? 1 : 1 - Armor.Protection)
            );
            HealthChanged?.Invoke(before, Health);
            if (Health > 0)
            {
                if (source.HasValue && !Noclip)
                {
                    var away = transform.position - source.Value;
                    away.y = 0;
                    if (!float.IsNaN(away.sqrMagnitude) && !float.IsInfinity(away.sqrMagnitude))
                    {
                        if (IsSeated)
                            StandUp();
                        if (IsRiding)
                            Dismount();
                        hitPush =
                            (away.sqrMagnitude > .0001f ? away.normalized : -transform.forward)
                            * 8.5f;
                        verticalSpeed = Mathf.Max(verticalSpeed, 3.4f);
                        hitControlUntil = Time.time + .14f;
                    }
                }
                stun.Extend(stunSeconds);
                if (Stunned)
                {
                    hitPush = Vector3.zero;
                    verticalSpeed = Mathf.Min(0, verticalSpeed);
                    miningTime = MiningProgress = 0;
                    HasBlockTarget = false;
                    TargetName = "";
                    outline.enabled = false;
                }
                return;
            }
            stun = default;
            StandUp();
            Dismount();
            Vector3 destination = defaultSpawn;
            bool bedValid =
                HasBedSpawn && FurnitureRules.BedSpawn(World, BedSpawn, out destination);
            if (!bedValid)
            {
                destination = FurnitureRules.FitsPlayer(World, defaultSpawn)
                    ? defaultSpawn
                    : World.FindSpawn();
            }
            SpawnPoint = destination;
            controller.enabled = false;
            var center = World.ChunkAt(destination);
            for (int x = -1; x <= 1; x++)
            for (int z = -1; z <= 1; z++)
                World.EnsureChunk(center + new Vector2Int(x, z));
            transform.position = destination;
            controller.enabled = !Noclip;
            verticalSpeed = 0;
            hitPush = Vector3.zero;
            hitControlUntil = 0;
            Health = World.Content.Settings.playerHealth;
            ResetBreath();
            ResetFallDistance();
            StopGrapple();
            ResetAirTalismans();
            regenerationTime = 0;
            burning = default;
            Notify(
                HasBedSpawn && !bedValid
                    ? GameText.Get("Кровать недоступна. Вы возродились в безопасной точке.")
                    : GameText.Get("Вы возродились. Предметы сохранены.")
            );
        }

        void ShowOutline(Vector3Int p)
        {
            var block = World.Content.Block(World.Sample(p));
            Vector3 min = block.partial ? block.shapeMin : Vector3.zero,
                max = block.partial ? block.shapeMax : Vector3.one;
            if (block.aquatic)
            {
                min = new Vector3(.12f, 0, .12f);
                max = new Vector3(.88f, block.aquaticHeight, .88f);
            }
            if (block.IsFence)
            {
                var boxes = FenceShape.Collision(FenceShape.Resolve(World, p, block));
                var bounds = boxes[0];
                for (int i = 1; i < boxes.Length; i++)
                    bounds.Encapsulate(boxes[i]);
                min = bounds.min;
                max = bounds.max;
            }
            Vector3 a = (Vector3)p + min - Vector3.one * .004f,
                b = (Vector3)p + max + Vector3.one * .004f;
            outline.SetPositions(
                new[]
                {
                    new Vector3(a.x, a.y, a.z),
                    new Vector3(b.x, a.y, a.z),
                    new Vector3(b.x, a.y, b.z),
                    new Vector3(a.x, a.y, b.z),
                    new Vector3(a.x, a.y, a.z),
                    new Vector3(a.x, b.y, a.z),
                    new Vector3(b.x, b.y, a.z),
                    new Vector3(b.x, a.y, a.z),
                    new Vector3(b.x, b.y, a.z),
                    new Vector3(b.x, b.y, b.z),
                    new Vector3(b.x, a.y, b.z),
                    new Vector3(b.x, b.y, b.z),
                    new Vector3(a.x, b.y, b.z),
                    new Vector3(a.x, a.y, b.z),
                    new Vector3(a.x, b.y, b.z),
                    new Vector3(a.x, b.y, a.z),
                }
            );
            outline.enabled = true;
        }

        void OnApplicationFocus(bool focus)
        {
            if (!focus && World != null)
                SetMenu(true);
        }

        void OnDestroy()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (outlineMaterial)
                Destroy(outlineMaterial);
            if (grappleMaterial)
                Destroy(grappleMaterial);
            if (grappleTipMesh)
                Destroy(grappleTipMesh);
        }
    }
}
