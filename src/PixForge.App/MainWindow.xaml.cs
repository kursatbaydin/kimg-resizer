using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using PixForge.App.Dialogs;
using PixForge.App.Helpers;
using PixForge.App.Models;
using PixForge.Core.Models;
using PixForge.Core.Services;
using ImgResizeMode = PixForge.Core.Models.ResizeMode;

namespace PixForge.App;

public partial class MainWindow : Window
{
    private readonly ObservableCollection<QueueItem> _queue = [];
    private readonly ProfileManager _profileManager = new();
    private readonly List<ProcessingOptions> _profiles = [];
    private readonly DispatcherTimer _previewTimer;

    private bool _isLoadingUi = true;
    private bool _isDarkTheme = true;
    private bool _isProcessing;
    private CancellationTokenSource? _batchCts;
    private CancellationTokenSource? _previewCts;
    private string? _lastOutputDirectory;
    private string? _sortColumn;
    private bool _sortDescending;
    private GridViewColumnHeader? _lastSortHeader;
    private string? _lastSortBaseLabel;

    public MainWindow() : this(isSelfCheck: false) { }

    public MainWindow(bool isSelfCheck)
    {
        InitializeComponent();
        SourceInitialized += (_, _) => DwmHelper.ApplyWindowTheme(this, _isDarkTheme);

        _previewTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(220) };
        _previewTimer.Tick += (_, _) =>
        {
            _previewTimer.Stop();
            TriggerPreviewRender();
        };

        QueueListView.ItemsSource = _queue;
        PopulateEnumCombos();
        LoadProfilesAndApplyDefault();
        UpdateShellButtonState();
        UpdateConditionalVisibility();
        UpdateMaskPreview();

        _isLoadingUi = false;

