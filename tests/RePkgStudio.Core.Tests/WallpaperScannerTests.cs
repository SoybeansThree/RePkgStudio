using RePkgStudio.Core.Models;
using RePkgStudio.Core.Services;
using Xunit;

namespace RePkgStudio.Core.Tests;

public class WallpaperScannerTests
{
    private static void WriteWallpaperFolder(string directory, string title, string workshopId, string previewName)
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(
            Path.Combine(directory, "project.json"),
            $$"""{"title":"{{title}}","type":"scene","file":"scene.pkg","preview":"{{previewName}}","workshopid":"{{workshopId}}"}""");
        File.WriteAllBytes(Path.Combine(directory, "scene.pkg"), [1, 2, 3, 4, 5, 6]);
        File.WriteAllBytes(Path.Combine(directory, previewName), [0xFF, 0xD8, 0xFF, 0xD9]);
    }

    [Fact]
    public void Scan_MatchesWallpaperEngineProjectAndCover_AndSeparatesPlainPkg()
    {
        using var temp = new TestPaths();
        var source = temp.Combine("workshop");
        var output = temp.Combine("output");
        var weDir = Path.Combine(source, "111222333");
        WriteWallpaperFolder(weDir, "雨中的路", "111222333", "preview.jpg");
        
        var nestedWeDir = Path.Combine(source, "group", "444555666");
        WriteWallpaperFolder(nestedWeDir, "Nested Scene", "444555666", "preview.gif");
        
        Directory.CreateDirectory(Path.Combine(source, "plain"));
        File.WriteAllBytes(Path.Combine(source, "plain", "sample.pkg"), [9, 8, 7]);

        var scanner = new WallpaperScanner();
        var result = scanner.Scan(new ScanOptions
        {
            SourceFolder = source,
            OutputRoot = output,
            Recursive = true,
        });

        Assert.Equal(3, result.Items.Count);
        Assert.Equal(2, result.WallpaperEngineCount);
        var we = result.Items.Single(i => i.WorkshopId == "111222333");
        Assert.Equal("雨中的路", we.Title);
        Assert.True(we.IsWallpaperEngine);
        Assert.Equal("scene", we.ProjectType);
        Assert.Equal("场景", we.TypeLabel);
        Assert.Equal(Path.Combine(weDir, "preview.jpg"), we.CoverPath);
        Assert.StartsWith("自动匹配", we.CoverOrigin);
        Assert.Equal(Path.Combine(weDir, "project.json"), we.ProjectJsonPath);
        Assert.Contains("壁纸引擎", we.SearchIndex);
        Assert.Equal(Path.Combine(output, we.OutputFolderName), we.OutputDirectory);

        var plain = result.Items.Single(i => i.PkgBaseName == "sample");
        Assert.False(plain.IsWallpaperEngine);
        Assert.Null(plain.WorkshopId);
        Assert.Null(plain.ProjectJsonPath);
        Assert.Null(plain.CoverPath);
    }

    [Fact]
    public void Scan_RespectsRecursionSetting_AndManualCoverOverride()
    {
        using var temp = new TestPaths();
        var source = temp.Combine("workshop");
        var output = temp.Combine("output");
        // 不递归时只扫描源文件夹本身，因此把 PKG 直接放在源根目录。
        WriteWallpaperFolder(source, "根目录场景", "999000111", "preview.jpg");
        var weDir = Path.Combine(source, "111222333");
        WriteWallpaperFolder(weDir, "雨中的路", "111222333", "preview.jpg");
        WriteWallpaperFolder(Path.Combine(source, "group", "444555666"), "Nested", "444555666", "preview.jpg");
        var customCover = temp.Combine("my-cover.jpg");
        File.WriteAllBytes(customCover, [0xFF, 0xD8, 0xFF, 0xD9]);

        var scanner = new WallpaperScanner();
        var flat = scanner.Scan(new ScanOptions
        {
            SourceFolder = source,
            OutputRoot = output,
            Recursive = false,
        });
        Assert.Single(flat.Items);

        var pkgPath = Path.Combine(source, "scene.pkg");
        var withOverride = scanner.Scan(new ScanOptions
        {
            SourceFolder = source,
            OutputRoot = output,
            Recursive = false,
            CoverOverrides = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [pkgPath] = customCover,
            },
        });
        var item = Assert.Single(withOverride.Items);
        Assert.Equal("999000111", item.WorkshopId);
        Assert.Equal(customCover, item.CoverPath);
        Assert.Equal("手动匹配", item.CoverOrigin);
    }

    [Fact]
    public void Scan_UsesManifestFromOutputFolder_ToDetectExtractedAndStaleItems()
    {
        using var temp = new TestPaths();
        var source = temp.Combine("workshop");
        var output = temp.Combine("output");
        var weDir = Path.Combine(source, "111222333");
        WriteWallpaperFolder(weDir, "雨中的路", "111222333", "preview.jpg");

        var scanner = new WallpaperScanner();
        ScanOptions Options() => new() { SourceFolder = source, OutputRoot = output, Recursive = true };

        var first = Assert.Single(scanner.Scan(Options()).Items);
        Assert.Equal(ExtractionState.NotExtracted, first.State);

        var pkgInfo = new FileInfo(first.PkgPath);
        OutputManifestStore.Write(first.OutputDirectory, new OutputManifest
        {
            PkgPath = first.PkgPath,
            PkgSize = pkgInfo.Length,
            PkgLastWriteUtc = pkgInfo.LastWriteTimeUtc,
            Title = first.Title,
            WorkshopId = first.WorkshopId,
            OutputFolderName = first.OutputFolderName,
            ExtractedAtUtc = DateTime.UtcNow,
            ExitCode = 0,
            FileCount = 1,
            ImageCount = 1,
            MainImageRelativePath = "preview.jpg",
        });

        var extracted = Assert.Single(scanner.Scan(Options()).Items);
        Assert.Equal(ExtractionState.Succeeded, extracted.State);
        Assert.NotNull(extracted.Manifest);
        Assert.False(extracted.HasStaleOutput);

        // 源 PKG 发生变化后，旧产物应标记为过期，等待重新提取。
        File.WriteAllBytes(first.PkgPath, [.. File.ReadAllBytes(first.PkgPath), 7, 7, 7, 7]);
        File.SetLastWriteTimeUtc(first.PkgPath, DateTime.UtcNow.AddMinutes(5));
        var stale = Assert.Single(scanner.Scan(Options()).Items);
        Assert.True(stale.HasStaleOutput);
        Assert.NotEqual(ExtractionState.Succeeded, stale.State);
    }
}
