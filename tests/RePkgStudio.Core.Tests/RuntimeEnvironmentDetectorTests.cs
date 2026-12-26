using RePkgStudio.Core.Services;
using Xunit;

namespace RePkgStudio.Core.Tests;

public class RuntimeEnvironmentDetectorTests
{
    private const string DesktopFolder = "Microsoft.WindowsDesktop.App";

    [Fact]
    public void Detect_ListsInstalledCompatibleDesktopRuntimes_AndMarksCurrentAndMinimum()
    {
        using var temp = new TestPaths("RePkgStudio.RuntimeDetectorTests");
        var rootA = temp.Combine("rootA", "shared");
        var rootB = temp.Combine("rootB", "shared");
        foreach (var version in new[] { "5.0.0", "6.0.36", "8.0.33", "9.0.22", "10.0.14" })
        {
            Directory.CreateDirectory(Path.Combine(rootA, DesktopFolder, version));
        }

        Directory.CreateDirectory(Path.Combine(rootB, DesktopFolder, "8.0.33"));
        Directory.CreateDirectory(Path.Combine(rootB, DesktopFolder, "not-a-version"));

        var info = RuntimeEnvironmentDetector.Detect(new Version(10, 0, 14), ".NET 10.0.14", [rootA, rootB]);

        Assert.Equal(8, info.MinimumMajor);
        Assert.Contains(".NET 8 Desktop Runtime (x64)", info.RequirementText);
        Assert.Equal(new[] { 8, 9, 10 }, info.Installed.Select(runtime => runtime.Version.Major));
        Assert.Equal(new[] { "8.0.33", "9.0.22", "10.0.14" }, info.Installed.Select(runtime => runtime.VersionText));
        Assert.DoesNotContain(info.Installed, runtime => runtime.Version.Major < 8);

        var minimum = info.Installed[0];
        Assert.True(minimum.IsMinimumSupported);
        Assert.False(minimum.IsCurrent);
        Assert.Equal("最低要求", minimum.BadgeText);

        var current = info.Installed[2];
        Assert.True(current.IsCurrent);
        Assert.False(current.IsMinimumSupported);
        Assert.Equal("当前使用", current.BadgeText);
        Assert.Equal(Path.Combine(rootA, DesktopFolder, "10.0.14"), current.InstallPath);
        Assert.Contains(".NET 10 Desktop Runtime (x64)", info.ActiveText);
        Assert.Contains("10.0.14", info.ActiveText);
    }

    [Fact]
    public void Detect_WhenCurrentRuntimeNotInSharedRoots_StillIncludesSyntheticCurrentEntry()
    {
        using var temp = new TestPaths("RePkgStudio.RuntimeDetectorTests");
        var shared = temp.Combine("shared");
        Directory.CreateDirectory(Path.Combine(shared, DesktopFolder, "8.0.33"));

        var info = RuntimeEnvironmentDetector.Detect(new Version(10, 0, 14), string.Empty, [shared]);

        Assert.Equal(2, info.Installed.Count);
        var current = Assert.Single(info.Installed, runtime => runtime.IsCurrent);
        Assert.Equal("10.0.14", current.VersionText);
        Assert.Equal("由当前进程加载", current.InstallPathText);
        Assert.Equal(".NET 10.0.14", info.FrameworkDescription);
    }

    [Fact]
    public void Detect_WhenMinimumVersionIsAlsoCurrent_ShowsCombinedBadge()
    {
        using var temp = new TestPaths("RePkgStudio.RuntimeDetectorTests");
        var shared = temp.Combine("shared");
        Directory.CreateDirectory(Path.Combine(shared, DesktopFolder, "8.0.33"));

        var info = RuntimeEnvironmentDetector.Detect(new Version(8, 0, 33), ".NET 8.0.33", [shared]);

        var current = Assert.Single(info.Installed);
        Assert.True(current.IsCurrent);
        Assert.True(current.IsMinimumSupported);
        Assert.Equal("当前使用 · 最低要求", current.BadgeText);
    }
}
