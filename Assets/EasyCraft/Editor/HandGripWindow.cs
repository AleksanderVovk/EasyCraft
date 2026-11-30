using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace EasyCraft.Editor
{
    public sealed class HandGripWindow : EditorWindow
    {
        const string AssetFolder = "Assets/EasyCraft/Editor/";

        [SerializeField]
        string selectedId;
        ContentRegistry content;
        HandGripPreview preview;
        readonly Dictionary<string, HeldGrip> drafts = new Dictionary<string, HeldGrip>();
        readonly List<ItemDefinition> filtered = new List<ItemDefinition>();
        ItemDefinition[] items;
        ItemDefinition selected;
        ListView itemList;
        TextField search;
        Image previewImage;
        Toggle sideView;
        Vector3Field positionField,
            rotationField;
        FloatField scaleField;
        Label itemTitle,
            status;
        Button save,
            copy,
            paste,
            reset;
        bool renderQueued;

        [MenuItem("EasyCraft/Редактор хвата")]
        public static void Open()
        {
            var window = GetWindow<HandGripWindow>("Редактор хвата");
            window.minSize = new Vector2(800, 520);
            window.Show();
        }

        public void CreateGUI()
        {
            rootVisualElement.Clear();
            ReleasePreview();
            try
            {
                content = ContentRegistry.Load();
                preview = new HandGripPreview(content);
                var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(
                    AssetFolder + "HandGripWindow.uxml"
                );
                var style = AssetDatabase.LoadAssetAtPath<StyleSheet>(
                    AssetFolder + "HandGripWindow.uss"
                );
                if (!tree || !style)
                    throw new InvalidDataException(
                        "Не удалось загрузить разметку редактора хвата."
                    );
                if (!rootVisualElement.styleSheets.Contains(style))
                    rootVisualElement.styleSheets.Add(style);
                tree.CloneTree(rootVisualElement);
                BindControls();
                items = content
                    .Items.Values.OrderBy(
                        item => item.displayName,
                        StringComparer.CurrentCultureIgnoreCase
                    )
                    .ThenBy(item => item.id, StringComparer.Ordinal)
                    .ToArray();
                selected = items.FirstOrDefault(item => item.id == selectedId)
                    ?? items.FirstOrDefault(item => item.id == "orc_mace")
                    ?? items.FirstOrDefault();
                RefreshList();
                if (selected != null)
                    SelectItem(selected);
            }
            catch (Exception error)
            {
                ReleasePreview();
                rootVisualElement.Clear();
                rootVisualElement.Add(new HelpBox(error.Message, HelpBoxMessageType.Error));
            }
        }

        void BindControls()
        {
            var root = rootVisualElement;
            itemList = root.Q<ListView>("itemList");
            search = root.Q<TextField>("itemSearch");
            previewImage = root.Q<Image>("preview");
            sideView = root.Q<Toggle>("sideView");
            positionField = root.Q<Vector3Field>("gripPosition");
            rotationField = root.Q<Vector3Field>("gripRotation");
            scaleField = root.Q<FloatField>("gripScale");
            itemTitle = root.Q<Label>("itemTitle");
            status = root.Q<Label>("status");
            save = root.Q<Button>("save");
            copy = root.Q<Button>("copy");
            paste = root.Q<Button>("paste");
            reset = root.Q<Button>("reset");

            previewImage.scaleMode = ScaleMode.ScaleToFit;
            previewImage.image = preview.Texture;
            itemList.fixedItemHeight = 30;
            itemList.makeItem = MakeItemRow;
            itemList.bindItem = BindItemRow;
            itemList.itemsSource = filtered;
            itemList.selectionChanged += selection =>
            {
                if (selection.FirstOrDefault() is ItemDefinition item)
                    SelectItem(item);
            };
            search.RegisterValueChangedCallback(_ => RefreshList());
            sideView.RegisterValueChangedCallback(_ => QueueRender());
            positionField.RegisterValueChangedCallback(_ => ReadFields());
            rotationField.RegisterValueChangedCallback(_ => ReadFields());
            scaleField.RegisterValueChangedCallback(_ => ReadFields());
            save.clicked += SaveChanges;
            copy.clicked += CopyGrip;
            paste.clicked += PasteGrip;
            reset.clicked += ResetGrip;
            saveChangesMessage = "В редакторе хвата есть несохранённые настройки предметов.";
        }

        static VisualElement MakeItemRow()
        {
            var row = new VisualElement();
            row.AddToClassList("grip-item");
            var icon = new Image { name = "icon", scaleMode = ScaleMode.ScaleToFit };
            icon.AddToClassList("grip-icon");
            row.Add(icon);
            var label = new Label { name = "caption" };
            label.AddToClassList("grip-item-name");
            row.Add(label);
            return row;
        }

        void BindItemRow(VisualElement row, int index)
        {
            var item = filtered[index];
            var icon = row.Q<Image>("icon");
            icon.image = preview.Atlas;
            icon.uv = AtlasBuilder.UV(content.Atlas, item.tile);
            row.Q<Label>("caption").text =
                item.displayName + (drafts.ContainsKey(item.id) ? " *" : "");
            row.tooltip = item.id;
        }

        void RefreshList()
        {
            string query = search.value?.Trim() ?? string.Empty;
            filtered.Clear();
            foreach (var item in items)
                if (
                    item.displayName.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0
                    || item.id.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
                )
                    filtered.Add(item);
            itemList.Rebuild();
            int index = filtered.IndexOf(selected);
            itemList.SetSelectionWithoutNotify(index >= 0 ? new[] { index } : Array.Empty<int>());
        }

        void SelectItem(ItemDefinition item)
        {
            selected = item;
            selectedId = item.id;
            itemTitle.text = item.displayName + "  ·  " + item.id;
            WriteFields(ActiveGrip());
            RefreshStatus();
            QueueRender();
        }

        HeldGrip ActiveGrip() =>
            drafts.TryGetValue(selected.id, out var draft)
                ? draft
                : content.FirstPersonGrip(selected);

        void WriteFields(HeldGrip grip)
        {
            positionField.SetValueWithoutNotify(grip.position);
            rotationField.SetValueWithoutNotify(grip.rotation);
            scaleField.SetValueWithoutNotify(grip.scale);
        }

        void ReadFields()
        {
            if (selected == null)
                return;
            var grip = new HeldGrip
            {
                position = positionField.value,
                rotation = rotationField.value,
                scale = scaleField.value,
            };
            if (!grip.IsValid)
            {
                RefreshStatus("Введите конечные числа. Масштаб должен быть больше нуля.");
                save.SetEnabled(false);
                copy.SetEnabled(false);
                reset.SetEnabled(true);
                return;
            }

            var original = content.FirstPersonGrip(selected);
            if (
                grip.position.Equals(original.position)
                && grip.rotation.Equals(original.rotation)
                && grip.scale == original.scale
            )
                drafts.Remove(selected.id);
            else
                drafts[selected.id] = grip;
            hasUnsavedChanges = drafts.Count > 0;
            itemList.RefreshItems();
            RefreshStatus();
            QueueRender();
        }

        void RefreshStatus(string message = null)
        {
            status.text = message
                ?? (
                    drafts.Count == 0
                        ? "Настройки сохранены."
                        : "Предметов с правками: " + drafts.Count
                );
            save.SetEnabled(drafts.Count > 0);
            copy.SetEnabled(selected != null);
            paste.SetEnabled(selected != null);
            reset.SetEnabled(selected != null && drafts.ContainsKey(selected.id));
        }

        void QueueRender()
        {
            if (renderQueued || preview == null || selected == null)
                return;
            renderQueued = true;
            rootVisualElement.schedule.Execute(() =>
            {
                renderQueued = false;
                if (preview == null || selected == null)
                    return;
                try
                {
                    preview.Render(selected, ActiveGrip(), sideView.value);
                    previewImage.MarkDirtyRepaint();
                }
                catch (Exception error)
                {
                    RefreshStatus("Ошибка предпросмотра: " + error.Message);
                }
            });
        }

        void CopyGrip()
        {
            GUIUtility.systemCopyBuffer = JsonUtility.ToJson(ActiveGrip(), true);
            RefreshStatus("Хват скопирован в буфер обмена.");
        }

        void PasteGrip()
        {
            try
            {
                string clipboard = GUIUtility.systemCopyBuffer;
                if (string.IsNullOrWhiteSpace(clipboard))
                    throw new FormatException();
                var value = JsonUtility.FromJson<HeldGrip>(clipboard);
                if (!value.IsValid)
                    throw new FormatException();
                WriteFields(value);
                ReadFields();
            }
            catch (Exception error) when (error is ArgumentException || error is FormatException)
            {
                RefreshStatus("В буфере обмена нет настроек хвата.");
            }
        }

        void ResetGrip()
        {
            WriteFields(content.FirstPersonGrip(selected));
            ReadFields();
        }

        public override void SaveChanges()
        {
            try
            {
                WriteGripFile(Path.Combine(content.Root, HeldGripFile.FileName), drafts);
                WebContentPreparation.Prepare();
                content = ContentRegistry.Load();
                drafts.Clear();
                itemList.RefreshItems();
                base.SaveChanges();
                RefreshStatus("Хват сохранён. Игра прочитает его при следующей загрузке мира.");
            }
            catch (Exception error)
            {
                RefreshStatus("Ошибка сохранения: " + error.Message);
            }
        }

        internal static void WriteGripFile(
            string path,
            IReadOnlyDictionary<string, HeldGrip> changes
        )
        {
            if (changes.Count == 0)
                return;
            bool exists = File.Exists(path);
            var file = exists
                ? JsonUtility.FromJson<HeldGripFile>(File.ReadAllText(path))
                : new HeldGripFile();
            var entries = file.grips.ToDictionary(entry => entry.item, StringComparer.Ordinal);
            foreach (var pair in changes)
            {
                if (string.IsNullOrWhiteSpace(pair.Key) || !pair.Value.IsValid)
                    throw new InvalidDataException("Недопустимый хват: " + pair.Key);
                entries[pair.Key] = new HeldGripEntry { item = pair.Key, grip = pair.Value };
            }
            file.grips = entries
                .Values.OrderBy(entry => entry.item, StringComparer.Ordinal)
                .ToArray();
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, JsonUtility.ToJson(file, true) + Environment.NewLine);
                if (exists)
                    File.Replace(temporary, path, null);
                else
                    File.Move(temporary, path);
            }
            finally
            {
                if (File.Exists(temporary))
                    File.Delete(temporary);
            }
        }

        public override void DiscardChanges()
        {
            drafts.Clear();
            if (selected != null)
                WriteFields(ActiveGrip());
            base.DiscardChanges();
        }

        void ReleasePreview()
        {
            if (previewImage != null)
                previewImage.image = null;
            preview?.Dispose();
            preview = null;
            renderQueued = false;
        }

        void OnDisable() => ReleasePreview();
    }
}
