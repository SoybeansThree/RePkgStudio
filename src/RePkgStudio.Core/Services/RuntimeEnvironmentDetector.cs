using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace RePkgStudio.Core.Services;

/// <summary>本机检测到的一个兼容的 .NET 桌面运行时版本。</summary>
public sealed class InstalledDesktopRuntime
{
    public required Version Version { get; init; }
    public bool IsCurrent { get; init; }
    public bool IsMinimumSupported { get; init; }
    public string InstallPath { get; init; } = string.Empty;

    public string DisplayName => $".NET {Version.Major} Desktop Runtime (x64)";
    public string VersionText => Version.ToString(3);
    public string BadgeText => IsCurrent && IsMinimumSupported
        ? "当前使用 · 最低要求"
        : IsCurrent
            ? "当前使用"
            : IsMinimumSupported
                ? "最低要求"
                : "兼容";
    public string InstallPathText => string.IsNullOrEmpty(InstallPath) ? "由当前进程加载" : $"位置：{InstallPath}";
}

/// <summary>本程序依赖的桌面运行时要求，以及本机上符合要求的版本列表。</summary>
public sealed class RuntimeDependencyInfo
{
    public const string DesktopRuntimeName = "Microsoft.WindowsDesktop.App";

    public int MinimumMajor { get; init; }
    public required string MinimumDisplayName { get; init; }
    public required string RequirementText { get; init; }
    public required Version ActiveVersion { get; init; }
    public required string ActiveDisplayName { get; init; }
    public required string ActiveText { get; init; }
    public required string FrameworkDescription { get; init; }
    public required string Hint { get; init; }
    public IReadOnlyList<InstalledDesktopRuntime> Installed { get; init; } = [];
}

/// <summary>
/// 检测本程序依赖的 .NET 桌面运行时。软件自身不携带运行时，而是由 .NET 宿主直接复用本机已安装的
/// Microsoft.WindowsDesktop.App；这里读取共享运行时目录，列出所有兼容版本并标记当前进程实际使用的版本。
/// </summary>
public static class RuntimeEnvironmentDetector
{
    public const int MinimumDesktopMajor = 8;

    public static RuntimeDependencyInfo Detect() =>
        Detect(Environment.Version, RuntimeInformation.FrameworkDescription, GetDefaultSharedRoots());

    /// <summary>返回可能包含 Microsoft.WindowsDesktop.App 的 shared 目录（去重）。</summary>
    public static IReadOnlyList<string> GetDefaultSharedRoots()
    {
        var roots = new List<string>();

        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        if (!string.IsNullOrWhiteSpace(programFiles))
        {
            AddSharedRoot(roots, Path.Combine(programFiles, "dotnet"));
        }

        AddSharedRoot(roots, Environment.GetEnvironmentVariable("DOTNET_ROOT"));
        AddSharedRoot(roots, Environment.GetEnvironmentVariable("DOTNET_ROOT_X64"));

        try
        {
            if (Registry.GetValue(
                    @"HKEY_LOCAL_MACHINE\SOFTWARE\dotnet\Setup\InstalledVersions\x64",
                    "InstallLocation",
                    null) is string installLocation)
            {
                AddSharedRoot(roots, installLocation);
            }
        }
        catch
        {
            // 注册表不可用时仅依赖目录与环境变量
        }

        return roots.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>
    /// 可测试的重载：sharedRoots 指向包含 Microsoft.WindowsDesktop.App 子目录的 shared 目录。
    /// </summary>
    public static RuntimeDependencyInfo Detect(
        Version activeVersion,
        string frameworkDescription,
        IEnumerable<string> sharedRoots)
    {
        ArgumentNullException.ThrowIfNull(activeVersion);

        var active = new Version(activeVersion.Major, activeVersion.Minor, Math.Max(activeVersion.Build, 0));
        var activeKey = (active.Major, active.Minor, active.Build);
        var found = new Dictionary<(int Major, int Minor, int Build), (Version Version, string InstallPath)>();

        foreach (var sharedRoot in (sharedRoots ?? []).Where(r => !string.IsNullOrWhiteSpace(r)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var desktopDirectory = Path.Combine(sharedRoot, RuntimeDependencyInfo.DesktopRuntimeName);
            if (!Directory.Exists(desktopDirectory))
            {
                continue;
            }

            List<string> versionDirectories;
            try
            {
                versionDirectories = Directory.EnumerateDirectories(desktopDirectory, "*", new EnumerationOptions
                {
                    IgnoreInaccessible = true,
                    AttributesToSkip = FileAttributes.ReparsePoint,
                }).ToList();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var directory in versionDirectories)
            {
                var folderName = Path.GetFileName(directory);
                if (!Version.TryParse(folderName, out var version) || version.Major < MinimumDesktopMajor)
                {
                    continue;
                }

                var normalized = new Version(version.Major, version.Minor, Math.Max(version.Build, 0));
                var key = (normalized.Major, normalized.Minor, normalized.Build);
                found.TryAdd(key, (normalized, directory));
            }
        }

        // 当前进程实际加载的版本必然满足运行条件；即使不在常见安装目录里（例如通过 DOTNET_ROOT 启动），也应展示为当前使用项。
        found.TryAdd(activeKey, (active, string.Empty));

        var installed = found
            .OrderBy(entry => entry.Key.Major)
            .ThenBy(entry => entry.Key.Minor)
            .ThenBy(entry => entry.Key.Build)
            .Select(entry => new InstalledDesktopRuntime
            {
                Version = entry.Value.Version,
                InstallPath = entry.Value.InstallPath,
                IsCurrent = entry.Key == activeKey,
                IsMinimumSupported = entry.Key.Major == MinimumDesktopMajor,
            })
            .ToList();

        var minimumDisplayName = $".NET {MinimumDesktopMajor} Desktop Runtime (x64)";
        var activeDisplayName = $".NET {active.Major} Desktop Runtime (x64)";
        return new RuntimeDependencyInfo
        {
            MinimumMajor = MinimumDesktopMajor,
            MinimumDisplayName = minimumDisplayName,
            RequirementText = $"需要 {minimumDisplayName} 或更高版本。",
            ActiveVersion = active,
            ActiveDisplayName = activeDisplayName,
            ActiveText = $"当前使用 {activeDisplayName} · {active}",
            FrameworkDescription = string.IsNullOrWhiteSpace(frameworkDescription) ? $".NET {active}" : frameworkDescription,
            Hint = "程序不携带运行时，启动时由 .NET 宿主从本机已安装的桌面运行时中选择适用版本。",
            Installed = installed,
        };
    }

    private static void AddSharedRoot(List<string> roots, string? dotnetRoot)
    {
        if (string.IsNullOrWhiteSpace(dotnetRoot))
        {
            return;
        }

        try
        {
            var full = Path.GetFullPath(dotnetRoot.Trim().Trim('"'));
            var leaf = Path.GetFileName(full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            roots.Add(string.Equals(leaf, "shared", StringComparison.OrdinalIgnoreCase) ? full : Path.Combine(full, "shared"));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            // 非法路径忽略
        }
    }
}
