using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using PixForge.Core.Models;

namespace PixForge.Core.Services;

public sealed class ProfileManager
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _profilesPath;
    private readonly string? _legacyProfilesPath;

    public ProfileManager(string? customPath = null)
    {
        if (!string.IsNullOrWhiteSpace(customPath))
        {
            _profilesPath = customPath;
        }
        else
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            _profilesPath = Path.Combine(appData, "KimgResizer", "profiles.json");
            _legacyProfilesPath = Path.Combine(appData, "PixForgeResizer", "profiles.json");
        }
    }

    public static List<ProcessingOptions> GetBuiltInProfiles() =>
    [
        new ProcessingOptions
        {
            ProfileName = "Web Hızlı Optimize 1920px (WebP)",
            ResizeMode = ResizeMode.Fit,
            Width = 1920,
            Height = 1920,
            SizeUnit = SizeUnit.Pixels,
            DontEnlarge = true,
            OutputFormat = OutputFormat.WebP,
            Quality = 82,
            Lossless = false,
            StripExifAndMetadata = true,
            StripAiLabelsAndC2pa = true,
            CleanPixelReencode = true,
            ConvertAndKeepSrgbProfile = true,
            AutoOrient = true,
            SubfolderName = "web_webp"
        },
        new ProcessingOptions
        {
            ProfileName = "E Ticaret Kare 2000px (Beyaz Boşluk + WebP)",
            ResizeMode = ResizeMode.PadToCanvas,
            Width = 2000,
            Height = 2000,
            SizeUnit = SizeUnit.Pixels,
            AutoSquareFromLongestSide = false,
            DontEnlarge = false,
            PadBackgroundMode = PadBackgroundMode.White,
            PadCustomHex = "#FFFFFF",
            PadMarginPercent = 4.0,
            OutputFormat = OutputFormat.WebP,
            Quality = 88,
            Lossless = false,
            StripExifAndMetadata = true,
            StripAiLabelsAndC2pa = true,
            CleanPixelReencode = true,
            ConvertAndKeepSrgbProfile = true,
            AutoOrient = true,
            SubfolderName = "cikti"
        },
        new ProcessingOptions
        {
            ProfileName = "AVIF Ultra Sıkıştırma 1600px",
            ResizeMode = ResizeMode.Fit,
            Width = 1600,
            Height = 1600,
            SizeUnit = SizeUnit.Pixels,
            DontEnlarge = true,
            OutputFormat = OutputFormat.Avif,
            Quality = 75,
            Lossless = false,
            StripExifAndMetadata = true,
            StripAiLabelsAndC2pa = true,
            CleanPixelReencode = true,
            ConvertAndKeepSrgbProfile = true,
            AutoOrient = true,
            SubfolderName = "avif"
        },
        new ProcessingOptions
        {
            ProfileName = "Otomatik 1:1 Kare (Köşe Rengi + WebP)",
            ResizeMode = ResizeMode.PadToCanvas,
            Width = 2000,
            Height = 2000,
            SizeUnit = SizeUnit.Pixels,
            AutoSquareFromLongestSide = true,
            DontEnlarge = true,
            PadBackgroundMode = PadBackgroundMode.AutoCorner,
            PadMarginPercent = 0.0,
            OutputFormat = OutputFormat.WebP,
            Quality = 90,
            Lossless = false,
            StripExifAndMetadata = true,
            StripAiLabelsAndC2pa = true,
            CleanPixelReencode = true,
            ConvertAndKeepSrgbProfile = true,
            AutoOrient = true,
            SubfolderName = "kare"
        },
        new ProcessingOptions
        {
            ProfileName = "Sadece EXIF ve AI İzi Temizle",
            ResizeMode = ResizeMode.KeepOriginal,
            OutputFormat = OutputFormat.SameAsOriginal,
            Quality = 95,
            Lossless = false,
            StripExifAndMetadata = true,
            StripAiLabelsAndC2pa = true,
            CleanPixelReencode = true,
            ConvertAndKeepSrgbProfile = true,
            AutoOrient = true,
            SubfolderName = "temiz"
        },
        new ProcessingOptions
        {
            ProfileName = "Sadece Boyutlandır (Format Aynı + Üzerine Yaz)",
            ResizeMode = ResizeMode.Fit,
            Width = 1920,
            Height = 1920,
            SizeUnit = SizeUnit.Pixels,
            DontEnlarge = true,
            OutputFormat = OutputFormat.SameAsOriginal,
            Quality = 90,
            Lossless = false,
            OutputAction = OutputAction.OverwriteOriginal,
            StripExifAndMetadata = true,
            StripAiLabelsAndC2pa = true,
            CleanPixelReencode = true,
            ConvertAndKeepSrgbProfile = true,
            AutoOrient = true
        }
    ];

    public List<ProcessingOptions> LoadProfiles()
    {
        try
        {
            var readPath = File.Exists(_profilesPath)
                ? _profilesPath
                : (_legacyProfilesPath is not null && File.Exists(_legacyProfilesPath) ? _legacyProfilesPath : null);

            if (readPath is null)
            {
                return GetBuiltInProfiles();
            }

            var json = File.ReadAllText(readPath);
            var loaded = JsonSerializer.Deserialize<List<ProcessingOptions>>(json, JsonOptions);
            if (loaded is null || loaded.Count == 0)
            {
                return GetBuiltInProfiles();
            }
            return loaded;
        }
        catch
        {
            return GetBuiltInProfiles();
        }
    }

    public void SaveProfiles(IEnumerable<ProcessingOptions> profiles)
    {
        var dir = Path.GetDirectoryName(_profilesPath);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var json = JsonSerializer.Serialize(profiles.ToList(), JsonOptions);
        File.WriteAllText(_profilesPath, json);
    }
}
