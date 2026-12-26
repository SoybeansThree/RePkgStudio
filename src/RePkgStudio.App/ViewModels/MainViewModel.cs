using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows.Data;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using RePkgStudio.App.Infrastructure;
using RePkgStudio.App.Services;
using RePkgStudio.Core.Models;
using RePkgStudio.Core.Services;
using Wpf.Ui.Controls;

namespace RePkgStudio.App.ViewModels;

/// <summary>主窗口工作区：配置、扫描、筛选、自动提取、产物分类与封面匹配。</summary>
public sealed class MainViewModel : ObservableObject
{
    private const string StatusUnknown = "unknown";
    private const string StatusOk = "ok";
    private const string StatusInvalid = "invalid";

    private readonly SettingsLoadResult _loaded;
    private readonly AppSettings _settings;
    private readonly SettingsStore _settingsStore;
    private readonly CoverOverrideStore _coverStore;
    private readonly RePkgClient _rePkgClient;
    private readonly ExtractionService _extractionService;
    private readonly WallpaperScanner _scanner;
    private readonly IDialogService _dialogs;
    private readonly IShellService _shell;
    private readonly AppPaths _paths;
    private readonly RuntimeDependencyInfo _runtimeInfo;
    private readonly Dispatcher _dispatcher;
    private readonly DispatcherTimer _saveTimer;
    private readonly DispatcherTimer _noticeTimer;
    private readonly DispatcherTimer _rescanTimer;

    private CancellationTokenSource? _scanCts;
    private CancellationTokenSource? _extractCts;
    private CancellationTokenSource? _validateCts;
    private Task? _extractionTask;
    private WallpaperItemViewModel? _extractingItem;

    private bool _isInitializing = true;
    private bool _isScanning;
    private bool _isExtracting;
    private bool _isClearingOutput;
    private bool _isClosing;
    private bool _autoNotifyInvalidRePkg;
    private string _validatedRePkgPath = string.Empty;
    private string? _validatedRePkgVersion;

    private string _rePkgPath = string.Empty;
    private string _rePkgStatusText = "未指定 RePKG 程序";
    private string _rePkgStatusKey = StatusUnknown;
    private string _sourceFolder = string.Empty;
    private string _outputRoot = string.Empty;
    private string _ffmpegPath = string.Empty;
    private string _ffmpegStatusText = string.Empty;
    private string _ffmpegStatusKey = StatusUnknown;
    private AppPage _currentPage = AppPage.Home;
    private ThemePreference _selectedTheme = ThemePreference.System;

    private WallpaperItemViewModel? _selectedWallpaper;
    private WallpaperFilterOption? _selectedWallpaperFilter;
    private SortOption? _selectedSortOption;
    private string _searchText = string.Empty;
    private string _scanStatusText = string.Empty;

    private OutputCategoryFilter? _selectedOutputCategory;
    private OutputFileViewModel? _selectedOutput;
    private BitmapSource? _selectedOutputImage;

    private bool _noticeIsOpen;
    private string _noticeTitle = string.Empty;
    private string _noticeMessage = string.Empty;
    private InfoBarSeverity _noticeSeverity = InfoBarSeverity.Informational;
    private bool _hasExtractionLog;
    private string _extractionStatus = string.Empty;
    private string _extractionLogLine = string.Empty;
    private string _scannedSource = string.Empty;
    private string _scannedOutput = string.Empty;
    private bool _scannedRecursive;

    public MainViewModel(
        SettingsLoadResult loaded,
        SettingsStore settingsStore,
        CoverOverrideStore coverStore,
        RePkgClient rePkgClient,
        ExtractionService extractionService,
        WallpaperScanner scanner,
        IDialogService dialogs,
        IShellService shell,
        AppPaths paths)
    {
        _loaded = loaded;
        _settings = loaded.Settings;
        _settingsStore = settingsStore;
        _coverStore = coverStore;
        _rePkgClient = rePkgClient;
        _extractionService = extractionService;
        _scanner = scanner;
        _dialogs = dialogs;
        _shell = shell;
        _paths = paths;
        _dispatcher = Dispatcher.CurrentDispatcher;
        _runtimeInfo = RuntimeEnvironmentDetector.Detect();
        InstalledRuntimes = _runtimeInfo.Installed;

        _rePkgPath = _settings.RePkgPath;
        _sourceFolder = _settings.SourceFolder;
        _outputRoot = _settings.OutputRoot;
        _ffmpegPath = _settings.FfmpegPath;
        _selectedTheme = _settings.Theme;
        RefreshFfmpegStatus();

        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _saveTimer.Tick += (_, _) =>
        {
            _saveTimer.Stop();
            SaveSettingsNow(notifyOnFailure: true);
        };

        _noticeTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(8) };
        _noticeTimer.Tick += (_, _) =>
        {
            _noticeTimer.Stop();
            NoticeIsOpen = false;
        };

        _rescanTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
        _rescanTimer.Tick += (_, _) =>
        {
            _rescanTimer.Stop();
            if (!_isClosing && !_isInitializing && !IsExtracting && !string.IsNullOrWhiteSpace(SourceFolder) && Directory.Exists(SourceFolder))
            {
                _ = ScanAsync();
            }
        };

        ThemeOptions =
        [
            new ThemeOption { Value = ThemePreference.System, Name = "跟随系统" },
            new ThemeOption { Value = ThemePreference.Light, Name = "浅色" },
            new ThemeOption { Value = ThemePreference.Dark, Name = "深色" },
        ];

        WallpaperFilters =
        [
            new WallpaperFilterOption { Key = "all", Name = "全部" },
            new WallpaperFilterOption { Key = "we", Name = "壁纸引擎" },
            new WallpaperFilterOption { Key = "scene", Name = "场景" },
            new WallpaperFilterOption { Key = "pending", Name = "待提取" },
            new WallpaperFilterOption { Key = "extracted", Name = "已提取" },
        ];
        _selectedWallpaperFilter = WallpaperFilters[0];

        SortOptions =
        [
            new SortOption { Key = "default", Name = "默认顺序" },
            new SortOption { Key = "title", Name = "按名称 A→Z" },
        ];
        _selectedSortOption = SortOptions[0];

        WallpapersView = CollectionViewSource.GetDefaultView(Wallpapers);
        WallpapersView.Filter = FilterWallpaper;

        OutputsView = CollectionViewSource.GetDefaultView(AllOutputs);
        OutputsView.Filter = FilterOutput;

