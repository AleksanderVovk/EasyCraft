using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;

namespace EasyCraft.Editor
{
    public static class LocalizationChecks
    {
        [MenuItem("EasyCraft/Check Translations")]
        public static void Run()
        {
            var catalog = JsonUtility.FromJson<TranslationCatalog>(
                File.ReadAllText("Assets/StreamingAssets/EasyCraft/localization.json")
            );
            if (catalog?.entries == null || catalog.entries.Length == 0)
                throw new InvalidDataException("No translations");
            var sources = new HashSet<string>(StringComparer.Ordinal);
            var keys = new HashSet<string>();
            var font = Resources.Load<TMP_FontAsset>("EasyCraftFont");
            foreach (var item in catalog.entries)
            {
                if (!sources.Add(item.ru) || !keys.Add(item.key))
                    throw new InvalidDataException("Duplicate translation: " + item.key);
                var placeholders = Regex
                    .Matches(item.ru, @"\{\d+[^}]*\}")
                    .Cast<Match>()
                    .Select(m => m.Value)
                    .OrderBy(v => v)
                    .ToArray();
                foreach (string value in new[] { item.ru, item.en, item.tr })
                {
                    if (string.IsNullOrWhiteSpace(value))
                        throw new InvalidDataException("Empty translation: " + item.key);
                    var actual = Regex
                        .Matches(value, @"\{\d+[^}]*\}")
                        .Cast<Match>()
                        .Select(m => m.Value)
                        .OrderBy(v => v);
                    if (!actual.SequenceEqual(placeholders))
                        throw new InvalidDataException("Translation arguments differ: " + item.key);
                    foreach (char glyph in value)
                        if (!char.IsControl(glyph) && !font.HasCharacter(glyph, false, false))
                            throw new InvalidDataException(
                                "Font missing U+" + ((int)glyph).ToString("X4") + " in " + item.key
                            );
                }
            }
            foreach (
                string file in Directory.GetFiles("Assets/StreamingAssets/EasyCraft", "*.json")
            )
            {
                if (Path.GetFileName(file) == "localization.json")
                    continue;
                foreach (
                    var token in ((JContainer)JToken.Parse(File.ReadAllText(file)))
                        .DescendantsAndSelf()
                        .OfType<JValue>()
                )
                {
                    if (token.Type != JTokenType.String)
                        continue;
                    string value = token.Value<string>();
                    if (Regex.IsMatch(value ?? "", "[А-Яа-яЁё]") && !sources.Contains(value))
                        throw new InvalidDataException(
                            "Missing content translation: "
                                + Path.GetFileName(file)
                                + " / "
                                + token.Path
                                + " / "
                                + value
                        );
                }
            }
            int checkedCount = 0;
            foreach (var collection in LocalizationEditorSettings.GetStringTableCollections())
            foreach (var key in collection.SharedData.Entries)
            foreach (var table in collection.StringTables)
            {
                checkedCount++;
                if (string.IsNullOrWhiteSpace(table.GetEntry(key.Id)?.Value))
                    throw new InvalidDataException(
                        "Missing table entry: " + table.LocaleIdentifier + " / " + key.Key
                    );
            }
            if (checkedCount != catalog.entries.Length * 3)
                throw new InvalidDataException("Expected 3 complete language tables");
            Debug.Log(
                "LOCALIZATION_PASS "
                    + catalog.entries.Length
                    + " source entries, "
                    + checkedCount
                    + " translations, complete content and font coverage."
            );
        }
    }
}
