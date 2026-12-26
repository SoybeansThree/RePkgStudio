using System.Text.Json;
using RePkgStudio.Core.Models;

namespace RePkgStudio.Core.Services;

public sealed class ProjectReadResult
{
    public static readonly ProjectReadResult Missing = new(null, null);

    public ProjectReadResult(WallpaperProjectInfo? info, string? warning)
    {
        Info = info;
        Warning = warning;
    }

    public WallpaperProjectInfo? Info { get; }
    public string? Warning { get; }
}

/// <summary>只解析 project.json 的顶层常用字段，避免大文件拖慢扫描。</summary>
public static class WallpaperProjectReader
{
    private const long MaxProjectJsonBytes = 32L * 1024 * 1024;

    public static ProjectReadResult Read(string directory)
    {
        var path = Path.Combine(directory, "project.json");
        if (!File.Exists(path))
        {
            return ProjectReadResult.Missing;
        }

        try
        {
            byte[] bytes;
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                if (stream.Length > MaxProjectJsonBytes)
                {
                    return new ProjectReadResult(null, $"project.json 文件过大，已跳过：{path}");
                }

                using var buffer = new MemoryStream();
                stream.CopyTo(buffer);
                bytes = buffer.ToArray();
            }

            using var document = JsonDocument.Parse(bytes, new JsonDocumentOptions
            {
                AllowTrailingCommas = true,
                CommentHandling = JsonCommentHandling.Skip,
            });

            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return new ProjectReadResult(null, $"project.json 根节点不是对象，已忽略：{directory}");
            }

            var root = document.RootElement;
            var info = new WallpaperProjectInfo
            {
                Title = ReadString(root, "title"),
                Type = ReadString(root, "type"),
                File = ReadString(root, "file"),
                Preview = ReadString(root, "preview"),
                WorkshopId = ReadScalar(root, "workshopid"),
            };
            return new ProjectReadResult(info, null);
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return new ProjectReadResult(null, $"project.json 解析失败：{directory}（{ex.Message}）");
        }
    }

    private static string? ReadString(JsonElement root, string name)
    {
        var value = ReadProperty(root, name);
        if (value is not { ValueKind: JsonValueKind.String })
        {
            return null;
        }

        var text = value.Value.GetString();
        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }

    private static string? ReadScalar(JsonElement root, string name)
    {
        var value = ReadProperty(root, name);
        if (value is null)
        {
            return null;
        }

        return value.Value.ValueKind switch
        {
            JsonValueKind.String => string.IsNullOrWhiteSpace(value.Value.GetString()) ? null : value.Value.GetString()!.Trim(),
            JsonValueKind.Number => value.Value.GetRawText(),
            _ => null,
        };
    }

    private static JsonElement? ReadProperty(JsonElement root, string name)
    {
        foreach (var property in root.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return property.Value;
            }
        }

        return null;
    }
}
