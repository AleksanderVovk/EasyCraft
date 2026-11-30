using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace EasyCraft
{
    [Serializable]
    public sealed class TranslationCatalog
    {
        public TranslationEntry[] entries;
    }

    [Serializable]
    public sealed class TranslationEntry
    {
        public string key,
            ru,
            en,
            tr;
    }

    /// <summary>Unity Localization owns locale selection. Resource tables also work offline in WebGL.</summary>
    public static class GameText
    {
        public const string TableName = "GameText",
            PreferenceKey = "EasyCraft.Settings.Language";
        static readonly Dictionary<string, string> keys = new Dictionary<string, string>(
            StringComparer.Ordinal
        );
        static readonly Dictionary<string, StringTable> tables =
            new Dictionary<string, StringTable>();
        static bool initialized;
        public static event Action Changed;
        public static string Code
        {
            get
            {
                Initialize();
                return LocalizationSettings.SelectedLocale?.Identifier.Code ?? "ru";
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            if (initialized)
                LocalizationSettings.SelectedLocaleChanged -= LocaleChanged;
            initialized = false;
            keys.Clear();
            tables.Clear();
            Changed = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void Initialize()
        {
            if (initialized)
                return;
            var settings = Resources.Load<LocalizationSettings>(
                "Localization/GameLocalizationSettings"
            );
            var catalog = Resources.Load<TextAsset>("EasyCraftContent/localization");
            if (!settings || !catalog)
                return;
            initialized = true;
            LocalizationSettings.Instance = settings;
            var data = JsonUtility.FromJson<TranslationCatalog>(catalog.text);
            foreach (var entry in data.entries)
            {
                keys[entry.key] = entry.key;
                keys[entry.ru] = entry.key;
                if (!keys.ContainsKey(entry.en))
                    keys[entry.en] = entry.key;
                if (!keys.ContainsKey(entry.tr))
                    keys[entry.tr] = entry.key;
            }
            foreach (var table in Resources.LoadAll<StringTable>("Localization"))
                if (table.TableCollectionName == TableName)
                    tables[table.LocaleIdentifier.Code] = table;
            LocalizationSettings.SelectedLocaleChanged += LocaleChanged;
        }

        static void LocaleChanged(Locale locale) => Changed?.Invoke();

        public static void Select(string code)
        {
            Initialize();
            var locale = LocalizationSettings.AvailableLocales.GetLocale(code);
            if (!locale)
                return;
            PlayerPrefs.SetString(PreferenceKey, locale.Identifier.Code);
            PlayerPrefs.Save();
            LocalizationSettings.SelectedLocale = locale;
        }

        public static bool TryKey(string source, out string key)
        {
            Initialize();
            key = null;
            return source != null && keys.TryGetValue(source, out key);
        }

        public static string Get(string source)
        {
            if (string.IsNullOrEmpty(source))
                return source;
            Initialize();
            if (!keys.TryGetValue(source, out var key))
                return source;
            var code = LocalizationSettings.SelectedLocale?.Identifier.Code ?? "ru";
            if (
                tables.TryGetValue(code, out var table)
                && table.GetEntry(key) is StringTableEntry entry
            )
                return entry.LocalizedValue;
            return source;
        }

        public static string Format(string source, params object[] args)
        {
            Initialize();
            var culture = LocalizationSettings.SelectedLocale?.Identifier.CultureInfo
                ?? CultureInfo.InvariantCulture;
            return string.Format(culture, Get(source), args);
        }

        public static void Set(TMP_Text label, string text)
        {
            if (!label)
                return;
            var binding = label.GetComponent<LocalizedLabel>();
            if (TryKey(text, out var key))
            {
                if (!binding)
                    binding = label.gameObject.AddComponent<LocalizedLabel>();
                binding.SetKey(label, key, text);
            }
            else
            {
                if (binding)
                    binding.Unbind();
                label.text = text;
            }
        }

        public static void UserText(TMP_Text label, string text)
        {
            var binding = label.GetComponent<LocalizedLabel>();
            if (binding)
                binding.Unbind();
            label.text = text;
        }

        public static string SearchKey(string text)
        {
            var result = new System.Text.StringBuilder();
            foreach (
                char c in (text ?? "")
                    .Trim()
                    .ToLowerInvariant()
                    .Normalize(System.Text.NormalizationForm.FormD)
            )
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                    result.Append(
                        c == 'ı' ? 'i'
                        : c == 'ё' ? 'е'
                        : c
                    );
            return result.ToString();
        }

        public static string ErrorMessage(Exception error)
        {
            Debug.LogException(error);
            return TryKey(error.Message, out _) ? Get(error.Message) : Get("Неизвестная ошибка");
        }

        public static string ConnectionReason(object reason)
        {
            Debug.Log("EasyCraft connection status: " + reason);
            return Get("Соединение прервано");
        }
    }

    [Serializable]
    public sealed class GameLocalesProvider : ILocalesProvider
    {
        [NonSerialized]
        List<Locale> locales;
        public List<Locale> Locales =>
            locales ??= new List<Locale>(Resources.LoadAll<Locale>("Localization"));

        public Locale GetLocale(LocaleIdentifier id) => Locales.Find(l => l.Identifier == id);

        public void AddLocale(Locale locale)
        {
            if (locale && !Locales.Contains(locale))
                Locales.Add(locale);
        }

        public bool RemoveLocale(Locale locale) => Locales.Remove(locale);
    }

    [Serializable]
    public sealed class SavedGameLocaleSelector : IStartupLocaleSelector
    {
        public Locale GetStartupLocale(ILocalesProvider available)
        {
            string fallback =
                Application.systemLanguage == SystemLanguage.Russian ? "ru"
                : Application.systemLanguage == SystemLanguage.Turkish ? "tr"
                : "en";
            return available.GetLocale(PlayerPrefs.GetString(GameText.PreferenceKey, fallback))
                ?? available.GetLocale("en");
        }
    }

    [Serializable]
    public sealed class GameTableProvider : ITableProvider
    {
        public AsyncOperationHandle<TTable> ProvideTableAsync<TTable>(string name, Locale locale)
            where TTable : LocalizationTable
        {
            if (name != GameText.TableName || typeof(TTable) != typeof(StringTable))
                return default;
            foreach (var table in Resources.LoadAll<StringTable>("Localization"))
                if (
                    table.TableCollectionName == name
                    && table.LocaleIdentifier == locale.Identifier
                )
                    return Addressables.ResourceManager.CreateCompletedOperation(
                        table as TTable,
                        null
                    );
            return default;
        }
    }
}