        BrowseRePkgCommand = new AsyncRelayCommand(BrowseRePkgAsync);
        AutoDetectRePkgCommand = new AsyncRelayCommand(AutoDetectRePkgAsync);
        ValidateRePkgCommand = new AsyncRelayCommand(() => ValidateRePkgAsync(announce: true));
        BrowseSourceCommand = new AsyncRelayCommand(BrowseSourceAsync);
        BrowseOutputCommand = new AsyncRelayCommand(BrowseOutputAsync);
        AutoDetectSteamCommand = new AsyncRelayCommand(AutoDetectSteamAsync);
        ScanCommand = new AsyncRelayCommand(ScanAsync);
        CancelScanCommand = new RelayCommand(CancelScan);
        ExtractSelectedCommand = new AsyncRelayCommand(ExtractSelectedAsync, () => !IsExtracting && !IsClearingOutput && SelectedWallpaper is not null);
        CancelExtractionCommand = new RelayCommand(CancelExtraction, () => IsExtracting);
        ClearSelectedOutputCommand = new AsyncRelayCommand(ClearSelectedOutputAsync, CanExecuteClearSelectedOutput);
        OpenOutputFolderCommand = new RelayCommand(p => OpenSelectedOutputFolder(p as WallpaperItemViewModel), p => p is WallpaperItemViewModel || SelectedWallpaper is not null);
        OpenSourceFolderCommand = new RelayCommand(p => OpenSelectedSourceFolder(p as WallpaperItemViewModel), p => p is WallpaperItemViewModel || SelectedWallpaper is not null);
        OpenOutputFileCommand = new RelayCommand(p => OpenOutputFile(p as OutputFileViewModel), p => p is OutputFileViewModel);
        RevealOutputFileCommand = new RelayCommand(p => RevealOutputFile(p as OutputFileViewModel), p => p is OutputFileViewModel);
        CopyTextCommand = new RelayCommand(p => CopyText(p as string));
        MatchCoverCommand = new RelayCommand(ChooseCover, () => SelectedWallpaper is not null);
        ClearCoverCommand = new RelayCommand(ClearCover, () => SelectedWallpaper is { IsManualCover: true });
        OpenWorkshopPageCommand = new RelayCommand(OpenWorkshopPage, () => SelectedWallpaper is { HasWorkshopId: true });
        OpenExtractionLogCommand = new RelayCommand(OpenExtractionLog, () => HasExtractionLog);
        OpenDataFolderCommand = new RelayCommand(() => ShellOpenFolder(_paths.DataDirectory));
        DismissNoticeCommand = new RelayCommand(() => NoticeIsOpen = false);
        NavigateHomeCommand = new RelayCommand(() => CurrentPage = AppPage.Home);
        NavigateSettingsCommand = new RelayCommand(() => CurrentPage = AppPage.Settings);
        BrowseFfmpegCommand = new AsyncRelayCommand(BrowseFfmpegAsync);
        AutoDetectFfmpegCommand = new RelayCommand(AutoDetectFfmpeg);
        OpenSoftwareFolderCommand = new RelayCommand(OpenSoftwareFolder);
        OpenRootOutputFolderCommand = new RelayCommand(() => ShellOpenFolder(EffectiveOutputRoot));
        UseDefaultOutputCommand = new AsyncRelayCommand(UseDefaultOutputAsync);
        _hasExtractionLog = File.Exists(Path.Combine(_paths.LogDirectory, "last-extraction.log"));
    }

    // ---------------------------------------------------------------- 集合与选项

    public ObservableCollection<WallpaperItemViewModel> Wallpapers { get; } = [];
    public ICollectionView WallpapersView { get; }
    public ObservableCollection<WallpaperFilterOption> WallpaperFilters { get; }
    public ObservableCollection<SortOption> SortOptions { get; }
    public IReadOnlyList<ThemeOption> ThemeOptions { get; }

    public ObservableCollection<OutputFileViewModel> AllOutputs { get; } = [];
    public ObservableCollection<OutputCategoryFilter> OutputCategoryFilters { get; } = [];
    public ICollectionView OutputsView { get; }

    // ---------------------------------------------------------------- 命令

    public AsyncRelayCommand BrowseRePkgCommand { get; }
    public AsyncRelayCommand AutoDetectRePkgCommand { get; }
    public AsyncRelayCommand ValidateRePkgCommand { get; }
    public AsyncRelayCommand BrowseSourceCommand { get; }
    public AsyncRelayCommand BrowseOutputCommand { get; }
    public AsyncRelayCommand AutoDetectSteamCommand { get; }
    public AsyncRelayCommand ScanCommand { get; }
    public RelayCommand CancelScanCommand { get; }
    public AsyncRelayCommand ExtractSelectedCommand { get; }
    public RelayCommand CancelExtractionCommand { get; }
    public AsyncRelayCommand ClearSelectedOutputCommand { get; }
    public RelayCommand OpenOutputFolderCommand { get; }
    public RelayCommand OpenSourceFolderCommand { get; }
    public RelayCommand OpenOutputFileCommand { get; }
    public RelayCommand RevealOutputFileCommand { get; }
    public RelayCommand CopyTextCommand { get; }
    public RelayCommand MatchCoverCommand { get; }
    public RelayCommand ClearCoverCommand { get; }
    public RelayCommand OpenWorkshopPageCommand { get; }
    public RelayCommand OpenExtractionLogCommand { get; }
    public RelayCommand OpenDataFolderCommand { get; }
    public RelayCommand DismissNoticeCommand { get; }
    public RelayCommand NavigateHomeCommand { get; }
    public RelayCommand NavigateSettingsCommand { get; }
    public AsyncRelayCommand BrowseFfmpegCommand { get; }
    public RelayCommand AutoDetectFfmpegCommand { get; }
    public RelayCommand OpenSoftwareFolderCommand { get; }
    public RelayCommand OpenRootOutputFolderCommand { get; }
    public AsyncRelayCommand UseDefaultOutputCommand { get; }

    // ---------------------------------------------------------------- 设置绑定

    public string RePkgPath
    {
        get => _rePkgPath;
        set
        {
            var next = value ?? string.Empty;
            if (!SetProperty(ref _rePkgPath, next))
            {
                return;
            }

            _settings.RePkgPath = next.Trim();
            if (!string.Equals(PathUtil.NormalizeKey(next), PathUtil.NormalizeKey(_validatedRePkgPath), StringComparison.Ordinal))
            {
                _validatedRePkgVersion = null;
                if (RePkgStatusKey == StatusOk)
                {
                    RePkgStatusKey = StatusUnknown;
                    RePkgStatusText = "路径已更改，等待验证";
                }
            }

            RaiseCommandStates();
            ScheduleSave();
        }
    }

    public string RePkgStatusText
    {
        get => _rePkgStatusText;
        private set => SetProperty(ref _rePkgStatusText, value);
    }

    public string RePkgStatusKey
    {
        get => _rePkgStatusKey;
        private set
        {
            if (SetProperty(ref _rePkgStatusKey, value))
            {
                OnPropertyChanged(nameof(IsRePkgReady));
            }
        }
    }

    public bool IsRePkgReady => RePkgStatusKey == StatusOk;

    public string SourceFolder
    {
        get => _sourceFolder;
        set
        {
            var next = value ?? string.Empty;
            if (!SetProperty(ref _sourceFolder, next))
            {
                return;
            }

            _settings.SourceFolder = next.Trim();
            OnPropertyChanged(nameof(HasScannedResult));
            OnPropertyChanged(nameof(EmptyStateTitle));
            OnPropertyChanged(nameof(EmptyStateMessage));
            OnPropertyChanged(nameof(SourceFolderStatusKey));
            OnPropertyChanged(nameof(SourceFolderStatusText));
            ScheduleSave();
            ScheduleRescan();
        }
    }

    public string SourceFolderStatusKey =>
        string.IsNullOrWhiteSpace(_sourceFolder) ? StatusUnknown : Directory.Exists(_sourceFolder.Trim()) ? StatusOk : StatusInvalid;

    public string SourceFolderStatusText => SourceFolderStatusKey switch
    {
        StatusOk => "目录存在",
        StatusInvalid => "目录不存在",
        _ => "未指定",
    };

    public string OutputRoot
    {
        get => _outputRoot;
        set
        {
            var next = value ?? string.Empty;
            if (!SetProperty(ref _outputRoot, next))
            {
                return;
            }

            _settings.OutputRoot = next.Trim();
            OnPropertyChanged(nameof(EffectiveOutputRoot));
            OnPropertyChanged(nameof(OutputFolderHint));
            ScheduleSave();
            ScheduleRescan();
        }
    }

    public string EffectiveOutputRoot =>
        string.IsNullOrWhiteSpace(_outputRoot) ? _paths.DefaultOutputRoot : _outputRoot;

    public string OutputFolderHint => string.IsNullOrWhiteSpace(_outputRoot)
        ? $"留空时使用默认目录：{_paths.DefaultOutputRoot}"
        : "提取产物按作品名称分目录保存在该路径。";

    public string FfmpegPath
    {
        get => _ffmpegPath;
        set
        {
            var next = value ?? string.Empty;
            if (!SetProperty(ref _ffmpegPath, next))
            {
                return;
            }

            _settings.FfmpegPath = next.Trim();
            RefreshFfmpegStatus();
            ScheduleSave();
        }
    }

    public string FfmpegStatusText
    {
        get => _ffmpegStatusText;
        private set => SetProperty(ref _ffmpegStatusText, value);
    }

    public string FfmpegStatusKey
    {
        get => _ffmpegStatusKey;
        private set => SetProperty(ref _ffmpegStatusKey, value);
    }

    // ---------------------------------------------------------------- 页面与运行时信息

    public AppPage CurrentPage
    {
        get => _currentPage;
        set
        {
            if (SetProperty(ref _currentPage, value))
            {
                OnPropertyChanged(nameof(IsHomePage));
                OnPropertyChanged(nameof(IsSettingsPage));
            }
        }
    }

    public bool IsHomePage
    {
        get => CurrentPage == AppPage.Home;
        set
        {
            if (value)
            {
                CurrentPage = AppPage.Home;
            }
        }
    }

    public bool IsSettingsPage
    {
        get => CurrentPage == AppPage.Settings;
        set
        {
            if (value)
            {
                CurrentPage = AppPage.Settings;
            }
        }
    }

    public string SoftwareDirectory => _paths.BaseDirectory;
    public string DataDirectory => _paths.DataDirectory;
    public IReadOnlyList<InstalledDesktopRuntime> InstalledRuntimes { get; }
    public string RuntimeRequirementText => _runtimeInfo.RequirementText;
    public string RuntimeActiveText => _runtimeInfo.ActiveText;
    public string RuntimeHint => _runtimeInfo.Hint;
    public string InstalledRuntimesHeader => $"已安装的兼容桌面运行时（{InstalledRuntimes.Count} 个）";

    public bool RecursiveScan
    {
        get => _settings.RecursiveScan;
        set
        {
            if (_settings.RecursiveScan == value)
            {
                return;
            }

            _settings.RecursiveScan = value;
            OnPropertyChanged();
            ScheduleSave();
            if (_scannedSource.Length > 0 && value != _scannedRecursive)
            {
                ScheduleRescan();
            }
        }
    }

    public bool AutoExtractOnSelect
    {
        get => _settings.AutoExtractOnSelect;
        set
        {
            if (_settings.AutoExtractOnSelect == value)
            {
                return;
            }

            _settings.AutoExtractOnSelect = value;
            OnPropertyChanged();
            ScheduleSave();
            if (value && SelectedWallpaper is { } selected && selected.NeedsExtraction && !IsExtracting)
            {
                _ = TryAutoExtractAsync(selected, force: false);
            }
        }
    }

    public bool ExtractVideoStill
    {
        get => _settings.ExtractVideoStill;
        set
        {
            if (_settings.ExtractVideoStill == value)
            {
                return;
            }

            _settings.ExtractVideoStill = value;
            OnPropertyChanged();
            ScheduleSave();
        }
    }

    public bool ConfirmBeforeClearingOutput
    {
        get => _settings.ConfirmBeforeClearingOutput;
        set
        {
            if (_settings.ConfirmBeforeClearingOutput == value)
            {
                return;
            }

            _settings.ConfirmBeforeClearingOutput = value;
            OnPropertyChanged();
            ScheduleSave();
        }
    }

    public ThemePreference SelectedTheme
    {
        get => _selectedTheme;
        set
        {
            if (_selectedTheme == value)
            {
                return;
            }

            _selectedTheme = value;
            _settings.Theme = value;
            OnPropertyChanged();
            ThemeService.Apply(value);
            ScheduleSave();
        }
    }

    // ---------------------------------------------------------------- 状态属性

    public bool IsInitializing
    {
        get => _isInitializing;
        private set
        {
            if (SetProperty(ref _isInitializing, value))
            {
                RaiseBusyChanged();
            }
        }
    }

    public bool IsScanning
    {
        get => _isScanning;
        private set
        {
            if (SetProperty(ref _isScanning, value))
            {
                RaiseBusyChanged();
            }
        }
    }

    public bool IsExtracting
    {
        get => _isExtracting;
        private set
        {
            if (SetProperty(ref _isExtracting, value))
            {
                RaiseBusyChanged();
            }
        }
    }

    public bool IsClearingOutput
    {
        get => _isClearingOutput;
        private set
        {
            if (SetProperty(ref _isClearingOutput, value))
            {
                OnPropertyChanged(nameof(CanClearSelectedOutput));
                OnPropertyChanged(nameof(FooterStatusText));
            }
        }
    }

    public bool IsBusy => IsScanning || IsExtracting;

    public bool HasScannedResult => _scannedSource.Length > 0;

    public string ScanStatusText
    {
        get => _scanStatusText;
        private set => SetProperty(ref _scanStatusText, value);
    }

    public string ExtractionStatus
    {
        get => _extractionStatus;
        private set
        {
            if (SetProperty(ref _extractionStatus, value))
            {
                OnPropertyChanged(nameof(FooterStatusText));
            }
        }
    }

    public string ExtractionLogLine
    {
        get => _extractionLogLine;
        private set => SetProperty(ref _extractionLogLine, value);
    }

    public string ExtractingTitle => _extractingItem?.Title ?? string.Empty;

    public string FooterStatusText
    {
        get
        {
            if (IsClearingOutput)
            {
                var title = SelectedWallpaper?.Title ?? string.Empty;
                return $"正在清除《{title}》的提取产物…";
            }

            if (IsExtracting)
            {
                var title = _extractingItem?.Title ?? string.Empty;
                return string.IsNullOrEmpty(ExtractionStatus)
                    ? $"正在提取《{title}》…"
                    : $"正在提取《{title}》：{ExtractionStatus}";
            }

            if (IsScanning || IsInitializing)
            {
                return string.IsNullOrWhiteSpace(ScanStatusText) ? "正在处理…" : ScanStatusText;
            }

            if (Wallpapers.Count == 0)
            {
                return string.IsNullOrWhiteSpace(SourceFolder) ? "等待选择源文件夹" : "未发现可提取的 PKG";
            }

            return $"共 {Wallpapers.Count} 个 PKG · {WallpaperEngineCount} 个壁纸引擎项目 · 已提取 {ExtractedCount} 个";
        }
    }

    // ---------------------------------------------------------------- 统计

    public int TotalCount => Wallpapers.Count;
    public int WallpaperEngineCount => Wallpapers.Count(w => w.IsWallpaperEngine);
    public int SceneCount => Wallpapers.Count(w => w.IsScene);
    public int ExtractedCount => Wallpapers.Count(w => w.IsExtracted);
    public int PendingCount => Wallpapers.Count(w => !w.IsExtracted);

    public string StatTotalText => TotalCount.ToString();
    public string StatWeText => WallpaperEngineCount.ToString();
    public string StatExtractedText => ExtractedCount.ToString();
    public string StatPendingText => PendingCount.ToString();

    // ---------------------------------------------------------------- 列表筛选与排序

    public WallpaperFilterOption? SelectedWallpaperFilter
    {
        get => _selectedWallpaperFilter;
        set
        {
            if (value is null || ReferenceEquals(_selectedWallpaperFilter, value))
            {
                return;
            }

            _selectedWallpaperFilter = value;
            OnPropertyChanged();
            RefreshWallpaperView();
        }
    }

    public SortOption? SelectedSortOption
    {
        get => _selectedSortOption;
        set
        {
            if (value is null || ReferenceEquals(_selectedSortOption, value))
            {
                return;
            }

            _selectedSortOption = value;
            OnPropertyChanged();
            ApplySort();
            RefreshWallpaperView();
        }
    }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (!SetProperty(ref _searchText, value ?? string.Empty))
            {
                return;
            }

            RefreshWallpaperView();
        }
    }

    public int VisibleCount => WallpapersView.Cast<object>().Count();

    public string ListSummaryText => $"显示 {VisibleCount} / 共 {Wallpapers.Count} 个";

    public bool IsWallpaperListEmpty => VisibleCount == 0;

    public string EmptyStateTitle
    {
        get
        {
            if (IsInitializing || (IsScanning && Wallpapers.Count == 0))
            {
                return "正在准备你的壁纸库…";
            }

            if (Wallpapers.Count == 0)
            {
                return "还没有可显示的壁纸";
            }

            return "没有符合筛选条件的壁纸";
        }
    }

    public string EmptyStateMessage
    {
        get
        {
            if (IsInitializing || (IsScanning && Wallpapers.Count == 0))
            {
                return "正在检测 RePKG、Steam 工坊并扫描 PKG 文件。";
            }

            if (Wallpapers.Count == 0)
            {
                return string.IsNullOrWhiteSpace(SourceFolder)
                    ? "打开“设置”页选择包含 .pkg 文件的文件夹（例如 wallpaper_engine 的 projects 目录），或点击“检测 Steam”。"
                    : "这个文件夹里没有发现 .pkg 文件。请换一个文件夹，或确认 Steam 壁纸引擎已订阅内容。";
            }

            return "试试清空搜索关键词，或切换到“全部”筛选。";
        }
    }

    // ---------------------------------------------------------------- 当前选中壁纸

    public WallpaperItemViewModel? SelectedWallpaper
    {
        get => _selectedWallpaper;
        set
        {
            if (ReferenceEquals(_selectedWallpaper, value))
            {
                return;
            }

            _selectedWallpaper = value;
            OnPropertyChanged();
            HandleSelectedWallpaperChanged(value, allowAutoExtract: true);
        }
    }

    public bool HasSelectedWallpaper => _selectedWallpaper is not null;

    public bool IsSelectedExtracting => _selectedWallpaper?.IsExtracting == true;

    public bool HasStaleOrFailed => _selectedWallpaper is { } vm && vm.State is ExtractionState.Failed or ExtractionState.Canceled;

    public bool HasClearableSelectedOutput => _selectedWallpaper?.HasClearableOutput == true;

    public bool CanClearSelectedOutput => !IsExtracting && !IsClearingOutput && _selectedWallpaper is { IsExtracting: false, HasClearableOutput: true };

    // ---------------------------------------------------------------- 产物

    public OutputCategoryFilter? SelectedOutputCategory
    {
        get => _selectedOutputCategory;
        set
        {
            if (ReferenceEquals(_selectedOutputCategory, value))
            {
                return;
            }

            _selectedOutputCategory = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(OutputCategoryTitle));
            OnPropertyChanged(nameof(OutputCategoryDescription));
            RefreshOutputsView();
        }
    }

    public string OutputCategoryTitle => _selectedOutputCategory?.Name ?? "产物";

    public string OutputCategoryDescription => _selectedOutputCategory?.Description ?? string.Empty;

    public bool HasOutputs => AllOutputs.Count > 0;

    public int VisibleOutputCount => OutputsView.Cast<object>().Count();

    public string OutputSummaryText => _selectedWallpaper is null
        ? string.Empty
        : AllOutputs.Count == 0
            ? (_selectedWallpaper.NeedsExtraction ? "尚未提取" : "没有产物")
            : $"{AllOutputs.Count} 个产物";

    public OutputFileViewModel? SelectedOutput
    {
        get => _selectedOutput;
        set
        {
            if (ReferenceEquals(_selectedOutput, value))
            {
                return;
            }

            _selectedOutput = value;
            OnPropertyChanged();
            LoadSelectedOutputPreview(value);
        }
    }

    public BitmapSource? SelectedOutputImage
    {
        get => _selectedOutputImage;
        private set
        {
            if (SetProperty(ref _selectedOutputImage, value))
            {
                RaiseOutputPreviewFlags();
            }
        }
    }

    public bool HasSelectedOutput => _selectedOutput is not null;

    public bool IsImagePreviewVisible => _selectedOutput is not null && _selectedOutputImage is not null;

    public bool IsTextPreviewVisible => _selectedOutput is { IsText: true };

    public bool IsOtherPreviewVisible => _selectedOutput is not null && !IsImagePreviewVisible && !IsTextPreviewVisible;

    // ---------------------------------------------------------------- 通知

    public bool NoticeIsOpen
    {
        get => _noticeIsOpen;
        set => SetProperty(ref _noticeIsOpen, value);
    }

    public string NoticeTitle
    {
        get => _noticeTitle;
        private set => SetProperty(ref _noticeTitle, value);
    }

    public string NoticeMessage
    {
        get => _noticeMessage;
        private set => SetProperty(ref _noticeMessage, value);
    }

    public InfoBarSeverity NoticeSeverity
    {
        get => _noticeSeverity;
        private set => SetProperty(ref _noticeSeverity, value);
    }

    public bool HasExtractionLog
    {
        get => _hasExtractionLog;
        private set
        {
            if (SetProperty(ref _hasExtractionLog, value))
            {
                OpenExtractionLogCommand.RaiseCanExecuteChanged();
            }
        }
    }

    // ---------------------------------------------------------------- 生命周期

    public async Task InitializeAsync()
    {
        IsInitializing = true;
        ScanStatusText = "正在准备你的壁纸库…";

        try
        {
            if (!string.IsNullOrWhiteSpace(_loaded.Warning))
            {
                ShowNotice(InfoBarSeverity.Warning, "设置已恢复默认", _loaded.Warning);
            }

            if (string.IsNullOrWhiteSpace(SourceFolder))
            {
                var location = SteamWorkshopLocator.Detect(Log);
                if (!string.IsNullOrWhiteSpace(location.WorkshopDirectory))
                {
                    SourceFolder = location.WorkshopDirectory;
                    Log($"自动定位 Steam 工坊目录：{location.WorkshopDirectory}（{location.ProjectCount} 个项目 / {location.PkgCount} 个 PKG）");
                }
                else
                {
                    ShowNotice(
                        InfoBarSeverity.Informational,
                        "未自动找到壁纸引擎工坊",
                        location.Note ?? "请到“设置”页手动选择包含 .pkg 文件的文件夹，或指定 Steam 工坊目录。");
                }
            }

            if (string.IsNullOrWhiteSpace(RePkgPath))
            {
                var candidate = RePkgLocator.EnumerateCandidates().FirstOrDefault(File.Exists);
                if (candidate is not null)
                {
                    SetRePkgPathSilently(PathUtil.NormalizeFullPath(candidate));
                    Log($"自动定位 RePKG：{RePkgPath}");
                }
            }

            if (string.IsNullOrWhiteSpace(OutputRoot))
            {
                OutputRoot = _paths.DefaultOutputRoot;
            }

            if (!string.IsNullOrWhiteSpace(RePkgPath))
            {
                await ValidateRePkgAsync(announce: false);
            }
            else
            {
                RePkgStatusKey = StatusInvalid;
                RePkgStatusText = "未指定 RePKG 程序";
            }

            SaveSettingsNow(notifyOnFailure: false);
        }
        catch (Exception ex)
        {
            Log($"初始化失败：{ex}");
        }
        finally
        {
            IsInitializing = false;
            ScanStatusText = string.Empty;
        }

        if (!string.IsNullOrWhiteSpace(SourceFolder))
        {
            if (Directory.Exists(SourceFolder))
            {
                await ScanAsync();
            }
            else
            {
                ShowNotice(InfoBarSeverity.Warning, "源文件夹不存在", $"找不到“{SourceFolder}”，请重新选择包含 .pkg 的文件夹。");
            }
        }
        else
        {
            RaiseBusyChanged();
            RefreshWallpaperView();
        }
    }

    public async Task ShutdownAsync()
    {
        _isClosing = true;
        _saveTimer.Stop();
        _rescanTimer.Stop();
        _scanCts?.Cancel();
        CancelExtraction();
        var task = _extractionTask;
        if (task is not null)
        {
            try
            {
                await Task.WhenAny(task, Task.Delay(TimeSpan.FromSeconds(6)));
            }
            catch
            {
                // 关闭时忽略提取异常
            }
        }

        SaveSettingsNow(notifyOnFailure: false);
    }

    // ---------------------------------------------------------------- RePKG 配置

    private async Task BrowseRePkgAsync()
    {
        var picked = _dialogs.PickExecutable("选择已有的 RePKG 程序（RePKG.exe）", RePkgPath);
        if (string.IsNullOrWhiteSpace(picked))
        {
            return;
        }

        RePkgPath = picked;
        await ValidateRePkgAsync(announce: true);
    }

    private async Task AutoDetectRePkgAsync()
    {
        var candidate = RePkgLocator.EnumerateCandidates(RePkgPath).FirstOrDefault(File.Exists);
        if (candidate is null)
        {
            ShowNotice(InfoBarSeverity.Warning, "未自动找到 RePKG", "请点击“选择 RePKG”，手动指定已有的 RePKG.exe。");
            return;
        }

        RePkgPath = candidate;
        await ValidateRePkgAsync(announce: true);
    }

    private async Task<bool> ValidateRePkgAsync(bool announce)
    {
        _validateCts?.Cancel();
        _validateCts?.Dispose();
        var cts = new CancellationTokenSource();
        _validateCts = cts;
        var requestedPath = RePkgPath;

        if (string.IsNullOrWhiteSpace(requestedPath))
        {
            _validatedRePkgPath = string.Empty;
            _validatedRePkgVersion = null;
            RePkgStatusKey = StatusInvalid;
            RePkgStatusText = "未指定 RePKG 程序";
            if (announce)
            {
                ShowNotice(InfoBarSeverity.Warning, "尚未指定 RePKG 程序", "请选择一个已有的 RePKG.exe，用于提取 PKG 中的静态图。");
            }

            RaiseCommandStates();
            return false;
        }

        RePkgStatusKey = StatusUnknown;
        RePkgStatusText = "正在验证 RePKG…";
        RePkgValidationResult result;
        try
        {
            result = await _rePkgClient.ValidateAsync(requestedPath, cts.Token);
        }
        catch (OperationCanceledException)
        {
            return false;
        }

        if (cts.IsCancellationRequested || !ReferenceEquals(_validateCts, cts))
        {
            return false;
        }

        if (result.IsValid)
        {
            _validatedRePkgPath = PathUtil.NormalizeFullPath(result.FilePath);
            _validatedRePkgVersion = result.Version;
            _autoNotifyInvalidRePkg = false;
            if (!string.Equals(PathUtil.NormalizeFullPath(requestedPath), _validatedRePkgPath, StringComparison.OrdinalIgnoreCase))
            {
                SetRePkgPathSilently(_validatedRePkgPath);
            }

            RePkgStatusKey = StatusOk;
            RePkgStatusText = $"已验证 · {result.Version ?? "RePKG"}";
            Log($"RePKG 校验通过：{result.FilePath} ({result.Version})");
            if (announce)
            {
                ShowNotice(InfoBarSeverity.Success, "RePKG 已验证", $"已找到可用的 {result.Version ?? "RePKG"}，选中壁纸后即可提取静态图。");
            }
        }
        else
        {
            _validatedRePkgPath = string.Empty;
            _validatedRePkgVersion = null;
            RePkgStatusKey = StatusInvalid;
            RePkgStatusText = result.Message;
            Log($"RePKG 校验失败：{requestedPath} -> {result.Message}");
            if (announce)
            {
                ShowNotice(InfoBarSeverity.Error, "RePKG 校验失败", result.Message);
            }
        }

        RaiseCommandStates();
        return result.IsValid;
    }

    private async Task<bool> EnsureRePkgReadyAsync(bool announce)
    {
        var current = PathUtil.NormalizeFullPath(RePkgPath);
        if (current.Length > 0
            && string.Equals(current, _validatedRePkgPath, StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrEmpty(_validatedRePkgVersion)
            && File.Exists(current))
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(RePkgPath))
        {
            if (announce)
            {
                ShowNotice(InfoBarSeverity.Warning, "尚未指定 RePKG 程序", "请先在“设置”页选择并验证已有的 RePKG.exe，再提取静态图。");
            }

            return false;
        }

        return await ValidateRePkgAsync(announce);
    }

    private void SetRePkgPathSilently(string normalizedPath)
    {
        if (string.Equals(_rePkgPath, normalizedPath, StringComparison.Ordinal))
        {
            _settings.RePkgPath = normalizedPath;
            return;
        }

        _rePkgPath = normalizedPath;
        _settings.RePkgPath = normalizedPath;
        OnPropertyChanged(nameof(RePkgPath));
    }

    // ---------------------------------------------------------------- 可选工具：FFmpeg

    private async Task BrowseFfmpegAsync()
    {
        var initial = FfmpegLocator.Find(FfmpegPath) ?? FfmpegPath;
        var picked = _dialogs.PickExecutable("选择 ffmpeg.exe（可选，用于视频贴图导出静帧）", initial);
        if (string.IsNullOrWhiteSpace(picked))
        {
            return;
        }

        FfmpegPath = picked;
        if (FfmpegStatusKey == StatusOk)
        {
            ShowNotice(InfoBarSeverity.Success, "FFmpeg 已指定", picked);
        }
        else
        {
            ShowNotice(InfoBarSeverity.Warning, "FFmpeg 路径不可用", FfmpegStatusText);
        }

        await Task.CompletedTask;
    }

    private void AutoDetectFfmpeg()
    {
        var candidate = FfmpegLocator.Find();
        if (candidate is null)
        {
            ShowNotice(
                InfoBarSeverity.Warning,
                "未检测到 FFmpeg",
                "未在软件目录、PATH 或常见安装位置找到 ffmpeg.exe。视频贴图仍会导出视频文件，但不会生成静帧。");
            return;
        }

        FfmpegPath = candidate;
        ShowNotice(InfoBarSeverity.Success, "已找到 FFmpeg", candidate);
    }

    private void RefreshFfmpegStatus()
    {
        var configured = _ffmpegPath.Trim().Trim('"');
        if (configured.Length > 0)
        {
            if (File.Exists(configured))
            {
                FfmpegStatusKey = StatusOk;
                FfmpegStatusText = $"已指定 · {PathUtil.NormalizeFullPath(configured)}";
            }
            else
            {
                FfmpegStatusKey = StatusInvalid;
                FfmpegStatusText = "指定的 FFmpeg 路径不存在";
            }

            return;
        }

        var detected = FfmpegLocator.Find();
        if (detected is null)
        {
            FfmpegStatusKey = StatusUnknown;
            FfmpegStatusText = "未检测到（可选）";
        }
        else
        {
            FfmpegStatusKey = StatusOk;
            FfmpegStatusText = $"已检测到 · {detected}";
        }
    }

    // ---------------------------------------------------------------- 文件夹与扫描

    private async Task BrowseSourceAsync()
    {
        if (IsExtracting)
        {
            ShowNotice(InfoBarSeverity.Informational, "提取进行中", "当前正在提取壁纸，请等待完成或先取消提取，再更换源文件夹。");
            return;
        }

        var picked = _dialogs.PickFolder("选择包含 .pkg 文件的文件夹", ExistingDirectoryOrNull(SourceFolder));
        if (string.IsNullOrWhiteSpace(picked))
        {
            return;
        }

        SourceFolder = picked;
        await ScanAsync();
    }

    private async Task BrowseOutputAsync()
    {
        if (IsExtracting)
        {
            ShowNotice(InfoBarSeverity.Informational, "提取进行中", "当前正在提取壁纸，请等待完成或先取消提取，再更换输出文件夹。");
            return;
        }

        var picked = _dialogs.PickFolder("选择提取产物的保存位置", ExistingDirectoryOrNull(EffectiveOutputRoot));
        if (string.IsNullOrWhiteSpace(picked))
        {
            return;
        }

        OutputRoot = picked;
        if (!string.IsNullOrWhiteSpace(SourceFolder) && Directory.Exists(SourceFolder))
        {
            await ScanAsync();
        }
    }

    private async Task AutoDetectSteamAsync()
    {
        if (IsExtracting)
        {
            ShowNotice(InfoBarSeverity.Informational, "提取进行中", "当前正在提取壁纸，请等待完成或先取消提取，再更换源文件夹。");
            return;
        }

        var location = SteamWorkshopLocator.Detect(Log);
        if (string.IsNullOrWhiteSpace(location.WorkshopDirectory) || !Directory.Exists(location.WorkshopDirectory))
        {
            ShowNotice(InfoBarSeverity.Warning, "未检测到壁纸引擎工坊目录", location.Note ?? "请确认已安装 Steam 与 Wallpaper Engine，或手动选择包含 .pkg 的文件夹。");
            return;
        }

        SourceFolder = location.WorkshopDirectory;
        if (string.IsNullOrWhiteSpace(OutputRoot))
        {
            OutputRoot = _paths.DefaultOutputRoot;
        }

        await ScanAsync();
    }

    private async Task ScanAsync()
    {
        if (IsClearingOutput)
        {
            ShowNotice(InfoBarSeverity.Informational, "正在清除产物", "请稍候片刻，清除完成后再重新扫描 PKG。");
            return;
        }

        if (IsExtracting)
        {
            ShowNotice(InfoBarSeverity.Informational, "提取进行中", "请等待当前提取结束，或先取消提取，再重新扫描 PKG。");
            return;
        }

        _rescanTimer.Stop();
        _scanCts?.Cancel();
        _scanCts?.Dispose();
        var cts = new CancellationTokenSource();
        _scanCts = cts;

        var source = PathUtil.NormalizeFullPath(SourceFolder);
        if (string.IsNullOrWhiteSpace(source) || !Directory.Exists(source))
        {
            if (string.IsNullOrWhiteSpace(SourceFolder))
            {
                ShowNotice(InfoBarSeverity.Informational, "请选择源文件夹", "打开“设置”页选择包含 .pkg 文件的文件夹，或点击“检测 Steam”。");
            }
            else
            {
                ShowNotice(InfoBarSeverity.Warning, "源文件夹不存在", $"找不到“{SourceFolder}”，请检查路径或重新选择。");
            }

            return;
        }

        if (string.IsNullOrWhiteSpace(OutputRoot))
        {
            OutputRoot = _paths.DefaultOutputRoot;
        }

        var output = PathUtil.NormalizeFullPath(EffectiveOutputRoot);
        var recursive = RecursiveScan;
        var overrides = _coverStore.Snapshot();

        IsScanning = true;
        ScanStatusText = "正在扫描 PKG 并匹配封面…";
        RaiseBusyChanged();
        Log($"开始扫描：{source}（递归={recursive}，输出={output}）");
        try
        {
            var result = await _scanner.ScanAsync(
                new ScanOptions
                {
                    SourceFolder = source,
                    OutputRoot = output,
                    Recursive = recursive,
                    CoverOverrides = overrides,
                },
                cts.Token);

            if (cts.IsCancellationRequested || !ReferenceEquals(_scanCts, cts))
            {
                return;
            }

            ApplyScanResult(result, source, output, recursive);
        }
        catch (OperationCanceledException)
        {
            // 新扫描替换旧扫描
        }
        catch (Exception ex)
        {
            Log($"扫描失败：{ex}");
            ShowNotice(InfoBarSeverity.Error, "扫描失败", ex.Message);
        }
        finally
        {
            if (ReferenceEquals(_scanCts, cts))
            {
                IsScanning = false;
                ScanStatusText = string.Empty;
                RaiseBusyChanged();
            }
        }
    }

    private void ApplyScanResult(ScanResult result, string source, string output, bool recursive)
    {
        _scannedSource = source;
        _scannedOutput = output;
        _scannedRecursive = recursive;

        var previousSelection = _selectedWallpaper;
        var previousKey = previousSelection is null ? null : PathUtil.NormalizeKey(previousSelection.PkgPath);

        Wallpapers.Clear();
        foreach (var item in result.Items)
        {
            Wallpapers.Add(new WallpaperItemViewModel(item));
        }

        Log($"扫描完成：{result.Items.Count} 个 PKG，其中 {result.WallpaperEngineCount} 个壁纸引擎项目，{result.Warnings.Count} 条警告。");
        if (result.Warnings.Count > 0)
        {
            foreach (var warning in result.Warnings.Take(20))
            {
                Log($"扫描警告：{warning}");
            }

            var summary = string.Join("\n", result.Warnings.Take(3));
            if (result.Warnings.Count > 3)
            {
                summary += $"\n…另有 {result.Warnings.Count - 3} 条提示";
            }

            ShowNotice(InfoBarSeverity.Warning, $"扫描完成，有 {result.Warnings.Count} 条提示", summary);
        }
        else if (result.Items.Count == 0)
        {
            ShowNotice(InfoBarSeverity.Informational, "没有发现 PKG 文件", $"在“{source}”下没有找到 .pkg 文件。{(!recursive ? "也可以勾选“包含子文件夹”后再试。" : string.Empty)}");
        }

        UpdateCounts();
        RefreshWallpaperView();
        OnPropertyChanged(nameof(HasScannedResult));

        var nextSelection = previousKey is not null
            ? Wallpapers.FirstOrDefault(w => PathUtil.NormalizeKey(w.PkgPath) == previousKey)
            : null;
        nextSelection ??= Wallpapers.FirstOrDefault();

        if (!ReferenceEquals(_selectedWallpaper, nextSelection))
        {
            _selectedWallpaper = nextSelection;
            OnPropertyChanged(nameof(SelectedWallpaper));
            HandleSelectedWallpaperChanged(nextSelection, allowAutoExtract: false);
        }
        else
        {
            HandleSelectedWallpaperChanged(nextSelection, allowAutoExtract: false);
        }

        RaiseBusyChanged();
    }

    private void RefreshWallpaperView()
    {
        WallpapersView.Refresh();
        OnPropertyChanged(nameof(VisibleCount));
        OnPropertyChanged(nameof(ListSummaryText));
        OnPropertyChanged(nameof(IsWallpaperListEmpty));
        OnPropertyChanged(nameof(EmptyStateTitle));
        OnPropertyChanged(nameof(EmptyStateMessage));
    }

    private void ApplySort()
    {
        WallpapersView.SortDescriptions.Clear();
        if (_selectedSortOption?.Key == "title")
        {
            WallpapersView.SortDescriptions.Add(new SortDescription(nameof(WallpaperItemViewModel.Title), ListSortDirection.Ascending));
            WallpapersView.SortDescriptions.Add(new SortDescription(nameof(WallpaperItemViewModel.PkgBaseName), ListSortDirection.Ascending));
        }
    }

    private bool FilterWallpaper(object obj)
    {
        if (obj is not WallpaperItemViewModel vm)
        {
            return false;
        }

        var key = _selectedWallpaperFilter?.Key ?? "all";
        if (!MatchesWallpaperFilter(vm, key))
        {
            return false;
        }

        var term = _searchText.Trim();
        return term.Length == 0 || vm.SearchIndex.Contains(term, StringComparison.OrdinalIgnoreCase);
    }

    private static bool MatchesWallpaperFilter(WallpaperItemViewModel vm, string key) => key switch
    {
        "we" => vm.IsWallpaperEngine,
        "scene" => vm.IsScene,
        "extracted" => vm.IsExtracted,
        "pending" => !vm.IsExtracted,
        _ => true,
    };

    private void UpdateCounts()
    {
        foreach (var option in WallpaperFilters)
        {
            option.Count = option.Key switch
            {
                "all" => Wallpapers.Count,
                "we" => WallpaperEngineCount,
                "scene" => SceneCount,
                "pending" => PendingCount,
                "extracted" => ExtractedCount,
                _ => 0,
            };
        }

        OnPropertyChanged(nameof(TotalCount));
        OnPropertyChanged(nameof(WallpaperEngineCount));
        OnPropertyChanged(nameof(SceneCount));
        OnPropertyChanged(nameof(ExtractedCount));
        OnPropertyChanged(nameof(PendingCount));
        OnPropertyChanged(nameof(StatTotalText));
        OnPropertyChanged(nameof(StatWeText));
        OnPropertyChanged(nameof(StatExtractedText));
        OnPropertyChanged(nameof(StatPendingText));
        OnPropertyChanged(nameof(FooterStatusText));
    }

    private void EnsureSelectedStillVisible()
    {
        if (_selectedWallpaper is not null
            && _selectedWallpaperFilter is not null
            && !MatchesWallpaperFilter(_selectedWallpaper, _selectedWallpaperFilter.Key))
        {
            _selectedWallpaperFilter = WallpaperFilters[0];
            OnPropertyChanged(nameof(SelectedWallpaperFilter));
        }
    }

    private void ScheduleRescan()
    {
        if (_isClosing || IsExtracting || IsClearingOutput)
        {
            return;
        }

        _rescanTimer.Stop();
        _rescanTimer.Start();
    }

    private void CancelScan()
    {
        _scanCts?.Cancel();
        ScanStatusText = "正在取消扫描…";
    }

    // ---------------------------------------------------------------- 选中项变化

    private void HandleSelectedWallpaperChanged(WallpaperItemViewModel? vm, bool allowAutoExtract)
    {
        LoadOutputsForSelected();
        RaiseDetailFlags();
        RaiseCommandStates();
        UpdateFooter();

        if (allowAutoExtract && AutoExtractOnSelect && vm is not null && vm.NeedsExtraction && !IsExtracting && !IsClearingOutput && !_isClosing)
        {
            _ = TryAutoExtractAsync(vm, force: false);
        }
    }

    private void RaiseDetailFlags()
    {
        OnPropertyChanged(nameof(HasSelectedWallpaper));
        OnPropertyChanged(nameof(IsSelectedExtracting));
        OnPropertyChanged(nameof(HasStaleOrFailed));
        OnPropertyChanged(nameof(HasClearableSelectedOutput));
        OnPropertyChanged(nameof(CanClearSelectedOutput));
        OnPropertyChanged(nameof(OutputSummaryText));
    }

    // ---------------------------------------------------------------- 提取

    private async Task ExtractSelectedAsync()
    {
        var vm = SelectedWallpaper;
        if (vm is null || IsExtracting || IsClearingOutput)
        {
            return;
        }

        if (!await EnsureRePkgReadyAsync(announce: true))
        {
            return;
        }

        if (ReferenceEquals(SelectedWallpaper, vm))
        {
            await RunExtractionAsync(vm, force: true);
        }
    }

    private async Task TryAutoExtractAsync(WallpaperItemViewModel vm, bool force)
    {
        if (_isClosing || !AutoExtractOnSelect || IsExtracting || IsClearingOutput || !ReferenceEquals(SelectedWallpaper, vm) || (!force && !vm.NeedsExtraction))
        {
            return;
        }

        if (!await EnsureRePkgReadyAsync(announce: false))
        {
            if (!_autoNotifyInvalidRePkg && ReferenceEquals(SelectedWallpaper, vm))
            {
                _autoNotifyInvalidRePkg = true;
                ShowNotice(InfoBarSeverity.Warning, "尚未指定有效的 RePKG 程序", "请在“设置”页指定 RePKG.exe 并验证通过后，选中壁纸即可自动提取静态图。");
            }

            return;
        }

        if (_isClosing || IsExtracting || IsClearingOutput || !AutoExtractOnSelect || !ReferenceEquals(SelectedWallpaper, vm) || (!force && !vm.NeedsExtraction))
        {
            return;
        }

        await RunExtractionAsync(vm, force);
    }

    private async Task RunExtractionAsync(WallpaperItemViewModel vm, bool force)
    {
        if (IsExtracting || IsClearingOutput || _isClosing)
        {
            return;
        }

        if (!force && !vm.NeedsExtraction)
        {
            return;
        }

        var pkgPath = PathUtil.NormalizeFullPath(vm.PkgPath);
        if (!File.Exists(pkgPath))
        {
            vm.MarkFailure(ExtractionState.Failed, "源 PKG 文件不存在，请重新扫描。");
            ShowNotice(InfoBarSeverity.Error, "找不到源 PKG 文件", $"“{vm.PkgPath}”已被移动或删除，请重新扫描源文件夹。");
            return;
        }

        var output = PathUtil.NormalizeFullPath(EffectiveOutputRoot);
        var outputDirectory = PathUtil.NormalizeFullPath(vm.OutputDirectory);
        if (!PathUtil.IsStrictlyUnder(outputDirectory, output))
        {
            ShowNotice(InfoBarSeverity.Warning, "输出位置已更改", "输出文件夹与当前列表不一致，正在重新扫描后重试，请稍候再次点击提取。");
            _ = ScanAsync();
            return;
        }

        if (!File.Exists(_validatedRePkgPath))
        {
            ShowNotice(InfoBarSeverity.Warning, "RePKG 程序不可用", "找不到已验证的 RePKG.exe，请重新选择 RePKG 程序。");
            return;
        }

        IsExtracting = true;
        _extractCts?.Dispose();
        var cts = new CancellationTokenSource();
        _extractCts = cts;
        _extractingItem = vm;
        ExtractionStatus = "准备调用 RePKG…";
        ExtractionLogLine = string.Empty;
        vm.MarkExtracting();
        OnPropertyChanged(nameof(ExtractingTitle));
        EnsureSelectedStillVisible();
        UpdateCounts();
        RefreshWallpaperView();
        RaiseDetailFlags();
        RaiseCommandStates();

        var item = vm;
        var request = new ExtractionRequest
        {
            RePkgPath = _validatedRePkgPath,
            RePkgVersion = _validatedRePkgVersion,
            PkgPath = pkgPath,
            OutputRoot = output,
            OutputDirectory = outputDirectory,
            Title = item.Title,
            WorkshopId = item.WorkshopId,
            OutputFolderName = item.OutputFolderName,
            FfmpegPath = _settings.FfmpegPath,
            ExtractVideoStill = _settings.ExtractVideoStill,
        };

        void OnProgress(ExtractionProgress progress)
        {
            _dispatcher.BeginInvoke(() =>
            {
                if (!ReferenceEquals(_extractCts, cts) || !IsExtracting)
                {
                    return;
                }

                if (!string.IsNullOrWhiteSpace(progress.Status))
                {
                    ExtractionStatus = progress.Status!;
                }

                if (!string.IsNullOrWhiteSpace(progress.Detail))
                {
                    ExtractionLogLine = Shorten(progress.Detail!.Trim(), 180);
                }
            });
        }

        var task = _extractionService.ExtractAsync(request, OnProgress, cts.Token);
        _extractionTask = task;
        ExtractionResult? result = null;
        Exception? error = null;
        try
        {
            result = await task;
        }
        catch (Exception ex)
        {
            error = ex;
        }
        finally
        {
            _extractionTask = null;
            _extractCts = null;
            _extractingItem = null;
            cts.Dispose();
            IsExtracting = false;
            ExtractionStatus = string.Empty;
            ExtractionLogLine = string.Empty;
            OnPropertyChanged(nameof(ExtractingTitle));
        }

        if (result is not null)
        {
            WriteExtractionLog(item, request, result, error);
        }
        else if (error is not null)
        {
            try
            {
                ExtractLogFile(item, error.ToString());
            }
            catch
            {
                // 忽略日志写入失败
            }
        }

        if (result is { Success: true })
        {
            item.ApplyExtractionSuccess(result);
            Log($"提取成功：{item.Title} -> {outputDirectory}（{result.Files.Count} 个文件，用时 {DisplayFormat.Duration(result.Duration)}）");
            if (ReferenceEquals(SelectedWallpaper, item))
            {
                LoadOutputsForSelected();
            }

            var warnings = result.Warnings;
            if (warnings.Count > 0)
            {
                Log($"提取提示：{item.Title} -> {string.Join(" | ", warnings)}");
                ShowNotice(
                    InfoBarSeverity.Warning,
                    "提取完成，但有提示",
                    $"《{item.Title}》已生成 {result.Manifest?.ImageCount ?? 0} 张静态图、共 {result.Manifest?.FileCount ?? result.Files.Count} 个文件，用时 {DisplayFormat.Duration(result.Duration)}。{Shorten(string.Join(" ", warnings), 200)}");
            }
        }
        else if (result is { Canceled: true })
        {
            item.MarkFailure(ExtractionState.Canceled, "已取消提取。");
            ShowNotice(InfoBarSeverity.Informational, "已取消提取", $"已取消《{item.Title}》的提取，已有产物保持不变。");
        }
        else
        {
            var message = result?.ErrorMessage ?? error?.Message ?? "未知错误。";
            item.MarkFailure(ExtractionState.Failed, message);
            Log($"提取失败：{item.Title} -> {message}");
            ShowNotice(InfoBarSeverity.Error, $"提取失败 · {item.Title}", message);
        }

        EnsureSelectedStillVisible();
        UpdateCounts();
        RefreshWallpaperView();
        if (ReferenceEquals(SelectedWallpaper, item))
        {
            RaiseDetailFlags();
        }

        RaiseCommandStates();
        UpdateFooter();

        if (!_isClosing && AutoExtractOnSelect && SelectedWallpaper is { } next && !ReferenceEquals(next, item) && next.NeedsExtraction && !IsExtracting)
        {
            _ = TryAutoExtractAsync(next, force: false);
        }
    }

    private void CancelExtraction()
    {
        var cts = _extractCts;
        if (cts is null || cts.IsCancellationRequested)
        {
            return;
        }

        ExtractionStatus = "正在取消提取…";
        try
        {
            cts.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // 提取已经结束
        }
    }

    private bool CanExecuteClearSelectedOutput() =>
        !IsExtracting && !IsClearingOutput && _selectedWallpaper is { IsExtracting: false, HasClearableOutput: true };

    private async Task ClearSelectedOutputAsync()
    {
        var vm = SelectedWallpaper;
        if (vm is null || IsExtracting || IsClearingOutput || _isClosing)
        {
            return;
        }

        var outputRoot = PathUtil.NormalizeFullPath(EffectiveOutputRoot);
        var outputDirectory = PathUtil.NormalizeFullPath(vm.OutputDirectory);
        if (!PathUtil.IsStrictlyUnder(outputDirectory, outputRoot))
        {
            ShowNotice(InfoBarSeverity.Warning, "输出位置已更改", "输出文件夹与当前列表不一致，正在重新扫描，请稍后再次清除。");
            _ = ScanAsync();
            return;
        }

        if (ConfirmBeforeClearingOutput)
        {
            var confirmed = _dialogs.Confirm(
                "清除提取产物",
                $"将删除《{vm.Title}》的提取产物目录：\n{outputDirectory}\n\n只会删除这张壁纸的提取产物，源 PKG 文件、封面匹配和其他壁纸的产物不受影响。清除后需要重新提取。",
                "清除产物",
                "取消");
            if (!confirmed)
            {
                return;
            }
        }

        if (_isClosing || IsExtracting || IsClearingOutput || !ReferenceEquals(SelectedWallpaper, vm))
        {
            return;
        }

        IsClearingOutput = true;
        RaiseCommandStates();
        OutputClearResult result;
        try
        {
            result = await Task.Run(() => OutputCleaner.Clear(outputRoot, outputDirectory));
        }
        catch (Exception ex)
        {
            result = OutputClearResult.Fail($"无法删除输出目录：{ex.Message}");
        }
        finally
        {
            IsClearingOutput = false;
            RaiseCommandStates();
        }

        if (!result.Success)
        {
            Log($"清除产物失败：{vm.Title} -> {result.ErrorMessage}");
            ShowNotice(InfoBarSeverity.Error, $"清除产物失败 · {vm.Title}", result.ErrorMessage ?? "未知错误。");
            if (!_isClosing)
            {
                _ = ScanAsync();
            }

            return;
        }

        vm.ClearOutputState();
        Log($"已清除提取产物：{vm.Title} -> {outputDirectory}（{(result.Deleted ? "已删除" : "目录原本不存在")}）");
        UpdateCounts();
        RefreshWallpaperView();
        EnsureSelectedStillVisible();
        LoadOutputsForSelected();
        RaiseDetailFlags();
        RaiseCommandStates();
        UpdateFooter();
    }

    private void WriteExtractionLog(WallpaperItemViewModel item, ExtractionRequest request, ExtractionResult result, Exception? error)
    {
        var header = $"RePKG Studio 提取日志\n时间：{DateTime.Now:yyyy-MM-dd HH:mm:ss}\n壁纸：{item.Title}\n源 PKG：{request.PkgPath}\n输出：{request.OutputDirectory}\n" +
                     $"结果：{(result.Success ? "成功" : result.Canceled ? "已取消" : "失败")}\n退出码：{result.ExitCode}\n用时：{DisplayFormat.Duration(result.Duration)}\n" +
                     $"RePKG：{_validatedRePkgPath} ({request.RePkgVersion})\n提取选项：-r\n错误：{result.ErrorMessage}\n" +
                     (error is null ? string.Empty : $"异常：{error}\n") +
                     "----- RePKG 输出 -----\n";
        ExtractLogFile(item, header + result.Log);
    }

    private void ExtractLogFile(WallpaperItemViewModel item, string text)
    {
        try
        {
            Directory.CreateDirectory(_paths.LogDirectory);
            File.WriteAllText(Path.Combine(_paths.LogDirectory, "last-extraction.log"), text);
            HasExtractionLog = true;
        }
        catch (Exception ex)
        {
            Log($"写入提取日志失败：{ex.Message}");
        }
    }

    private void OpenExtractionLog()
    {
        var file = Path.Combine(_paths.LogDirectory, "last-extraction.log");
        if (!File.Exists(file))
        {
            ShowNotice(InfoBarSeverity.Informational, "暂无提取日志", "成功或失败提取一次后，这里会保留最近一次的 RePKG 输出日志。");
            return;
        }

        if (!_shell.OpenFile(file))
        {
            if (Directory.Exists(_paths.LogDirectory))
            {
                _dialogs.ShowFolderBrowser(_paths.LogDirectory, "查看提取日志", Path.GetFileName(file), ShellFallbackNote);
            }
            else
            {
                ShowNotice(InfoBarSeverity.Warning, "无法打开日志", "可以点击“打开数据目录”，然后进入 logs 文件夹查看。");
            }
        }
    }

    // ---------------------------------------------------------------- 产物视图

    private void LoadOutputsForSelected()
    {
        _selectedOutput = null;
        _selectedOutputImage = null;
        OnPropertyChanged(nameof(SelectedOutput));
        OnPropertyChanged(nameof(SelectedOutputImage));
        RaiseOutputPreviewFlags();

        AllOutputs.Clear();
        OutputCategoryFilters.Clear();

        var vm = _selectedWallpaper;
        if (vm is null)
        {
            _selectedOutputCategory = null;
            OnPropertyChanged(nameof(SelectedOutputCategory));
            OnPropertyChanged(nameof(OutputCategoryTitle));
            OnPropertyChanged(nameof(OutputCategoryDescription));
            OnPropertyChanged(nameof(HasOutputs));
            OnPropertyChanged(nameof(OutputSummaryText));
            RefreshOutputsView();
            return;
        }

        var files = vm.OutputFiles;
        foreach (var file in files)
        {
            AllOutputs.Add(new OutputFileViewModel(file));
        }

        var filters = new List<OutputCategoryFilter>();
        filters.Add(new OutputCategoryFilter
        {
            Category = null,
            Name = "全部",
            Description = "当前壁纸的全部提取产物。",
            Count = files.Count,
        });
        foreach (var meta in Core.Models.OutputCategories.All)
        {
            var count = files.Count(f => f.Category == meta.Category);
            if (count > 0)
            {
                filters.Add(new OutputCategoryFilter
                {
                    Category = meta.Category,
                    Name = meta.DisplayName,
                    Description = meta.Description,
                    Count = count,
                });
            }
        }

        foreach (var filter in filters)
        {
            OutputCategoryFilters.Add(filter);
        }

        _selectedOutputCategory = OutputCategoryFilters[0];
        OnPropertyChanged(nameof(SelectedOutputCategory));
        OnPropertyChanged(nameof(OutputCategoryTitle));
        OnPropertyChanged(nameof(OutputCategoryDescription));
        OnPropertyChanged(nameof(HasOutputs));
        OnPropertyChanged(nameof(OutputSummaryText));
        RefreshOutputsView();
    }

    private bool FilterOutput(object obj) =>
        obj is OutputFileViewModel vm &&
        (_selectedOutputCategory?.Category is null || vm.Category == _selectedOutputCategory.Category);

    private void RefreshOutputsView()
    {
        OutputsView.Refresh();
        OnPropertyChanged(nameof(VisibleOutputCount));
        OnPropertyChanged(nameof(HasOutputs));
        OnPropertyChanged(nameof(OutputSummaryText));

        var current = _selectedOutput;
        if (current is null || !AllOutputs.Contains(current) || !FilterOutput(current))
        {
            var preferred = current is null && _selectedOutputCategory?.Category is null
                ? AllOutputs.FirstOrDefault(o => o.IsMainImage) ?? AllOutputs.FirstOrDefault(o => o.IsImage)
                : null;
            SelectedOutput = preferred ?? OutputsView.Cast<OutputFileViewModel>().FirstOrDefault();
        }

        RaiseOutputPreviewFlags();
    }

    private void LoadSelectedOutputPreview(OutputFileViewModel? value)
    {
        _selectedOutputImage = value?.PreviewImagePath is { } imagePath ? ImageLoader.Load(imagePath, 1400) : null;
        OnPropertyChanged(nameof(SelectedOutputImage));
        RaiseOutputPreviewFlags();
    }

    private void RaiseOutputPreviewFlags()
    {
        OnPropertyChanged(nameof(HasSelectedOutput));
        OnPropertyChanged(nameof(IsImagePreviewVisible));
        OnPropertyChanged(nameof(IsTextPreviewVisible));
        OnPropertyChanged(nameof(IsOtherPreviewVisible));
    }

    private void OpenOutputFile(OutputFileViewModel? output)
    {
        if (output is null)
        {
            return;
        }

        if (!File.Exists(output.FullPath))
        {
            ShowNotice(InfoBarSeverity.Warning, "无法打开文件", "文件可能已被移动或删除，重新提取一次即可恢复。");
            return;
        }

        if (!_shell.OpenFile(output.FullPath))
        {
            var parent = Path.GetDirectoryName(output.FullPath);
            if (!string.IsNullOrEmpty(parent) && Directory.Exists(parent))
            {
                _dialogs.ShowFolderBrowser(parent, "查看输出文件", Path.GetFileName(output.FullPath), ShellFallbackNote);
            }
            else
            {
                ShowNotice(InfoBarSeverity.Warning, "无法打开文件", "文件可能已被移动或删除，重新提取一次即可恢复。");
            }
        }
    }

    private void RevealOutputFile(OutputFileViewModel? output)
    {
        if (output is null)
        {
            return;
        }

        if (!File.Exists(output.FullPath))
        {
            ShowNotice(InfoBarSeverity.Warning, "无法定位文件", "文件可能已被移动或删除。");
            return;
        }

        if (!_shell.RevealInExplorer(output.FullPath))
        {
            var parent = Path.GetDirectoryName(output.FullPath);
            if (!string.IsNullOrEmpty(parent) && Directory.Exists(parent))
            {
                _dialogs.ShowFolderBrowser(parent, "定位输出文件", Path.GetFileName(output.FullPath), ShellFallbackNote);
            }
            else
            {
                ShowNotice(InfoBarSeverity.Warning, "无法定位文件", "文件可能已被移动或删除。");
            }
        }
    }

    // ---------------------------------------------------------------- 封面匹配

    private void ChooseCover()
    {
        var vm = SelectedWallpaper;
        if (vm is null)
        {
            return;
        }

        var initial = !string.IsNullOrWhiteSpace(vm.CoverPath) && File.Exists(vm.CoverPath)
            ? vm.CoverPath
            : vm.SourceDirectory;
        var picked = _dialogs.PickImage($"为《{vm.Title}》选择封面图片", initial);
        if (string.IsNullOrWhiteSpace(picked))
        {
            return;
        }

        var normalized = PathUtil.NormalizeFullPath(picked);
        if (!CoverResolver.IsImageFile(normalized))
        {
            ShowNotice(InfoBarSeverity.Warning, "不是支持的图片格式", "请选择 .jpg、.png、.gif、.bmp 或 .webp 图片作为封面。");
            return;
        }

        try
        {
            _coverStore.Set(vm.PkgPath, normalized);
            vm.ApplyCover(CoverResolver.ResolveForPkg(vm.PkgPath, normalized));
            RefreshWallpaperView();
            RaiseCommandStates();
            ShowNotice(InfoBarSeverity.Success, "封面已更新", $"已为《{vm.Title}》手动匹配封面，下次扫描也会保留。");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ShowNotice(InfoBarSeverity.Error, "保存封面匹配失败", ex.Message);
        }
    }

    private void ClearCover()
    {
        var vm = SelectedWallpaper;
        if (vm is null || !vm.IsManualCover)
        {
            return;
        }

        try
        {
            _coverStore.Remove(vm.PkgPath);
            vm.ApplyCover(CoverResolver.ResolveForPkg(vm.PkgPath, null));
            RefreshWallpaperView();
            RaiseCommandStates();
            ShowNotice(InfoBarSeverity.Informational, "已恢复自动封面", $"《{vm.Title}》已恢复使用目录中的 preview 封面。");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ShowNotice(InfoBarSeverity.Error, "恢复自动封面失败", ex.Message);
        }
    }

    // ---------------------------------------------------------------- Shell 相关

    private const string ShellFallbackNote =
        "系统未能直接打开资源管理器（通常是被安全软件拦截）。已在软件内打开所在目录：可双击进入文件夹、复制路径，再到资源管理器地址栏粘贴。";

    private void OpenSelectedOutputFolder(WallpaperItemViewModel? target)
    {
        var vm = target ?? SelectedWallpaper;
        if (vm is null)
        {
            ShowNotice(InfoBarSeverity.Informational, "尚未选择壁纸", "先在列表中选择一个壁纸，再打开它的输出目录。");
            return;
        }

        if (!Directory.Exists(vm.OutputDirectory))
        {
            ShowNotice(InfoBarSeverity.Informational, "还没有输出目录", "这张壁纸尚未提取，或输出文件夹已被移动。先提取一次即可生成。");
            return;
        }

        if (!_shell.OpenFolder(vm.OutputDirectory))
        {
            _dialogs.ShowFolderBrowser(vm.OutputDirectory, $"输出文件夹 · {vm.Title}", null, ShellFallbackNote);
        }
    }

    private void OpenSelectedSourceFolder(WallpaperItemViewModel? target)
    {
        var vm = target ?? SelectedWallpaper;
        var folder = vm?.SourceDirectory ?? (!string.IsNullOrWhiteSpace(SourceFolder) && Directory.Exists(SourceFolder) ? SourceFolder : null);
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
        {
            ShowNotice(InfoBarSeverity.Informational, "源文件夹不存在", "请先选择一个存在的源文件夹。");
            return;
        }

        if (!_shell.OpenFolder(folder))
        {
            _dialogs.ShowFolderBrowser(folder, "源文件夹", null, ShellFallbackNote);
        }
    }

    private void OpenWorkshopPage()
    {
        var id = SelectedWallpaper?.WorkshopId;
        if (string.IsNullOrWhiteSpace(id))
        {
            return;
        }

        if (!_shell.OpenUrl($"https://steamcommunity.com/sharedfiles/filedetails/?id={Uri.EscapeDataString(id)}"))
        {
            ShowNotice(InfoBarSeverity.Warning, "无法打开浏览器", "请检查系统默认浏览器设置。");
        }
    }

    private void ShellOpenFolder(string folder)
    {
        if (!Directory.Exists(folder))
        {
            ShowNotice(InfoBarSeverity.Informational, "目录不存在", folder);
            return;
        }

        if (!_shell.OpenFolder(folder))
        {
            _dialogs.ShowFolderBrowser(folder, "浏览目录", null, ShellFallbackNote);
        }
    }

    private void CopyText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            ShowNotice(InfoBarSeverity.Informational, "没有可复制的路径", "先选择一个壁纸或产物。");
            return;
        }

        if (_shell.CopyText(text))
        {
            ShowNotice(InfoBarSeverity.Success, "已复制到剪贴板", text);
        }
        else
        {
            ShowNotice(InfoBarSeverity.Warning, "复制失败", "剪贴板暂时不可用，请稍后再试。");
        }
    }

    private void OpenDataFolder()
    {
        ShellOpenFolder(_paths.DataDirectory);
    }

    private void OpenSoftwareFolder()
    {
        ShellOpenFolder(_paths.BaseDirectory);
    }

    private async Task UseDefaultOutputAsync()
    {
        if (IsExtracting || IsClearingOutput)
        {
            ShowNotice(InfoBarSeverity.Informational, "任务进行中", "请等待当前提取或清除操作结束，再修改输出文件夹。");
            return;
        }

        var defaultRoot = PathUtil.NormalizeFullPath(_paths.DefaultOutputRoot);
        if (string.Equals(PathUtil.NormalizeFullPath(OutputRoot), defaultRoot, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        OutputRoot = _paths.DefaultOutputRoot;
        if (!string.IsNullOrWhiteSpace(SourceFolder) && Directory.Exists(SourceFolder))
        {
            await ScanAsync();
        }

        ShowNotice(InfoBarSeverity.Informational, "已恢复默认输出位置", _paths.DefaultOutputRoot);
    }

    // ---------------------------------------------------------------- 提示与持久化

    public void ShowNotice(InfoBarSeverity severity, string title, string message)
    {
        _noticeTimer.Stop();
        NoticeSeverity = severity;
        NoticeTitle = title;
        NoticeMessage = message ?? string.Empty;
        NoticeIsOpen = true;
        if (severity is InfoBarSeverity.Success or InfoBarSeverity.Informational)
        {
            _noticeTimer.Start();
        }
    }

    private void ScheduleSave()
    {
        if (_isClosing)
        {
            return;
        }

        _saveTimer.Stop();
        _saveTimer.Start();
    }

    private void SaveSettingsNow(bool notifyOnFailure)
    {
        _settings.RePkgPath = _rePkgPath.Trim();
        _settings.SourceFolder = _sourceFolder.Trim();
        _settings.OutputRoot = _outputRoot.Trim();
        try
        {
            _settingsStore.Save(_settings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log($"保存设置失败：{ex.Message}");
            if (notifyOnFailure)
            {
                ShowNotice(InfoBarSeverity.Warning, "设置未能保存", $"写入设置文件失败：{ex.Message}");
            }
        }
    }

    private void RaiseBusyChanged()
    {
        OnPropertyChanged(nameof(IsBusy));
        OnPropertyChanged(nameof(FooterStatusText));
        OnPropertyChanged(nameof(EmptyStateTitle));
        OnPropertyChanged(nameof(EmptyStateMessage));
        RaiseCommandStates();
    }

    private void UpdateFooter()
    {
        OnPropertyChanged(nameof(FooterStatusText));
    }

    private void RaiseCommandStates()
    {
        ExtractSelectedCommand.RaiseCanExecuteChanged();
        CancelExtractionCommand.RaiseCanExecuteChanged();
        ClearSelectedOutputCommand.RaiseCanExecuteChanged();
        MatchCoverCommand.RaiseCanExecuteChanged();
        ClearCoverCommand.RaiseCanExecuteChanged();
        OpenWorkshopPageCommand.RaiseCanExecuteChanged();
        OpenOutputFolderCommand.RaiseCanExecuteChanged();
        OpenSourceFolderCommand.RaiseCanExecuteChanged();
        OpenOutputFileCommand.RaiseCanExecuteChanged();
        RevealOutputFileCommand.RaiseCanExecuteChanged();
    }

    private static string? ExistingDirectoryOrNull(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        return Directory.Exists(path) ? path : null;
    }

    private static string Shorten(string text, int maxLength) =>
        text.Length <= maxLength ? text : text[..maxLength] + "…";

    public static void Log(string message)
    {
        try
        {
            var paths = AppPaths.Create();
            Directory.CreateDirectory(paths.LogDirectory);
            File.AppendAllText(paths.LogFile, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}");
        }
        catch
        {
            // 日志失败不影响主流程
        }
    }
}
