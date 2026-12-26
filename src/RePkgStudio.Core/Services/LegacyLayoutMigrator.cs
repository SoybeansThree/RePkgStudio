using System.Security.Cryptography;

namespace RePkgStudio.Core.Services;

public sealed class LegacyMigrationResult
{
    public List<string> Notes { get; } = [];

    public List<string> Warnings { get; } = [];

    public bool HasWarnings => Warnings.Count > 0;

    public bool HasAnyMessage => Notes.Count > 0 || Warnings.Count > 0;
}

/// <summary>
/// 把上一版本放在 LocalAppData 的数据与“图片\RePKG Studio”的默认输出，
/// 一次性迁移到软件目录下的 data / output。迁移只做复制或移动：
/// 不覆盖新目录里已存在的同名项目，遇到冲突会保留旧文件并给出提示。
/// </summary>
public static class LegacyLayoutMigrator
{
    public static LegacyMigrationResult Migrate(
        AppPaths paths,
        string? legacyDataDirectory = null,
        string? legacyOutputRoot = null)
    {
        ArgumentNullException.ThrowIfNull(paths);
        var result = new LegacyMigrationResult();

        var oldData = legacyDataDirectory ?? AppPaths.LegacyDataDirectory;
        var oldOutput = legacyOutputRoot ?? AppPaths.LegacyDefaultOutputRoot;

        MigrateData(oldData, paths.DataDirectory, result);
        MigrateOutput(oldOutput, paths.DefaultOutputRoot, result);
        return result;
    }

