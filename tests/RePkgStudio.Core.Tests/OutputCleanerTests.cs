using RePkgStudio.Core.Models;
using RePkgStudio.Core.Services;
using Xunit;

namespace RePkgStudio.Core.Tests;

public class OutputCleanerTests
{
    [Fact]
    public void Clear_RejectsDirectoryOutsideOutputRoot()
    {
        using var temp = new TestPaths();
        var root = temp.Combine("output");
        var outside = temp.Combine("elsewhere", "Out");
        Directory.CreateDirectory(root);
        Directory.CreateDirectory(outside);
        var sentinel = Path.Combine(outside, "keep.txt");
        File.WriteAllText(sentinel, "keep");

        var result = OutputCleaner.Clear(root, outside);

        Assert.False(result.Success);
        Assert.False(result.Deleted);
        Assert.Contains("输出根目录之内", result.ErrorMessage);
        Assert.True(File.Exists(sentinel));
    }

    [Fact]
    public void Clear_RejectsOutputRootItself()
    {
        using var temp = new TestPaths();
        var root = temp.Combine("output");
        Directory.CreateDirectory(root);
        var sentinel = Path.Combine(root, "keep.txt");
        File.WriteAllText(sentinel, "keep");

        var result = OutputCleaner.Clear(root, root);

        Assert.False(result.Success);
        Assert.Contains("输出根目录之内", result.ErrorMessage);
        Assert.True(File.Exists(sentinel));
    }

    [Fact]
    public void Clear_DeletesOnlySelectedWallpaperFolder()
    {
        using var temp = new TestPaths();
        var root = temp.Combine("output");
        var selected = Path.Combine(root, "RainyRoad [1283197874]");
        var other = Path.Combine(root, "RainyRoad [9999999999]");
        Directory.CreateDirectory(Path.Combine(selected, "materials"));
        Directory.CreateDirectory(other);
        File.WriteAllText(Path.Combine(selected, "scene.json"), "{}");
        File.WriteAllText(Path.Combine(selected, "materials", "main.png"), "png");
        File.WriteAllText(Path.Combine(selected, OutputManifest.FileName), "{}");
        var otherFile = Path.Combine(other, "keep.txt");
        File.WriteAllText(otherFile, "keep");
        var rootFile = Path.Combine(root, "root.txt");
        File.WriteAllText(rootFile, "keep");

        var result = OutputCleaner.Clear(root, selected);

        Assert.True(result.Success, result.ErrorMessage);
        Assert.True(result.Deleted);
        Assert.False(Directory.Exists(selected));
        Assert.True(File.Exists(otherFile));
        Assert.True(File.Exists(rootFile));
    }

    [Fact]
    public void Clear_MissingDirectoryIsSuccessfulNoOp()
    {
        using var temp = new TestPaths();
        var root = temp.Combine("output");
        Directory.CreateDirectory(root);

        var result = OutputCleaner.Clear(root, Path.Combine(root, "NotExtracted"));

        Assert.True(result.Success);
        Assert.False(result.Deleted);
    }

    [Fact]
    public void Clear_RejectsEmptyPaths()
    {
        using var temp = new TestPaths();

        var result = OutputCleaner.Clear(temp.Combine("output"), "  ");

        Assert.False(result.Success);
        Assert.Contains("为空", result.ErrorMessage);
    }
}
