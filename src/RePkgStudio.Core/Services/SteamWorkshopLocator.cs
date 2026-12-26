using System.Text.RegularExpressions;
using Microsoft.Win32;
using RePkgStudio.Core.Models;

namespace RePkgStudio.Core.Services;

/// <summary>只读探测 Steam 库与 Wallpaper Engine 创意工坊目录（app 431960）。</summary>
public static partial class SteamWorkshopLocator
{
    public const string WallpaperEngineAppId = "431960";

    public static WallpaperEngineLocation Detect(Action<string>? onNote = null)
    {
        var notes = new List<string>();
        var steamRoots = new List<string>();
        var libraries = new List<string>();
        try
        {
            if (OperatingSystem.IsWindows())
            {
                AddSteamRoot(steamRoots, Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string);
                AddSteamRoot(steamRoots, Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath", null) as string);
                AddSteamRoot(steamRoots, Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam", "InstallPath", null) as string);
            }
        }
        catch (Exception ex)
        {
            notes.Add($"读取 Steam 注册表失败：{ex.Message}");
        }

        foreach (var root in steamRoots)
        {
            AddLibrary(libraries, root);
            var vdfPath = Path.Combine(root, "steamapps", "libraryfolders.vdf");
            if (File.Exists(vdfPath))
            {
                try
                {
                    foreach (var library in ParseLibraryPaths(File.ReadAllText(vdfPath)))
                    {
                        AddLibrary(libraries, library);
                    }
                }
                catch (Exception ex)
                {
                    notes.Add($"解析 libraryfolders.vdf 失败：{ex.Message}");
                }
            }
        }

        // 允许通过环境变量覆盖，便于测试和便携场景
        var extra = Environment.GetEnvironmentVariable("REPKGSTUDIO_WORKSHOP_DIR");
        if (!string.IsNullOrWhiteSpace(extra))
        {
            AddLibrary(libraries, extra);
        }

        string? wallpaperEngineDirectory = null;
        foreach (var library in libraries)
        {
            var weDirectory = Path.Combine(library, "steamapps", "common", "wallpaper_engine");
            if (Directory.Exists(weDirectory))
            {
                wallpaperEngineDirectory = weDirectory;
                break;
            }
        }

        WallpaperEngineLocation? best = null;
        foreach (var library in libraries)
        {
            var workshop = Path.Combine(library, "steamapps", "workshop", "content", WallpaperEngineAppId);
            if (!Directory.Exists(workshop))
            {
                continue;
            }

            var (projectCount, pkgCount) = CountWorkshopItems(workshop);
            var candidate = new WallpaperEngineLocation
            {
                WorkshopDirectory = workshop,
                ProjectCount = projectCount,
                PkgCount = pkgCount,
                WallpaperEngineDirectory = wallpaperEngineDirectory,
                SteamLibraries = libraries.ToList(),
            };
            if (best is null || candidate.PkgCount > best.PkgCount ||
                (candidate.PkgCount == best.PkgCount && candidate.ProjectCount > best.ProjectCount))
            {
                best = candidate;
            }
        }

        if (best is not null)
        {
            return best;
        }

        var result = new WallpaperEngineLocation
        {
            WorkshopDirectory = null,
            ProjectCount = 0,
            PkgCount = 0,
            WallpaperEngineDirectory = wallpaperEngineDirectory,
            SteamLibraries = libraries.ToList(),
            Note = notes.Count > 0
                ? string.Join("；", notes)
                : "未自动找到 Wallpaper Engine 创意工坊目录，请手动选择 431960 文件夹。",
        };
        onNote?.Invoke(result.Note!);
        return result;
    }

    internal static IReadOnlyList<string> ParseLibraryPaths(string text)
    {
        var results = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match match in LibraryPathRegex().Matches(text))
        {
            var path = match.Groups["value"].Value.Replace(@"\\", @"\").Trim();
            if (path.Length == 0)
            {
                continue;
            }

            try
            {
                path = Path.GetFullPath(path);
            }
            catch
            {
                continue;
            }

            if (seen.Add(path))
            {
                results.Add(path);
            }
        }

        return results;
    }

    private static void AddSteamRoot(List<string> roots, string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        try
        {
            var normalized = Path.GetFullPath(path.Replace('/', '\\'));
            if (!roots.Contains(normalized, StringComparer.OrdinalIgnoreCase))
            {
                roots.Add(normalized);
            }
        }
        catch
        {
            // 无效注册表路径忽略
        }
    }

    private static void AddLibrary(List<string> libraries, string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        try
        {
            var normalized = Path.GetFullPath(path);
            if (!libraries.Contains(normalized, StringComparer.OrdinalIgnoreCase))
            {
                libraries.Add(normalized);
            }
        }
        catch
        {
            // 忽略无效库路径
        }
    }

    private static (int ProjectCount, int PkgCount) CountWorkshopItems(string workshop)
    {
        var projects = 0;
        var pkgs = 0;
        try
        {
            foreach (var directory in Directory.EnumerateDirectories(workshop))
            {
                if (File.Exists(Path.Combine(directory, "project.json")))
                {
                    projects++;
                }

                try
                {
                    if (Directory.EnumerateFiles(directory, "*.pkg", SearchOption.TopDirectoryOnly).Any())
                    {
                        pkgs++;
                    }
                }
                catch
                {
                    // 忽略不可访问条目
                }
            }
        }
        catch
        {
            // 忽略不可访问目录
        }

        return (projects, pkgs);
    }

    [GeneratedRegex(@"""path""\s*""(?<value>(?:\\.|[^""\\])*)""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LibraryPathRegex();
}
