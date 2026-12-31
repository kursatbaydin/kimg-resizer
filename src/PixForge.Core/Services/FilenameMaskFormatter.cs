using System.Globalization;
using System.IO;
using System.Text;
using PixForge.Core.Models;

namespace PixForge.Core.Services;

public static class FilenameMaskFormatter
{
    private static readonly char[] InvalidChars = Path.GetInvalidFileNameChars();

    public static string FormatBaseName(
        string mask,
        string sourceFilePath,
        int outputWidth,
        int outputHeight,
        string outputExtensionWithoutDot,
        int sequenceIndex1Based,
        DateTime? timestamp = null)
    {
        var baseName = Path.GetFileNameWithoutExtension(sourceFilePath);
        var template = string.IsNullOrWhiteSpace(mask) ? "%F" : mask.Trim();
        var dateStr = (timestamp ?? DateTime.Now).ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        var seqStr = sequenceIndex1Based.ToString("D3", CultureInfo.InvariantCulture);
        var ext = outputExtensionWithoutDot.TrimStart('.').ToLowerInvariant();

        var sb = new StringBuilder(template.Length + 32);
        for (int i = 0; i < template.Length; i++)
        {
            if (template[i] == '%' && i + 1 < template.Length)
            {
                char token = char.ToUpperInvariant(template[i + 1]);
                switch (token)
                {
                    case 'F':
                        sb.Append(baseName);
                        i++;
                        continue;
                    case 'W':
                        sb.Append(outputWidth);
                        i++;
                        continue;
                    case 'H':
                        sb.Append(outputHeight);
                        i++;
                        continue;
                    case 'E':
                        sb.Append(ext);
                        i++;
                        continue;
                    case 'N':
                        sb.Append(seqStr);
                        i++;
                        continue;
                    case 'D':
                        sb.Append(dateStr);
                        i++;
                        continue;
                }
            }
            sb.Append(template[i]);
        }

        return SanitizeFileName(sb.ToString());
    }

    public static string ResolveOutputPath(
        string sourceFilePath,
        string? rootSourceFolder,
        int outputWidth,
        int outputHeight,
        string outputExtensionWithDot,
        int sequenceIndex1Based,
        ProcessingOptions options,
        out bool shouldSkip)
    {
        shouldSkip = false;
        var sourceDir = Path.GetDirectoryName(sourceFilePath) ?? ".";
        var extWithDot = outputExtensionWithDot.StartsWith('.') ? outputExtensionWithDot : "." + outputExtensionWithDot;
        var extNoDot = extWithDot.TrimStart('.');

        string targetDir = options.OutputAction switch
        {
            OutputAction.OverwriteOriginal => sourceDir,
            OutputAction.SameFolderWithMask => sourceDir,
            OutputAction.SubfolderNextToSource => Path.Combine(
                sourceDir,
                SanitizeFileName(string.IsNullOrWhiteSpace(options.SubfolderName) ? "cikti" : options.SubfolderName)),
            OutputAction.CopyToFolder => ResolveCopyFolder(sourceDir, rootSourceFolder, options),
            _ => sourceDir
        };

        string formattedBase;
        if (options.OutputAction == OutputAction.OverwriteOriginal)
        {
            formattedBase = Path.GetFileNameWithoutExtension(sourceFilePath);
        }
        else
        {
            formattedBase = FormatBaseName(
                options.FilenameMask,
                sourceFilePath,
                outputWidth,
                outputHeight,
                extNoDot,
                sequenceIndex1Based);
        }

        string candidate = Path.Combine(targetDir, formattedBase + extWithDot.ToLowerInvariant());

        if (options.OutputAction == OutputAction.OverwriteOriginal)
        {
            return candidate;
        }

        // Prevent overwriting the exact source file unintentionally in SameFolderWithMask mode
        bool sameAsSource = string.Equals(
            Path.GetFullPath(candidate),
            Path.GetFullPath(sourceFilePath),
            StringComparison.OrdinalIgnoreCase);

        if (File.Exists(candidate) || sameAsSource)
        {
            switch (options.CollisionMode)
            {
                case CollisionMode.Skip:
                    shouldSkip = true;
                    return candidate;
                case CollisionMode.Overwrite:
                    if (!sameAsSource)
                    {
                        return candidate;
                    }
                    break; // Fall through to auto-number so source isn't clobbered unexpectedly
                case CollisionMode.AutoNumber:
                    break;
            }

            int counter = 1;
            while (true)
            {
                var numbered = Path.Combine(targetDir, $"{formattedBase}_{counter}{extWithDot.ToLowerInvariant()}");
                if (!File.Exists(numbered) &&
                    !string.Equals(Path.GetFullPath(numbered), Path.GetFullPath(sourceFilePath), StringComparison.OrdinalIgnoreCase))
                {
                    return numbered;
                }
                counter++;
            }
        }

        return candidate;
    }

    private static string ResolveCopyFolder(string sourceDir, string? rootSourceFolder, ProcessingOptions options)
    {
        var baseDest = string.IsNullOrWhiteSpace(options.DestinationFolder)
            ? Path.Combine(sourceDir, "cikti")
            : options.DestinationFolder;

        if (options.PreserveFolderStructure && !string.IsNullOrWhiteSpace(rootSourceFolder))
        {
            try
            {
                var rel = Path.GetRelativePath(rootSourceFolder, sourceDir);
                if (!string.IsNullOrEmpty(rel) && rel != "." && !rel.StartsWith("..", StringComparison.Ordinal))
                {
                    return Path.Combine(baseDest, rel);
                }
            }
            catch
            {
                // Different drive or invalid path -> flatten
            }
        }

        return baseDest;
    }

    public static string SanitizeFileName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return "gorsel";
        }

        var sb = new StringBuilder(name.Length);
        foreach (char c in name)
        {
            sb.Append(Array.IndexOf(InvalidChars, c) >= 0 ? '_' : c);
        }

        var cleaned = sb.ToString().Trim().TrimEnd('.');
        return string.IsNullOrWhiteSpace(cleaned) ? "gorsel" : cleaned;
    }
}
