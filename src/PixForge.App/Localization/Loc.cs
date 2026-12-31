using System.Windows;
using PixForge.Core.Services;

namespace PixForge.App.Localization;

public static class Loc
{
    public static string CurrentLanguage { get; private set; } = "en";

    public static bool IsTurkish =>
        string.Equals(CurrentLanguage, "tr", StringComparison.OrdinalIgnoreCase);

    public static string Get(string key)
    {
        if (Application.Current?.TryFindResource(key) is string value)
        {
            return value;
        }
        return key;
    }

    public static void ApplyLanguage(string langCode)
    {
        var normalized = AppSettingsManager.NormalizeLanguage(langCode);
        CurrentLanguage = normalized;

        var merged = Application.Current?.Resources.MergedDictionaries;
        if (merged is not null && merged.Count > 1)
        {
            var uri = new Uri(
                normalized == "tr" ? "Localization/Strings.tr.xaml" : "Localization/Strings.en.xaml",
                UriKind.Relative);
            merged[1] = new ResourceDictionary { Source = uri };
        }
    }
}