        if (!isSelfCheck)
        {
            UpdateEmptyHint();
        }
    }

    private void PopulateEnumCombos()
    {
        ResizeModeCombo.ItemsSource = new[]
        {
            new EnumOption<ImgResizeMode>(ImgResizeMode.Fit, "Orantıyı koruyarak içine sığdır"),
            new EnumOption<ImgResizeMode>(ImgResizeMode.PadToCanvas, "Kenarlara boşluk ekleyerek sığdır (Kare / Tuval)"),
            new EnumOption<ImgResizeMode>(ImgResizeMode.FillCrop, "Doldur ve ortadan kırp"),
            new EnumOption<ImgResizeMode>(ImgResizeMode.Stretch, "Orantısız esnet"),
            new EnumOption<ImgResizeMode>(ImgResizeMode.KeepOriginal, "Boyutu değiştirme (orijinal kalsın)")
        };

        SizeUnitCombo.ItemsSource = new[]
        {
            new EnumOption<SizeUnit>(SizeUnit.Pixels, "Piksel"),
            new EnumOption<SizeUnit>(SizeUnit.Percent, "Yüzde (%)")
        };

        PadBgModeCombo.ItemsSource = new[]
        {
            new EnumOption<PadBackgroundMode>(PadBackgroundMode.White, "Beyaz"),
            new EnumOption<PadBackgroundMode>(PadBackgroundMode.Black, "Siyah"),
            new EnumOption<PadBackgroundMode>(PadBackgroundMode.Transparent, "Şeffaf (PNG / WebP / AVIF)"),
            new EnumOption<PadBackgroundMode>(PadBackgroundMode.AutoCorner, "Otomatik köşe rengi"),
            new EnumOption<PadBackgroundMode>(PadBackgroundMode.CustomHex, "Özel HEX renk")
        };

        FilterCombo.ItemsSource = new[]
        {
            new EnumOption<ResampleFilter>(ResampleFilter.Lanczos, "Lanczos (keskin ve dengeli)"),
            new EnumOption<ResampleFilter>(ResampleFilter.Catrom, "Catmull Rom (çok keskin)"),
            new EnumOption<ResampleFilter>(ResampleFilter.Mitchell, "Mitchell (yumuşak geçiş)"),
            new EnumOption<ResampleFilter>(ResampleFilter.Triangle, "Triangle (hızlı)")
        };

        RotationCombo.ItemsSource = new[]
        {
            new EnumOption<int>(0, "Döndürme yok (0°)"),
            new EnumOption<int>(90, "Sağa 90°"),
            new EnumOption<int>(180, "180°"),
            new EnumOption<int>(270, "Sola 90°")
        };

        OutputFormatCombo.ItemsSource = new[]
        {
            new EnumOption<OutputFormat>(OutputFormat.WebP, "WebP (önerilen web formatı)"),
            new EnumOption<OutputFormat>(OutputFormat.Avif, "AVIF (en küçük dosya boyutu)"),
            new EnumOption<OutputFormat>(OutputFormat.Jpeg, "JPEG"),
            new EnumOption<OutputFormat>(OutputFormat.Png, "PNG"),
            new EnumOption<OutputFormat>(OutputFormat.SameAsOriginal, "Orijinal formatı koru"),
            new EnumOption<OutputFormat>(OutputFormat.Tiff, "TIFF"),
            new EnumOption<OutputFormat>(OutputFormat.Bmp, "BMP"),
            new EnumOption<OutputFormat>(OutputFormat.Ico, "ICO (256px simge)")
        };

        WatermarkTypeCombo.ItemsSource = new[]
        {
            new EnumOption<WatermarkType>(WatermarkType.None, "Filigran kapalı"),
            new EnumOption<WatermarkType>(WatermarkType.Text, "Metin filigranı"),
            new EnumOption<WatermarkType>(WatermarkType.Image, "Logo görsel filigranı")
        };

        WatermarkPosCombo.ItemsSource = new[]
        {
            new EnumOption<AnchorPosition>(AnchorPosition.TopLeft, "Sol Üst"),
            new EnumOption<AnchorPosition>(AnchorPosition.TopCenter, "Üst Orta"),
            new EnumOption<AnchorPosition>(AnchorPosition.TopRight, "Sağ Üst"),
            new EnumOption<AnchorPosition>(AnchorPosition.MiddleLeft, "Sol Orta"),
            new EnumOption<AnchorPosition>(AnchorPosition.Center, "Tam Orta"),
            new EnumOption<AnchorPosition>(AnchorPosition.MiddleRight, "Sağ Orta"),
            new EnumOption<AnchorPosition>(AnchorPosition.BottomLeft, "Sol Alt"),
            new EnumOption<AnchorPosition>(AnchorPosition.BottomCenter, "Alt Orta"),
            new EnumOption<AnchorPosition>(AnchorPosition.BottomRight, "Sağ Alt")
        };

        OutputActionCombo.ItemsSource = new[]
        {
            new EnumOption<OutputAction>(OutputAction.SubfolderNextToSource, "Kaynak yanında alt klasöre kaydet"),
            new EnumOption<OutputAction>(OutputAction.CopyToFolder, "Özel klasöre kaydet"),
            new EnumOption<OutputAction>(OutputAction.SameFolderWithMask, "Aynı klasöre yeni adla kaydet"),
            new EnumOption<OutputAction>(OutputAction.OverwriteOriginal, "Orijinal dosyaların üzerine yaz")
        };

        CollisionCombo.ItemsSource = new[]
        {
            new EnumOption<CollisionMode>(CollisionMode.AutoNumber, "Numara ekle (_1, _2)"),
            new EnumOption<CollisionMode>(CollisionMode.Overwrite, "Üzerine yaz"),
            new EnumOption<CollisionMode>(CollisionMode.Skip, "Atla")
        };
    }

    private void LoadProfilesAndApplyDefault()
    {
        _profiles.Clear();
        _profiles.AddRange(_profileManager.LoadProfiles());
        ProfileCombo.ItemsSource = null;
        ProfileCombo.ItemsSource = _profiles;
        if (_profiles.Count > 0)
        {
            int defaultIdx = _profiles.FindIndex(p => p.ResizeMode == ImgResizeMode.Fit);
            if (defaultIdx < 0) defaultIdx = 0;
            ProfileCombo.SelectedIndex = defaultIdx;
            ApplyOptionsToUi(_profiles[defaultIdx]);
        }
    }

    private void ApplyOptionsToUi(ProcessingOptions o)
    {
        _isLoadingUi = true;
        try
        {
            SelectEnum(ResizeModeCombo, o.ResizeMode);
            WidthBox.Text = o.Width.ToString();
            HeightBox.Text = o.Height.ToString();
            SelectEnum(SizeUnitCombo, o.SizeUnit);
            DontEnlargeCheck.IsChecked = o.DontEnlarge;

            AutoSquareLongestCheck.IsChecked = o.AutoSquareFromLongestSide;
            SelectEnum(PadBgModeCombo, o.PadBackgroundMode);
            PadCustomHexBox.Text = o.PadCustomHex;
            UpdatePadSwatch(o.PadCustomHex);
            PadMarginSlider.Value = o.PadMarginPercent;
            PadMarginLabel.Text = $"%{(int)Math.Round(o.PadMarginPercent)}";

            SelectEnum(FilterCombo, o.Filter);
            SelectEnum(RotationCombo, o.RotationDegrees);
            FlipHCheck.IsChecked = o.FlipHorizontal;
            FlipVCheck.IsChecked = o.FlipVertical;

            SelectEnum(OutputFormatCombo, o.OutputFormat);
            QualitySlider.Value = o.Quality;
            QualityLabel.Text = o.Quality.ToString();
            LosslessCheck.IsChecked = o.Lossless;
            TargetKbCheck.IsChecked = o.UseTargetFileSizeKb;
            TargetKbBox.Text = o.TargetFileSizeKb.ToString();
            OverrideDpiCheck.IsChecked = o.OverrideDpi;
            DpiBox.Text = o.Dpi.ToString();

            StripExifCheck.IsChecked = o.StripExifAndMetadata;
            StripAiCheck.IsChecked = o.StripAiLabelsAndC2pa;
            CleanPixelReencodeCheck.IsChecked = o.CleanPixelReencode;
            AutoOrientCheck.IsChecked = o.AutoOrient;
            KeepSrgbCheck.IsChecked = o.ConvertAndKeepSrgbProfile;

            SelectEnum(WatermarkTypeCombo, o.WatermarkType);
            WatermarkTextBox.Text = o.WatermarkText;
            WatermarkImageBox.Text = o.WatermarkImagePath;
            SelectEnum(WatermarkPosCombo, o.WatermarkPosition);
            WatermarkOpacitySlider.Value = o.WatermarkOpacity;
            WatermarkOpacityLabel.Text = $"%{o.WatermarkOpacity}";
            WatermarkScaleSlider.Value = o.WatermarkScalePercent;
            WatermarkScaleLabel.Text = $"%{o.WatermarkScalePercent}";
            WatermarkMarginBox.Text = o.WatermarkMarginPx.ToString();

            SelectEnum(OutputActionCombo, o.OutputAction);
            SubfolderBox.Text = o.SubfolderName;
            DestFolderBox.Text = o.DestinationFolder;
            PreserveTreeCheck.IsChecked = o.PreserveFolderStructure;
            MaskBox.Text = o.FilenameMask;
            SelectEnum(CollisionCombo, o.CollisionMode);
            ParallelismBox.Text = o.MaxDegreeOfParallelism.ToString();

            QuickKeepFormatCheck.IsChecked = o.OutputFormat == OutputFormat.SameAsOriginal;
            QuickOverwriteCheck.IsChecked = o.OutputAction == OutputAction.OverwriteOriginal;

            UpdateConditionalVisibility();
            UpdateMaskPreview();
        }
        finally
        {
            _isLoadingUi = false;
        }
    }

    private ProcessingOptions ReadOptionsFromUi()
    {
        return new ProcessingOptions
        {
            ProfileName = (ProfileCombo.SelectedItem as ProcessingOptions)?.ProfileName ?? "Özel",
            ResizeMode = GetEnum(ResizeModeCombo, ImgResizeMode.Fit),
            Width = ParseInt(WidthBox.Text, 2000, 1, 16384),
            Height = ParseInt(HeightBox.Text, 2000, 1, 16384),
            SizeUnit = GetEnum(SizeUnitCombo, SizeUnit.Pixels),
            DontEnlarge = DontEnlargeCheck.IsChecked == true,
            AutoSquareFromLongestSide = AutoSquareLongestCheck.IsChecked == true,
            PadBackgroundMode = GetEnum(PadBgModeCombo, PadBackgroundMode.White),
            PadCustomHex = string.IsNullOrWhiteSpace(PadCustomHexBox.Text) ? "#FFFFFF" : PadCustomHexBox.Text.Trim(),
            PadMarginPercent = PadMarginSlider.Value,
            Filter = GetEnum(FilterCombo, ResampleFilter.Lanczos),
            RotationDegrees = GetEnum(RotationCombo, 0),
            FlipHorizontal = FlipHCheck.IsChecked == true,
            FlipVertical = FlipVCheck.IsChecked == true,
            OutputFormat = GetEnum(OutputFormatCombo, OutputFormat.WebP),
            Quality = (int)Math.Round(QualitySlider.Value),
            Lossless = LosslessCheck.IsChecked == true,
            UseTargetFileSizeKb = TargetKbCheck.IsChecked == true,
            TargetFileSizeKb = ParseInt(TargetKbBox.Text, 500, 10, 50000),
            OverrideDpi = OverrideDpiCheck.IsChecked == true,
            Dpi = ParseInt(DpiBox.Text, 72, 1, 2400),
            StripExifAndMetadata = StripExifCheck.IsChecked == true,
            StripAiLabelsAndC2pa = StripAiCheck.IsChecked == true,
            CleanPixelReencode = CleanPixelReencodeCheck.IsChecked == true,
            AutoOrient = AutoOrientCheck.IsChecked == true,
            ConvertAndKeepSrgbProfile = KeepSrgbCheck.IsChecked == true,
            WatermarkType = GetEnum(WatermarkTypeCombo, WatermarkType.None),
            WatermarkText = WatermarkTextBox.Text,
            WatermarkImagePath = WatermarkImageBox.Text.Trim(),
            WatermarkPosition = GetEnum(WatermarkPosCombo, AnchorPosition.BottomRight),
            WatermarkOpacity = (int)Math.Round(WatermarkOpacitySlider.Value),
            WatermarkScalePercent = (int)Math.Round(WatermarkScaleSlider.Value),
            WatermarkMarginPx = ParseInt(WatermarkMarginBox.Text, 24, 0, 1000),
            OutputAction = GetEnum(OutputActionCombo, OutputAction.SubfolderNextToSource),
            SubfolderName = string.IsNullOrWhiteSpace(SubfolderBox.Text) ? "cikti" : SubfolderBox.Text.Trim(),
            DestinationFolder = DestFolderBox.Text.Trim(),
            PreserveFolderStructure = PreserveTreeCheck.IsChecked == true,
            FilenameMask = string.IsNullOrWhiteSpace(MaskBox.Text) ? "%F" : MaskBox.Text.Trim(),
            CollisionMode = GetEnum(CollisionCombo, CollisionMode.AutoNumber),
            MaxDegreeOfParallelism = ParseInt(ParallelismBox.Text, Math.Max(1, Environment.ProcessorCount - 1), 1, 32)
        };
    }

    private void UpdateConditionalVisibility()
    {
        var resizeMode = GetEnum(ResizeModeCombo, ImgResizeMode.Fit);
        PadSettingsBox.Visibility = resizeMode == ImgResizeMode.PadToCanvas ? Visibility.Visible : Visibility.Collapsed;

        bool autoSquare = AutoSquareLongestCheck.IsChecked == true;
        bool dimsEditable = resizeMode != ImgResizeMode.KeepOriginal && !(resizeMode == ImgResizeMode.PadToCanvas && autoSquare);
        WidthBox.IsEnabled = dimsEditable;
        HeightBox.IsEnabled = dimsEditable;
        SizeUnitCombo.IsEnabled = dimsEditable;

        var padBg = GetEnum(PadBgModeCombo, PadBackgroundMode.White);
        PadCustomHexRow.Visibility = padBg == PadBackgroundMode.CustomHex ? Visibility.Visible : Visibility.Collapsed;

        var wm = GetEnum(WatermarkTypeCombo, WatermarkType.None);
        WatermarkTextPanel.Visibility = wm == WatermarkType.Text ? Visibility.Visible : Visibility.Collapsed;
        WatermarkImagePanel.Visibility = wm == WatermarkType.Image ? Visibility.Visible : Visibility.Collapsed;
        WatermarkExtraPanel.Visibility = wm != WatermarkType.None ? Visibility.Visible : Visibility.Collapsed;

        var action = GetEnum(OutputActionCombo, OutputAction.SubfolderNextToSource);
        SubfolderPanel.Visibility = action == OutputAction.SubfolderNextToSource ? Visibility.Visible : Visibility.Collapsed;
        DestFolderPanel.Visibility = action == OutputAction.CopyToFolder ? Visibility.Visible : Visibility.Collapsed;
        MaskBox.IsEnabled = action != OutputAction.OverwriteOriginal;
        CollisionCombo.IsEnabled = action != OutputAction.OverwriteOriginal;

        bool lossless = LosslessCheck.IsChecked == true;
        QualitySlider.IsEnabled = !lossless;
        TargetKbCheck.IsEnabled = !lossless;
        TargetKbBox.IsEnabled = !lossless && TargetKbCheck.IsChecked == true;
        DpiBox.IsEnabled = OverrideDpiCheck.IsChecked == true;

        QuickKeepFormatCheck.IsChecked = GetEnum(OutputFormatCombo, OutputFormat.WebP) == OutputFormat.SameAsOriginal;
        QuickOverwriteCheck.IsChecked = action == OutputAction.OverwriteOriginal;
    }

    private void UpdateMaskPreview()
    {
        var format = GetEnum(OutputFormatCombo, OutputFormat.WebP);
        var ext = ImageProcessor.GetExtensionForFormat(format, "urun_gorseli.jpg");
        var w = ParseInt(WidthBox.Text, 2000, 1, 16384);
        var h = ParseInt(HeightBox.Text, 2000, 1, 16384);
        var name = FilenameMaskFormatter.FormatBaseName(MaskBox.Text, "urun_gorseli.jpg", w, h, ext, 1);
        MaskPreviewLabel.Text = $"Örnek: {name}{ext}";
    }

    private void UpdatePadSwatch(string hex)
    {
        try
        {
            var clean = hex.Trim();
            if (!clean.StartsWith('#')) clean = "#" + clean;
            var color = (Color)ColorConverter.ConvertFromString(clean);
            PadColorSwatch.Background = new SolidColorBrush(color);
        }
        catch
        {
            // Leave previous swatch color while user types
        }
    }

    // ============ FILE QUEUE MANAGEMENT ============

    public void EnqueuePathsFromExternal(IEnumerable<string> paths)
    {
        AddPaths(paths, recursive: RecursiveCheck.IsChecked == true);
    }

    private void AddPaths(IEnumerable<string> paths, bool recursive)
    {
        var existing = new HashSet<string>(_queue.Select(q => Path.GetFullPath(q.FilePath)), StringComparer.OrdinalIgnoreCase);
        var added = new List<QueueItem>();

        foreach (var raw in paths)
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            var path = raw.Trim();

            if (Directory.Exists(path))
            {
                var option = recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
                try
                {
                    foreach (var file in Directory.EnumerateFiles(path, "*.*", option))
                    {
                        if (!ImageProcessor.IsSupportedImage(file)) continue;
                        var full = Path.GetFullPath(file);
                        if (!existing.Add(full)) continue;
                        added.Add(CreateQueueItem(full, path));
                    }
                }
                catch { }
            }
            else if (File.Exists(path) && ImageProcessor.IsSupportedImage(path))
            {
                var full = Path.GetFullPath(path);
                if (!existing.Add(full)) continue;
                added.Add(CreateQueueItem(full, Path.GetDirectoryName(full)));
            }
        }

        if (added.Count == 0) return;

        foreach (var item in added)
        {
            _queue.Add(item);
        }

        UpdateEmptyHint();

        if (QueueListView.SelectedItem is null && _queue.Count > 0)
        {
            QueueListView.SelectedIndex = 0;
        }

        SummaryLabel.Text = $"{_queue.Count} görsel kuyrukta. Ayarları kontrol edip İşlemi Başlat düğmesine basın.";

        // Load thumbnails, dimensions, and metadata/AI scan asynchronously
        Task.Run(() =>
        {
            Parallel.ForEach(added, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Math.Min(4, Environment.ProcessorCount)) }, item =>
            {
                try
                {
                    var dims = ImageProcessor.GetImageDimensions(item.FilePath);
                    var report = MetadataInspector.Inspect(item.FilePath, deepProfileRead: true);
                    var thumb = LoadThumbnail(item.FilePath, 72);

                    Dispatcher.Invoke(() =>
                    {
                        item.Width = dims.Width;
                        item.Height = dims.Height;
                        item.MetadataReport = report;
                        item.Thumbnail = thumb;

                        if (ReferenceEquals(QueueListView.SelectedItem, item))
                        {
                            DisplayMetadataReport(report, "Kaynak İncelemesi");
                            SchedulePreview();
                        }
                    });
                }
                catch
                {
                    Dispatcher.Invoke(() =>
                    {
                        item.MetadataBadge = "Okunamadı";
                        item.Status = "Hata";
                    });
                }
            });
        });
    }

    private static QueueItem CreateQueueItem(string fullPath, string? rootFolder)
    {
        long bytes = 0;
        try { bytes = new FileInfo(fullPath).Length; } catch { }
        return new QueueItem
        {
            FilePath = fullPath,
            RootSourceFolder = rootFolder,
            FileBytes = bytes,
            SizeText = QueueItem.FormatBytes(bytes)
        };
    }

    private static BitmapSource? LoadThumbnail(string path, int maxSide)
    {
        try
        {
            using var img = new ImageMagick.MagickImage(path);
            img.AutoOrient();
            img.Resize(new ImageMagick.MagickGeometry((uint)maxSide, (uint)maxSide) { IgnoreAspectRatio = false });
            using var ms = new MemoryStream();
            img.Write(ms, ImageMagick.MagickFormat.Png);
            ms.Position = 0;

            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.StreamSource = ms;
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch
        {
            return null;
        }
    }

    private void UpdateEmptyHint()
    {
        EmptyHintPanel.Visibility = _queue.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    // ============ PREVIEW & INSPECTOR ============

    private void SchedulePreview()
    {
        if (_isLoadingUi) return;
        _previewTimer.Stop();
        _previewTimer.Start();
    }

    private void TriggerPreviewRender()
    {
        var selected = QueueListView.SelectedItem as QueueItem;
        if (selected is null || !File.Exists(selected.FilePath))
        {
            PreviewImage.Source = null;
            PreviewPlaceholder.Visibility = Visibility.Visible;
            PreviewMetaLabel.Text = "";
            return;
        }

        _previewCts?.Cancel();
        _previewCts = new CancellationTokenSource();
        var token = _previewCts.Token;
        var opts = ReadOptionsFromUi();
        var path = selected.FilePath;

        Task.Run(() =>
        {
            try
            {
                var result = ImageProcessor.RenderPreview(path, opts, 460);
                if (token.IsCancellationRequested) return;

                using var ms = new MemoryStream(result.PngBytes);
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.StreamSource = ms;
                bmp.EndInit();
                bmp.Freeze();

                Dispatcher.Invoke(() =>
                {
                    if (token.IsCancellationRequested) return;
                    PreviewImage.Source = bmp;
                    PreviewPlaceholder.Visibility = Visibility.Collapsed;
                    PreviewMetaLabel.Text = $"{result.PredictedWidth}×{result.PredictedHeight} · {result.OutputExtension.TrimStart('.').ToUpperInvariant()}";
                });
            }
            catch
            {
                Dispatcher.Invoke(() =>
                {
                    PreviewPlaceholder.Text = "Önizleme oluşturulamadı";
                    PreviewPlaceholder.Visibility = Visibility.Visible;
                });
            }
        }, token);
    }

    private void DisplayMetadataReport(MetadataReport? report, string headerSuffix)
    {
        InspectorTitle.Text = $"EXIF ve AI İzi · {headerSuffix}";
        InspectorPanel.Children.Clear();

        if (report is null)
        {
            InspectorPanel.Children.Add(new TextBlock
            {
                Text = "Taranıyor...",
                FontSize = 11.5,
                Foreground = (Brush)FindResource("TextSecondaryBrush")
            });
            return;
        }

        if (report.IsClean)
        {
            InspectorPanel.Children.Add(new Border
            {
                Background = (Brush)FindResource("BadgeCleanBgBrush"),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 8, 10, 8),
                Child = new TextBlock
                {
                    Text = "Bu dosyada EXIF, GPS, XMP, IPTC, PNG metin chunk'ı, AI etiketi veya C2PA izi tespit edilmedi.",
                    Foreground = (Brush)FindResource("BadgeCleanFgBrush"),
                    FontSize = 12,
                    FontWeight = FontWeights.SemiBold,
                    TextWrapping = TextWrapping.Wrap
                }
            });
            return;
        }

        foreach (var f in report.Findings)
        {
            var bgKey = f.IsAiOrC2pa ? "BadgeAiBgBrush" : "BadgeWarnBgBrush";
            var fgKey = f.IsAiOrC2pa ? "BadgeAiFgBrush" : "BadgeWarnFgBrush";

            var row = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var pill = new Border
            {
                Background = (Brush)FindResource(bgKey),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(6, 2, 6, 2),
                Margin = new Thickness(0, 1, 8, 0),
                VerticalAlignment = VerticalAlignment.Top,
                Child = new TextBlock
                {
                    Text = f.Category,
                    Foreground = (Brush)FindResource(fgKey),
                    FontSize = 10.5,
                    FontWeight = FontWeights.Bold
                }
            };
            Grid.SetColumn(pill, 0);
            row.Children.Add(pill);

            var details = new StackPanel();
            details.Children.Add(new TextBlock
            {
                Text = f.Key,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap
            });
            if (!string.IsNullOrWhiteSpace(f.Value))
            {
                details.Children.Add(new TextBlock
                {
                    Text = f.Value,
                    FontSize = 11,
                    Foreground = (Brush)FindResource("TextSecondaryBrush"),
                    TextWrapping = TextWrapping.Wrap
                });
            }
            Grid.SetColumn(details, 1);
            row.Children.Add(details);

            InspectorPanel.Children.Add(row);
        }
    }

    // ============ BATCH PROCESSING ============

    private async void StartBatchBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_isProcessing)
        {
            _batchCts?.Cancel();
            StartBatchBtn.IsEnabled = false;
            StartBatchBtn.Content = "İptal ediliyor...";
            return;
        }

        if (_queue.Count == 0)
        {
            MessageBox.Show("İşleme başlamak için önce en az bir görsel ekleyin.", "Kimg Resizer",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var options = ReadOptionsFromUi();
        if (options.OutputAction == OutputAction.OverwriteOriginal)
        {
            var confirm = MessageBox.Show(
                "Orijinal dosyaların üzerine yazma seçeneği aktif. Devam etmek istiyor musunuz?",
                "Üzerine Yazma Onayı",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (confirm != MessageBoxResult.Yes) return;
        }

        _isProcessing = true;
        _batchCts = new CancellationTokenSource();
        var token = _batchCts.Token;

        StartBatchBtn.Content = "İptal Et";
        BatchProgressBar.Value = 0;
        BatchProgressBar.Maximum = _queue.Count;

        var items = _queue.ToList();
        foreach (var item in items)
        {
            item.Status = "Bekliyor";
        }

        int done = 0;
        int okCount = 0;
        int skipCount = 0;
        int errCount = 0;
        long totalBefore = 0;
        long totalAfter = 0;
        string? firstOutDir = null;
        var sw = Stopwatch.StartNew();

        await Task.Run(() =>
        {
            var po = new ParallelOptions
            {
                MaxDegreeOfParallelism = Math.Max(1, options.MaxDegreeOfParallelism),
                CancellationToken = token
            };

            try
            {
                Parallel.For(0, items.Count, po, i =>
                {
                    var item = items[i];
                    Dispatcher.Invoke(() => item.Status = "İşleniyor...");

                    var result = ImageProcessor.ProcessFile(item.FilePath, item.RootSourceFolder, i + 1, options, token);

                    int currentDone = Interlocked.Increment(ref done);
                    if (result.Success && !result.Skipped)
                    {
                        Interlocked.Increment(ref okCount);
                        Interlocked.Add(ref totalBefore, result.OriginalBytes);
                        Interlocked.Add(ref totalAfter, result.OutputBytes);
                        if (firstOutDir is null && !string.IsNullOrWhiteSpace(result.OutputPath))
                        {
                            firstOutDir = Path.GetDirectoryName(result.OutputPath);
                        }
                    }
                    else if (result.Skipped)
                    {
                        Interlocked.Increment(ref skipCount);
                    }
                    else
                    {
                        Interlocked.Increment(ref errCount);
                    }

                    Dispatcher.Invoke(() =>
                    {
                        BatchProgressBar.Value = currentDone;
                        if (result.Skipped)
                        {
                            item.Status = "Atlandı";
                            item.LastOutputPath = result.OutputPath;
                        }
                        else if (result.Success)
                        {
                            item.LastOutputPath = result.OutputPath;
                            item.OutputBytes = result.OutputBytes;
                            item.Status = $"Tamam ({QueueItem.FormatBytes(result.OutputBytes)})";
                        }
                        else
                        {
                            item.Status = $"Hata: {result.ErrorMessage}";
                        }

                        SummaryLabel.Text = $"{currentDone}/{items.Count} işlendi...";
                    });
                });
            }
            catch (OperationCanceledException)
            {
                // Clean cancellation
            }
        });

        sw.Stop();
        bool wasCancelled = token.IsCancellationRequested;

        _isProcessing = false;
        _batchCts?.Dispose();
        _batchCts = null;

        StartBatchBtn.Content = "İşlemi Başlat";
        StartBatchBtn.IsEnabled = true;

        if (!string.IsNullOrWhiteSpace(firstOutDir))
        {
            _lastOutputDirectory = firstOutDir;
            OpenOutputBtn.IsEnabled = Directory.Exists(firstOutDir);
        }

        var selected = QueueListView.SelectedItem as QueueItem;
        VerifyOutputBtn.IsEnabled = selected?.LastOutputPath is not null && File.Exists(selected.LastOutputPath);

        var stats = new BatchSummaryStats
        {
            ProcessedCount = okCount,
            SkippedCount = skipCount,
            ErrorCount = errCount,
            TotalBeforeBytes = totalBefore,
            TotalAfterBytes = totalAfter,
            ElapsedSeconds = sw.Elapsed.TotalSeconds,
            WasCancelled = wasCancelled,
            OutputDirectory = firstOutDir ?? _lastOutputDirectory
        };

        string savingsText = okCount > 0 && totalBefore > 0
            ? $" · {BatchSummaryStats.FormatBytes(totalBefore)} → {BatchSummaryStats.FormatBytes(totalAfter)} · {stats.GetSummaryMessage()}"
            : "";

        SummaryLabel.Text = wasCancelled
            ? $"İptal edildi. {okCount} tamamlandı, {errCount} hata."
            : $"Bitti: {okCount} tamamlandı" +
              (skipCount > 0 ? $", {skipCount} atlandı" : "") +
              (errCount > 0 ? $", {errCount} hata" : "") +
              savingsText;

        if (okCount > 0 || errCount > 0 || skipCount > 0)
        {
            var dlg = new BatchSummaryDialog(stats, _isDarkTheme) { Owner = this };
            dlg.ShowDialog();
        }
    }

    // ============ UI EVENTS ============

    private void AddFilesBtn_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "Görselleri Seç",
            Multiselect = true,
            Filter = "Görsel Dosyaları|*.jpg;*.jpeg;*.png;*.webp;*.avif;*.bmp;*.tif;*.tiff;*.gif;*.heic;*.heif;*.ico;*.jfif|Tüm Dosyalar|*.*"
        };
        if (dlg.ShowDialog(this) == true)
        {
            AddPaths(dlg.FileNames, recursive: false);
        }
    }

    private void AddFolderBtn_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog
        {
            Title = "Görsel Klasörünü Seç",
            Multiselect = true
        };
        if (dlg.ShowDialog(this) == true)
        {
            AddPaths(dlg.FolderNames, recursive: RecursiveCheck.IsChecked == true);
        }
    }

    private void RemoveSelectedBtn_Click(object sender, RoutedEventArgs e)
    {
        var selected = QueueListView.SelectedItems.Cast<QueueItem>().ToList();
        foreach (var item in selected)
        {
            _queue.Remove(item);
        }
        UpdateEmptyHint();
        SchedulePreview();
    }

    private void ClearQueueBtn_Click(object sender, RoutedEventArgs e)
    {
        _queue.Clear();
        PreviewImage.Source = null;
        PreviewPlaceholder.Visibility = Visibility.Visible;
        PreviewMetaLabel.Text = "";
        InspectorPanel.Children.Clear();
        VerifyOutputBtn.IsEnabled = false;
        UpdateEmptyHint();
        SummaryLabel.Text = "Liste temizlendi.";
    }

    private void Window_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] dropped)
        {
            AddPaths(dropped, recursive: RecursiveCheck.IsChecked == true);
            e.Handled = true;
        }
    }

    private void Queue_DragOver(object sender, DragEventArgs e)
    {
        bool hasFiles = e.Data.GetDataPresent(DataFormats.FileDrop);
        e.Effects = hasFiles ? DragDropEffects.Copy : DragDropEffects.None;
        if (hasFiles)
        {
            var accent = (Brush)FindResource("AccentBrush");
            QueueListView.BorderBrush = accent;
            EmptyHintPanel.BorderBrush = accent;
        }
        e.Handled = true;
    }

    private void Queue_DragLeave(object sender, DragEventArgs e)
    {
        var normal = (Brush)FindResource("BorderBrush");
        QueueListView.BorderBrush = normal;
        EmptyHintPanel.BorderBrush = normal;
    }

    private void Queue_Drop(object sender, DragEventArgs e)
    {
        var normal = (Brush)FindResource("BorderBrush");
        QueueListView.BorderBrush = normal;
        EmptyHintPanel.BorderBrush = normal;

        if (e.Data.GetData(DataFormats.FileDrop) is string[] dropped)
        {
            AddPaths(dropped, recursive: RecursiveCheck.IsChecked == true);
            e.Handled = true;
        }
    }

    private void QuickKeepFormatCheck_Click(object sender, RoutedEventArgs e)
    {
        if (_isLoadingUi) return;
        _isLoadingUi = true;
        try
        {
            SelectEnum(OutputFormatCombo, QuickKeepFormatCheck.IsChecked == true ? OutputFormat.SameAsOriginal : OutputFormat.WebP);
            UpdateConditionalVisibility();
            UpdateMaskPreview();
        }
        finally
        {
            _isLoadingUi = false;
        }
        SchedulePreview();
    }

    private void QuickOverwriteCheck_Click(object sender, RoutedEventArgs e)
    {
        if (_isLoadingUi) return;
        _isLoadingUi = true;
        try
        {
            SelectEnum(OutputActionCombo, QuickOverwriteCheck.IsChecked == true ? OutputAction.OverwriteOriginal : OutputAction.SubfolderNextToSource);
            UpdateConditionalVisibility();
            UpdateMaskPreview();
        }
        finally
        {
            _isLoadingUi = false;
        }
        SchedulePreview();
    }

    private void QueueColumnHeader_Click(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is not GridViewColumnHeader header ||
            header.Role == GridViewColumnHeaderRole.Padding ||
            header.Tag is not string sortKey)
        {
            return;
        }

        if (string.Equals(_sortColumn, sortKey, StringComparison.Ordinal))
        {
            _sortDescending = !_sortDescending;
        }
        else
        {
            _sortColumn = sortKey;
            _sortDescending = sortKey is "FileBytes" or "Dimensions" or "Metadata";
            if (_lastSortHeader is not null && _lastSortBaseLabel is not null)
            {
                _lastSortHeader.Content = _lastSortBaseLabel;
            }
            _lastSortHeader = header;
            _lastSortBaseLabel = (header.Content?.ToString() ?? "").TrimEnd(' ', '▲', '▼');
        }

        header.Content = $"{_lastSortBaseLabel} {(_sortDescending ? "▼" : "▲")}";
        ApplyQueueSort(sortKey, _sortDescending);
    }

    private void ApplyQueueSort(string sortKey, bool descending)
    {
        if (_queue.Count <= 1) return;

        IOrderedEnumerable<QueueItem> ordered = sortKey switch
        {
            "FileName" => descending
                ? _queue.OrderByDescending(q => q.FileName, NaturalStringComparer.Instance)
                : _queue.OrderBy(q => q.FileName, NaturalStringComparer.Instance),
            "Dimensions" => descending
                ? _queue.OrderByDescending(q => q.PixelArea).ThenByDescending(q => q.Width).ThenByDescending(q => q.Height)
                : _queue.OrderBy(q => q.PixelArea).ThenBy(q => q.Width).ThenBy(q => q.Height),
            "FileBytes" => descending
                ? _queue.OrderByDescending(q => q.FileBytes)
                : _queue.OrderBy(q => q.FileBytes),
            "Metadata" => descending
                ? _queue.OrderByDescending(q => q.MetadataSortRank).ThenByDescending(q => q.MetadataBadge, StringComparer.CurrentCultureIgnoreCase)
                : _queue.OrderBy(q => q.MetadataSortRank).ThenBy(q => q.MetadataBadge, StringComparer.CurrentCultureIgnoreCase),
            "Status" => descending
                ? _queue.OrderByDescending(q => q.Status, StringComparer.CurrentCultureIgnoreCase)
                : _queue.OrderBy(q => q.Status, StringComparer.CurrentCultureIgnoreCase),
            _ => _queue.OrderBy(q => q.FileName, NaturalStringComparer.Instance)
        };

        var target = ordered.ToList();
        for (int newIdx = 0; newIdx < target.Count; newIdx++)
        {
            int oldIdx = _queue.IndexOf(target[newIdx]);
            if (oldIdx != newIdx)
            {
                _queue.Move(oldIdx, newIdx);
            }
        }
    }

    private void QueueListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var item = QueueListView.SelectedItem as QueueItem;
        if (item is null)
        {
            VerifyOutputBtn.IsEnabled = false;
            return;
        }

        DisplayMetadataReport(item.MetadataReport, "Kaynak");
        VerifyOutputBtn.IsEnabled = !string.IsNullOrWhiteSpace(item.LastOutputPath) && File.Exists(item.LastOutputPath);
        SchedulePreview();
    }

    private void VerifyOutputBtn_Click(object sender, RoutedEventArgs e)
    {
        var item = QueueListView.SelectedItem as QueueItem;
        if (item?.LastOutputPath is null || !File.Exists(item.LastOutputPath)) return;

        var report = MetadataInspector.Inspect(item.LastOutputPath, deepProfileRead: true);
        DisplayMetadataReport(report, "Çıktı Doğrulaması");
    }

    private void ProfileCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoadingUi) return;
        if (ProfileCombo.SelectedItem is ProcessingOptions p)
        {
            ApplyOptionsToUi(p);
            SchedulePreview();
        }
    }

    private void SaveProfileBtn_Click(object sender, RoutedEventArgs e)
    {
        var current = ReadOptionsFromUi();
        var defaultName = current.ProfileName == "Varsayılan" || string.IsNullOrWhiteSpace(current.ProfileName)
            ? "Yeni Profil"
            : current.ProfileName;

        var name = PromptDialog.Show(this, "Profili Kaydet", "Profil adını girin:", defaultName, _isDarkTheme);
        if (string.IsNullOrWhiteSpace(name)) return;

        current.ProfileName = name.Trim();
        var existingIndex = _profiles.FindIndex(p => string.Equals(p.ProfileName, current.ProfileName, StringComparison.OrdinalIgnoreCase));
        if (existingIndex >= 0)
        {
            _profiles[existingIndex] = current;
        }
        else
        {
            _profiles.Add(current);
        }

        _profileManager.SaveProfiles(_profiles);
        _isLoadingUi = true;
        ProfileCombo.ItemsSource = null;
        ProfileCombo.ItemsSource = _profiles;
        ProfileCombo.SelectedItem = existingIndex >= 0 ? _profiles[existingIndex] : current;
        _isLoadingUi = false;

        SummaryLabel.Text = $"Profil kaydedildi: {current.ProfileName}";
    }

    private void DeleteProfileBtn_Click(object sender, RoutedEventArgs e)
    {
        if (ProfileCombo.SelectedItem is not ProcessingOptions p) return;
        if (_profiles.Count <= 1)
        {
            MessageBox.Show("En az bir profil kalmalıdır.", "Kimg Resizer", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        _profiles.Remove(p);
        _profileManager.SaveProfiles(_profiles);
        _isLoadingUi = true;
        ProfileCombo.ItemsSource = null;
        ProfileCombo.ItemsSource = _profiles;
        ProfileCombo.SelectedIndex = 0;
        ApplyOptionsToUi(_profiles[0]);
        _isLoadingUi = false;
    }

    private void ShellToggleBtn_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (ShellIntegrationService.IsRegistered())
            {
                ShellIntegrationService.Unregister();
                SummaryLabel.Text = "Windows sağ tık menüsü kaydı kaldırıldı.";
            }
            else
            {
                var exePath = Process.GetCurrentProcess().MainModule?.FileName;
                if (string.IsNullOrWhiteSpace(exePath))
                {
                    MessageBox.Show("Çalıştırılabilir dosya yolu alınamadı.", "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }
                ShellIntegrationService.Register(exePath);
                SummaryLabel.Text = "Windows sağ tık menüsüne eklendi.";
            }
            UpdateShellButtonState();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Sağ tık menüsü güncellenemedi: {ex.Message}", "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void UpdateShellButtonState()
    {
        ShellToggleBtn.Content = ShellIntegrationService.IsRegistered()
            ? "Sağ Tık: Açık"
            : "Sağ Tık: Kapalı";
    }

    private void ThemeToggleBtn_Click(object sender, RoutedEventArgs e)
    {
        _isDarkTheme = !_isDarkTheme;
        ((App)Application.Current).SwitchTheme(_isDarkTheme);
        DwmHelper.ApplyWindowTheme(this, _isDarkTheme);
        ThemeToggleBtn.Content = _isDarkTheme ? "Açık Tema" : "Koyu Tema";
    }

    private void MinimizeBtn_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void MaximizeBtn_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState == WindowState.Maximized
            ? WindowState.Normal
            : WindowState.Maximized;
    }

    private void CloseBtn_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void Window_StateChanged(object sender, EventArgs e)
    {
        if (WindowState == WindowState.Maximized)
        {
            RootChromeBorder.Padding = new Thickness(7);
            RootChromeBorder.BorderThickness = new Thickness(0);
            MaximizeIconPath.Data = Geometry.Parse("M 2.5,0.5 L 9.5,0.5 L 9.5,7.5 M 0.5,2.5 L 7.5,2.5 L 7.5,9.5 L 0.5,9.5 Z");
            MaximizeBtn.ToolTip = "Önceki Boyut";
        }
        else
        {
            RootChromeBorder.Padding = new Thickness(0);
            RootChromeBorder.BorderThickness = new Thickness(1);
            MaximizeIconPath.Data = Geometry.Parse("M 0.5,0.5 L 9.5,0.5 L 9.5,9.5 L 0.5,9.5 Z");
            MaximizeBtn.ToolTip = "Ekranı Kapla";
        }
    }

    private void SwapDimensionsBtn_Click(object sender, RoutedEventArgs e)
    {
        (WidthBox.Text, HeightBox.Text) = (HeightBox.Text, WidthBox.Text);
    }

    private void PickWatermarkBtn_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "Filigran Logo Görselini Seç",
            Filter = "Görseller|*.png;*.webp;*.jpg;*.jpeg"
        };
        if (dlg.ShowDialog(this) == true)
        {
            WatermarkImageBox.Text = dlg.FileName;
        }
    }

    private void PickDestFolderBtn_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog { Title = "Hedef Klasörü Seç" };
        if (dlg.ShowDialog(this) == true)
        {
            DestFolderBox.Text = dlg.FolderName;
        }
    }

    private void OpenOutputBtn_Click(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(_lastOutputDirectory) && Directory.Exists(_lastOutputDirectory))
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = _lastOutputDirectory,
                UseShellExecute = true
            });
        }
    }

    private void Setting_Changed(object sender, RoutedEventArgs e)
    {
        if (_isLoadingUi) return;
        UpdateConditionalVisibility();
        UpdateMaskPreview();
        SchedulePreview();
    }

    private void Setting_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoadingUi) return;
        UpdateConditionalVisibility();
        UpdateMaskPreview();
        SchedulePreview();
    }

    private void Setting_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_isLoadingUi) return;
        UpdateMaskPreview();
        SchedulePreview();
    }

    private void PadHex_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_isLoadingUi) return;
        UpdatePadSwatch(PadCustomHexBox.Text);
        SchedulePreview();
    }

    private void PadMarginSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (PadMarginLabel is null) return;
        PadMarginLabel.Text = $"%{(int)Math.Round(e.NewValue)}";
        if (!_isLoadingUi) SchedulePreview();
    }

    private void QualitySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (QualityLabel is null) return;
        QualityLabel.Text = ((int)Math.Round(e.NewValue)).ToString();
    }

    private void WatermarkSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (WatermarkOpacityLabel is not null)
            WatermarkOpacityLabel.Text = $"%{(int)Math.Round(WatermarkOpacitySlider.Value)}";
        if (WatermarkScaleLabel is not null)
            WatermarkScaleLabel.Text = $"%{(int)Math.Round(WatermarkScaleSlider.Value)}";
        if (!_isLoadingUi) SchedulePreview();
    }

    // ============ HELPERS ============

    private static void SelectEnum<T>(ComboBox combo, T value)
    {
        if (combo.ItemsSource is IEnumerable<EnumOption<T>> items)
        {
            combo.SelectedItem = items.FirstOrDefault(i => EqualityComparer<T>.Default.Equals(i.Value, value));
        }
    }

    private static T GetEnum<T>(ComboBox combo, T fallback)
    {
        return combo.SelectedItem is EnumOption<T> opt ? opt.Value : fallback;
    }

    private static int ParseInt(string? text, int fallback, int min, int max)
    {
        if (int.TryParse(text?.Trim(), out int val))
        {
            return Math.Clamp(val, min, max);
        }
        return fallback;
    }
}

