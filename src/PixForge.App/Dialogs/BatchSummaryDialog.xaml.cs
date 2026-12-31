using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using PixForge.App.Helpers;
using PixForge.App.Localization;
using PixForge.Core.Services;

namespace PixForge.App.Dialogs;

public partial class BatchSummaryDialog : Window
{
    private readonly string? _outputDirectory;

    public BatchSummaryDialog(BatchSummaryStats stats, bool isDark)
    {
        InitializeComponent();
        SourceInitialized += (_, _) => DwmHelper.ApplyWindowTheme(this, isDark);

        _outputDirectory = stats.OutputDirectory;
        bool tr = Loc.IsTurkish;

        HeadingText.Text = stats.WasCancelled
            ? Loc.Get("Str_SummaryCancelled")
            : Loc.Get("Str_SummaryCompleted");

        var parts = new List<string>
        {
            tr ? $"{stats.ProcessedCount} görsel işlendi" : $"{stats.ProcessedCount} images processed"
        };
        if (stats.SkippedCount > 0)
            parts.Add(tr ? $"{stats.SkippedCount} atlandı" : $"{stats.SkippedCount} skipped");
        if (stats.ErrorCount > 0)
            parts.Add(tr ? $"{stats.ErrorCount} hata" : $"{stats.ErrorCount} failed");
        parts.Add(tr ? $"Süre: {stats.ElapsedSeconds:0.0} sn" : $"Time: {stats.ElapsedSeconds:0.0} s");
        CountsText.Text = string.Join(" · ", parts);

        BeforeSizeText.Text = BatchSummaryStats.FormatBytes(stats.TotalBeforeBytes);
        AfterSizeText.Text = BatchSummaryStats.FormatBytes(stats.TotalAfterBytes);

        ResultBannerText.Text = stats.GetSummaryMessage(tr);
        if (stats.IsSmaller)
        {
            ResultBanner.Background = (Brush)FindResource("BadgeCleanBgBrush");
            ResultBannerText.Foreground = (Brush)FindResource("BadgeCleanFgBrush");
        }
        else if (stats.IsLarger)
        {
            ResultBanner.Background = (Brush)FindResource("BadgeAiBgBrush");
            ResultBannerText.Foreground = (Brush)FindResource("BadgeAiFgBrush");
        }
        else
        {
            ResultBanner.Background = (Brush)FindResource("BgSurfaceAltBrush");
            ResultBannerText.Foreground = (Brush)FindResource("TextSecondaryBrush");
        }

        bool canOpen = !string.IsNullOrWhiteSpace(_outputDirectory) && Directory.Exists(_outputDirectory);
        OpenFolderBtn.IsEnabled = canOpen;
        OpenFolderBtn.Visibility = canOpen ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OpenFolderBtn_Click(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(_outputDirectory) && Directory.Exists(_outputDirectory))
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = _outputDirectory,
                UseShellExecute = true
            });
        }
        Close();
    }
}
