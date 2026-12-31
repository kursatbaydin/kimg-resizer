using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using PixForge.App.Dialogs;
using PixForge.App.Helpers;
using PixForge.App.Localization;
using PixForge.App.Models;
using PixForge.Core.Models;
using PixForge.Core.Services;
using ImgResizeMode = PixForge.Core.Models.ResizeMode;

namespace PixForge.App;

public partial class MainWindow : Window
{
    private readonly ObservableCollection<QueueItem> _queue = [];
    private readonly ProfileManager _profileManager = new();
    private readonly AppSettingsManager _settingsManager = new();
    private readonly AppSettings _settings;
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
    private string _inspectorContext = "source";

    public MainWindow() : this(isSelfCheck: false) { }

    public MainWindow(bool isSelfCheck)
    {
        InitializeComponent();

        _settings = isSelfCheck ? new AppSettings() : _settingsManager.Load();
        _isDarkTheme = _settings.IsDarkTheme;

        if (Application.Current is App app)
        {
            app.SwitchTheme(_isDarkTheme);
            app.SwitchLanguage(_settings.Language);
        }

        SourceInitialized += (_, _) => DwmHelper.ApplyWindowTheme(this, _isDarkTheme);

        _previewTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(220) };
        _previewTimer.Tick += (_, _) =>
        {
            _previewTimer.Stop();
            TriggerPreviewRender();
        };

        QueueListView.ItemsSource = _queue;
        PopulateEnumCombos(preserveSelection: false);
        LoadProfilesAndApplyDefault();
        UpdateHeaderButtonsState();
        UpdateConditionalVisibility();
        UpdateMaskPreview();
        UpdateColumnHeaders();
        InspectorTitle.Text = $"{Loc.Get("Str_InspectorPrefix")} · {Loc.Get("Str_InspectorSource")}";

        _isLoadingUi = false;