internal sealed class PromptDialog : Window
{
    private readonly TextBox _input;

    private PromptDialog(Window owner, string title, string prompt, string defaultValue, bool isDark)
    {
        Owner = owner;
        Title = title;
        Width = 420;
        SizeToContent = SizeToContent.Height;
        MinHeight = 175;
        ResizeMode = System.Windows.ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = (Brush)owner.FindResource("BgWindowBrush");
        SourceInitialized += (_, _) => DwmHelper.ApplyWindowTheme(this, isDark);

        var root = new Grid { Margin = new Thickness(18) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var label = new TextBlock
        {
            Text = prompt,
            FontSize = 13,
            Foreground = (Brush)owner.FindResource("TextPrimaryBrush"),
            Margin = new Thickness(0, 0, 0, 10)
        };
        Grid.SetRow(label, 0);
        root.Children.Add(label);

        _input = new TextBox { Text = defaultValue, Margin = new Thickness(0, 0, 0, 16), MinHeight = 32 };
        Grid.SetRow(_input, 1);
        root.Children.Add(_input);

        var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var cancel = new Button
        {
            Content = "İptal",
            Style = (Style)owner.FindResource("AppButton"),
            Padding = new Thickness(16, 7, 16, 7),
            Margin = new Thickness(0, 0, 10, 0),
            IsCancel = true
        };
        var ok = new Button
        {
            Content = "Kaydet",
            Style = (Style)owner.FindResource("PrimaryButton"),
            Padding = new Thickness(16, 7, 16, 7),
            IsDefault = true
        };
        ok.Click += (_, _) => DialogResult = true;
        btns.Children.Add(cancel);
        btns.Children.Add(ok);
        Grid.SetRow(btns, 2);
        root.Children.Add(btns);

        Content = root;
        Loaded += (_, _) => { _input.Focus(); _input.SelectAll(); };
    }

    public static string? Show(Window owner, string title, string prompt, string defaultValue, bool isDark)
    {
        var dlg = new PromptDialog(owner, title, prompt, defaultValue, isDark);
        return dlg.ShowDialog() == true ? dlg._input.Text : null;
    }
}
