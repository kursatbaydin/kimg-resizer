using System.IO;
using ImageMagick;
using ImageMagick.Drawing;
using PixForge.Core.Models;

namespace PixForge.Core.Services;

public static class ImageProcessor
{
    public static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp", ".avif", ".bmp",
        ".tif", ".tiff", ".gif", ".heic", ".heif", ".ico", ".jfif"
    };

    public static bool IsSupportedImage(string path)
    {
        var ext = Path.GetExtension(path);
        return !string.IsNullOrEmpty(ext) && SupportedExtensions.Contains(ext);
    }

    public static string GetExtensionForFormat(OutputFormat format, string sourcePath, bool preserveExactExtension = false)
    {
        return format switch
        {
            OutputFormat.WebP => ".webp",
            OutputFormat.Avif => ".avif",
            OutputFormat.Jpeg => ".jpg",
            OutputFormat.Png => ".png",
            OutputFormat.Bmp => ".bmp",
            OutputFormat.Tiff => ".tiff",
            OutputFormat.Ico => ".ico",
            OutputFormat.SameAsOriginal => NormalizeOriginalExtension(Path.GetExtension(sourcePath), preserveExactExtension),
            _ => ".webp"
        };
    }

    private static string NormalizeOriginalExtension(string ext, bool preserveExactExtension)
    {
        if (string.IsNullOrWhiteSpace(ext)) return ".png";
        var lower = ext.ToLowerInvariant();
        if (preserveExactExtension)
        {
            return lower switch
            {
                ".heic" or ".heif" => ".jpg",
                _ => lower
            };
        }
        return lower switch
        {
            ".jpeg" => ".jpg",
            ".jfif" => ".jpg",
            ".heic" or ".heif" => ".jpg",
            _ => lower
        };
    }

    public static MagickFormat ResolveMagickFormat(OutputFormat format, string sourcePath)
    {
        return format switch
        {
            OutputFormat.WebP => MagickFormat.WebP,
            OutputFormat.Avif => MagickFormat.Avif,
            OutputFormat.Jpeg => MagickFormat.Jpeg,
            OutputFormat.Png => MagickFormat.Png,
            OutputFormat.Bmp => MagickFormat.Bmp,
            OutputFormat.Tiff => MagickFormat.Tiff,
            OutputFormat.Ico => MagickFormat.Ico,
            OutputFormat.SameAsOriginal => Path.GetExtension(sourcePath).ToLowerInvariant() switch
            {
                ".jpg" or ".jpeg" or ".jfif" => MagickFormat.Jpeg,
                ".png" => MagickFormat.Png,
                ".webp" => MagickFormat.WebP,
                ".avif" => MagickFormat.Avif,
                ".bmp" => MagickFormat.Bmp,
                ".tif" or ".tiff" => MagickFormat.Tiff,
                ".ico" => MagickFormat.Ico,
                ".gif" => MagickFormat.Gif,
                _ => MagickFormat.Jpeg
            },
            _ => MagickFormat.WebP
        };
    }

    public static bool FormatSupportsAlpha(MagickFormat format) =>
        format is MagickFormat.Png or MagickFormat.WebP or MagickFormat.Avif
               or MagickFormat.Tiff or MagickFormat.Ico or MagickFormat.Gif;

    public static (int Width, int Height) GetImageDimensions(string inputPath)
    {
        using var fs = new FileStream(inputPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var info = new MagickImageInfo(fs);
        return ((int)info.Width, (int)info.Height);
    }

    public static byte[] GenerateThumbnailPng(string inputPath, int maxSide = 72)
    {
        using var fs = new FileStream(inputPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var readSettings = new MagickReadSettings();
        var ext = Path.GetExtension(inputPath).ToLowerInvariant();
        if (ext is ".jpg" or ".jpeg" or ".jfif")
        {
            readSettings.SetDefine(MagickFormat.Jpeg, "size", $"{maxSide * 3}x{maxSide * 3}");
        }

        using var img = new MagickImage(fs, readSettings);
        img.AutoOrient();
        img.Thumbnail(new MagickGeometry((uint)maxSide, (uint)maxSide) { IgnoreAspectRatio = false });

        try
        {
            if (img.ColorSpace is ColorSpace.CMYK or ColorSpace.CMY || img.GetColorProfile() is not null)
            {
                img.TransformColorSpace(ColorProfiles.SRGB);
            }
        }
        catch
        {
            img.ColorSpace = ColorSpace.sRGB;
        }

        img.Strip();
        img.ColorSpace = ColorSpace.sRGB;
        img.Depth = 8;

        using var ms = new MemoryStream();
        img.Write(ms, MagickFormat.Png32);
        return ms.ToArray();
    }

    public static ProcessResult ProcessFile(
        string inputPath,
        string? rootSourceFolder,
        int sequenceIndex1Based,
        ProcessingOptions options,
        CancellationToken ct = default)
    {
        long origBytes = 0;
        int origW = 0;
        int origH = 0;

        try
        {
            ct.ThrowIfCancellationRequested();

            var fi = new FileInfo(inputPath);
            if (!fi.Exists)
            {
                return new ProcessResult
                {
                    InputPath = inputPath,
                    Success = false,
                    ErrorMessage = "Dosya bulunamadı."
                };
            }
            origBytes = fi.Length;

            var targetFormat = ResolveMagickFormat(options.OutputFormat, inputPath);
            var targetExt = GetExtensionForFormat(
                options.OutputFormat,
                inputPath,
                preserveExactExtension: options.OutputAction == OutputAction.OverwriteOriginal);
            bool supportsAlpha = FormatSupportsAlpha(targetFormat);

            MagickImage loaded;
            using (var fs = new FileStream(inputPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                loaded = new MagickImage(fs);
            }
            using var loadedGuard = loaded;
            origW = (int)loaded.Width;
            origH = (int)loaded.Height;

            MagickImage working = TransformPipeline(loaded, options, supportsAlpha, ct);
            try
            {
                int outW = (int)working.Width;
                int outH = (int)working.Height;

                string outputPath = FilenameMaskFormatter.ResolveOutputPath(
                    inputPath,
                    rootSourceFolder,
                    outW,
                    outH,
                    targetExt,
                    sequenceIndex1Based,
                    options,
                    out bool shouldSkip);

                if (shouldSkip)
                {
                    return new ProcessResult
                    {
                        InputPath = inputPath,
                        OutputPath = outputPath,
                        Success = true,
                        Skipped = true,
                        OriginalBytes = origBytes,
                        OutputBytes = origBytes,
                        OriginalWidth = origW,
                        OriginalHeight = origH,
                        OutputWidth = outW,
                        OutputHeight = outH
                    };
                }

                var outDir = Path.GetDirectoryName(outputPath);
                if (!string.IsNullOrWhiteSpace(outDir))
                {
                    Directory.CreateDirectory(outDir);
                }

                // Clean metadata / C2PA / AI traces via pixel-only re-encode
                if (options.StripExifAndMetadata || options.StripAiLabelsAndC2pa)
                {
                    var bgFallback = ResolvePadColor(working, options, supportsAlpha);
                    var clean = StripAndReencodePixels(working, options, targetFormat, supportsAlpha, bgFallback);
                    if (!ReferenceEquals(clean, working))
                    {
                        working.Dispose();
                        working = clean;
                    }
                }

                if (options.OverrideDpi && options.Dpi > 0)
                {
                    working.Density = new Density(options.Dpi, options.Dpi, DensityUnit.PixelsPerInch);
                }

                // ICO max dimension is 256x256
                if (targetFormat == MagickFormat.Ico && (working.Width > 256 || working.Height > 256))
                {
                    working.Resize(new MagickGeometry(256, 256) { IgnoreAspectRatio = false });
                }

                outW = (int)working.Width;
                outH = (int)working.Height;

                ct.ThrowIfCancellationRequested();

                byte[] encodedBytes = EncodeToBytes(working, targetFormat, options);

                // Atomic write when overwriting or writing next to source
                bool overwritingSame = string.Equals(
                    Path.GetFullPath(outputPath),
                    Path.GetFullPath(inputPath),
                    StringComparison.OrdinalIgnoreCase);

                if (overwritingSame)
                {
                    var tmpPath = outputPath + ".pf_tmp_" + Guid.NewGuid().ToString("N")[..8];
                    try
                    {
                        File.WriteAllBytes(tmpPath, encodedBytes);
                        File.Move(tmpPath, outputPath, overwrite: true);
                    }
                    finally
                    {
                        if (File.Exists(tmpPath))
                        {
                            try { File.Delete(tmpPath); } catch { }
                        }
                    }
                }
                else
                {
                    File.WriteAllBytes(outputPath, encodedBytes);
                }

                return new ProcessResult
                {
                    InputPath = inputPath,
                    OutputPath = outputPath,
                    Success = true,
                    OriginalBytes = origBytes,
                    OutputBytes = encodedBytes.LongLength,
                    OriginalWidth = origW,
                    OriginalHeight = origH,
                    OutputWidth = outW,
                    OutputHeight = outH
                };
            }
            finally
            {
                working.Dispose();
            }
        }
        catch (OperationCanceledException)
        {
            return new ProcessResult
            {
                InputPath = inputPath,
                Success = false,
                ErrorMessage = "İptal edildi.",
                OriginalBytes = origBytes,
                OriginalWidth = origW,
                OriginalHeight = origH
            };
        }
        catch (Exception ex)
        {
            return new ProcessResult
            {
                InputPath = inputPath,
                Success = false,
                ErrorMessage = ex.Message,
                OriginalBytes = origBytes,
                OriginalWidth = origW,
                OriginalHeight = origH
            };
        }
    }

    public static PreviewResult RenderPreview(string inputPath, ProcessingOptions options, int maxPreviewSize = 480)
    {
        var targetFormat = ResolveMagickFormat(options.OutputFormat, inputPath);
        var targetExt = GetExtensionForFormat(options.OutputFormat, inputPath);
        bool supportsAlpha = FormatSupportsAlpha(targetFormat);

        using var fs = new FileStream(inputPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var loaded = new MagickImage(fs);
        using var processed = TransformPipeline(loaded, options, supportsAlpha, CancellationToken.None);

        int predictedW = (int)processed.Width;
        int predictedH = (int)processed.Height;

        if (processed.Width > maxPreviewSize || processed.Height > maxPreviewSize)
        {
            processed.Resize(new MagickGeometry((uint)maxPreviewSize, (uint)maxPreviewSize)
            {
                IgnoreAspectRatio = false
            });
        }

        processed.Format = MagickFormat.Png;
        using var ms = new MemoryStream();
        processed.Write(ms, MagickFormat.Png);

        return new PreviewResult
        {
            PngBytes = ms.ToArray(),
            PredictedWidth = predictedW,
            PredictedHeight = predictedH,
            OutputExtension = targetExt
        };
    }

    private static MagickImage TransformPipeline(
        MagickImage source,
        ProcessingOptions options,
        bool supportsAlpha,
        CancellationToken ct)
    {
        var image = (MagickImage)source.Clone();

        // 1. AutoOrient BEFORE EXIF is stripped!
        if (options.AutoOrient)
        {
            image.AutoOrient();
        }

        // 2. Manual rotate / flip
        if (options.RotationDegrees is 90 or 180 or 270)
        {
            image.Rotate(options.RotationDegrees);
        }
        if (options.FlipHorizontal) image.Flop();
        if (options.FlipVertical) image.Flip();

        // 3. Convert non-sRGB color space (e.g. Display P3 / CMYK / AdobeRGB) cleanly to sRGB
        if (options.ConvertAndKeepSrgbProfile)
        {
            try
            {
                if (image.GetColorProfile() is not null)
                {
                    image.TransformColorSpace(ColorProfiles.SRGB);
                }
                else if (image.ColorSpace is ColorSpace.CMYK or ColorSpace.CMY)
                {
                    image.TransformColorSpace(ColorProfiles.SRGB);
                }
                else
                {
                    image.ColorSpace = ColorSpace.sRGB;
                }
            }
            catch
            {
                image.ColorSpace = ColorSpace.sRGB;
            }
        }

        ct.ThrowIfCancellationRequested();

        // 4. Resample filter
        image.FilterType = MapFilter(options.Filter);

        // 5. Resize / Pad-to-Square / Crop / Stretch
        switch (options.ResizeMode)
        {
            case ResizeMode.KeepOriginal:
                break;

            case ResizeMode.Fit:
            {
                var (tw, th) = ComputeTargetDimensions(image, options);
                if (!options.DontEnlarge || image.Width > tw || image.Height > th)
                {
                    image.Resize(new MagickGeometry(tw, th) { IgnoreAspectRatio = false });
                }
                break;
            }

            case ResizeMode.Stretch:
            {
                var (tw, th) = ComputeTargetDimensions(image, options);
                if (!options.DontEnlarge || image.Width > tw || image.Height > th)
                {
                    image.Resize(new MagickGeometry(tw, th) { IgnoreAspectRatio = true });
                }
                break;
            }

            case ResizeMode.FillCrop:
            {
                var (tw, th) = ComputeTargetDimensions(image, options);
                if (!options.DontEnlarge || image.Width >= tw || image.Height >= th)
                {
                    image.Resize(new MagickGeometry(tw, th) { FillArea = true });
                }
                image.Extent(tw, th, Gravity.Center, MagickColors.Transparent);
                if (!supportsAlpha)
                {
                    FlattenOnColor(image, MagickColors.White);
                }
                break;
            }

            case ResizeMode.PadToCanvas:
            {
                uint tw, th;
                if (options.AutoSquareFromLongestSide)
                {
                    uint side = Math.Max(image.Width, image.Height);
                    tw = side;
                    th = side;
                }
                else
                {
                    (tw, th) = ComputeTargetDimensions(image, options);
                }

                // Sample pad background color BEFORE resizing so corner sampling reads true original edges
                var padColor = ResolvePadColor(image, options, supportsAlpha);

                double marginPct = Math.Clamp(options.PadMarginPercent, 0, 40);
                uint innerW = Math.Max(1u, (uint)Math.Round(tw * (1.0 - 2.0 * marginPct / 100.0)));
                uint innerH = Math.Max(1u, (uint)Math.Round(th * (1.0 - 2.0 * marginPct / 100.0)));

                if (!options.DontEnlarge || image.Width > innerW || image.Height > innerH)
                {
                    image.Resize(new MagickGeometry(innerW, innerH) { IgnoreAspectRatio = false });
                }

                if (padColor.A == 0 && supportsAlpha)
                {
                    image.Alpha(AlphaOption.Set);
                }
                else if (!supportsAlpha || padColor.A == byte.MaxValue)
                {
                    // Flatten existing transparency onto pad color if output lacks alpha or solid background
                    if (image.HasAlpha && !supportsAlpha)
                    {
                        FlattenOnColor(image, padColor);
                    }
                }

                image.BackgroundColor = padColor;
                image.Extent(tw, th, Gravity.Center, padColor);
                break;
            }
        }

        // 6. Watermark
        if (options.WatermarkType != WatermarkType.None)
        {
            ApplyWatermark(image, options);
        }

        // If target format has no alpha channel, flatten onto white (or pad color)
        if (!supportsAlpha && image.HasAlpha)
        {
            var bg = options.ResizeMode == ResizeMode.PadToCanvas
                ? ResolvePadColor(image, options, false)
                : MagickColors.White;
            FlattenOnColor(image, bg);
        }

        return image;
    }

    private static (uint Width, uint Height) ComputeTargetDimensions(MagickImage image, ProcessingOptions options)
    {
        if (options.SizeUnit == SizeUnit.Percent)
        {
            double pctW = Math.Clamp(options.Width, 1, 1000) / 100.0;
            double pctH = Math.Clamp(options.Height, 1, 1000) / 100.0;
            return (
                Math.Max(1u, (uint)Math.Round(image.Width * pctW)),
                Math.Max(1u, (uint)Math.Round(image.Height * pctH))
            );
        }

        return (
            Math.Max(1u, (uint)Math.Clamp(options.Width, 1, 16384)),
            Math.Max(1u, (uint)Math.Clamp(options.Height, 1, 16384))
        );
    }

    private static MagickColor ResolvePadColor(MagickImage image, ProcessingOptions options, bool supportsAlpha)
    {
        return options.PadBackgroundMode switch
        {
            PadBackgroundMode.White => MagickColors.White,
            PadBackgroundMode.Black => MagickColors.Black,
            PadBackgroundMode.Transparent => supportsAlpha ? MagickColors.Transparent : MagickColors.White,
            PadBackgroundMode.AutoCorner => SampleCornerAverageColor(image, supportsAlpha),
            PadBackgroundMode.CustomHex => ParseHexColor(options.PadCustomHex),
            _ => MagickColors.White
        };
    }

    private static MagickColor SampleCornerAverageColor(MagickImage image, bool supportsAlpha)
    {
        try
        {
            int w = (int)image.Width;
            int h = (int)image.Height;
            if (w <= 0 || h <= 0) return MagickColors.White;

            using var pixels = image.GetPixelsUnsafe();
            (int X, int Y)[] corners =
            [
                (0, 0),
                (w - 1, 0),
                (0, h - 1),
                (w - 1, h - 1)
            ];

            int rSum = 0, gSum = 0, bSum = 0, count = 0;
            foreach (var (x, y) in corners)
            {
                var c = pixels.GetPixel(x, y).ToColor();
                if (c is null) continue;
                if (c.A < 250) continue; // Ignore transparent corners
                rSum += c.R;
                gSum += c.G;
                bSum += c.B;
                count++;
            }

            if (count == 0)
            {
                return supportsAlpha ? MagickColors.Transparent : MagickColors.White;
            }

            return new MagickColor(
                (byte)Math.Round(rSum / (double)count),
                (byte)Math.Round(gSum / (double)count),
                (byte)Math.Round(bSum / (double)count),
                byte.MaxValue);
        }
        catch
        {
            return MagickColors.White;
        }
    }

    private static MagickColor ParseHexColor(string? hex)
    {
        if (string.IsNullOrWhiteSpace(hex)) return MagickColors.White;
        var clean = hex.Trim();
        if (!clean.StartsWith('#')) clean = "#" + clean;
        try
        {
            return new MagickColor(clean);
        }
        catch
        {
            return MagickColors.White;
        }
    }

    private static void FlattenOnColor(MagickImage image, MagickColor color)
    {
        if (color.A < byte.MaxValue)
        {
            color = new MagickColor(color.R, color.G, color.B, byte.MaxValue);
        }
        image.BackgroundColor = color;
        image.Alpha(AlphaOption.Remove);
    }

    private static void ApplyWatermark(MagickImage image, ProcessingOptions options)
    {
        double opacityFactor = Math.Clamp(options.WatermarkOpacity, 0, 100) / 100.0;
        if (opacityFactor <= 0) return;

        var gravity = MapGravity(options.WatermarkPosition);
        int margin = Math.Max(0, options.WatermarkMarginPx);

        if (options.WatermarkType == WatermarkType.Image &&
            !string.IsNullOrWhiteSpace(options.WatermarkImagePath) &&
            File.Exists(options.WatermarkImagePath))
        {
            using var logo = new MagickImage(options.WatermarkImagePath);
            double scale = Math.Clamp(options.WatermarkScalePercent, 3, 80) / 100.0;
            uint targetW = Math.Max(1u, (uint)Math.Round(image.Width * scale));
            logo.Resize(new MagickGeometry(targetW, targetW) { IgnoreAspectRatio = false });
            logo.Alpha(AlphaOption.Set);
            logo.Evaluate(Channels.Alpha, EvaluateOperator.Multiply, opacityFactor);

            image.Composite(logo, gravity, margin, margin, CompositeOperator.Over);
        }
        else if (options.WatermarkType == WatermarkType.Text &&
                 !string.IsNullOrWhiteSpace(options.WatermarkText))
        {
            double fontSize = Math.Max(12, image.Width * (Math.Clamp(options.WatermarkScalePercent, 3, 60) / 300.0));
            byte alpha = (byte)Math.Round(opacityFactor * 255);
            byte shadowAlpha = (byte)Math.Round(opacityFactor * 140);

            // Subtle dark shadow for contrast on bright backgrounds
            new Drawables()
                .Font("Segoe UI")
                .FontPointSize(fontSize)
                .Gravity(gravity)
                .FillColor(new MagickColor(0, 0, 0, shadowAlpha))
                .Text(margin + 2, margin + 2, options.WatermarkText)
                .FillColor(new MagickColor(255, 255, 255, alpha))
                .Text(margin, margin, options.WatermarkText)
                .Draw(image);
        }
    }

    private static MagickImage StripAndReencodePixels(
        MagickImage source,
        ProcessingOptions options,
        MagickFormat targetFormat,
        bool supportsAlpha,
        MagickColor bgFallback)
    {
        MagickImage clean;

        if (options.CleanPixelReencode)
        {
            bool keepAlpha = supportsAlpha && source.HasAlpha;
            if (!keepAlpha && source.HasAlpha)
            {
                FlattenOnColor(source, bgFallback);
            }

            var mapping = keepAlpha ? PixelMapping.RGBA : PixelMapping.RGB;
            using var pixels = source.GetPixelsUnsafe();
            byte[] rawBytes = pixels.ToByteArray(mapping)
                ?? throw new InvalidOperationException("Ham piksel verisi okunamadı.");

            var readSettings = new PixelReadSettings(source.Width, source.Height, StorageType.Char, mapping);
            clean = new MagickImage(rawBytes, readSettings);
            clean.ColorSpace = ColorSpace.sRGB;
            clean.Density = source.Density;
        }
        else
        {
            clean = source;
        }

        // Remove every metadata profile & attribute
        clean.Strip();
        foreach (var attrName in clean.AttributeNames.ToList())
        {
            clean.RemoveAttribute(attrName);
        }

        if (options.ConvertAndKeepSrgbProfile && targetFormat != MagickFormat.Bmp)
        {
            clean.SetProfile(ColorProfiles.SRGB);
        }

        // Explicitly block PNG metadata / text / C2PA chunks at encode time
        if (targetFormat == MagickFormat.Png)
        {
            clean.Settings.SetDefine(MagickFormat.Png, "exclude-chunk", "tEXt,iTXt,zTXt,eXIf,tIME,caBX");
        }

        return clean;
    }

    private static byte[] EncodeToBytes(MagickImage image, MagickFormat format, ProcessingOptions options)
    {
        image.Format = format;
        ConfigureFormatSettings(image, format, options.Quality, options.Lossless);

        bool canUseTargetKb = options.UseTargetFileSizeKb &&
                              options.TargetFileSizeKb > 0 &&
                              !options.Lossless &&
                              format is MagickFormat.Jpeg or MagickFormat.WebP or MagickFormat.Avif;

        byte[] initial = WriteToBuffer(image, format);
        if (!canUseTargetKb)
        {
            return initial;
        }

        long targetBytes = options.TargetFileSizeKb * 1024L;
        if (initial.LongLength <= targetBytes)
        {
            return initial;
        }

        // Binary search quality between 15 and options.Quality (up to 6 tries)
        int low = 15;
        int high = Math.Max(low, options.Quality - 1);
        byte[] smallestAttempt = initial;
        byte[]? bestFit = null;

        for (int step = 0; step < 6 && low <= high; step++)
        {
            int mid = (low + high) / 2;
            ConfigureFormatSettings(image, format, mid, false);
            byte[] candidate = WriteToBuffer(image, format);

            if (candidate.LongLength < smallestAttempt.LongLength)
            {
                smallestAttempt = candidate;
            }

            if (candidate.LongLength <= targetBytes)
            {
                bestFit = candidate;
                low = mid + 1;
            }
            else
            {
                high = mid - 1;
            }
        }

        return bestFit ?? smallestAttempt;
    }

    private static void ConfigureFormatSettings(MagickImage image, MagickFormat format, int quality, bool lossless)
    {
        uint q = (uint)Math.Clamp(quality, 1, 100);
        switch (format)
        {
            case MagickFormat.WebP:
                if (lossless)
                {
                    image.Settings.SetDefine(MagickFormat.WebP, "lossless", "true");
                    image.Quality = 100;
                }
                else
                {
                    image.Settings.SetDefine(MagickFormat.WebP, "lossless", "false");
                    image.Settings.SetDefine(MagickFormat.WebP, "method", "4");
                    image.Quality = q;
                }
                break;

            case MagickFormat.Avif:
                image.Settings.SetDefine(MagickFormat.Avif, "speed", "6");
                if (lossless)
                {
                    image.Settings.SetDefine(MagickFormat.Avif, "lossless", "true");
                    image.Quality = 100;
                }
                else
                {
                    image.Settings.SetDefine(MagickFormat.Avif, "lossless", "false");
                    image.Quality = q;
                }
                break;

            case MagickFormat.Jpeg:
                image.Quality = q;
                break;

            case MagickFormat.Png:
                image.Settings.SetDefine(MagickFormat.Png, "exclude-chunk", "tEXt,iTXt,zTXt,eXIf,tIME,caBX");
                break;
        }
    }

    private static byte[] WriteToBuffer(MagickImage image, MagickFormat format)
    {
        using var ms = new MemoryStream();
        image.Write(ms, format);
        return ms.ToArray();
    }

    private static FilterType MapFilter(ResampleFilter filter) => filter switch
    {
        ResampleFilter.Lanczos => FilterType.Lanczos,
        ResampleFilter.Catrom => FilterType.Catrom,
        ResampleFilter.Mitchell => FilterType.Mitchell,
        ResampleFilter.Triangle => FilterType.Triangle,
        _ => FilterType.Lanczos
    };

    private static Gravity MapGravity(AnchorPosition pos) => pos switch
    {
        AnchorPosition.TopLeft => Gravity.Northwest,
        AnchorPosition.TopCenter => Gravity.North,
        AnchorPosition.TopRight => Gravity.Northeast,
        AnchorPosition.MiddleLeft => Gravity.West,
        AnchorPosition.Center => Gravity.Center,
        AnchorPosition.MiddleRight => Gravity.East,
        AnchorPosition.BottomLeft => Gravity.Southwest,
        AnchorPosition.BottomCenter => Gravity.South,
        AnchorPosition.BottomRight => Gravity.Southeast,
        _ => Gravity.Southeast
    };
}