    private static void MigrateData(string legacyDirectory, string newDirectory, LegacyMigrationResult result)
    {
        if (!Directory.Exists(legacyDirectory))
        {
            return;
        }

        var legacy = PathUtil.NormalizeFullPath(legacyDirectory);
        var target = PathUtil.NormalizeFullPath(newDirectory);
        if (string.IsNullOrEmpty(legacy) || string.IsNullOrEmpty(target) ||
            PathUtil.NormalizeKey(legacy) == PathUtil.NormalizeKey(target))
        {
            return;
        }

        if (PathUtil.IsWithinOrEqual(target, legacy) || PathUtil.IsWithinOrEqual(legacy, target))
        {
            result.Warnings.Add($"旧数据目录与新数据目录相互包含，未自动迁移：{legacy}");
            return;
        }

        try
        {
            Directory.CreateDirectory(target);
        }
        catch (Exception ex) when (IsFileSystemError(ex))
        {
            result.Warnings.Add($"无法创建数据目录，旧数据保留在原位置：{ex.Message}");
            return;
        }

        var copied = 0;
        var conflicts = 0;
        var failures = 0;

        IEnumerable<string> files;
        try
        {
            files = Directory.EnumerateFiles(legacy, "*", SearchOption.AllDirectories).ToList();
        }
        catch (Exception ex) when (IsFileSystemError(ex))
        {
            result.Warnings.Add($"读取旧数据目录失败，旧数据保留在原位置：{ex.Message}");
            return;
        }

        foreach (var source in files)
        {
            var relative = Path.GetRelativePath(legacy, source);
            var destination = Path.Combine(target, relative);
            try
            {
                if (File.Exists(destination))
                {
                    if (FilesEqual(source, destination))
                    {
                        TryDeleteFile(source);
                    }
                    else
                    {
                        conflicts++;
                    }

                    continue;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                File.Copy(source, destination, overwrite: false);

                // 复制成功后才删除旧文件。删除失败时保留旧文件，
                // 下次启动会识别为“内容相同”并再次尝试清理，不会丢失数据。
                if (File.Exists(destination))
                {
                    copied++;
                    TryDeleteFile(source);
                }
            }
            catch (Exception ex) when (IsFileSystemError(ex))
            {
                failures++;
                result.Warnings.Add($"迁移旧数据文件失败：{relative}（{ex.Message}）");
            }
        }

        DeleteEmptyDirectories(legacy);

        if (copied > 0)
        {
            result.Notes.Add($"已将旧版本设置与日志（{copied} 个文件）迁移到 {target}。");
        }

        if (conflicts > 0)
        {
            result.Warnings.Add($"旧数据目录中有 {conflicts} 个文件与现有文件不同，已保留在 {legacy}，请手动确认。");
        }
        else if (failures == 0 && Directory.Exists(legacy) && !Directory.EnumerateFileSystemEntries(legacy).Any())
        {
            TryDeleteDirectory(legacy);
        }
    }

    private static void MigrateOutput(string legacyDirectory, string newDirectory, LegacyMigrationResult result)
    {
        if (!Directory.Exists(legacyDirectory))
        {
            return;
        }

        var legacy = PathUtil.NormalizeFullPath(legacyDirectory);
        var target = PathUtil.NormalizeFullPath(newDirectory);
        if (string.IsNullOrEmpty(legacy) || string.IsNullOrEmpty(target) ||
            PathUtil.NormalizeKey(legacy) == PathUtil.NormalizeKey(target))
        {
            return;
        }

        if (PathUtil.IsWithinOrEqual(target, legacy) || PathUtil.IsWithinOrEqual(legacy, target))
        {
            result.Warnings.Add($"旧输出目录与新输出目录相互包含，未自动迁移：{legacy}");
            return;
        }

        try
        {
            Directory.CreateDirectory(target);
        }
        catch (Exception ex) when (IsFileSystemError(ex))
        {
            result.Warnings.Add($"无法创建输出目录，旧提取产物保留在原位置：{ex.Message}");
            return;
        }

        List<string> entries;
        try
        {
            entries = Directory.EnumerateFileSystemEntries(legacy).ToList();
        }
        catch (Exception ex) when (IsFileSystemError(ex))
        {
            result.Warnings.Add($"读取旧输出目录失败，旧提取产物保留在原位置：{ex.Message}");
            return;
        }

        var moved = 0;
        var conflicts = 0;
        foreach (var source in entries)
        {
            var name = Path.GetFileName(source);
            if (IsTemporaryExtractionDirectory(name))
            {
                continue;
            }

            var destination = Path.Combine(target, name);
            if (File.Exists(destination) || Directory.Exists(destination))
            {
                conflicts++;
                continue;
            }

            var isDirectory = Directory.Exists(source);
            try
            {
                // 先完整复制到新目录（跨盘移动时目录无法直接 Move）。
                if (isDirectory)
                {
                    CopyDirectory(source, destination);
                }
                else
                {
                    File.Copy(source, destination, overwrite: false);
                }
            }
            catch (Exception ex) when (IsFileSystemError(ex))
            {
                // 复制本身失败：只清理这次可能写了一半的新副本，旧位置保持原样。
                if (isDirectory)
                {
                    TryDeleteDirectory(destination);
                }
                else
                {
                    TryDeleteFile(destination);
                }

                result.Warnings.Add($"迁移旧提取产物失败：{name}（{ex.Message}）");
                continue;
            }

            // 新副本已经完整，才尝试清理旧位置。即使清理失败也不能删除新副本。
            moved++;
            try
            {
                if (isDirectory)
                {
                    Directory.Delete(source, recursive: true);
                }
                else
                {
                    File.Delete(source);
                }
            }
            catch (Exception ex) when (IsFileSystemError(ex))
            {
                result.Warnings.Add($"旧产物已复制到新目录，但清理旧位置失败：{name}（{ex.Message}）");
            }
        }

        if (moved > 0)
        {
            result.Notes.Add($"已将 {moved} 项旧提取产物迁移到 {target}。");
        }

        if (conflicts > 0)
        {
            result.Warnings.Add($"旧输出目录中有 {conflicts} 项与新目录同名，已保留在 {legacy}，请手动确认。");
        }

        var leftovers = Directory.Exists(legacy) ? Directory.EnumerateFileSystemEntries(legacy).ToList() : [];
        if (leftovers.Count > 0 && leftovers.All(path => IsTemporaryExtractionDirectory(Path.GetFileName(path))))
        {
            result.Warnings.Add($"旧输出目录中还留有未完成的临时提取目录，可确认后手动删除：{legacy}");
        }

        DeleteEmptyDirectories(legacy);
        if (Directory.Exists(legacy) && !Directory.EnumerateFileSystemEntries(legacy).Any())
        {
            TryDeleteDirectory(legacy);
        }
    }

    private static bool IsTemporaryExtractionDirectory(string name) =>
        name.Contains(".extracting-", StringComparison.OrdinalIgnoreCase) ||
        name.Contains(".previous-", StringComparison.OrdinalIgnoreCase);

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var directory in Directory.EnumerateDirectories(source, "*", SearchOption.AllDirectories))
        {
            Directory.CreateDirectory(Path.Combine(destination, Path.GetRelativePath(source, directory)));
        }

        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            File.Copy(file, Path.Combine(destination, Path.GetRelativePath(source, file)), overwrite: false);
        }
    }

    private static bool FilesEqual(string left, string right)
    {
        try
        {
            var leftInfo = new FileInfo(left);
            var rightInfo = new FileInfo(right);
            if (leftInfo.Length != rightInfo.Length)
            {
                return false;
            }

            var leftHash = SHA256.HashData(File.ReadAllBytes(left));
            var rightHash = SHA256.HashData(File.ReadAllBytes(right));
            return leftHash.AsSpan().SequenceEqual(rightHash);
        }
        catch (Exception ex) when (IsFileSystemError(ex))
        {
            return false;
        }
    }

    private static void DeleteEmptyDirectories(string root)
    {
        try
        {
            var directories = Directory.EnumerateDirectories(root, "*", SearchOption.AllDirectories)
                .OrderByDescending(path => path.Length)
                .ToList();
            foreach (var directory in directories)
            {
                if (!Directory.EnumerateFileSystemEntries(directory).Any())
                {
                    TryDeleteDirectory(directory);
                }
            }
        }
        catch (Exception ex) when (IsFileSystemError(ex))
        {
            // 清理空目录失败不影响迁移结果
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception ex) when (IsFileSystemError(ex))
        {
            // 旧文件清理失败时保留，不抛出
        }
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch (Exception ex) when (IsFileSystemError(ex))
        {
            // 清理失败不影响已完成的迁移
        }
    }

    private static bool IsFileSystemError(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException;
}
