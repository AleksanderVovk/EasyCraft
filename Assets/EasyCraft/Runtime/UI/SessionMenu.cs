using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace EasyCraft
{
    public sealed class SessionMenu : MonoBehaviour
    {
        EasyCraftGame game;
        GameObject canvasRoot,
            landscape;
        Camera vista;
        TMP_FontAsset font;
        TMP_InputField nickname,
            room;
        TextMeshProUGUI status;
        UnityEngine.UI.Button create,
            join,
            offline;
        PixelUiArt art;
        bool busy;
        Vector3 focus;
        ExplorerAvatar preview;
        TextMeshProUGUI skinLabel;
        UnityEngine.UI.Button boyButton,
            girlButton;
        WorldLibrary worlds;
        GameObject worldsOverlay;
        public FusionSession Session { get; private set; }

        public void Initialize(EasyCraftGame game)
        {
            Application.runInBackground = true;
            this.game = game;
            art = new PixelUiArt();
            font = Resources.Load<TMP_FontAsset>("EasyCraftFont") ?? TMP_Settings.defaultFontAsset;
            var content = ContentRegistry.Load();
            if (content.MultiplayerEnabled)
                Session = gameObject.AddComponent<FusionSession>();
            landscape = new GameObject("Menu Voxel Landscape");
            var world = landscape.AddComponent<VoxelWorld>();
            world.Initialize(content, content.Settings.seed, TerrainGenerator.ExpandedVersion);
            Vector3 spawn = world.FindSpawn();
            focus = spawn + Vector3.up * 2;
            var center = world.ChunkAt(spawn);
            for (int x = -1; x <= 1; x++)
            for (int z = -1; z <= 1; z++)
                world.EnsureChunk(center + new Vector2Int(x, z));
            var cameraObject = new GameObject("Landscape Camera");
            cameraObject.transform.SetParent(landscape.transform);
            vista = cameraObject.AddComponent<Camera>();
            vista.clearFlags = CameraClearFlags.SolidColor;
            vista.backgroundColor = new Color(.48f, .7f, .82f);
            vista.farClipPlane = 150;
            vista.fieldOfView = 55;
            cameraObject.AddComponent<AudioListener>();
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = vista.backgroundColor;
            RenderSettings.fogStartDistance = 24;
            RenderSettings.fogEndDistance = 40;
            preview = new GameObject("Explorer Preview").AddComponent<ExplorerAvatar>();
            preview.transform.SetParent(cameraObject.transform, false);
            preview.transform.localPosition = new Vector3(1.6f, -1.05f, 3.9f);
            preview.transform.localRotation = Quaternion.Euler(0, 195, 0);
            preview.Initialize(world);
            preview.State(0, "stone_sword", false);
            canvasRoot = new GameObject(
                "Session Menu",
                typeof(Canvas),
                typeof(UnityEngine.UI.CanvasScaler),
                typeof(UnityEngine.UI.GraphicRaycaster)
            );
            var canvas = canvasRoot.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasRoot.GetComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 0;
            if (PlayerInput.Mobile)
                scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.Expand;
            if (!FindFirstObjectByType<EventSystem>())
                new GameObject(
                    "EventSystem",
                    typeof(EventSystem),
                    typeof(InputSystemUIInputModule)
                );
            var tint = Panel(canvasRoot.transform, new Color(.035f, .07f, .09f, .28f));
            tint.rectTransform.anchorMin = Vector2.zero;
            tint.rectTransform.anchorMax = Vector2.one;
            tint.rectTransform.offsetMin = tint.rectTransform.offsetMax = Vector2.zero;
            var frame = Panel(canvasRoot.transform, new Color(.075f, .12f, .14f, .96f));
            Place(frame.rectTransform, new Vector2(80, -60), new Vector2(440, Session ? 590 : 285));
            frame.rectTransform.anchorMin = frame.rectTransform.anchorMax = new Vector2(0, 1);
            frame.rectTransform.pivot = new Vector2(0, 1);
            var title = Label(frame.transform, "EASYCRAFT", 42, new Color32(241, 219, 163, 255));
            title.fontStyle = FontStyles.Bold;
            Place(title.rectTransform, new Vector2(28, -28), new Vector2(390, 62));
            var sub = Label(
                frame.transform,
                GameText.Get("МИРЫ И ПРИКЛЮЧЕНИЯ"),
                14,
                new Color32(166, 191, 170, 255)
            );
            Place(sub.rectTransform, new Vector2(30, -93), new Vector2(380, 28));
            if (Session)
            {
                nickname = Input(
                    frame.transform,
                    GameText.Get("Имя путешественника"),
                    PlayerPrefs.GetString("EasyCraft.Nickname", GameText.Get("Путешественник")),
                    153
                );
                room = Input(
                    frame.transform,
                    GameText.Get("Название комнаты"),
                    GameText.Get("Лесная долина"),
                    245
                );
                create = Button(
                    frame.transform,
                    GameText.Get("Создать комнату"),
                    () => Connect(true),
                    338
                );
                join = Button(
                    frame.transform,
                    GameText.Get("Войти в комнату"),
                    () => Connect(false),
                    398
                );
            }
            offline = Button(
                frame.transform,
                GameText.Get("Одиночная игра"),
                StartOffline,
                Session ? 458 : 153
            );
            status = Label(frame.transform, "", 13, new Color32(229, 195, 151, 255));
            Place(
                status.rectTransform,
                new Vector2(28, Session ? -524 : -216),
                new Vector2(384, 54)
            );
            var skinPanel = Panel(canvasRoot.transform, new Color(.075f, .12f, .14f, .96f));
            Place(skinPanel.rectTransform, Vector2.zero, new Vector2(590, 54));
            skinPanel.rectTransform.anchorMin = skinPanel.rectTransform.anchorMax = new Vector2(
                1,
                0
            );
            skinPanel.rectTransform.pivot = new Vector2(1, 0);
            skinPanel.rectTransform.anchoredPosition = new Vector2(-30, 26);
            var previous = Button(skinPanel.transform, "‹", () => ChangeSkin(-1), 3);
            Place((RectTransform)previous.transform, new Vector2(5, -3), new Vector2(56, 48));
            FitArrow(previous);
            var next = Button(skinPanel.transform, "›", () => ChangeSkin(1), 3);
            Place((RectTransform)next.transform, new Vector2(529, -3), new Vector2(56, 48));
            FitArrow(next);
            skinLabel = Label(
                skinPanel.transform,
                ExplorerAvatar.SelectedSkinName,
                21,
                new Color32(250, 231, 192, 255)
            );
            skinLabel.alignment = TextAlignmentOptions.Center;
            Place(skinLabel.rectTransform, new Vector2(65, -10), new Vector2(460, 36));
            var bodyPanel = Panel(canvasRoot.transform, new Color(.075f, .12f, .14f, .96f));
            Place(bodyPanel.rectTransform, Vector2.zero, new Vector2(590, 54));
            bodyPanel.rectTransform.anchorMin = bodyPanel.rectTransform.anchorMax = new Vector2(
                1,
                0
            );
            bodyPanel.rectTransform.pivot = new Vector2(1, 0);
            bodyPanel.rectTransform.anchoredPosition = new Vector2(-30, 88);
            boyButton = Button(
                bodyPanel.transform,
                GameText.Get("Мальчик"),
                () => ChangeBody(0),
                3
            );
            Place((RectTransform)boyButton.transform, new Vector2(5, -3), new Vector2(285, 48));
            FitArrow(boyButton);
            girlButton = Button(
                bodyPanel.transform,
                GameText.Get("Девочка"),
                () => ChangeBody(1),
                3
            );
            Place((RectTransform)girlButton.transform, new Vector2(300, -3), new Vector2(285, 48));
            FitArrow(girlButton);
            RefreshBodyButtons();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            var languagePanel = Panel(canvasRoot.transform, new Color(.075f, .12f, .14f, .96f));
            var languageRect = languagePanel.rectTransform;
            languageRect.anchorMin = languageRect.anchorMax = languageRect.pivot = Vector2.one;
            languageRect.anchoredPosition = new Vector2(-24, -24);
            languageRect.sizeDelta = new Vector2(344, 72);
            var languageTitle = Label(
                languagePanel.transform,
                GameText.Get("Язык"),
                14,
                new Color32(183, 201, 185, 255)
            );
            Place(languageTitle.rectTransform, new Vector2(10, -5), new Vector2(324, 20));
            var languages = LanguageSelector.Create(languagePanel.transform, font, art);
            Place(languages, new Vector2(8, -28), new Vector2(328, 36));
            if (!Session)
                return;
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-easycraft-name")
                    nickname.text = args[i + 1];
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-easycraft-join")
                {
                    room.text = args[i + 1];
                    Connect(false);
                    break;
                }
        }

        static void FitArrow(UnityEngine.UI.Button b)
        {
            var r = b.GetComponentInChildren<TextMeshProUGUI>().rectTransform;
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.zero;
            r.offsetMax = Vector2.zero;
        }

        void RefreshBodyButtons()
        {
            boyButton.targetGraphic.color =
                ExplorerAvatar.SelectedBody == 0
                    ? new Color32(220, 196, 133, 255)
                    : new Color32(79, 111, 91, 255);
            girlButton.targetGraphic.color =
                ExplorerAvatar.SelectedBody == 1
                    ? new Color32(220, 196, 133, 255)
                    : new Color32(79, 111, 91, 255);
        }

        public void ChangeBody(int body)
        {
            if (busy)
                return;
            PlayerPrefs.SetInt("EasyCraft.Body", Mathf.Clamp(body, 0, 1));
            PlayerPrefs.Save();
            preview.SetBody(ExplorerAvatar.SelectedBody);
            preview.SetSkin(ExplorerAvatar.SelectedSkin);
            GameText.Set(skinLabel, ExplorerAvatar.SelectedSkinName);
            RefreshBodyButtons();
        }

        public void ChangeSkin(int step)
        {
            if (busy)
                return;
            int index = (ExplorerAvatar.SelectedSkin + step % 5 + 5) % 5;
            PlayerPrefs.SetInt(ExplorerAvatar.SkinKey, index);
            PlayerPrefs.Save();
            preview.SetSkin(index);
            GameText.Set(skinLabel, ExplorerAvatar.SelectedSkinName);
        }

        void Update()
        {
            if (!vista)
                return;
            float angle = Time.unscaledTime * .015f;
            vista.transform.position =
                focus + new Vector3(Mathf.Sin(angle) * 20, 12, Mathf.Cos(angle) * 20);
            vista.transform.LookAt(focus);
        }

        async void Connect(bool host)
        {
            if (busy || !Session)
                return;
            if (string.IsNullOrWhiteSpace(room.text))
            {
                GameText.Set(status, GameText.Get("Название комнаты не указано"));
                return;
            }
            busy = true;
            create.interactable = join.interactable = offline.interactable = false;
            GameText.Set(status, GameText.Get("Подключение…"));
            PlayerPrefs.SetString("EasyCraft.Nickname", nickname.text);
            bool ok = await Session.Connect(room.text, nickname.text, host);
            if (!this)
                return;
            if (ok)
            {
                game.Launch(true);
                if (game.IsReady)
                {
                    Finish();
                    Session.Attach(game);
                }
                else
                {
                    if (Session.Runner)
                        await Session.Runner.Shutdown();
                    LoadFailed();
                }
            }
            else
            {
                GameMetrics.Current?.ConnectionError();
                busy = false;
                create.interactable = join.interactable = offline.interactable = true;
                GameText.Set(status, Session.Status);
            }
        }

        public void StartOffline()
        {
            if (busy)
                return;
            try
            {
                ShowModes();
            }
            catch (System.Exception e)
            {
                GameText.Set(
                    status,
                    GameText.Get("Не удалось прочитать миры: ") + GameText.ErrorMessage(e)
                );
            }
        }

        Transform WorldFrame(string title)
        {
            CloseWorlds();
            var shade = Panel(canvasRoot.transform, new Color(.015f, .025f, .035f, .86f));
            worldsOverlay = shade.gameObject;
            worldsOverlay.name = "World Selection";
            shade.rectTransform.anchorMin = Vector2.zero;
            shade.rectTransform.anchorMax = Vector2.one;
            shade.rectTransform.offsetMin = shade.rectTransform.offsetMax = Vector2.zero;
            var panel = Panel(shade.transform, new Color32(28, 43, 48, 255));
            Place(panel.rectTransform, Vector2.zero, new Vector2(660, 420));
            panel.rectTransform.anchorMin =
                panel.rectTransform.anchorMax =
                panel.rectTransform.pivot =
                    new Vector2(.5f, .5f);
            panel.rectTransform.anchoredPosition = Vector2.zero;
            var heading = Label(panel.transform, title, 30, new Color32(241, 219, 163, 255));
            Place(heading.rectTransform, new Vector2(28, -24), new Vector2(604, 48));
            return panel.transform;
        }

        void CloseWorlds()
        {
            if (worldsOverlay)
            {
                worldsOverlay.SetActive(false);
                Destroy(worldsOverlay);
            }
            worldsOverlay = null;
        }

        UnityEngine.UI.Button WorldButton(
            Transform parent,
            string text,
            UnityEngine.Events.UnityAction action,
            float x,
            float y,
            float width
        )
        {
            var b = Button(parent, text, action, y);
            Place((RectTransform)b.transform, new Vector2(x, -y), new Vector2(width, 48));
            FitArrow(b);
            return b;
        }

        void ShowModes()
        {
            var frame = WorldFrame(GameText.Get("Режим игры"));
            WorldButton(
                frame,
                GameText.Get("Выживание"),
                () =>
                {
                    worlds = new WorldLibrary();
                    ShowWorlds();
                },
                28,
                120,
                604
            );
            WorldButton(
                frame,
                "OneBlock",
                () =>
                {
                    worlds = new WorldLibrary(oneBlock: true);
                    ShowWorlds();
                },
                28,
                190,
                604
            );
            WorldButton(frame, GameText.Get("Назад"), CloseWorlds, 28, 338, 604);
        }

        void ShowWorlds()
        {
            var entries = worlds.Worlds;
            var frame = WorldFrame(worlds.IsOneBlock ? "OneBlock" : GameText.Get("Мои миры"));
            var size = Label(
                frame,
                worlds.IsOneBlock
                    ? GameText.Get("Один блок — целый мир")
                    : GameText.Get("2048 × 2048 блоков"),
                16,
                new Color32(166, 191, 170, 255)
            );
            Place(size.rectTransform, new Vector2(28, -73), new Vector2(604, 28));
            for (int id = 1; id <= WorldLibrary.Capacity; id++)
            {
                int slotId = id;
                WorldSlot slot = null;
                foreach (var entry in entries)
                    if (entry.id == id)
                        slot = entry;
                float y = 116 + (id - 1) * 94;
                if (slot == null)
                    WorldButton(
                        frame,
                        GameText.Get("+ Создать мир"),
                        () => CreateWorldDialog(),
                        28,
                        y,
                        604
                    );
                else
                {
                    var play = WorldButton(frame, slot.name, () => PlayWorld(slotId), 28, y, 494);
                    play.gameObject.name = "Play World " + id;
                    GameText.UserText(play.GetComponentInChildren<TextMeshProUGUI>(), slot.name);
                    play.GetComponentInChildren<TextMeshProUGUI>().richText = false;
                    var remove = WorldButton(
                        frame,
                        GameText.Get("Удалить"),
                        () => DeleteWorldDialog(slotId),
                        532,
                        y,
                        100
                    );
                    remove.gameObject.name = "Delete World " + id;
                    remove.targetGraphic.color = new Color32(135, 69, 61, 255);
                    remove.GetComponentInChildren<TextMeshProUGUI>().fontSize = 16;
                }
            }
            WorldButton(frame, GameText.Get("Назад"), ShowModes, 28, 338, 604);
        }

        void CreateWorldDialog()
        {
            if (worlds.Worlds.Count >= WorldLibrary.Capacity)
                return;
            var frame = WorldFrame(GameText.Get("Новый мир"));
            var input = Input(frame, GameText.Get("Название мира"), "", 135);
            input.gameObject.name = "World Name";
            input.characterLimit = 24;
            var inputImage = input.GetComponent<UnityEngine.UI.Image>();
            inputImage.sprite = art.Slot;
            inputImage.type = UnityEngine.UI.Image.Type.Sliced;
            inputImage.color = Color.white;
            Place((RectTransform)input.transform, new Vector2(28, -135), new Vector2(604, 52));
            input.textComponent.rectTransform.sizeDelta = new Vector2(576, 32);
            var error = Label(frame, "", 16, new Color32(239, 172, 143, 255));
            Place(error.rectTransform, new Vector2(28, -204), new Vector2(604, 66));
            WorldButton(
                frame,
                GameText.Get("Создать и играть"),
                () =>
                {
                    try
                    {
                        var slot = worlds.Create(input.text);
                        PlayWorld(slot.id);
                    }
                    catch (System.Exception e)
                    {
                        GameText.Set(error, GameText.ErrorMessage(e));
                    }
                },
                28,
                280,
                292
            );
            WorldButton(frame, GameText.Get("Отмена"), ShowWorlds, 340, 280, 292);
            input.ActivateInputField();
        }

        void DeleteWorldDialog(int id)
        {
            var slot = worlds.Get(id);
            var frame = WorldFrame(GameText.Get("Удалить мир?"));
            var name = Label(frame, slot.name, 24, new Color32(250, 231, 192, 255));
            GameText.UserText(name, slot.name);
            name.richText = false;
            Place(name.rectTransform, new Vector2(28, -110), new Vector2(604, 48));
            var text = Label(
                frame,
                GameText.Get("Этот слот освободится для нового мира."),
                18,
                new Color32(183, 201, 185, 255)
            );
            Place(text.rectTransform, new Vector2(28, -176), new Vector2(604, 60));
            var remove = WorldButton(
                frame,
                GameText.Get("Удалить"),
                () =>
                {
                    try
                    {
                        worlds.Delete(id);
                        ShowWorlds();
                    }
                    catch (System.Exception e)
                    {
                        GameText.Set(text, GameText.ErrorMessage(e));
                    }
                },
                28,
                280,
                292
            );
            remove.targetGraphic.color = new Color32(135, 69, 61, 255);
            WorldButton(frame, GameText.Get("Отмена"), ShowWorlds, 340, 280, 292);
        }

        public void PlayWorld(int id)
        {
            if (busy)
                return;
            var slot = worlds.Get(id);
            game.Launch(
                false,
                worlds.SavePath(id),
                slot.seed,
                slot.generationVersion,
                slot.oneBlock
            );
            if (game.IsReady)
            {
                game.Save();
                Finish();
            }
            else
            {
                CloseWorlds();
                LoadFailed();
            }
        }

        void LoadFailed()
        {
            GameText.Set(
                status,
                GameText.Get("Не удалось загрузить мир. Сохранение оставлено без изменений.")
            );
            if (create)
                create.interactable = join.interactable = false;
            offline.interactable = true;
            GameText.Set(
                offline.GetComponentInChildren<TextMeshProUGUI>(),
                GameText.Get("Вернуться в меню")
            );
            offline.onClick.RemoveAllListeners();
            offline.onClick.AddListener(() =>
                UnityEngine.SceneManagement.SceneManager.LoadScene(
                    UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex
                )
            );
        }

        public async void LeaveRoom()
        {
            GameMetrics.Current?.StopGameplay();
            game.Save();
            if (Session.Runner)
                await Session.Runner.Shutdown();
            UnityEngine.SceneManagement.SceneManager.LoadScene(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex
            );
        }

        void Finish()
        {
            GameMetrics.Current?.StartGameplay(game.Online);
            Destroy(canvasRoot);
            Destroy(landscape);
            vista = null;
        }

        UnityEngine.UI.Image Panel(Transform parent, Color color)
        {
            var o = new GameObject("Panel", typeof(RectTransform));
            o.transform.SetParent(parent, false);
            var i = o.AddComponent<UnityEngine.UI.Image>();
            i.color = color;
            return i;
        }

        TextMeshProUGUI Label(Transform parent, string text, float size, Color color)
        {
            var o = new GameObject("Label", typeof(RectTransform));
            o.transform.SetParent(parent, false);
            var t = o.AddComponent<TextMeshProUGUI>();
            t.font = font;
            t.fontSize = size;
            t.enableAutoSizing = true;
            t.fontSizeMin = Mathf.Max(8, size * .68f);
            t.fontSizeMax = size;
            GameText.Set(t, text);
            t.color = color;
            t.raycastTarget = false;
            return t;
        }

        static void Place(RectTransform r, Vector2 p, Vector2 size)
        {
            r.anchorMin = r.anchorMax = new Vector2(0, 1);
            r.pivot = new Vector2(0, 1);
            r.anchoredPosition = p;
            r.sizeDelta = size;
        }

        TMP_InputField Input(Transform parent, string caption, string value, float y)
        {
            var title = Label(parent, caption, 15, new Color32(183, 201, 185, 255));
            Place(title.rectTransform, new Vector2(28, -y + 30), new Vector2(384, 25));
            var bg = Panel(parent, new Color32(28, 43, 48, 255));
            Place(bg.rectTransform, new Vector2(28, -y), new Vector2(384, 52));
            var text = Label(bg.transform, value, 21, new Color32(244, 231, 201, 255));
            GameText.UserText(text, value);
            Place(text.rectTransform, new Vector2(14, -11), new Vector2(356, 32));
            var input = bg.gameObject.AddComponent<TMP_InputField>();
            input.textViewport = bg.rectTransform;
            input.textComponent = text;
            input.targetGraphic = bg;
            input.characterLimit = 24;
            input.text = value;
            return input;
        }

        UnityEngine.UI.Button Button(
            Transform parent,
            string text,
            UnityEngine.Events.UnityAction action,
            float y
        )
        {
            var bg = Panel(parent, new Color32(79, 111, 91, 255));
            bg.sprite = art.Button;
            bg.type = UnityEngine.UI.Image.Type.Sliced;
            Place(bg.rectTransform, new Vector2(28, -y), new Vector2(384, 48));
            var label = Label(bg.transform, text, 20, new Color32(250, 231, 192, 255));
            label.alignment = TextAlignmentOptions.Center;
            Place(label.rectTransform, new Vector2(0, -5), new Vector2(384, 38));
            var b = bg.gameObject.AddComponent<UnityEngine.UI.Button>();
            b.targetGraphic = bg;
            b.onClick.AddListener(action);
            return b;
        }

        void OnDestroy()
        {
            art?.Dispose();
            if (canvasRoot)
                Destroy(canvasRoot);
            if (landscape)
                Destroy(landscape);
        }
    }
}
