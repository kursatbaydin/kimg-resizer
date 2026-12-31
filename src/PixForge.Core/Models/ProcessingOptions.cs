namespace PixForge.Core.Models;

public enum ResizeMode
{
    Fit,
    PadToCanvas,
    FillCrop,
    Stretch,
    KeepOriginal
}

public enum SizeUnit
{
    Pixels,
    Percent
}

public enum OutputFormat
{
    SameAsOriginal,
    WebP,
    Avif,
    Jpeg,
    Png,
    Bmp,
    Tiff,
    Ico
}

public enum PadBackgroundMode
{
    White,
    Black,
    Transparent,
    AutoCorner,
    CustomHex
}

public enum OutputAction
{
    CopyToFolder,
    SubfolderNextToSource,
    SameFolderWithMask,
    OverwriteOriginal
}

public enum CollisionMode
{
    AutoNumber,
    Overwrite,
    Skip
}

public enum WatermarkType
{
    None,
    Text,
    Image
}

public enum AnchorPosition
{
    TopLeft,
    TopCenter,
    TopRight,
    MiddleLeft,
    Center,
    MiddleRight,
    BottomLeft,
    BottomCenter,
    BottomRight
}

public enum ResampleFilter
{
    Lanczos,
    Catrom,
    Mitchell,
    Triangle
}

public sealed class ProcessingOptions
{
    public string ProfileName { get; set; } = "Varsayılan";

    // Boyut ve Kare
    public ResizeMode ResizeMode { get; set; } = ResizeMode.Fit;
    public int Width { get; set; } = 2000;
    public int Height { get; set; } = 2000;
    public SizeUnit SizeUnit { get; set; } = SizeUnit.Pixels;
    public bool AutoSquareFromLongestSide { get; set; } = false;
    public bool DontEnlarge { get; set; } = true;
    public ResampleFilter Filter { get; set; } = ResampleFilter.Lanczos;

    // Bosluk ekleyerek kareye tamamlama
    public PadBackgroundMode PadBackgroundMode { get; set; } = PadBackgroundMode.White;
    public string PadCustomHex { get; set; } = "#FFFFFF";
    public double PadMarginPercent { get; set; } = 4.0;

    // Yonlendirme
    public bool AutoOrient { get; set; } = true;
    public int RotationDegrees { get; set; } = 0; // 0, 90, 180, 270
    public bool FlipHorizontal { get; set; } = false;
    public bool FlipVertical { get; set; } = false;

    // Format ve Sikistirma
    public OutputFormat OutputFormat { get; set; } = OutputFormat.WebP;
    public int Quality { get; set; } = 85;
    public bool Lossless { get; set; } = false;
    public bool UseTargetFileSizeKb { get; set; } = false;
    public int TargetFileSizeKb { get; set; } = 500;
    public bool OverrideDpi { get; set; } = false;
    public int Dpi { get; set; } = 72;

    // EXIF ve AI Izi Temizligi
    public bool StripExifAndMetadata { get; set; } = true;
    public bool StripAiLabelsAndC2pa { get; set; } = true;
    public bool CleanPixelReencode { get; set; } = true;
    public bool ConvertAndKeepSrgbProfile { get; set; } = true;

    // Filigran
    public WatermarkType WatermarkType { get; set; } = WatermarkType.None;
    public string WatermarkText { get; set; } = "";
    public string WatermarkImagePath { get; set; } = "";
    public AnchorPosition WatermarkPosition { get; set; } = AnchorPosition.BottomRight;
    public int WatermarkOpacity { get; set; } = 50;
    public int WatermarkScalePercent { get; set; } = 18;
    public int WatermarkMarginPx { get; set; } = 24;

    // Cikti Ayarlari
    public OutputAction OutputAction { get; set; } = OutputAction.SubfolderNextToSource;
    public string SubfolderName { get; set; } = "cikti";
    public string DestinationFolder { get; set; } = "";
    public bool PreserveFolderStructure { get; set; } = true;
    public string FilenameMask { get; set; } = "%F";
    public CollisionMode CollisionMode { get; set; } = CollisionMode.AutoNumber;

    // Performans
    public int MaxDegreeOfParallelism { get; set; } = Math.Max(1, Environment.ProcessorCount - 1);

    public ProcessingOptions Clone()
    {
        return (ProcessingOptions)MemberwiseClone();
    }

    public override string ToString() => ProfileName;
}

public sealed class ProcessResult
{
    public string InputPath { get; init; } = "";
    public string OutputPath { get; init; } = "";
    public bool Success { get; init; }
    public bool Skipped { get; init; }
    public string ErrorMessage { get; init; } = "";
    public long OriginalBytes { get; init; }
    public long OutputBytes { get; init; }
    public int OriginalWidth { get; init; }
    public int OriginalHeight { get; init; }
    public int OutputWidth { get; init; }
    public int OutputHeight { get; init; }
}

public sealed class PreviewResult
{
    public byte[] PngBytes { get; init; } = [];
    public int PredictedWidth { get; init; }
    public int PredictedHeight { get; init; }
    public string OutputExtension { get; init; } = "";
}
