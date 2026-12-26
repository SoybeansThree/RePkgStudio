using RePkgStudio.App.ViewModels;
using RePkgStudio.Core.Models;
using Xunit;

namespace RePkgStudio.Core.Tests;

public sealed class WallpaperItemViewModelTests
{
    [Fact]
    public void CancelReExtract_RestoresPreviousSuccessfulStateAndOutputs()
    {
        var vm = Create(ExtractionState.Succeeded, stale: false, manifest: Manifest("old"));
        var manifest = vm.Manifest;
        var changed = new List<string>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName ?? string.Empty);

        vm.MarkExtracting();
        Assert.Equal(ExtractionState.Extracting, vm.State);
        Assert.True(vm.IsExtracting);
        Assert.Null(vm.LastError);

        vm.MarkFailure(ExtractionState.Canceled, "已取消提取。");

        Assert.Equal(ExtractionState.Succeeded, vm.State);
        Assert.True(vm.IsExtracted);
        Assert.False(vm.IsStale);
        Assert.False(vm.NeedsExtraction);
        Assert.Same(manifest, vm.Manifest);
        Assert.Equal("重新提取", vm.ExtractButtonText);
        Assert.Equal("已取消提取。", vm.LastError);
        Assert.Contains("已保留原有产物", vm.StateDescription);
        Assert.Contains(nameof(WallpaperItemViewModel.StateDescription), changed);
        Assert.Contains(nameof(WallpaperItemViewModel.LastError), changed);
        Assert.Contains(nameof(WallpaperItemViewModel.IsExtracted), changed);
    }

    [Fact]
    public void FailedReExtract_KeepsStaleSuccessFlag()
    {
        var vm = Create(ExtractionState.Succeeded, stale: true, manifest: Manifest("old"));
        var manifest = vm.Manifest;

        vm.MarkExtracting();
        vm.MarkFailure(ExtractionState.Failed, "RePKG 退出码 1");

        Assert.Equal(ExtractionState.Succeeded, vm.State);
        Assert.True(vm.IsStale);
        Assert.False(vm.IsExtracted);
        Assert.True(vm.NeedsExtraction);
        Assert.Equal("源已变更", vm.StateLabel);
        Assert.Same(manifest, vm.Manifest);
        Assert.Contains("源 PKG", vm.StateDescription);
        Assert.Contains("RePKG 退出码 1", vm.StateDescription);
    }

    [Fact]
    public void CancelFirstExtract_ShowsCanceledState()
    {
        var vm = Create(ExtractionState.NotExtracted, stale: false, manifest: null);

        vm.MarkExtracting();
        vm.MarkFailure(ExtractionState.Canceled, "已取消提取。");

        Assert.Equal(ExtractionState.Canceled, vm.State);
        Assert.False(vm.IsExtracted);
        Assert.True(vm.NeedsExtraction);
        Assert.Equal("已取消", vm.StateLabel);
        Assert.Equal("提取静态图", vm.ExtractButtonText);
        Assert.Equal("已取消提取。", vm.LastError);
    }

    [Fact]
    public void FailedFirstExtract_ShowsFailedState()
    {
        var vm = Create(ExtractionState.NotExtracted, stale: false, manifest: null);

        vm.MarkExtracting();
        vm.MarkFailure(ExtractionState.Failed, "找不到 RePKG.exe");

        Assert.Equal(ExtractionState.Failed, vm.State);
        Assert.Equal("提取失败", vm.StateLabel);
        Assert.Equal("找不到 RePKG.exe", vm.StateDescription);
        Assert.Null(vm.Manifest);
    }

    [Fact]
    public void SuccessfulRetryAfterRestoredFailure_ReplacesManifestAndClearsError()
    {
        var vm = Create(ExtractionState.Succeeded, stale: false, manifest: Manifest("old"));
        vm.MarkExtracting();
        vm.MarkFailure(ExtractionState.Failed, "临时错误");

        var newManifest = Manifest("new");
        vm.MarkExtracting();
        Assert.Null(vm.LastError);
        vm.ApplyExtractionSuccess(new ExtractionResult
        {
            Success = true,
            OutputDirectory = vm.OutputDirectory,
            Manifest = newManifest,
            Files = [],
        });

        Assert.Equal(ExtractionState.Succeeded, vm.State);
        Assert.True(vm.IsExtracted);
        Assert.Same(newManifest, vm.Manifest);
        Assert.Null(vm.LastError);
        Assert.DoesNotContain("已保留原有产物", vm.StateDescription);
    }

    [Fact]
    public void ApplyCover_UpdatesCurrentCoverPath()
    {
        var vm = Create(ExtractionState.NotExtracted, stale: false, manifest: null);

        vm.ApplyCover(new CoverResolution(@"C:\covers\rainy.png", "手动匹配 · rainy.png", true));

        Assert.Equal(@"C:\covers\rainy.png", vm.CoverPath);
        Assert.True(vm.IsManualCover);
        Assert.Equal("手动封面", vm.CoverBadge);
    }

    private static WallpaperItemViewModel Create(ExtractionState state, bool stale, OutputManifest? manifest)
    {
        var item = new WallpaperItem
        {
            Id = "test",
            PkgPath = @"C:\workshop\1\scene.pkg",
            SourceDirectory = @"C:\workshop\1",
            Title = "RainyRoad",
            PkgFileName = "scene.pkg",
            PkgBaseName = "scene",
            OutputFolderName = "RainyRoad [1]",
            OutputDirectory = Path.Combine(Path.GetTempPath(), "RePkgStudioTests", "RainyRoad [1]"),
            WorkshopId = "1",
            IsWallpaperEngine = true,
            ProjectType = "scene",
            TypeLabel = "场景",
            CoverOrigin = "未找到封面",
            PkgSize = 1024,
            PkgLastWriteUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            Manifest = manifest,
            State = state,
            HasStaleOutput = stale,
        };
        return new WallpaperItemViewModel(item);
    }

    private static OutputManifest Manifest(string version) => new()
    {
        PkgPath = @"C:\workshop\1\scene.pkg",
        PkgSize = 1024,
        PkgLastWriteUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
        Title = "RainyRoad",
        WorkshopId = "1",
        OutputFolderName = "RainyRoad [1]",
        ExtractedAtUtc = new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc),
        DurationMs = 500,
        ExitCode = 0,
        RePkgVersion = version,
        ImageCount = 2,
        FileCount = 3,
    };
}
