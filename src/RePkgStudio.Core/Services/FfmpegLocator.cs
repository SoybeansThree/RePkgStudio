namespace RePkgStudio.Core.Services;

/// <summary>在设置路径、程序目录、PATH 与常见位置查找 FFmpeg。FFmpeg 是可选依赖，仅用于视频贴图截取静态帧。</summary>
public static class FfmpegLocator
{
    public static string? Find(string? configuredPath = null)
    {
        foreach (var candidate in EnumerateCandidates(configuredPath))
        {
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    public static IReadOnlyList<string> EnumerateCandidates(string? configuredPath = null)
    {
        var results = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Add(string? candidate)
        {
            if (string.IsNullOrWhiteSpace(candidate))
            {
                return;
            }

            try
            {
                var full = Path.GetFullPath(candidate.Trim().Trim('"'));
                if (seen.Add(full))
                {
                    results.Add(full);
                }
            }
            catch
            {
                // 忽略非法路径
            }
        }

        Add(configuredPath);

        var baseDirectory = AppContext.BaseDirectory;
        Add(Path.Combine(baseDirectory, "ffmpeg.exe"));
        Add(Path.Combine(baseDirectory, "ffmpeg", "bin", "ffmpeg.exe"));
        Add(Path.Combine(baseDirectory, "tools", "ffmpeg", "bin", "ffmpeg.exe"));

        var pathVariable = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var directory in pathVariable.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            Add(Path.Combine(directory.Trim().Trim('"'), "ffmpeg.exe"));
        }

        Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WinGet", "Links", "ffmpeg.exe"));
        Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "chocolatey", "bin", "ffmpeg.exe"));
        return results;
    }
}
