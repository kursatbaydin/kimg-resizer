using System.Buffers.Binary;
using System.IO;
using System.Text;
using ImageMagick;
using PixForge.Core.Models;
using PixForge.Core.Services;
using Xunit;

namespace PixForge.Tests;

public sealed class ImageProcessorTests : IDisposable
{
    private readonly string _tempDir;

    public ImageProcessorTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "PixForgeTests_" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDir))
                Directory.Delete(_tempDir, recursive: true);
        }
        catch { }
    }

    [Fact]
    public void PadToSquare_FixedWhiteWithMargin_CreatesExactSquareWithWhiteBorder()
    {
        string input = Path.Combine(_tempDir, "wide.png");
        using (var img = new MagickImage(new MagickColor(220, 40, 40), 400, 200))
        {
            img.Write(input, MagickFormat.Png);
        }

        var opts = new ProcessingOptions
        {
            ResizeMode = ResizeMode.PadToCanvas,
            Width = 1000,
            Height = 1000,
            AutoSquareFromLongestSide = false,
            DontEnlarge = false,
            PadBackgroundMode = PadBackgroundMode.White,
            PadMarginPercent = 5.0,
            OutputFormat = OutputFormat.Png,
            OutputAction = OutputAction.CopyToFolder,
            DestinationFolder = Path.Combine(_tempDir, "out")
        };

        var result = ImageProcessor.ProcessFile(input, _tempDir, 1, opts);
        Assert.True(result.Success, result.ErrorMessage);
        Assert.Equal(1000, result.OutputWidth);
        Assert.Equal(1000, result.OutputHeight);

        using var outImg = new MagickImage(result.OutputPath);
        Assert.Equal(1000u, outImg.Width);
        Assert.Equal(1000u, outImg.Height);
        using var px = outImg.GetPixels();
        var corner = px.GetPixel(2, 2).ToColor()!;
        Assert.True(corner.R >= 253 && corner.G >= 253 && corner.B >= 253, $"Expected white corner, got {corner}");
        var center = px.GetPixel(500, 500).ToColor()!;
        Assert.True(center.R >= 200 && center.G <= 60, $"Expected red center, got {center}");
    }

    [Fact]
    public void PadToSquare_AutoSquareLongestSide_UsesLongestEdge()
    {
        string input = Path.Combine(_tempDir, "rect.png");
        using (var img = new MagickImage(MagickColors.RoyalBlue, 300, 150))
        {
            img.Write(input, MagickFormat.Png);
        }

        var opts = new ProcessingOptions
        {
            ResizeMode = ResizeMode.PadToCanvas,
            AutoSquareFromLongestSide = true,
            PadBackgroundMode = PadBackgroundMode.White,
            PadMarginPercent = 0,
            OutputFormat = OutputFormat.Png,
            OutputAction = OutputAction.CopyToFolder,
            DestinationFolder = Path.Combine(_tempDir, "out_auto")
        };

        var result = ImageProcessor.ProcessFile(input, _tempDir, 1, opts);
        Assert.True(result.Success, result.ErrorMessage);
        Assert.Equal(300, result.OutputWidth);
        Assert.Equal(300, result.OutputHeight);
    }

    [Fact]
    public void PadToSquare_TransparentPng_KeepsTransparentCorner()
    {
        string input = Path.Combine(_tempDir, "trans_src.png");
        using (var img = new MagickImage(MagickColors.Green, 320, 160))
        {
            img.Write(input, MagickFormat.Png);
        }

        var opts = new ProcessingOptions
        {
            ResizeMode = ResizeMode.PadToCanvas,
            Width = 500,
            Height = 500,
            PadBackgroundMode = PadBackgroundMode.Transparent,
            PadMarginPercent = 0,
            OutputFormat = OutputFormat.Png,
            OutputAction = OutputAction.CopyToFolder,
            DestinationFolder = Path.Combine(_tempDir, "out_trans")
        };

        var result = ImageProcessor.ProcessFile(input, _tempDir, 1, opts);
        Assert.True(result.Success, result.ErrorMessage);

        using var outImg = new MagickImage(result.OutputPath);
        Assert.True(outImg.HasAlpha);
        using var px = outImg.GetPixels();
        var corner = px.GetPixel(4, 4).ToColor()!;
        Assert.Equal(0, corner.A);
    }

    [Fact]
    public void PadToSquare_AutoCorner_MatchesStudioBackground()
    {
        string input = Path.Combine(_tempDir, "beige.png");
        var studioBg = new MagickColor(0xE6, 0xE0, 0xD8);
        using (var img = new MagickImage(studioBg, 400, 240))
        {
            img.Write(input, MagickFormat.Png);
        }

        var opts = new ProcessingOptions
        {
            ResizeMode = ResizeMode.PadToCanvas,
            Width = 500,
            Height = 500,
            PadBackgroundMode = PadBackgroundMode.AutoCorner,
            PadMarginPercent = 0,
            OutputFormat = OutputFormat.Png,
            OutputAction = OutputAction.CopyToFolder,
            DestinationFolder = Path.Combine(_tempDir, "out_corner")
        };

        var result = ImageProcessor.ProcessFile(input, _tempDir, 1, opts);
        Assert.True(result.Success, result.ErrorMessage);

        using var outImg = new MagickImage(result.OutputPath);
        using var px = outImg.GetPixels();
        var corner = px.GetPixel(5, 5).ToColor()!;
        Assert.InRange(corner.R, 0xE6 - 3, 0xE6 + 3);
        Assert.InRange(corner.G, 0xE0 - 3, 0xE0 + 3);
        Assert.InRange(corner.B, 0xD8 - 3, 0xD8 + 3);
    }

    [Theory]
    [InlineData(OutputFormat.WebP, MagickFormat.WebP, false)]
    [InlineData(OutputFormat.WebP, MagickFormat.WebP, true)]
    [InlineData(OutputFormat.Avif, MagickFormat.Avif, false)]
    public void ConvertFormat_WebPAndAvif_ProducesValidFiles(OutputFormat outFmt, MagickFormat expected, bool lossless)
    {
        string input = Path.Combine(_tempDir, $"fmt_src_{outFmt}_{lossless}.png");
        using (var img = new MagickImage(MagickColors.Coral, 256, 192))
        {
            img.Write(input, MagickFormat.Png);
        }

        var opts = new ProcessingOptions
        {
            ResizeMode = ResizeMode.KeepOriginal,
            OutputFormat = outFmt,
            Quality = 80,
            Lossless = lossless,
            OutputAction = OutputAction.CopyToFolder,
            DestinationFolder = Path.Combine(_tempDir, $"out_{outFmt}_{lossless}")
        };

        var result = ImageProcessor.ProcessFile(input, _tempDir, 1, opts);
        Assert.True(result.Success, result.ErrorMessage);
        Assert.True(result.OutputBytes > 0);

        using var check = new MagickImage(result.OutputPath);
        Assert.Equal(expected, check.Format);
    }

    [Fact]
    public void TargetFileSizeKb_ComplexImage_CompressesUnderLimit()
    {
        string input = Path.Combine(_tempDir, "complex.png");
        using (var img = new MagickImage("plasma:fractal", new MagickReadSettings { Width = 1200, Height = 1200 }))
        {
            img.Write(input, MagickFormat.Png);
        }

        // Verify Q92 without limit is larger than target so binary search actually triggers
        var unlimitedOpts = new ProcessingOptions
        {
            ResizeMode = ResizeMode.KeepOriginal,
            OutputFormat = OutputFormat.WebP,
            Quality = 92,
            UseTargetFileSizeKb = false,
            OutputAction = OutputAction.CopyToFolder,
            DestinationFolder = Path.Combine(_tempDir, "out_unlimited")
        };
        var unlimitedResult = ImageProcessor.ProcessFile(input, _tempDir, 1, unlimitedOpts);
        Assert.True(unlimitedResult.Success, unlimitedResult.ErrorMessage);
        Assert.True(unlimitedResult.OutputBytes > 80 * 1024, $"Expected unlimited WebP > 80 KB, got {unlimitedResult.OutputBytes / 1024.0:F1} KB");

        var opts = new ProcessingOptions
        {
            ResizeMode = ResizeMode.KeepOriginal,
            OutputFormat = OutputFormat.WebP,
            Quality = 92,
            UseTargetFileSizeKb = true,
            TargetFileSizeKb = 80,
            OutputAction = OutputAction.CopyToFolder,
            DestinationFolder = Path.Combine(_tempDir, "out_kb")
        };

        var result = ImageProcessor.ProcessFile(input, _tempDir, 1, opts);
        Assert.True(result.Success, result.ErrorMessage);
        Assert.True(result.OutputBytes <= 85 * 1024, $"Expected <= 85 KB, got {result.OutputBytes / 1024.0:F1} KB");
    }

    [Theory]
    [InlineData(OutputFormat.Jpeg)]
    [InlineData(OutputFormat.Png)]
    [InlineData(OutputFormat.WebP)]
    [InlineData(OutputFormat.Avif)]
    public void MetadataAndAiCleaner_StripsPngPromptXmpExifAndCabx_AcrossAllFormats(OutputFormat targetFmt)
    {
        string dirtyPng = CreateDirtyAiPng("dirty_ai.png");

        var before = MetadataInspector.Inspect(dirtyPng, deepProfileRead: true);
        Assert.False(before.IsClean);
        Assert.True(before.HasExif, "Should detect EXIF before cleaning");
        Assert.True(before.HasAiLabels, "Should detect AI prompt/label before cleaning");
        Assert.True(before.HasC2pa, "Should detect caBX/C2PA chunk before cleaning");
        Assert.True(before.HasPngTextChunks, "Should detect PNG tEXt chunk before cleaning");

        var opts = new ProcessingOptions
        {
            ResizeMode = ResizeMode.KeepOriginal,
            OutputFormat = targetFmt,
            Quality = 85,
            StripExifAndMetadata = true,
            StripAiLabelsAndC2pa = true,
            CleanPixelReencode = true,
            ConvertAndKeepSrgbProfile = true,
            OutputAction = OutputAction.CopyToFolder,
            DestinationFolder = Path.Combine(_tempDir, $"clean_{targetFmt}")
        };

        var result = ImageProcessor.ProcessFile(dirtyPng, _tempDir, 1, opts);
        Assert.True(result.Success, result.ErrorMessage);

        var after = MetadataInspector.Inspect(result.OutputPath, deepProfileRead: true);
        Assert.False(after.HasExif, $"{targetFmt} leaked EXIF");
        Assert.False(after.HasGps, $"{targetFmt} leaked GPS");
        Assert.False(after.HasXmp, $"{targetFmt} leaked XMP");
        Assert.False(after.HasIptc, $"{targetFmt} leaked IPTC");
        Assert.False(after.HasC2pa, $"{targetFmt} leaked C2PA");
        Assert.False(after.HasAiLabels, $"{targetFmt} leaked AI labels");
        Assert.False(after.HasPngTextChunks, $"{targetFmt} leaked PNG text chunks");
        Assert.True(after.IsClean, $"{targetFmt} still has metadata: {after.SummaryBadge}");
    }

    [Fact]
    public void MetadataAndAiCleaner_StripsJpegExifGpsAndApp11C2pa()
    {
        string dirtyJpg = CreateDirtyAiJpeg("dirty_ai.jpg");

        var before = MetadataInspector.Inspect(dirtyJpg, deepProfileRead: true);
        Assert.False(before.IsClean);
        Assert.True(before.HasExif, "Should detect JPEG EXIF");
        Assert.True(before.HasC2pa, "Should detect JPEG APP11 JUMBF/C2PA");
        Assert.True(before.HasAiLabels, "Should detect JPEG AI markers");

        var opts = new ProcessingOptions
        {
            ResizeMode = ResizeMode.KeepOriginal,
            OutputFormat = OutputFormat.Jpeg,
            Quality = 88,
            StripExifAndMetadata = true,
            StripAiLabelsAndC2pa = true,
            CleanPixelReencode = true,
            ConvertAndKeepSrgbProfile = true,
            OutputAction = OutputAction.CopyToFolder,
            DestinationFolder = Path.Combine(_tempDir, "clean_jpg_src")
        };

        var result = ImageProcessor.ProcessFile(dirtyJpg, _tempDir, 1, opts);
        Assert.True(result.Success, result.ErrorMessage);

        var after = MetadataInspector.Inspect(result.OutputPath, deepProfileRead: true);
        Assert.True(after.IsClean, $"JPEG still dirty: {after.SummaryBadge}");
    }

    [Fact]
    public void FilenameMaskFormatter_FormatsTokensAndHandlesCollisions()
    {
        var date = new DateTime(2026, 12, 30);
        string name = FilenameMaskFormatter.FormatBaseName("%F_%Wx%H_%N_%D", @"C:\pics\urun.jpg", 2000, 2000, "webp", 7, date);
        Assert.Equal("urun_2000x2000_007_20261230", name);

        string src = Path.Combine(_tempDir, "sample.jpg");
        File.WriteAllText(src, "x");
        string outDir = Path.Combine(_tempDir, "collision");
        Directory.CreateDirectory(outDir);
        File.WriteAllText(Path.Combine(outDir, "sample.webp"), "existing");

        var opts = new ProcessingOptions
        {
            OutputAction = OutputAction.CopyToFolder,
            DestinationFolder = outDir,
            FilenameMask = "%F",
            CollisionMode = CollisionMode.AutoNumber
        };

        string resolved = FilenameMaskFormatter.ResolveOutputPath(src, _tempDir, 100, 100, ".webp", 1, opts, out bool skip);
        Assert.False(skip);
        Assert.Equal("sample_1.webp", Path.GetFileName(resolved));
    }

    [Fact]
    public void OverwriteOriginal_SameAsOriginal_PreservesJpegExtensionAndResizesInPlace()
    {
        string input = Path.Combine(_tempDir, "in_place.jpeg");
        using (var img = new MagickImage(MagickColors.SteelBlue, 800, 400))
        {
            var exif = new ExifProfile();
            exif.SetValue(ExifTag.Make, "OldCam");
            img.SetProfile(exif);
            img.Write(input, MagickFormat.Jpeg);
        }

        var opts = new ProcessingOptions
        {
            ResizeMode = ResizeMode.Fit,
            Width = 400,
            Height = 400,
            DontEnlarge = true,
            OutputFormat = OutputFormat.SameAsOriginal,
            OutputAction = OutputAction.OverwriteOriginal,
            Quality = 90,
            StripExifAndMetadata = true,
            StripAiLabelsAndC2pa = true,
            CleanPixelReencode = true
        };

        var result = ImageProcessor.ProcessFile(input, _tempDir, 1, opts);
        Assert.True(result.Success, result.ErrorMessage);
        Assert.Equal(Path.GetFullPath(input), Path.GetFullPath(result.OutputPath));
        Assert.False(File.Exists(Path.Combine(_tempDir, "in_place.jpg")), "Should not create duplicate .jpg file");
        Assert.Empty(Directory.GetDirectories(_tempDir));

        using var afterImg = new MagickImage(input);
        Assert.Equal(400u, afterImg.Width);
        Assert.Equal(200u, afterImg.Height);
        Assert.True(MetadataInspector.Inspect(input).IsClean);
    }

    [Fact]
    public void BatchSummaryStats_Decrease_ReportsPercentSaved()
    {
        var stats = new BatchSummaryStats
        {
            ProcessedCount = 5,
            TotalBeforeBytes = 10 * 1024 * 1024,
            TotalAfterBytes = (long)(3.5 * 1024 * 1024)
        };

        Assert.True(stats.IsSmaller);
        Assert.False(stats.IsLarger);
        Assert.Equal(65.0, stats.ChangePercent, 1);
        Assert.Contains("%65 düştü", stats.GetSummaryMessage());
    }

    [Fact]
    public void BatchSummaryStats_Increase_ReportsPercentGrowth()
    {
        var stats = new BatchSummaryStats
        {
            ProcessedCount = 3,
            TotalBeforeBytes = 1000 * 1024,
            TotalAfterBytes = 1250 * 1024
        };

        Assert.True(stats.IsLarger);
        Assert.False(stats.IsSmaller);
        Assert.Equal(25.0, stats.ChangePercent, 1);
        Assert.Contains("%25 arttı", stats.GetSummaryMessage());
    }

    [Fact]
    public void BatchSummaryStats_EqualOrZero_HandlesSafely()
    {
        var equal = new BatchSummaryStats { ProcessedCount = 2, TotalBeforeBytes = 5000, TotalAfterBytes = 5000 };
        Assert.False(equal.IsSmaller);
        Assert.False(equal.IsLarger);
        Assert.Equal(0.0, equal.ChangePercent);
        Assert.Contains("değişmedi", equal.GetSummaryMessage());

        var zero = new BatchSummaryStats { ProcessedCount = 0, TotalBeforeBytes = 0, TotalAfterBytes = 0 };
        Assert.False(zero.IsSmaller);
        Assert.False(zero.IsLarger);
        Assert.Equal(0.0, zero.ChangePercent);
    }

    [Fact]
    public void NaturalStringComparer_SortsNumericFileNamesProperly()
    {
        var names = new[] { "Dosya 340.jpg", "Dosya 78.jpg", "Dosya 170.jpg", "Dosya 11.jpg", "dosya 171.jpg" };
        var sorted = names.OrderBy(n => n, NaturalStringComparer.Instance).ToArray();
        Assert.Equal(["Dosya 11.jpg", "Dosya 78.jpg", "Dosya 170.jpg", "dosya 171.jpg", "Dosya 340.jpg"], sorted);
    }

    [Fact]
    public void AppSettingsManager_DefaultsToEnglish_AndPersistsLanguageAndTheme()
    {
        string path = Path.Combine(_tempDir, "settings.json");
        var mgr = new AppSettingsManager(path);

        var defaults = mgr.Load();
        Assert.Equal("en", defaults.Language);
        Assert.True(defaults.IsDarkTheme);

        mgr.Save(new AppSettings { Language = "tr", IsDarkTheme = false });
        var reloaded = mgr.Load();
        Assert.Equal("tr", reloaded.Language);
        Assert.False(reloaded.IsDarkTheme);
    }

    [Fact]
    public void BatchSummaryStats_EnglishMessages_FormatProperly()
    {
        var smaller = new BatchSummaryStats
        {
            ProcessedCount = 4,
            TotalBeforeBytes = 10 * 1024 * 1024,
            TotalAfterBytes = (long)(3.5 * 1024 * 1024)
        };
        Assert.Contains("reduced by 65%", smaller.GetSummaryMessage(isTurkish: false));

        var larger = new BatchSummaryStats
        {
            ProcessedCount = 2,
            TotalBeforeBytes = 1000 * 1024,
            TotalAfterBytes = 1250 * 1024
        };
        Assert.Contains("increased by 25%", larger.GetSummaryMessage(isTurkish: false));

        var equal = new BatchSummaryStats
        {
            ProcessedCount = 1,
            TotalBeforeBytes = 5000,
            TotalAfterBytes = 5000
        };
        Assert.Contains("unchanged", equal.GetSummaryMessage(isTurkish: false));
    }

    [Fact]
    public void MetadataReport_GetSummaryBadge_SupportsEnglishAndTurkish()
    {
        var clean = new MetadataReport();
        Assert.Equal("Temiz", clean.GetSummaryBadge(isTurkish: true));
        Assert.Equal("Clean", clean.GetSummaryBadge(isTurkish: false));

        var ai = new MetadataReport { HasC2pa = true, HasAiLabels = true };
        Assert.Equal("C2PA + AI İzi", ai.GetSummaryBadge(isTurkish: true));
        Assert.Equal("C2PA + AI Trace", ai.GetSummaryBadge(isTurkish: false));
    }

    [Fact]
    public void GenerateThumbnailPng_HandlesExifRotatedAndCmykAndIccJpegs()
    {
        // 1. Large landscape JPEG with EXIF Orientation=RightTop (should auto-orient upright) + sRGB ICC
        string rotatedPath = Path.Combine(_tempDir, "rotated_icc.jpg");
        using (var img = new MagickImage(MagickColors.Orange, 1600, 800))
        {
            img.SetProfile(ColorProfiles.SRGB);
            img.Orientation = OrientationType.RightTop;
            var exif = new ExifProfile();
            exif.SetValue(ExifTag.Orientation, (ushort)OrientationType.RightTop);
            exif.SetValue(ExifTag.GPSLatitudeRef, "N");
            img.SetProfile(exif);
            img.Write(rotatedPath, MagickFormat.Jpeg);
        }

        byte[] rotThumbBytes = ImageProcessor.GenerateThumbnailPng(rotatedPath, 72);
        Assert.NotEmpty(rotThumbBytes);
        using (var rotCheck = new MagickImage(rotThumbBytes))
        {
            Assert.Equal(MagickFormat.Png, rotCheck.Format);
            Assert.True(rotCheck.Height > rotCheck.Width, $"Expected upright portrait thumbnail, got {rotCheck.Width}x{rotCheck.Height}");
            Assert.True(rotCheck.Height <= 72 && rotCheck.Width <= 72);
            Assert.Null(rotCheck.GetExifProfile());
            Assert.Equal(ColorSpace.sRGB, rotCheck.ColorSpace);
        }

        // 2. CMYK JPEG (often renders blank/broken in naive decoders)
        string cmykPath = Path.Combine(_tempDir, "cmyk_sample.jpg");
        using (var cmyk = new MagickImage(MagickColors.CornflowerBlue, 1200, 900))
        {
            cmyk.ColorSpace = ColorSpace.CMYK;
            cmyk.Write(cmykPath, MagickFormat.Jpeg);
        }

        byte[] cmykThumbBytes = ImageProcessor.GenerateThumbnailPng(cmykPath, 72);
        Assert.NotEmpty(cmykThumbBytes);
        using (var cmykCheck = new MagickImage(cmykThumbBytes))
        {
            Assert.Equal(MagickFormat.Png, cmykCheck.Format);
            Assert.True(cmykCheck.Width <= 72 && cmykCheck.Height <= 72);
            Assert.Equal(ColorSpace.sRGB, cmykCheck.ColorSpace);
        }
    }

    // ============ SYNTHETIC DIRTY FILE BUILDERS ============

    private string CreateDirtyAiPng(string filename)
    {
        string path = Path.Combine(_tempDir, filename);
        using (var img = new MagickImage(MagickColors.SlateGray, 160, 120))
        {
            var exif = new ExifProfile();
            exif.SetValue(ExifTag.Make, "TestCam");
            exif.SetValue(ExifTag.Model, "Midjourney v6");
            exif.SetValue(ExifTag.Software, "ComfyUI");
            img.SetProfile(exif);

            string xmpXml = """
                <?xpacket begin='' id='W5M0MpCehiHzreSzNTczkc9d'?>
                <x:xmpmeta xmlns:x='adobe:ns:meta/'>
                  <rdf:RDF xmlns:rdf='http://www.w3.org/1999/02/22-rdf-syntax-ns#'>
                    <rdf:Description xmlns:Iptc4xmpExt='http://iptc.org/std/Iptc4xmpExt/2008-02-29/'>
                      <Iptc4xmpExt:DigitalSourceType>http://cv.iptc.org/newscodes/digitalsourcetype/trainedAlgorithmicMedia</Iptc4xmpExt:DigitalSourceType>
                    </rdf:Description>
                  </rdf:RDF>
                </x:xmpmeta>
                """;
            img.SetProfile(new XmpProfile(Encoding.UTF8.GetBytes(xmpXml)));
            img.Write(path, MagickFormat.Png);
        }

        // Inject synthetic PNG tEXt ("parameters") and caBX (C2PA) chunks right before IEND
        byte[] pngBytes = File.ReadAllBytes(path);
        int iendOffset = FindPngChunkOffset(pngBytes, "IEND");
        Assert.True(iendOffset > 8);

        byte[] textChunk = BuildPngChunk("tEXt", Encoding.Latin1.GetBytes("parameters\0prompt: futuristic chair, Midjourney, Steps: 30"));
        byte[] cabxPayload = Encoding.Latin1.GetBytes("jumb\0c2pa\0urn:uuid:d8fec3d6-1b0e-483c-9297-5828877ec481");
        byte[] cabxChunk = BuildPngChunk("caBX", cabxPayload);

        using var ms = new MemoryStream();
        ms.Write(pngBytes, 0, iendOffset);
        ms.Write(textChunk);
        ms.Write(cabxChunk);
        ms.Write(pngBytes, iendOffset, pngBytes.Length - iendOffset);
        File.WriteAllBytes(path, ms.ToArray());

        return path;
    }

    private string CreateDirtyAiJpeg(string filename)
    {
        string path = Path.Combine(_tempDir, filename);
        using (var img = new MagickImage(MagickColors.Teal, 160, 120))
        {
            var exif = new ExifProfile();
            exif.SetValue(ExifTag.Make, "TestCam");
            exif.SetValue(ExifTag.Software, "Gemini Imagen");
            exif.SetValue(ExifTag.GPSLatitudeRef, "N");
            img.SetProfile(exif);
            img.Write(path, MagickFormat.Jpeg);
        }

        // Inject synthetic APP11 (0xFF 0xEB) JUMBF/C2PA segment right after SOI (0xFF 0xD8)
        byte[] jpgBytes = File.ReadAllBytes(path);
        byte[] payload = Encoding.Latin1.GetBytes("JP\0\x01\0\0\0\x10jumbc2pa trainedAlgorithmicMedia");
        ushort segLen = (ushort)(payload.Length + 2);

        using var ms = new MemoryStream();
        ms.Write(jpgBytes, 0, 2); // SOI
        ms.WriteByte(0xFF);
        ms.WriteByte(0xEB); // APP11
        ms.WriteByte((byte)(segLen >> 8));
        ms.WriteByte((byte)(segLen & 0xFF));
        ms.Write(payload);
        ms.Write(jpgBytes, 2, jpgBytes.Length - 2);
        File.WriteAllBytes(path, ms.ToArray());

        return path;
    }

    private static int FindPngChunkOffset(byte[] png, string type)
    {
        int pos = 8;
        while (pos + 8 <= png.Length)
        {
            uint len = BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(pos, 4));
            string chunkType = Encoding.ASCII.GetString(png, pos + 4, 4);
            if (chunkType == type) return pos;
            pos += 12 + (int)len;
        }
        return -1;
    }

    private static byte[] BuildPngChunk(string type, byte[] data)
    {
        byte[] result = new byte[12 + data.Length];
        BinaryPrimitives.WriteUInt32BigEndian(result.AsSpan(0, 4), (uint)data.Length);
        Encoding.ASCII.GetBytes(type, result.AsSpan(4, 4));
        data.CopyTo(result, 8);

        // Compute CRC32 over type + data using simple IEEE polynomial (no external dependency)
        uint crc = ComputeCrc32(result.AsSpan(4, 4 + data.Length));
        BinaryPrimitives.WriteUInt32BigEndian(result.AsSpan(8 + data.Length, 4), crc);
        return result;
    }

    private static uint ComputeCrc32(ReadOnlySpan<byte> bytes)
    {
        uint crc = 0xFFFFFFFFu;
        foreach (byte b in bytes)
        {
            crc ^= b;
            for (int i = 0; i < 8; i++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : (crc >> 1);
            }
        }
        return ~crc;
    }
}