        if (!isSelfCheck)
        {
            UpdateEmptyHint();
        }
    }

    private void PopulateEnumCombos(bool preserveSelection)
    {
        var prevResize = preserveSelection ? GetEnum(ResizeModeCombo, ImgResizeMode.Fit) : ImgResizeMode.Fit;
        var prevUnit = preserveSelection ? GetEnum(SizeUnitCombo, SizeUnit.Pixels) : SizeUnit.Pixels;
        var prevPadBg = preserveSelection ? GetEnum(PadBgModeCombo, PadBackgroundMode.White) : PadBackgroundMode.White;
        var prevFilter = preserveSelection ? GetEnum(FilterCombo, ResampleFilter.Lanczos) : ResampleFilter.Lanczos;
        var prevRot = preserveSelection ? GetEnum(RotationCombo, 0) : 0;
        var prevFmt = preserveSelection ? GetEnum(OutputFormatCombo, OutputFormat.WebP) : OutputFormat.WebP;
        var prevWmType = preserveSelection ? GetEnum(WatermarkTypeCombo, WatermarkType.None) : WatermarkType.None;
        var prevWmPos = preserveSelection ? GetEnum(WatermarkPosCombo, AnchorPosition.BottomRight) : AnchorPosition.BottomRight;
        var prevOutAct = preserveSelection ? GetEnum(OutputActionCombo, OutputAction.SubfolderNextToSource) : OutputAction.SubfolderNextToSource;
        var prevColl = preserveSelection ? GetEnum(CollisionCombo, CollisionMode.AutoNumber) : CollisionMode.AutoNumber;

        bool tr = Loc.IsTurkish;

        bool wasLoading = _isLoadingUi;
        _isLoadingUi = true;
        try
        {
            ResizeModeCombo.ItemsSource = tr
                ? new[]
                {
                    new EnumOption<ImgResizeMode>(ImgResizeMode.Fit, "Orantıyı koruyarak içine sığdır"),
                    new EnumOption<ImgResizeMode>(ImgResizeMode.PadToCanvas, "Kenarlara boşluk ekleyerek sığdır (Kare / Tuval)"),
                    new EnumOption<ImgResizeMode>(ImgResizeMode.FillCrop, "Doldur ve ortadan kırp"),
                    new EnumOption<ImgResizeMode>(ImgResizeMode.Stretch, "Orantısız esnet"),
                    new EnumOption<ImgResizeMode>(ImgResizeMode.KeepOriginal, "Boyutu değiştirme (orijinal kalsın)")
                }
                : new[]
                {
                    new EnumOption<ImgResizeMode>(ImgResizeMode.Fit, "Fit inside while keeping aspect ratio"),
                    new EnumOption<ImgResizeMode>(ImgResizeMode.PadToCanvas, "Pad to canvas / square"),
                    new EnumOption<ImgResizeMode>(ImgResizeMode.FillCrop, "Fill and center crop"),
                    new EnumOption<ImgResizeMode>(ImgResizeMode.Stretch, "Stretch (ignore aspect ratio)"),
                    new EnumOption<ImgResizeMode>(ImgResizeMode.KeepOriginal, "Keep original dimensions")
                };

            SizeUnitCombo.ItemsSource = tr
                ? new[]
                {
                    new EnumOption<SizeUnit>(SizeUnit.Pixels, "Piksel"),
                    new EnumOption<SizeUnit>(SizeUnit.Percent, "Yüzde (%)")
                }
                : new[]
                {
                    new EnumOption<SizeUnit>(SizeUnit.Pixels, "Pixels"),
                    new EnumOption<SizeUnit>(SizeUnit.Percent, "Percent (%)")
                };

            PadBgModeCombo.ItemsSource = tr
                ? new[]
                {
                    new EnumOption<PadBackgroundMode>(PadBackgroundMode.White, "Beyaz"),
                    new EnumOption<PadBackgroundMode>(PadBackgroundMode.Black, "Siyah"),
                    new EnumOption<PadBackgroundMode>(PadBackgroundMode.Transparent, "Şeffaf (PNG / WebP / AVIF)"),
                    new EnumOption<PadBackgroundMode>(PadBackgroundMode.AutoCorner, "Otomatik köşe rengi"),
                    new EnumOption<PadBackgroundMode>(PadBackgroundMode.CustomHex, "Özel HEX renk")
                }
                : new[]
                {
                    new EnumOption<PadBackgroundMode>(PadBackgroundMode.White, "White"),
                    new EnumOption<PadBackgroundMode>(PadBackgroundMode.Black, "Black"),
                    new EnumOption<PadBackgroundMode>(PadBackgroundMode.Transparent, "Transparent (PNG / WebP / AVIF)"),
                    new EnumOption<PadBackgroundMode>(PadBackgroundMode.AutoCorner, "Auto corner color"),
                    new EnumOption<PadBackgroundMode>(PadBackgroundMode.CustomHex, "Custom HEX color")
                };

            FilterCombo.ItemsSource = tr
                ? new[]
                {
                    new EnumOption<ResampleFilter>(ResampleFilter.Lanczos, "Lanczos (keskin ve dengeli)"),
                    new EnumOption<ResampleFilter>(ResampleFilter.Catrom, "Catmull Rom (çok keskin)"),
                    new EnumOption<ResampleFilter>(ResampleFilter.Mitchell, "Mitchell (yumuşak geçiş)"),
                    new EnumOption<ResampleFilter>(ResampleFilter.Triangle, "Triangle (hızlı)")
                }
                : new[]
                {
                    new EnumOption<ResampleFilter>(ResampleFilter.Lanczos, "Lanczos (sharp and balanced)"),
                    new EnumOption<ResampleFilter>(ResampleFilter.Catrom, "Catmull Rom (very sharp)"),
                    new EnumOption<ResampleFilter>(ResampleFilter.Mitchell, "Mitchell (smooth)"),
                    new EnumOption<ResampleFilter>(ResampleFilter.Triangle, "Triangle (fast)")
                };

            RotationCombo.ItemsSource = tr
                ? new[]
                {
                    new EnumOption<int>(0, "Döndürme yok (0°)"),
                    new EnumOption<int>(90, "Sağa 90°"),
                    new EnumOption<int>(180, "180°"),
                    new EnumOption<int>(270, "Sola 90°")
                }
                : new[]
                {
                    new EnumOption<int>(0, "No rotation (0°)"),
                    new EnumOption<int>(90, "Rotate 90° CW"),
                    new EnumOption<int>(180, "Rotate 180°"),
                    new EnumOption<int>(270, "Rotate 90° CCW")
                };

            OutputFormatCombo.ItemsSource = tr
                ? new[]
                {
                    new EnumOption<OutputFormat>(OutputFormat.WebP, "WebP (önerilen web formatı)"),
                    new EnumOption<OutputFormat>(OutputFormat.Avif, "AVIF (en küçük dosya boyutu)"),
                    new EnumOption<OutputFormat>(OutputFormat.Jpeg, "JPEG"),
                    new EnumOption<OutputFormat>(OutputFormat.Png, "PNG"),
                    new EnumOption<OutputFormat>(OutputFormat.SameAsOriginal, "Orijinal formatı koru"),
                    new EnumOption<OutputFormat>(OutputFormat.Tiff, "TIFF"),
                    new EnumOption<OutputFormat>(OutputFormat.Bmp, "BMP"),
                    new EnumOption<OutputFormat>(OutputFormat.Ico, "ICO (256px simge)")
                }
                : new[]
                {
                    new EnumOption<OutputFormat>(OutputFormat.WebP, "WebP (recommended for web)"),
                    new EnumOption<OutputFormat>(OutputFormat.Avif, "AVIF (smallest file size)"),
                    new EnumOption<OutputFormat>(OutputFormat.Jpeg, "JPEG"),
                    new EnumOption<OutputFormat>(OutputFormat.Png, "PNG"),
                    new EnumOption<OutputFormat>(OutputFormat.SameAsOriginal, "Keep original format"),
                    new EnumOption<OutputFormat>(OutputFormat.Tiff, "TIFF"),
                    new EnumOption<OutputFormat>(OutputFormat.Bmp, "BMP"),
                    new EnumOption<OutputFormat>(OutputFormat.Ico, "ICO (256px icon)")
                };

            WatermarkTypeCombo.ItemsSource = tr
                ? new[]
                {
                    new EnumOption<WatermarkType>(WatermarkType.None, "Filigran kapalı"),
                    new EnumOption<WatermarkType>(WatermarkType.Text, "Metin filigranı"),
                    new EnumOption<WatermarkType>(WatermarkType.Image, "Logo görsel filigranı")
                }
                : new[]
                {
                    new EnumOption<WatermarkType>(WatermarkType.None, "No watermark"),
                    new EnumOption<WatermarkType>(WatermarkType.Text, "Text watermark"),
                    new EnumOption<WatermarkType>(WatermarkType.Image, "Image logo watermark")
                };

            WatermarkPosCombo.ItemsSource = tr
                ? new[]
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
                }
                : new[]
                {
                    new EnumOption<AnchorPosition>(AnchorPosition.TopLeft, "Top Left"),
                    new EnumOption<AnchorPosition>(AnchorPosition.TopCenter, "Top Center"),
                    new EnumOption<AnchorPosition>(AnchorPosition.TopRight, "Top Right"),
                    new EnumOption<AnchorPosition>(AnchorPosition.MiddleLeft, "Middle Left"),
                    new EnumOption<AnchorPosition>(AnchorPosition.Center, "Center"),
                    new EnumOption<AnchorPosition>(AnchorPosition.MiddleRight, "Middle Right"),
                    new EnumOption<AnchorPosition>(AnchorPosition.BottomLeft, "Bottom Left"),
                    new EnumOption<AnchorPosition>(AnchorPosition.BottomCenter, "Bottom Center"),
                    new EnumOption<AnchorPosition>(AnchorPosition.BottomRight, "Bottom Right")
                };

            OutputActionCombo.ItemsSource = tr
                ? new[]
                {
                    new EnumOption<OutputAction>(OutputAction.SubfolderNextToSource, "Kaynak yanında alt klasöre kaydet"),
                    new EnumOption<OutputAction>(OutputAction.CopyToFolder, "Özel klasöre kaydet"),
                    new EnumOption<OutputAction>(OutputAction.SameFolderWithMask, "Aynı klasöre yeni adla kaydet"),
                    new EnumOption<OutputAction>(OutputAction.OverwriteOriginal, "Orijinal dosyaların üzerine yaz")
                }
                : new[]
                {
                    new EnumOption<OutputAction>(OutputAction.SubfolderNextToSource, "Save to subfolder next to source"),
                    new EnumOption<OutputAction>(OutputAction.CopyToFolder, "Copy to custom folder"),
                    new EnumOption<OutputAction>(OutputAction.SameFolderWithMask, "Save to same folder with mask"),
                    new EnumOption<OutputAction>(OutputAction.OverwriteOriginal, "Overwrite original files")
                };

            CollisionCombo.ItemsSource = tr
                ? new[]
                {
                    new EnumOption<CollisionMode>(CollisionMode.AutoNumber, "Numara ekle (_1, _2)"),
                    new EnumOption<CollisionMode>(CollisionMode.Overwrite, "Üzerine yaz"),
                    new EnumOption<CollisionMode>(CollisionMode.Skip, "Atla")
                }
                : new[]
                {
                    new EnumOption<CollisionMode>(CollisionMode.AutoNumber, "Auto-number (_1, _2)"),
                    new EnumOption<CollisionMode>(CollisionMode.Overwrite, "Overwrite"),
                    new EnumOption<CollisionMode>(CollisionMode.Skip, "Skip")
                };

            if (preserveSelection)
            {
                SelectEnum(ResizeModeCombo, prevResize);
                SelectEnum(SizeUnitCombo, prevUnit);
                SelectEnum(PadBgModeCombo, prevPadBg);
                SelectEnum(FilterCombo, prevFilter);
                SelectEnum(RotationCombo, prevRot);
                SelectEnum(OutputFormatCombo, prevFmt);
                SelectEnum(WatermarkTypeCombo, prevWmType);
                SelectEnum(WatermarkPosCombo, prevWmPos);
                SelectEnum(OutputActionCombo, prevOutAct);
                SelectEnum(CollisionCombo, prevColl);
            }
        }
        finally
        {
            _isLoadingUi = wasLoading;
        }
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
            PadMarginLabel.Text = FormatPercent((int)Math.Round(o.PadMarginPercent));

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
            WatermarkOpacityLabel.Text = FormatPercent(o.WatermarkOpacity);
            WatermarkScaleSlider.Value = o.WatermarkScalePercent;
            WatermarkScaleLabel.Text = FormatPercent(o.WatermarkScalePercent);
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
        bool tr = Loc.IsTurkish;
        return new ProcessingOptions
        {
            ProfileName = (ProfileCombo.SelectedItem as ProcessingOptions)?.ProfileName ?? (tr ? "Özel" : "Custom"),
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
            SubfolderName = string.IsNullOrWhiteSpace(SubfolderBox.Text) ? "output" : SubfolderBox.Text.Trim(),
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
        bool tr = Loc.IsTurkish;
        var format = GetEnum(OutputFormatCombo, OutputFormat.WebP);
        var sample = tr ? "urun_gorseli.jpg" : "product_image.jpg";
        var ext = ImageProcessor.GetExtensionForFormat(format, sample);
        var w = ParseInt(WidthBox.Text, 2000, 1, 16384);
        var h = ParseInt(HeightBox.Text, 2000, 1, 16384);
        var name = FilenameMaskFormatter.FormatBaseName(MaskBox.Text, sample, w, h, ext, 1);
        MaskPreviewLabel.Text = tr ? $"Örnek: {name}{ext}" : $"Example: {name}{ext}";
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
        catch { }
    }

    private static string FormatPercent(int value) => Loc.IsTurkish ? $"%{value}" : $"{value}%";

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
            FocusSelectedQueueItem();
        }

        SummaryLabel.Text = Loc.IsTurkish
            ? $"{_queue.Count} görsel kuyrukta. Ayarları kontrol edip İşlemi Başlat düğmesine basın."
            : $"{_queue.Count} images queued. Check your settings and click Start.";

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
                        item.MetadataBadge = report.GetSummaryBadge(Loc.IsTurkish);
                        item.Thumbnail = thumb;

                        if (ReferenceEquals(QueueListView.SelectedItem, item))
                        {
                            _inspectorContext = "source";
                            DisplayMetadataReport(report, Loc.Get("Str_InspectorSource"));
                            SchedulePreview();
                        }
                    });
                }
                catch
                {
                    Dispatcher.Invoke(() =>
                    {
                        item.MetadataBadge = Loc.IsTurkish ? "Okunamadı" : "Error";
                        item.Status = Loc.IsTurkish ? "Hata" : "Error";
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
            SizeText = QueueItem.FormatBytes(bytes),
            MetadataBadge = Loc.IsTurkish ? "Taranıyor..." : "Scanning...",
            Status = Loc.IsTurkish ? "Bekliyor" : "Pending"
        };
    }

    private static BitmapSource? LoadThumbnail(string path, int maxSide)
    {
        // Primary: fast Magick shrink-on-load + AutoOrient + sRGB strip + IgnoreColorProfile
        try
        {
            var pngBytes = ImageProcessor.GenerateThumbnailPng(path, maxSide);
            using var ms = new MemoryStream(pngBytes);
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            bmp.StreamSource = ms;
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch
        {
            // Fallback: direct WPF WIC decoder ignoring embedded color profiles
            try
            {
                using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                bmp.DecodePixelWidth = maxSide;
                bmp.StreamSource = fs;
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }
            catch
            {
                return null;
            }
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
            PreviewPlaceholder.Text = Loc.Get("Str_PreviewPlaceholder");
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
                bmp.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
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
                    PreviewPlaceholder.Text = Loc.Get("Str_PreviewError");
                    PreviewPlaceholder.Visibility = Visibility.Visible;
                });
            }
        }, token);
    }

    private void DisplayMetadataReport(MetadataReport? report, string headerSuffix)
    {
        InspectorTitle.Text = $"{Loc.Get("Str_InspectorPrefix")} · {headerSuffix}";
        InspectorPanel.Children.Clear();

        if (report is null)
        {
            InspectorPanel.Children.Add(new TextBlock
            {
                Text = Loc.Get("Str_InspectorScanning"),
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
                    Text = Loc.Get("Str_InspectorClean"),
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
        bool tr = Loc.IsTurkish;

        if (_isProcessing)
        {
            _batchCts?.Cancel();
            StartBatchBtn.IsEnabled = false;
            StartBatchBtn.Content = Loc.Get("Str_Cancelling");
            return;
        }

        if (_queue.Count == 0)
        {
            MessageBox.Show(
                tr ? "İşleme başlamak için önce en az bir görsel ekleyin." : "Please add at least one image before starting.",
                "Kimg Resizer",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        var options = ReadOptionsFromUi();
        if (options.OutputAction == OutputAction.OverwriteOriginal)
        {
            var confirm = MessageBox.Show(
                tr ? "Orijinal dosyaların üzerine yazma seçeneği aktif. Devam etmek istiyor musunuz?"
                   : "Overwrite original files is enabled. Do you want to continue?",
                tr ? "Üzerine Yazma Onayı" : "Confirm Overwrite",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (confirm != MessageBoxResult.Yes) return;
        }

        _isProcessing = true;
        _batchCts = new CancellationTokenSource();
        var token = _batchCts.Token;

        StartBatchBtn.Content = Loc.Get("Str_Cancel");
        BatchProgressBar.Value = 0;
        BatchProgressBar.Maximum = _queue.Count;

        var items = _queue.ToList();
        foreach (var item in items)
        {
            item.Status = tr ? "Bekliyor" : "Pending";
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
                    Dispatcher.Invoke(() => item.Status = Loc.IsTurkish ? "İşleniyor..." : "Processing...");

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
                        bool isTr = Loc.IsTurkish;
                        BatchProgressBar.Value = currentDone;
                        if (result.Skipped)
                        {
                            item.Status = isTr ? "Atlandı" : "Skipped";
                            item.LastOutputPath = result.OutputPath;
                        }
                        else if (result.Success)
                        {
                            item.LastOutputPath = result.OutputPath;
                            item.OutputBytes = result.OutputBytes;
                            item.Status = isTr
                                ? $"Tamam ({QueueItem.FormatBytes(result.OutputBytes)})"
                                : $"Done ({QueueItem.FormatBytes(result.OutputBytes)})";
                        }
                        else
                        {
                            item.Status = isTr ? $"Hata: {result.ErrorMessage}" : $"Error: {result.ErrorMessage}";
                        }

                        SummaryLabel.Text = isTr
                            ? $"{currentDone}/{items.Count} işlendi..."
                            : $"{currentDone}/{items.Count} processed...";
                    });
                });
            }
            catch (OperationCanceledException) { }
        });

        sw.Stop();
        bool wasCancelled = token.IsCancellationRequested;
        tr = Loc.IsTurkish;

        _isProcessing = false;
        _batchCts?.Dispose();
        _batchCts = null;

        StartBatchBtn.Content = Loc.Get("Str_Start");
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
            ? $" · {BatchSummaryStats.FormatBytes(totalBefore)} → {BatchSummaryStats.FormatBytes(totalAfter)} · {stats.GetSummaryMessage(tr)}"
            : "";

        SummaryLabel.Text = wasCancelled
            ? (tr ? $"İptal edildi. {okCount} tamamlandı, {errCount} hata." : $"Cancelled. {okCount} completed, {errCount} failed.")
            : (tr
                ? $"Bitti: {okCount} tamamlandı" + (skipCount > 0 ? $", {skipCount} atlandı" : "") + (errCount > 0 ? $", {errCount} hata" : "")
                : $"Done: {okCount} completed" + (skipCount > 0 ? $", {skipCount} skipped" : "") + (errCount > 0 ? $", {errCount} failed" : ""))
              + savingsText;

        if (okCount > 0 || errCount > 0 || skipCount > 0)
        {
            var dlg = new BatchSummaryDialog(stats, _isDarkTheme) { Owner = this };
            dlg.ShowDialog();
        }
    }

    // ============ LANGUAGE & THEME ============

    private void LangToggleBtn_Click(object sender, RoutedEventArgs e)
    {
        var nextLang = Loc.IsTurkish ? "en" : "tr";
        _settings.Language = nextLang;
        _settingsManager.Save(_settings);

        Loc.ApplyLanguage(nextLang);
        RefreshLocalizedDynamicUi();
    }

    private void ThemeToggleBtn_Click(object sender, RoutedEventArgs e)
    {
        _isDarkTheme = !_isDarkTheme;
        _settings.IsDarkTheme = _isDarkTheme;
        _settingsManager.Save(_settings);

        ((App)Application.Current).SwitchTheme(_isDarkTheme);
        DwmHelper.ApplyWindowTheme(this, _isDarkTheme);
        UpdateHeaderButtonsState();
    }

    private void UpdateHeaderButtonsState()
    {
        LangToggleBtn.Content = Loc.IsTurkish ? "TR" : "EN";
        ThemeToggleBtn.Content = _isDarkTheme ? Loc.Get("Str_LightTheme") : Loc.Get("Str_DarkTheme");
        ShellToggleBtn.Content = ShellIntegrationService.IsRegistered()
            ? Loc.Get("Str_ShellOn")
            : Loc.Get("Str_ShellOff");
        MaximizeBtn.ToolTip = WindowState == WindowState.Maximized
            ? Loc.Get("Str_WinRestore")
            : Loc.Get("Str_WinMaximize");
    }

    private void UpdateColumnHeaders()
    {
        ColHeaderName.Content = FormatHeaderLabel(Loc.Get("Str_ColFileName"), "FileName");
        ColHeaderDimensions.Content = FormatHeaderLabel(Loc.Get("Str_ColDimensions"), "Dimensions");
        ColHeaderSize.Content = FormatHeaderLabel(Loc.Get("Str_ColSize"), "FileBytes");
        ColHeaderMetadata.Content = FormatHeaderLabel(Loc.Get("Str_ColMetadata"), "Metadata");
        ColHeaderStatus.Content = FormatHeaderLabel(Loc.Get("Str_ColStatus"), "Status");
    }

    private string FormatHeaderLabel(string baseText, string key)
    {
        if (string.Equals(_sortColumn, key, StringComparison.Ordinal))
        {
            return $"{baseText} {(_sortDescending ? "▼" : "▲")}";
        }
        return baseText;
    }

    private void RefreshLocalizedDynamicUi()
    {
        bool tr = Loc.IsTurkish;
        UpdateHeaderButtonsState();
        PopulateEnumCombos(preserveSelection: true);
        UpdateColumnHeaders();
        UpdateMaskPreview();

        PadMarginLabel.Text = FormatPercent((int)Math.Round(PadMarginSlider.Value));
        WatermarkOpacityLabel.Text = FormatPercent((int)Math.Round(WatermarkOpacitySlider.Value));
        WatermarkScaleLabel.Text = FormatPercent((int)Math.Round(WatermarkScaleSlider.Value));

        StartBatchBtn.Content = _isProcessing ? Loc.Get("Str_Cancel") : Loc.Get("Str_Start");

        if (_queue.Count == 0)
        {
            SummaryLabel.Text = Loc.Get("Str_Ready");
            PreviewPlaceholder.Text = Loc.Get("Str_PreviewPlaceholder");
        }

        foreach (var item in _queue)
        {
            if (item.MetadataReport is not null)
            {
                item.MetadataBadge = item.MetadataReport.GetSummaryBadge(tr);
            }
            if (item.Status is "Bekliyor" or "Pending")
            {
                item.Status = tr ? "Bekliyor" : "Pending";
            }
            else if (item.Status is "Atlandı" or "Skipped")
            {
                item.Status = tr ? "Atlandı" : "Skipped";
            }
            else if (item.Status.StartsWith("Tamam (", StringComparison.Ordinal) || item.Status.StartsWith("Done (", StringComparison.Ordinal))
            {
                item.Status = tr
                    ? $"Tamam ({QueueItem.FormatBytes(item.OutputBytes)})"
                    : $"Done ({QueueItem.FormatBytes(item.OutputBytes)})";
            }
        }

        var selected = QueueListView.SelectedItem as QueueItem;
        if (selected is not null)
        {
            if (_inspectorContext == "verify" && selected.LastOutputPath is not null && File.Exists(selected.LastOutputPath))
            {
                DisplayMetadataReport(MetadataInspector.Inspect(selected.LastOutputPath, deepProfileRead: true), Loc.Get("Str_InspectorVerify"));
            }
            else
            {
                DisplayMetadataReport(selected.MetadataReport, Loc.Get("Str_InspectorSource"));
            }
        }
        else
        {
            InspectorTitle.Text = $"{Loc.Get("Str_InspectorPrefix")} · {Loc.Get("Str_InspectorSource")}";
            InspectorPanel.Children.Clear();
            InspectorPanel.Children.Add(new TextBlock
            {
                Text = Loc.Get("Str_InspectorHint"),
                FontSize = 11.5,
                Foreground = (Brush)FindResource("TextSecondaryBrush"),
                TextWrapping = TextWrapping.Wrap
            });
        }
    }

    // ============ UI EVENTS ============

    private void AddFilesBtn_Click(object sender, RoutedEventArgs e)
    {
        bool tr = Loc.IsTurkish;
        var dlg = new OpenFileDialog
        {
            Title = tr ? "Görselleri Seç" : "Select Images",
            Multiselect = true,
            Filter = tr
                ? "Görsel Dosyaları|*.jpg;*.jpeg;*.png;*.webp;*.avif;*.bmp;*.tif;*.tiff;*.gif;*.heic;*.heif;*.ico;*.jfif|Tüm Dosyalar|*.*"
                : "Image Files|*.jpg;*.jpeg;*.png;*.webp;*.avif;*.bmp;*.tif;*.tiff;*.gif;*.heic;*.heif;*.ico;*.jfif|All Files|*.*"
        };
        if (dlg.ShowDialog(this) == true)
        {
            AddPaths(dlg.FileNames, recursive: false);
        }
    }

    private void AddFolderBtn_Click(object sender, RoutedEventArgs e)
    {
        bool tr = Loc.IsTurkish;
        var dlg = new OpenFolderDialog
        {
            Title = tr ? "Görsel Klasörünü Seç" : "Select Image Folder",
            Multiselect = true
        };
        if (dlg.ShowDialog(this) == true)
        {
            AddPaths(dlg.FolderNames, recursive: RecursiveCheck.IsChecked == true);
        }
    }

    private void RemoveSelectedBtn_Click(object sender, RoutedEventArgs e)
    {
        RemoveSelectedQueueItems();
    }

    private void RemoveSelectedQueueItems()
    {
        var selected = QueueListView.SelectedItems.Cast<QueueItem>().ToList();
        if (selected.Count == 0) return;

        int firstIdx = _queue.IndexOf(selected[0]);
        foreach (var item in selected)
        {
            _queue.Remove(item);
        }

        UpdateEmptyHint();

        if (_queue.Count > 0)
        {
            int nextIdx = Math.Clamp(firstIdx, 0, _queue.Count - 1);
            QueueListView.SelectedIndex = nextIdx;
            QueueListView.ScrollIntoView(_queue[nextIdx]);
            FocusSelectedQueueItem();
        }
        else
        {
            PreviewImage.Source = null;
            PreviewPlaceholder.Text = Loc.Get("Str_PreviewPlaceholder");
            PreviewPlaceholder.Visibility = Visibility.Visible;
            PreviewMetaLabel.Text = "";
            InspectorPanel.Children.Clear();
            InspectorPanel.Children.Add(new TextBlock
            {
                Text = Loc.Get("Str_InspectorHint"),
                FontSize = 11.5,
                Foreground = (Brush)FindResource("TextSecondaryBrush"),
                TextWrapping = TextWrapping.Wrap
            });
            VerifyOutputBtn.IsEnabled = false;
            SummaryLabel.Text = Loc.Get("Str_Ready");
        }
    }

    private void FocusSelectedQueueItem()
    {
        if (QueueListView.SelectedIndex < 0 || QueueListView.SelectedIndex >= _queue.Count) return;
        var item = _queue[QueueListView.SelectedIndex];
        QueueListView.ScrollIntoView(item);

        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (QueueListView.ItemContainerGenerator.ContainerFromItem(item) is ListViewItem container)
            {
                container.Focus();
            }
            else
            {
                QueueListView.Focus();
            }
        });
    }

    private static bool IsTextInputFocused()
    {
        return Keyboard.FocusedElement is TextBoxBase or ComboBox or PasswordBox;
    }

    private bool IsFocusInsideQueue()
    {
        if (Keyboard.FocusedElement is DependencyObject d)
        {
            DependencyObject? cur = d;
            while (cur is not null)
            {
                if (ReferenceEquals(cur, QueueListView)) return true;
                cur = VisualTreeHelper.GetParent(cur);
            }
        }
        return false;
    }

    private void QueueListView_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Delete)
        {
            RemoveSelectedQueueItems();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.A && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
        {
            QueueListView.SelectAll();
            e.Handled = true;
            return;
        }

        if (e.Key is Key.Up or Key.Down or Key.Home or Key.End && QueueListView.SelectedIndex < 0 && _queue.Count > 0)
        {
            QueueListView.SelectedIndex = 0;
            FocusSelectedQueueItem();
            e.Handled = true;
        }
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        // Global shortcuts that work regardless of focus
        if (e.Key == Key.O && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
        {
            AddFilesBtn_Click(this, new RoutedEventArgs());
            e.Handled = true;
            return;
        }

        if (e.Key == Key.F5 || (e.Key == Key.Enter && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control))
        {
            if (!_isProcessing) StartBatchBtn_Click(this, new RoutedEventArgs());
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Escape && _isProcessing)
        {
            StartBatchBtn_Click(this, new RoutedEventArgs());
            e.Handled = true;
            return;
        }

        // Queue navigation / deletion when user is not typing in a text field or dropdown
        if (IsTextInputFocused() || IsFocusInsideQueue() || _queue.Count == 0) return;

        if (e.Key == Key.Delete && QueueListView.SelectedItems.Count > 0)
        {
            RemoveSelectedQueueItems();
            e.Handled = true;
        }
        else if (e.Key == Key.Down)
        {
            int next = Math.Min(_queue.Count - 1, Math.Max(0, QueueListView.SelectedIndex + 1));
            QueueListView.SelectedIndex = next;
            FocusSelectedQueueItem();
            e.Handled = true;
        }
        else if (e.Key == Key.Up)
        {
            int prev = QueueListView.SelectedIndex < 0 ? 0 : Math.Max(0, QueueListView.SelectedIndex - 1);
            QueueListView.SelectedIndex = prev;
            FocusSelectedQueueItem();
            e.Handled = true;
        }
        else if (e.Key == Key.Home)
        {
            QueueListView.SelectedIndex = 0;
            FocusSelectedQueueItem();
            e.Handled = true;
        }
        else if (e.Key == Key.End)
        {
            QueueListView.SelectedIndex = _queue.Count - 1;
            FocusSelectedQueueItem();
            e.Handled = true;
        }
        else if (e.Key == Key.A && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
        {
            QueueListView.SelectAll();
            FocusSelectedQueueItem();
            e.Handled = true;
        }
    }

    private void ClearQueueBtn_Click(object sender, RoutedEventArgs e)
    {
        _queue.Clear();
        PreviewImage.Source = null;
        PreviewPlaceholder.Text = Loc.Get("Str_PreviewPlaceholder");
        PreviewPlaceholder.Visibility = Visibility.Visible;
        PreviewMetaLabel.Text = "";
        InspectorPanel.Children.Clear();
        InspectorPanel.Children.Add(new TextBlock
        {
            Text = Loc.Get("Str_InspectorHint"),
            FontSize = 11.5,
            Foreground = (Brush)FindResource("TextSecondaryBrush"),
            TextWrapping = TextWrapping.Wrap
        });
        VerifyOutputBtn.IsEnabled = false;
        UpdateEmptyHint();
        SummaryLabel.Text = Loc.IsTurkish ? "Liste temizlendi." : "Queue cleared.";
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
            _lastSortHeader = header;
        }

        UpdateColumnHeaders();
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

        _inspectorContext = "source";
        QueueListView.ScrollIntoView(item);
        DisplayMetadataReport(item.MetadataReport, Loc.Get("Str_InspectorSource"));
        VerifyOutputBtn.IsEnabled = !string.IsNullOrWhiteSpace(item.LastOutputPath) && File.Exists(item.LastOutputPath);
        SchedulePreview();
    }

    private void VerifyOutputBtn_Click(object sender, RoutedEventArgs e)
    {
        var item = QueueListView.SelectedItem as QueueItem;
        if (item?.LastOutputPath is null || !File.Exists(item.LastOutputPath)) return;

        _inspectorContext = "verify";
        var report = MetadataInspector.Inspect(item.LastOutputPath, deepProfileRead: true);
        DisplayMetadataReport(report, Loc.Get("Str_InspectorVerify"));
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
        bool tr = Loc.IsTurkish;
        var current = ReadOptionsFromUi();
        var defaultName = current.ProfileName is "Varsayılan" or "Custom" or "Özel" || string.IsNullOrWhiteSpace(current.ProfileName)
            ? (tr ? "Yeni Profil" : "New Profile")
            : current.ProfileName;

        var name = PromptDialog.Show(
            this,
            tr ? "Profili Kaydet" : "Save Profile",
            tr ? "Profil adını girin:" : "Enter profile name:",
            defaultName,
            tr ? "Kaydet" : "Save",
            tr ? "İptal" : "Cancel",
            _isDarkTheme);
        if (string.IsNullOrWhiteSpace(name)) return;

        current.ProfileName = name.Trim();
        var existingIndex = _profiles.FindIndex(p => string.Equals(p.ProfileName, current.ProfileName, StringComparison.OrdinalIgnoreCase));
        if (existingIndex >= 0) _profiles[existingIndex] = current;
        else _profiles.Add(current);

        _profileManager.SaveProfiles(_profiles);
        _isLoadingUi = true;
        ProfileCombo.ItemsSource = null;
        ProfileCombo.ItemsSource = _profiles;
        ProfileCombo.SelectedItem = existingIndex >= 0 ? _profiles[existingIndex] : current;
        _isLoadingUi = false;

        SummaryLabel.Text = tr ? $"Profil kaydedildi: {current.ProfileName}" : $"Profile saved: {current.ProfileName}";
    }

    private void DeleteProfileBtn_Click(object sender, RoutedEventArgs e)
    {
        bool tr = Loc.IsTurkish;
        if (ProfileCombo.SelectedItem is not ProcessingOptions p) return;
        if (_profiles.Count <= 1)
        {
            MessageBox.Show(
                tr ? "En az bir profil kalmalıdır." : "At least one profile must remain.",
                "Kimg Resizer",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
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
        bool tr = Loc.IsTurkish;
        try
        {
            if (ShellIntegrationService.IsRegistered())
            {
                ShellIntegrationService.Unregister();
                SummaryLabel.Text = tr ? "Windows sağ tık menüsü kaydı kaldırıldı." : "Removed from Windows context menu.";
            }
            else
            {
                var exePath = Process.GetCurrentProcess().MainModule?.FileName;
                if (string.IsNullOrWhiteSpace(exePath))
                {
                    MessageBox.Show(
                        tr ? "Çalıştırılabilir dosya yolu alınamadı." : "Could not determine executable path.",
                        tr ? "Hata" : "Error",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                    return;
                }
                ShellIntegrationService.Register(exePath);
                SummaryLabel.Text = tr ? "Windows sağ tık menüsüne eklendi." : "Added to Windows context menu.";
            }
            UpdateHeaderButtonsState();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                tr ? $"Sağ tık menüsü güncellenemedi: {ex.Message}" : $"Failed to update context menu: {ex.Message}",
                tr ? "Hata" : "Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void MinimizeBtn_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void MaximizeBtn_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    private void CloseBtn_Click(object sender, RoutedEventArgs e) => Close();

    private void Window_StateChanged(object sender, EventArgs e)
    {
        if (WindowState == WindowState.Maximized)
        {
            RootChromeBorder.Padding = new Thickness(7);
            RootChromeBorder.BorderThickness = new Thickness(0);
            MaximizeIconPath.Data = Geometry.Parse("M 2.5,0.5 L 9.5,0.5 L 9.5,7.5 M 0.5,2.5 L 7.5,2.5 L 7.5,9.5 L 0.5,9.5 Z");
            MaximizeBtn.ToolTip = Loc.Get("Str_WinRestore");
        }
        else
        {
            RootChromeBorder.Padding = new Thickness(0);
            RootChromeBorder.BorderThickness = new Thickness(1);
            MaximizeIconPath.Data = Geometry.Parse("M 0.5,0.5 L 9.5,0.5 L 9.5,9.5 L 0.5,9.5 Z");
            MaximizeBtn.ToolTip = Loc.Get("Str_WinMaximize");
        }
    }

    private void SwapDimensionsBtn_Click(object sender, RoutedEventArgs e)
    {
        (WidthBox.Text, HeightBox.Text) = (HeightBox.Text, WidthBox.Text);
    }

    private void PickWatermarkBtn_Click(object sender, RoutedEventArgs e)
    {
        bool tr = Loc.IsTurkish;
        var dlg = new OpenFileDialog
        {
            Title = tr ? "Filigran Logo Görselini Seç" : "Select Watermark Logo Image",
            Filter = tr ? "Görseller|*.png;*.webp;*.jpg;*.jpeg" : "Images|*.png;*.webp;*.jpg;*.jpeg"
        };
        if (dlg.ShowDialog(this) == true)
        {
            WatermarkImageBox.Text = dlg.FileName;
        }
    }

    private void PickDestFolderBtn_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog { Title = Loc.IsTurkish ? "Hedef Klasörü Seç" : "Select Destination Folder" };
        if (dlg.ShowDialog(this) == true)
        {
            DestFolderBox.Text = dlg.FolderName;
        }
    }

    private void OpenOutputBtn_Click(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(_lastOutputDirectory) && Directory.Exists(_lastOutputDirectory))
        {
            Process.Start(new ProcessStartInfo { FileName = _lastOutputDirectory, UseShellExecute = true });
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
        PadMarginLabel.Text = FormatPercent((int)Math.Round(e.NewValue));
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
            WatermarkOpacityLabel.Text = FormatPercent((int)Math.Round(WatermarkOpacitySlider.Value));
        if (WatermarkScaleLabel is not null)
            WatermarkScaleLabel.Text = FormatPercent((int)Math.Round(WatermarkScaleSlider.Value));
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

    private PromptDialog(Window owner, string title, string prompt, string defaultValue, string okLabel, string cancelLabel, bool isDark)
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
            Content = cancelLabel,
            Style = (Style)owner.FindResource("AppButton"),
            Padding = new Thickness(16, 7, 16, 7),
            Margin = new Thickness(0, 0, 10, 0),
            IsCancel = true
        };
        var ok = new Button
        {
            Content = okLabel,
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

    public static string? Show(Window owner, string title, string prompt, string defaultValue, string okLabel, string cancelLabel, bool isDark)
    {
        var dlg = new PromptDialog(owner, title, prompt, defaultValue, okLabel, cancelLabel, isDark);
        return dlg.ShowDialog() == true ? dlg._input.Text : null;
    }
}
