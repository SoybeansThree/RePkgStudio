using System.IO;
using System.Windows.Media.Imaging;
using RePkgStudio.App.Infrastructure;
using RePkgStudio.App.Services;
using RePkgStudio.Core.Models;
using RePkgStudio.Core.Services;

namespace RePkgStudio.App.ViewModels;

/// <summary>列表中的一张壁纸 / 一个 PKG。状态可变，原地更新以保持列表选中项稳定。</summary>
public sealed class WallpaperItemViewModel : ObservableObject
{
    private readonly WallpaperItem _model;
    private ExtractionState _state;
    private bool _hasStaleOutput;
    private OutputManifest? _manifest;
    private string? _lastError;
    private string? _coverPath;
    private string _coverOrigin;
    private bool _isManualCover;
    private IReadOnlyList<OutputFile>? _outputFiles;
    private BitmapSource? _coverImage;
    private BitmapSource? _detailCoverImage;
    private bool _coverLoaded;
    private bool _detailCoverLoaded;
    private bool _restoreSuccessOnFailure;
    private bool _restoreStaleOutput;

    public WallpaperItemViewModel(WallpaperItem model)
    {
        _model = model;
        _state = model.State;
        _hasStaleOutput = model.HasStaleOutput;
        _manifest = model.Manifest;
        _coverPath = model.CoverPath;
        _coverOrigin = model.CoverOrigin;
        _isManualCover = model.CoverOrigin.StartsWith("手动", StringComparison.Ordinal);
    }

    public WallpaperItem Model => _model;

    public string Id => _model.Id;
    public string Title => _model.Title;
    public string PkgPath => _model.PkgPath;
    public string PkgFileName => _model.PkgFileName;
    public string PkgBaseName => _model.PkgBaseName;
    public string OutputDirectory => _model.OutputDirectory;
    public string OutputFolderName => _model.OutputFolderName;
    public string SourceDirectory => _model.SourceDirectory;
    public string? ProjectJsonPath => _model.ProjectJsonPath;
    public string? ProjectType => _model.ProjectType;
    public string TypeLabel => _model.TypeLabel;
    public bool IsWallpaperEngine => _model.IsWallpaperEngine;
    public string? WorkshopId => _model.WorkshopId;
    public bool HasWorkshopId => !string.IsNullOrWhiteSpace(_model.WorkshopId);
    public string FolderHint => _model.FolderHint;
    public string? CoverPath => _coverPath;
    public string CoverOrigin => _coverOrigin;
    public bool IsManualCover => _isManualCover;
    public bool IsScene => _model.IsWallpaperEngine &&
                           string.Equals(_model.ProjectType, "scene", StringComparison.OrdinalIgnoreCase);
    public string SearchIndex => _model.SearchIndex;
    public string PkgSizeText => DisplayFormat.Bytes(_model.PkgSize);
    public string SourceFolderLabel => _model.SourceDirectory;

    public string CoverBadge => _isManualCover ? "手动封面" : (!string.IsNullOrWhiteSpace(_coverPath) ? "自动匹配" : "无封面");

    public ExtractionState State => _state;

    public bool HasStaleOutput => _hasStaleOutput;

    public OutputManifest? Manifest => _manifest;

    public string? LastError => _lastError;

    public bool IsExtracted => _state == ExtractionState.Succeeded && !_hasStaleOutput;

    public bool IsStale => _state == ExtractionState.Succeeded && _hasStaleOutput;

    public bool IsExtracting => _state == ExtractionState.Extracting;

    public bool NeedsExtraction => _state != ExtractionState.Succeeded || _hasStaleOutput;

    public bool HasClearableOutput => Directory.Exists(OutputDirectory);

    public string StateKey => _state switch
    {
        ExtractionState.Extracting => "extracting",
        ExtractionState.Failed => "failed",
        ExtractionState.Canceled => "canceled",
        ExtractionState.Succeeded when _hasStaleOutput => "outdated",
        ExtractionState.Succeeded => "extracted",
        _ => "ready",
    };

    public string StateLabel => _state switch
    {
        ExtractionState.Extracting => "提取中",
        ExtractionState.Failed => "提取失败",
        ExtractionState.Canceled => "已取消",
        ExtractionState.Succeeded when _hasStaleOutput => "源已变更",
        ExtractionState.Succeeded => "已提取",
        _ => "未提取",
    };

    public string StateDescription
    {
        get
        {
            if (_state == ExtractionState.Succeeded)
            {
                var summary = _hasStaleOutput
                    ? "源 PKG 在上次提取后有改动，建议重新提取。"
                    : _manifest is null
                        ? "已提取。"
                        : $"于 {DisplayFormat.LocalTime(_manifest.ExtractedAtUtc)} 提取 · {_manifest.ImageCount} 张图片 · {_manifest.FileCount} 个文件";
                return string.IsNullOrWhiteSpace(_lastError)
                    ? summary
                    : $"{summary} 上次重新提取未完成：{_lastError!.Trim().TrimEnd('。').ReplaceLineEndings(" ")}；已保留原有产物。";
            }

            return _state switch
            {
                ExtractionState.Failed => string.IsNullOrWhiteSpace(_lastError) ? "上次提取失败，可重试。" : _lastError!,
                ExtractionState.Canceled => "上次提取已取消。",
                ExtractionState.Extracting => "正在调用 RePKG 提取，请稍候…",
                _ => "尚未提取，点击“提取静态图”开始。",
            };
        }
    }

