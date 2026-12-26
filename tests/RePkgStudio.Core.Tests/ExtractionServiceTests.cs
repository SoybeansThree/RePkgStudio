using RePkgStudio.Core.Models;
using RePkgStudio.Core.Services;
using Xunit;

namespace RePkgStudio.Core.Tests;

public class ExtractionServiceTests
{
    private const string DefaultRePkgPath = @"D:\repkg\RePKG.exe";
    private const string DefaultPkgPath = @"D:\Valve\steamapps\workshop\content\431960\1283197874\scene.pkg";

    [Fact]
    public async Task ExtractAsync_RejectsOutputDirectoryOutsideRoot()
    {
        using var temp = new TestPaths();
        var service = new ExtractionService();
        var request = new ExtractionRequest
        {
            RePkgPath = "missing.exe",
            PkgPath = "missing.pkg",
            OutputRoot = temp.Combine("output"),
            OutputDirectory = temp.Combine("elsewhere", "Out"),
            Title = "Outside",
        };

        var result = await service.ExtractAsync(request);

        Assert.False(result.Success);
        Assert.Contains("输出目录必须位于输出根目录之内", result.ErrorMessage);
    }

    [Fact]
    public async Task ExtractAsync_FreshExtraction_ReturnsExistingFilesInFinalOutputDirectory()
    {
        // 集成测试：本机没有 RePKG 或测试 PKG 时自动跳过。
        var exe = Environment.GetEnvironmentVariable("REPKGSTUDIO_TEST_REPKG") ?? DefaultRePkgPath;
        var pkg = Environment.GetEnvironmentVariable("REPKGSTUDIO_TEST_PKG") ?? DefaultPkgPath;
        if (!File.Exists(exe) || !File.Exists(pkg))
        {
            return;
        }

        using var temp = new TestPaths("RePkgStudio.IntegrationTests");
        var outputRoot = temp.Combine("output");
        var outputDirectory = Path.Combine(outputRoot, "RainyRoad [1283197874]");
        var request = new ExtractionRequest
        {
            RePkgPath = exe,
            RePkgVersion = "test",
            PkgPath = pkg,
            OutputRoot = outputRoot,
            OutputDirectory = outputDirectory,
            Title = "RainyRoad",
            WorkshopId = "1283197874",
            OutputFolderName = "RainyRoad [1283197874]",
        };

        var service = new ExtractionService();
        var progress = new List<ExtractionProgress>();
        var result = await service.ExtractAsync(request, progress.Add);

        Assert.True(result.Success, result.ErrorMessage + Environment.NewLine + result.Log);
        Assert.NotEmpty(result.Files);
        Assert.Contains(result.Files, f => f.Category == OutputCategory.Images);
        Assert.Single(result.Files, f => f.IsMainImage);
        Assert.NotNull(result.Manifest);
        Assert.True(result.Manifest!.FileCount > 0);

        var finalRoot = Path.GetFullPath(outputDirectory);
        foreach (var file in result.Files)
        {
            // 关键回归点：返回的路径必须指向最终目录，而不是已经被移走的 .extracting-* 暂存目录。
            Assert.StartsWith(finalRoot + Path.DirectorySeparatorChar, Path.GetFullPath(file.FullPath), StringComparison.OrdinalIgnoreCase);
            Assert.True(File.Exists(file.FullPath), $"提取结果中的文件不存在：{file.FullPath}");
            Assert.DoesNotContain(".extracting-", file.FullPath, StringComparison.OrdinalIgnoreCase);
        }

        var mainImage = result.Files.Single(f => f.IsMainImage);
        Assert.NotNull(result.Manifest.MainImageRelativePath);
        Assert.Equal(result.Manifest.MainImageRelativePath, mainImage.RelativePath);
        Assert.True(File.Exists(Path.Combine(finalRoot, result.Manifest.MainImageRelativePath!)));
        Assert.True(File.Exists(Path.Combine(finalRoot, OutputManifest.FileName)));
        Assert.Contains(progress, p => p.Status == "提取完成。");

        // 同一输出目录再次提取时应原子替换旧目录，旧状态不会残留。
        var second = await service.ExtractAsync(request);
        Assert.True(second.Success, second.ErrorMessage + Environment.NewLine + second.Log);
        Assert.All(second.Files, f => Assert.True(File.Exists(f.FullPath), f.FullPath));
        Assert.Single(second.Files, f => f.IsMainImage);
        Assert.Empty(Directory.GetDirectories(outputRoot, "*.extracting-*"));
        Assert.Empty(Directory.GetDirectories(outputRoot, "*.previous-*"));
    }
}
