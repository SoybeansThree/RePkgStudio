using System.Security.Cryptography;
using System.Text;

namespace RePkgStudio.Core.Services;

public static class PathUtil
{
    private static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    public static string NormalizeFullPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return string.Empty;
        }

        try
        {
            var full = Path.GetFullPath(path.Trim());
            if (full.Length > 3)
            {
                full = full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            }

            return full;
        }
        catch
        {
            return path.Trim();
        }
    }

    public static string NormalizeKey(string? path) => NormalizeFullPath(path).ToLowerInvariant();

    /// <summary>candidate 是否就是 root 或位于 root 之下（不区分大小写）。</summary>
    public static bool IsWithinOrEqual(string candidate, string root)
    {
        var fullCandidate = NormalizeFullPath(candidate);
        var fullRoot = NormalizeFullPath(root);
        if (fullCandidate.Length == 0 || fullRoot.Length == 0)
        {
            return false;
        }

        if (string.Equals(fullCandidate, fullRoot, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var prefix = fullRoot.EndsWith(Path.DirectorySeparatorChar)
            ? fullRoot
            : fullRoot + Path.DirectorySeparatorChar;
        return fullCandidate.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>candidate 必须严格位于 root 之下，不能等于 root。</summary>
    public static bool IsStrictlyUnder(string candidate, string root)
    {
        var fullCandidate = NormalizeFullPath(candidate);
        var fullRoot = NormalizeFullPath(root);
        if (fullCandidate.Length == 0 || fullRoot.Length == 0 ||
            string.Equals(fullCandidate, fullRoot, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var prefix = fullRoot.EndsWith(Path.DirectorySeparatorChar)
            ? fullRoot
            : fullRoot + Path.DirectorySeparatorChar;
        return fullCandidate.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

    public static string SanitizeFileName(string? name, int maxLength = 90)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return "未命名";
        }

        var invalid = Path.GetInvalidFileNameChars();
        var builder = new StringBuilder(name.Length);
        foreach (var ch in name.Trim())
        {
            if (char.IsControl(ch) || Array.IndexOf(invalid, ch) >= 0)
            {
                builder.Append('_');
            }
            else
            {
                builder.Append(ch);
            }
        }

        var result = builder.ToString().Trim().TrimEnd('.');
        while (result.Contains("  ", StringComparison.Ordinal))
        {
            result = result.Replace("  ", " ", StringComparison.Ordinal);
        }

        if (result.Length == 0)
        {
            return "未命名";
        }

        var stem = result.Split('.')[0];
        if (ReservedNames.Contains(stem))
        {
            result = "_" + result;
        }

        if (result.Length > maxLength)
        {
            result = result[..maxLength].TrimEnd(' ', '.');
        }

        return result.Length == 0 ? "未命名" : result;
    }

    public static string HashShort(string text, int length = 8)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(text));
        var hex = Convert.ToHexString(hash).ToLowerInvariant();
        return hex[..Math.Clamp(length, 1, hex.Length)];
    }

    public static string CombineRelative(string relative) =>
        relative.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
}
