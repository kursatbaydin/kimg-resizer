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

    public string GetSummaryMessage()
    {
        if (ProcessedCount == 0 || TotalBeforeBytes <= 0)
        {
            return "Karşılaştırılacak dosya boyutu verisi oluşmadı.";
        }

        if (IsSmaller)
        {
            return $"Dosya boyutu %{ChangePercent:0.#} düştü ({FormatBytes(TotalBeforeBytes - TotalAfterBytes)} alan kazanıldı)";
        }

        if (IsLarger)
        {
            return $"Dosya boyutu %{ChangePercent:0.#} arttı (+{FormatBytes(TotalAfterBytes - TotalBeforeBytes)} artış)";
        }

        return "Dosya boyutu değişmedi (%0)";
    }

    public static string FormatBytes(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:F1} KB";
        return $"{bytes / (1024.0 * 1024.0):F2} MB";
    }
}