    public string ExtractButtonText => _state == ExtractionState.Succeeded ? "重新提取" : "提取静态图";

    public string ManifestSummary => _manifest is null
        ? string.Empty
        : $"{_manifest.ImageCount} 张图片 · {_manifest.FileCount} 个文件 · {DisplayFormat.Duration(_manifest.Duration)}";

    public string ExtractedAtText => _manifest is null ? string.Empty : DisplayFormat.LocalTime(_manifest.ExtractedAtUtc);

    public string? RePkgVersionText => _manifest?.RePkgVersion;

    public string OutputRootHint => _manifest is null
        ? _model.OutputDirectory
        : _model.OutputDirectory;

    public BitmapSource? CoverImage
    {
        get
        {
            if (!_coverLoaded)
            {
                _coverLoaded = true;
                _coverImage = ImageLoader.Load(_coverPath, 440);
            }

            return _coverImage;
        }
    }

    public BitmapSource? DetailCoverImage
    {
        get
        {
            if (!_detailCoverLoaded)
            {
                _detailCoverLoaded = true;
                _detailCoverImage = ImageLoader.Load(_coverPath, 900);
            }

            return _detailCoverImage;
        }
    }

    public IReadOnlyList<OutputFile> OutputFiles
    {
        get
        {
            EnsureOutputsLoaded();
            return _outputFiles ?? [];
        }
    }

    public void EnsureOutputsLoaded()
    {
        if (_outputFiles is not null)
        {
            return;
        }

        if (_state != ExtractionState.Succeeded || !Directory.Exists(OutputDirectory))
        {
            _outputFiles = [];
            return;
        }

        var files = OutputClassifier.CollectFiles(OutputDirectory);
        var main = files.FirstOrDefault(f => f.IsMainImage)
                   ?? files.FirstOrDefault(f => f.RelativePath == _manifest?.MainImageRelativePath)
                   ?? OutputClassifier.SelectMainImage(files);
        if (main is not null)
        {
            foreach (var file in files)
            {
                file.IsMainImage = ReferenceEquals(file, main);
            }
        }

        _outputFiles = files;
    }

    public void MarkExtracting()
    {
        // 重新提取时先记住已有的成功结果：取消或失败时不能丢掉仍有效的旧产物。
        if (_state == ExtractionState.Succeeded)
        {
            _restoreSuccessOnFailure = true;
            _restoreStaleOutput = _hasStaleOutput;
        }

        _lastError = null;
        _state = ExtractionState.Extracting;
        RaiseStateChanged();
    }

    public void MarkFailure(ExtractionState state, string message)
    {
        _lastError = message;
        if (_restoreSuccessOnFailure)
        {
            _restoreSuccessOnFailure = false;
            _state = ExtractionState.Succeeded;
            _hasStaleOutput = _restoreStaleOutput;
        }
        else
        {
            _state = state;
        }

        RaiseStateChanged();
    }

    public void ApplyExtractionSuccess(ExtractionResult result)
    {
        _restoreSuccessOnFailure = false;
        _state = ExtractionState.Succeeded;
        _hasStaleOutput = false;
        _lastError = null;
        _manifest = result.Manifest;
        _outputFiles = result.Files;
        RaiseStateChanged();
        OnPropertyChanged(nameof(ManifestSummary));
        OnPropertyChanged(nameof(ExtractedAtText));
        OnPropertyChanged(nameof(RePkgVersionText));
    }

    public void ClearOutputState()
    {
        _restoreSuccessOnFailure = false;
        _restoreStaleOutput = false;
        _state = ExtractionState.NotExtracted;
        _hasStaleOutput = false;
        _lastError = null;
        _manifest = null;
        _outputFiles = [];
        RaiseStateChanged();
        OnPropertyChanged(nameof(ManifestSummary));
        OnPropertyChanged(nameof(ExtractedAtText));
        OnPropertyChanged(nameof(RePkgVersionText));
    }

    public void ApplyCover(CoverResolution resolution)
    {
        _coverPath = resolution.Path;
        _coverOrigin = resolution.Origin;
        _isManualCover = resolution.IsManual;
        _coverImage = null;
        _detailCoverImage = null;
        _coverLoaded = false;
        _detailCoverLoaded = false;
        OnPropertyChanged(nameof(CoverImage));
        OnPropertyChanged(nameof(DetailCoverImage));
        OnPropertyChanged(nameof(CoverOrigin));
        OnPropertyChanged(nameof(IsManualCover));
        OnPropertyChanged(nameof(CoverBadge));
    }

    private void RaiseStateChanged()
    {
        OnPropertyChanged(nameof(State));
        OnPropertyChanged(nameof(HasStaleOutput));
        OnPropertyChanged(nameof(IsExtracted));
        OnPropertyChanged(nameof(IsStale));
        OnPropertyChanged(nameof(IsExtracting));
        OnPropertyChanged(nameof(NeedsExtraction));
        OnPropertyChanged(nameof(HasClearableOutput));
        OnPropertyChanged(nameof(StateKey));
        OnPropertyChanged(nameof(StateLabel));
        OnPropertyChanged(nameof(StateDescription));
        OnPropertyChanged(nameof(ExtractButtonText));
        OnPropertyChanged(nameof(LastError));
    }
}
