using System.IO;
using System.Text.Json;

namespace PixForge.Core.Services;

public sealed class AppSettings
{
    public string Language { get; set; } = "en";
    public bool IsDarkTheme { get; set; } = true;
}

public sealed class AppSettingsManager
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private readonly string _settingsPath;

    public AppSettingsManager(string? customPath = null)
    {
        if (!string.IsNullOrWhiteSpace(customPath))
        {
            _settingsPath = customPath;
        }
        else
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            _settingsPath = Path.Combine(appData, "KimgResizer", "settings.json");
        }
    }

    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(_settingsPath))
            {
                return new AppSettings();
            }

            var json = File.ReadAllText(_settingsPath);
            var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
            settings.Language = NormalizeLanguage(settings.Language);
            return settings;
        }
        catch
        {
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        try
        {
            settings.Language = NormalizeLanguage(settings.Language);
            var dir = Path.GetDirectoryName(_settingsPath);
            if (!string.IsNullOrWhiteSpace(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var json = JsonSerializer.Serialize(settings, JsonOptions);
            File.WriteAllText(_settingsPath, json);
        }
        catch
        {
            // Failing to persist UI preferences should never crash the app
        }
    }

    public static string NormalizeLanguage(string? code) =>
        string.Equals(code?.Trim(), "tr", StringComparison.OrdinalIgnoreCase) ? "tr" : "en";
}
