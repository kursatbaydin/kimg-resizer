namespace PixForge.Core.Services;

public sealed class BatchSummaryStats
{
    public int ProcessedCount { get; init; }
    public int SkippedCount { get; init; }
    public int ErrorCount { get; init; }
    public long TotalBeforeBytes { get; init; }
    public long TotalAfterBytes { get; init; }
    public double ElapsedSeconds { get; init; }
    public bool WasCancelled { get; init; }
    public string? OutputDirectory { get; init; }

    public long DeltaBytes => TotalAfterBytes - TotalBeforeBytes;

    public double ChangePercent =>
        TotalBeforeBytes <= 0
            ? 0.0
            : Math.Abs(DeltaBytes) * 100.0 / TotalBeforeBytes;

    public bool IsSmaller => TotalBeforeBytes > 0 && TotalAfterBytes < TotalBeforeBytes;
    public bool IsLarger => TotalBeforeBytes > 0 && TotalAfterBytes > TotalBeforeBytes;

    public string GetSummaryMessage() => GetSummaryMessage(isTurkish: true);

    public string GetSummaryMessage(bool isTurkish)
    {
        if (ProcessedCount == 0 || TotalBeforeBytes <= 0)
        {
            return isTurkish
                ? "Karşılaştırılacak dosya boyutu verisi oluşmadı."
                : "No file size comparison available.";
        }

        if (IsSmaller)
        {
            return isTurkish
                ? $"Dosya boyutu %{ChangePercent:0.#} düştü ({FormatBytes(TotalBeforeBytes - TotalAfterBytes)} alan kazanıldı)"
                : $"File size reduced by {ChangePercent:0.#}% ({FormatBytes(TotalBeforeBytes - TotalAfterBytes)} saved)";
        }

        if (IsLarger)
        {
            return isTurkish
                ? $"Dosya boyutu %{ChangePercent:0.#} arttı (+{FormatBytes(TotalAfterBytes - TotalBeforeBytes)} artış)"
                : $"File size increased by {ChangePercent:0.#}% (+{FormatBytes(TotalAfterBytes - TotalBeforeBytes)})";
        }

        return isTurkish
            ? "Dosya boyutu değişmedi (%0)"
            : "File size unchanged (0%)";
    }

    public static string FormatBytes(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:F1} KB";
        return $"{bytes / (1024.0 * 1024.0):F2} MB";
    }
}
