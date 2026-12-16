using System.Windows;
using ScrcpyDeck.Models;
using ScrcpyDeck.UI.Localization;

namespace ScrcpyDeck.UI;

/// <summary>
/// Manages runtime UI localization for English (default) and Indonesian
/// via dynamic WPF resource dictionaries and helper methods for code-behind strings.
/// </summary>
public static class LocalizationManager
{
    private static ResourceDictionary? _activeDict;

    public static AppLanguage CurrentLanguage { get; private set; } = AppLanguage.English;

    public static event Action<AppLanguage>? LanguageChanged;

    public static string Tr(string english, string indonesian) =>
        CurrentLanguage == AppLanguage.Indonesian ? indonesian : english;

    public static string Get(string key)
    {
        if (Application.Current?.Resources[key] is string resourceValue)
        {
            return resourceValue;
        }

        return LocalizationCatalog.Lookup(key, CurrentLanguage);
    }

    public static void ApplyLanguage(AppLanguage language)
    {
        if (!Enum.IsDefined(typeof(AppLanguage), language))
        {
            language = AppLanguage.English;
        }

        CurrentLanguage = language;
        bool isId = language == AppLanguage.Indonesian;

        if (Application.Current is not null)
        {
            var dict = new ResourceDictionary();
            foreach (LocalizationCatalog.Entry entry in LocalizationCatalog.Entries)
            {
                dict[entry.Key] = isId ? entry.Indonesian : entry.English;
            }

            var merged = Application.Current.Resources.MergedDictionaries;
            if (_activeDict is not null)
            {
                merged.Remove(_activeDict);
            }

            merged.Add(dict);
            _activeDict = dict;
        }

        LanguageChanged?.Invoke(CurrentLanguage);
    }
}
