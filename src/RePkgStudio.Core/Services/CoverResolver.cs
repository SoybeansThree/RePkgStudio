using RePkgStudio.Core.Models;

namespace RePkgStudio.Core.Services;

/// <summary>
/// 封面匹配规则：
/// 1. 手动指定的封面（持久化在 cover-overrides.json）；
/// 2. project.json 的 preview 字段；
/// 3. 与 project.json 同目录的 preview.*；
/// 4. 与 project.json 同目录的 cover.*。
/// </summary>
public static class CoverResolver
{
    private static readonly string[] ImageExtensions =
    [
        ".jpg", ".jpeg", ".png", ".gif", ".webp", ".bmp", ".tif", ".tiff",
    ];

    private static readonly string[] NamePrefixes = ["preview", "cover"];

    public static bool IsImageFile(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        var extension = System.IO.Path.GetExtension(path);
        return ImageExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase);
    }

    public static CoverResolution ResolveAuto(string directory, WallpaperProjectInfo? project)
    {
        if (!string.IsNullOrWhiteSpace(project?.Preview))
        {
            try
            {
                var preview = project.Preview.Trim();
                var candidate = Path.GetFullPath(Path.IsPathRooted(preview) ? preview : System.IO.Path.Combine(directory, preview));
                if (IsImageFile(candidate) && File.Exists(candidate))
                {
                    return new CoverResolution(candidate, $"自动匹配 · {preview}", isManual: false);
                }
            }
            catch
            {
                // project.json 中的 preview 路径无效时继续按文件名回退
            }
        }

        foreach (var prefix in NamePrefixes)
        {
            foreach (var extension in ImageExtensions)
            {
                var candidate = System.IO.Path.Combine(directory, prefix + extension);
                if (File.Exists(candidate))
                {
                    return new CoverResolution(candidate, $"自动匹配 · {prefix}{extension}", isManual: false);
                }
            }
        }

        return CoverResolution.None;
    }

    public static CoverResolution ApplyOverride(CoverResolution automatic, string? overridePath)
    {
        if (string.IsNullOrWhiteSpace(overridePath))
        {
            return automatic;
        }

        try
        {
            var full = System.IO.Path.GetFullPath(overridePath.Trim());
            if (IsImageFile(full) && File.Exists(full))
            {
                return new CoverResolution(full, "手动匹配", isManual: true);
            }
        }
        catch
        {
            // 忽略无效的手动封面
        }

        return automatic;
    }

    /// <summary>读取指定 PKG 的自动/手动封面，用于更换或恢复封面后的界面刷新。</summary>
    public static CoverResolution ResolveForPkg(string pkgPath, string? overridePath)
    {
        var directory = Path.GetDirectoryName(pkgPath) ?? string.Empty;
        var project = WallpaperProjectReader.Read(directory).Info;
        return ApplyOverride(ResolveAuto(directory, project), overridePath);
    }
}
