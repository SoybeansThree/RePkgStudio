namespace RePkgStudio.Core.Services;

public sealed record OutputClearResult(bool Success, bool Deleted, string? ErrorMessage = null)
{
    public static OutputClearResult Ok(bool deleted) => new(true, deleted);

    public static OutputClearResult Fail(string message) => new(false, false, message);
}

/// <summary>只删除指定壁纸自己的输出目录；根目录、根目录外的路径以及符号链接一律拒绝。</summary>
public static class OutputCleaner
{
    public static OutputClearResult Clear(string outputRoot, string outputDirectory)
    {
        var root = PathUtil.NormalizeFullPath(outputRoot);
        var directory = PathUtil.NormalizeFullPath(outputDirectory);
        if (root.Length == 0 || directory.Length == 0)
        {
            return OutputClearResult.Fail("输出根目录或壁纸输出目录为空，无法清除。");
        }

        if (!PathUtil.IsStrictlyUnder(directory, root))
        {
            return OutputClearResult.Fail("输出目录必须位于输出根目录之内，已拒绝清除。");
        }

        if (!Directory.Exists(directory))
        {
            return OutputClearResult.Ok(deleted: false);
        }

        try
        {
            if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0)
            {
                return OutputClearResult.Fail("该输出目录是符号链接或目录联接，已拒绝清除。");
            }

            DeleteDirectoryWithRetry(directory);
            return Directory.Exists(directory)
                ? OutputClearResult.Fail("清除后输出目录仍然存在，可能被其他程序占用，请关闭占用后重试。")
                : OutputClearResult.Ok(deleted: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return OutputClearResult.Fail($"无法删除输出目录：{ex.Message}");
        }
    }

    private static void DeleteDirectoryWithRetry(string directory)
    {
        const int maxAttempts = 5;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                Directory.Delete(directory, recursive: true);
                return;
            }
            catch (Exception ex) when (attempt < maxAttempts && ex is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(100 * attempt);
            }
        }
    }
}
