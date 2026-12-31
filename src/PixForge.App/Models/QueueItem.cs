using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using PixForge.Core.Services;

namespace PixForge.App.Models;

public sealed class QueueItem : INotifyPropertyChanged
{
    private string _dimensionsText = "...";
    private string _sizeText = "";
    private string _metadataBadge = "Taranıyor...";
    private bool _hasAiOrC2pa;
    private bool _isMetadataClean;
    private string _status = "Bekliyor";
    private ImageSource? _thumbnail;
    private string? _lastOutputPath;
    private long _outputBytes;
    private int _width;
    private int _height;
    private MetadataReport? _metadataReport;

    public required string FilePath { get; init; }
    public string? RootSourceFolder { get; init; }
    public string FileName => Path.GetFileName(FilePath);
    public long FileBytes { get; init; }
    public long PixelArea => (long)Width * Height;
    public int MetadataSortRank =>
        HasAiOrC2pa ? 3 :
        (MetadataReport?.HasGps == true ? 2 :
        (IsMetadataClean ? 0 : 1));

    public int Width
    {
        get => _width;
        set
        {
            _width = value;
            OnPropertyChanged();
            DimensionsText = value > 0 && _height > 0 ? $"{value}×{_height}" : "?";
        }
    }

    public int Height
    {
        get => _height;
        set
        {
            _height = value;
            OnPropertyChanged();
            DimensionsText = _width > 0 && value > 0 ? $"{_width}×{value}" : "?";
        }
    }

    public string DimensionsText
    {
        get => _dimensionsText;
        set { _dimensionsText = value; OnPropertyChanged(); }
    }

    public string SizeText
    {
        get => _sizeText;
        set { _sizeText = value; OnPropertyChanged(); }
    }

    public string MetadataBadge
    {
        get => _metadataBadge;
        set { _metadataBadge = value; OnPropertyChanged(); }
    }

    public bool HasAiOrC2pa
    {
        get => _hasAiOrC2pa;
        set { _hasAiOrC2pa = value; OnPropertyChanged(); }
    }

    public bool IsMetadataClean
    {
        get => _isMetadataClean;
        set { _isMetadataClean = value; OnPropertyChanged(); }
    }

    public string Status
    {
        get => _status;
        set { _status = value; OnPropertyChanged(); }
    }

    public ImageSource? Thumbnail
    {
        get => _thumbnail;
        set { _thumbnail = value; OnPropertyChanged(); }
    }

    public string? LastOutputPath
    {
        get => _lastOutputPath;
        set { _lastOutputPath = value; OnPropertyChanged(); }
    }

    public long OutputBytes
    {
        get => _outputBytes;
        set { _outputBytes = value; OnPropertyChanged(); }
    }

    public MetadataReport? MetadataReport
    {
        get => _metadataReport;
        set
        {
            _metadataReport = value;
            if (value is not null)
            {
                MetadataBadge = value.SummaryBadge;
                HasAiOrC2pa = value.HasAiLabels || value.HasC2pa;
                IsMetadataClean = value.IsClean;
            }
            OnPropertyChanged();
        }
    }

    public static string FormatBytes(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:F1} KB";
        return $"{bytes / (1024.0 * 1024.0):F2} MB";
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? prop = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(prop));
}

public sealed record EnumOption<T>(T Value, string Label)
{
    public override string ToString() => Label;
}
