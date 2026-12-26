using System.Globalization;
using RePkgStudio.Core.Models;

namespace RePkgStudio.Core.Services;

public static class DisplayFormat
{
    public static string Bytes(long bytes)
    {
        if (bytes < 0)
        {
            return "0 B";
        }

        if (bytes < 1024)
        {
            return $"{bytes} B";
        }

        double value = bytes / 1024d;
        if (value < 1024)
        {
            return string.Format(CultureInfo.InvariantCulture, "{0:0.#} KB", value);
        }

        value /= 1024d;
        if (value < 1024)
        {
            return string.Format(CultureInfo.InvariantCulture, "{0:0.##} MB", value);
        }

        value /= 1024d;
        return string.Format(CultureInfo.InvariantCulture, "{0:0.##} GB", value);
    }

    public static string Duration(TimeSpan duration)
    {
        if (duration.TotalMinutes < 1)
        {
            return string.Format(CultureInfo.InvariantCulture, "{0:0.#} 秒", Math.Max(0, duration.TotalSeconds));
        }

        return $"{(int)duration.TotalMinutes} 分 {duration.Seconds:00} 秒";
    }

    public static string LocalTime(DateTime utc) => utc.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

    public static string TypeLabel(string? projectType, bool isWallpaperEngine)
    {
        if (!isWallpaperEngine)
        {
            return "独立 PKG";
        }

        var type = projectType?.Trim().ToLowerInvariant();
        return type switch
        {
            "scene" => "场景",
            "video" => "视频",
            "web" => "网页",
            "preset" => "预设",
            "application" => "应用",
            null or "" => "壁纸引擎",
            _ => projectType!.Trim(),
        };
    }

    public static string StateLabel(ExtractionState state, bool hasStaleOutput) => state switch
    {
        ExtractionState.Extracting => "提取中…",
        ExtractionState.Succeeded => hasStaleOutput ? "待更新" : "已提取",
        ExtractionState.Failed => "提取失败",
        ExtractionState.Canceled => "已取消",
        _ => hasStaleOutput ? "待更新" : "未提取",
    };

    public static string Dimensions(int width, int height) =>
        width > 0 && height > 0 ? $"{width} × {height}" : string.Empty;
}
