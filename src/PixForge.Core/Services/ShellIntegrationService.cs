using Microsoft.Win32;

namespace PixForge.Core.Services;

public static class ShellIntegrationService
{
    private const string ImageKeyPath = @"Software\Classes\SystemFileAssociations\image\shell\KimgResizer";
    private const string DirectoryKeyPath = @"Software\Classes\Directory\shell\KimgResizer";
    private const string LegacyImageKeyPath = @"Software\Classes\SystemFileAssociations\image\shell\PixForgeResizer";
    private const string LegacyDirectoryKeyPath = @"Software\Classes\Directory\shell\PixForgeResizer";
    private const string MenuText = "Kimg Resizer ile Düzenle";

    public static bool IsRegistered()
    {
        try
        {
            using var imgKey = Registry.CurrentUser.OpenSubKey(ImageKeyPath);
            using var dirKey = Registry.CurrentUser.OpenSubKey(DirectoryKeyPath);
            return imgKey is not null && dirKey is not null;
        }
        catch
        {
            return false;
        }
    }

    public static void Register(string exePath)
    {
        // Clean up any legacy PixForgeResizer shell menu entries
        Registry.CurrentUser.DeleteSubKeyTree(LegacyImageKeyPath, throwOnMissingSubKey: false);
        Registry.CurrentUser.DeleteSubKeyTree(LegacyDirectoryKeyPath, throwOnMissingSubKey: false);

        var command = $"\"{exePath}\" \"%1\"";
        var icon = $"\"{exePath}\",0";

        using (var imgKey = Registry.CurrentUser.CreateSubKey(ImageKeyPath))
        {
            imgKey.SetValue(null, MenuText);
            imgKey.SetValue("Icon", icon);
            using var cmdKey = imgKey.CreateSubKey("command");
            cmdKey.SetValue(null, command);
        }

        using (var dirKey = Registry.CurrentUser.CreateSubKey(DirectoryKeyPath))
        {
            dirKey.SetValue(null, MenuText);
            dirKey.SetValue("Icon", icon);
            using var cmdKey = dirKey.CreateSubKey("command");
            cmdKey.SetValue(null, command);
        }
    }

    public static void Unregister()
    {
        Registry.CurrentUser.DeleteSubKeyTree(ImageKeyPath, throwOnMissingSubKey: false);
        Registry.CurrentUser.DeleteSubKeyTree(DirectoryKeyPath, throwOnMissingSubKey: false);
        Registry.CurrentUser.DeleteSubKeyTree(LegacyImageKeyPath, throwOnMissingSubKey: false);
        Registry.CurrentUser.DeleteSubKeyTree(LegacyDirectoryKeyPath, throwOnMissingSubKey: false);
    }
}
