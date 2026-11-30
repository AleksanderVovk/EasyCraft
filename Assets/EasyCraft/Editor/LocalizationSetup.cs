using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

namespace EasyCraft.Editor
{
    public sealed class LocalizationBuildPreparation : UnityEditor.Build.IPreprocessBuildWithReport
    {
        public int callbackOrder => -110;

        public void OnPreprocessBuild(UnityEditor.Build.Reporting.BuildReport report)
        {
            LocalizationSetup.Prepare();
            LocalizationChecks.Run();
        }
    }

    public static class LocalizationSetup
    {
        [MenuItem("EasyCraft/Prepare Translations")]
        public static void Prepare()
        {
            const string directory = "Assets/EasyCraft/Resources/Localization";
            Directory.CreateDirectory(directory);
            AssetDatabase.Refresh();
            string settingsPath = directory + "/GameLocalizationSettings.asset";
            var settings = AssetDatabase.LoadAssetAtPath<LocalizationSettings>(settingsPath);
            if (!settings)
            {
                settings = ScriptableObject.CreateInstance<LocalizationSettings>();
                AssetDatabase.CreateAsset(settings, settingsPath);
            }
            LocalizationEditorSettings.ActiveLocalizationSettings = settings;
            foreach (string code in new[] { "ru", "en", "tr" })
            {
                string path = directory + "/Locale_" + code + ".asset";
                var locale = AssetDatabase.LoadAssetAtPath<Locale>(path);
                if (!locale)
                {
                    locale = Locale.CreateLocale(code);
                    AssetDatabase.CreateAsset(locale, path);
                }
                if (!LocalizationEditorSettings.GetLocales().Any(l => l.Identifier.Code == code))
                    LocalizationEditorSettings.AddLocale(locale);
            }
            var collection = LocalizationEditorSettings.GetStringTableCollection(GameText.TableName)
                ?? LocalizationEditorSettings.CreateStringTableCollection(
                    GameText.TableName,
                    directory,
                    LocalizationEditorSettings
                        .GetLocales()
                        .Where(l => l.Identifier.Code is "ru" or "en" or "tr")
                        .ToList()
                );
            var catalog = JsonUtility.FromJson<TranslationCatalog>(
                File.ReadAllText("Assets/StreamingAssets/EasyCraft/localization.json")
            );
            foreach (var table in collection.StringTables)
            {
                foreach (var entry in catalog.entries)
                {
                    string value = table.LocaleIdentifier.Code switch
                    {
                        "ru" => entry.ru,
                        "en" => entry.en,
                        "tr" => entry.tr,
                        _ => null,
                    };
                    if (string.IsNullOrEmpty(value))
                        throw new System.IO.InvalidDataException(
                            "Missing " + table.LocaleIdentifier.Code + " / " + entry.key
                        );
                    table.AddEntry(entry.key, value);
                }
                EditorUtility.SetDirty(table);
            }
            EditorUtility.SetDirty(collection);
            EditorUtility.SetDirty(collection.SharedData);
            settings.SetAvailableLocales(new GameLocalesProvider());
            settings.GetStartupLocaleSelectors().Clear();
            settings.GetStartupLocaleSelectors().Add(new SavedGameLocaleSelector());
            settings.GetStringDatabase().TableProvider = new GameTableProvider();
            settings.GetStringDatabase().DefaultTable = GameText.TableName;
            LocalizationSettings.InitializeSynchronously = false;
            EditorUtility.SetDirty(settings);
            LocalizationEditorSettings.EditorEvents.RaiseCollectionModified(
                typeof(LocalizationSetup),
                collection
            );
            AssetDatabase.SaveAssets();
            WebContentPreparation.Prepare();
            Debug.Log(
                "EasyCraft translation tables prepared: "
                    + catalog.entries.Length
                    + " keys × 3 locales."
            );
        }
    }
}
