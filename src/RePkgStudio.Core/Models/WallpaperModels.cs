namespace RePkgStudio.Core.Models;

public enum ExtractionState
{
    NotExtracted,
    Extracting,
    Succeeded,
    Failed,
    Canceled,
}

/// <summary>壁纸引擎项目目录下的 project.json 摘要（只读取顶层常用字段）。</summary>
public sealed class WallpaperProjectInfo
{
    public string? Title { get; init; }

    public string? Type { get; init; }

    public string? File { get; init; }

    public string? Preview { get; init; }

    public string? WorkshopId { get; init; }

    /// <summary>是否具备壁纸引擎项目的基本特征。</summary>
    public bool IsWallpaperEngine =>
        !string.IsNullOrWhiteSpace(Type) ||
        !string.IsNullOrWhiteSpace(File) ||
        !string.IsNullOrWhiteSpace(Preview) ||
        !string.IsNullOrWhiteSpace(WorkshopId);
}

public sealed class CoverResolution
{
    public static readonly CoverResolution None = new(null, "未找到封面", false);

    public CoverResolution(string? path, string origin, bool isManual)
    {
        Path = path;
        Origin = origin;
        IsManual = isManual;
    }

    public string? Path { get; }

    /// <summary>面向界面的封面来源说明，例如“自动匹配 · preview.jpg”。</summary>
    public string Origin { get; }

    public bool IsManual { get; }
}

/// <summary>一个可提取的 PKG 及其壁纸引擎元数据。</summary>
public sealed class WallpaperItem
{
    public required string Id { get; init; }
    public required string PkgPath { get; init; }
    public required string SourceDirectory { get; init; }
    public required string Title { get; init; }
    public required string PkgFileName { get; init; }
    public required string PkgBaseName { get; init; }
    public required string OutputFolderName { get; init; }
    public required string OutputDirectory { get; init; }
    public string? WorkshopId { get; init; }
    public bool IsWallpaperEngine { get; init; }
    public string? ProjectType { get; init; }
    public required string TypeLabel { get; init; }
    public string? CoverPath { get; init; }
    public required string CoverOrigin { get; init; }
    public string? ProjectJsonPath { get; init; }
    public long PkgSize { get; init; }
    public DateTime PkgLastWriteUtc { get; init; }
    public OutputManifest? Manifest { get; init; }
    public ExtractionState State { get; init; }
    public bool HasStaleOutput { get; init; }

    public bool IsExtracted => State == ExtractionState.Succeeded;

    /// <summary>是否需要（重新）运行 RePKG。</summary>
    public bool NeedsExtraction => State != ExtractionState.Succeeded || HasStaleOutput;

    public string FolderHint =>
        !string.IsNullOrWhiteSpace(WorkshopId) ? $"工坊 {WorkshopId}" : SourceDirectory;

    public string SearchIndex { get; init; } = string.Empty;
}

public sealed class ScanOptions
{
    public required string SourceFolder { get; init; }
    public required string OutputRoot { get; init; }
    public bool Recursive { get; init; } = true;
    public IReadOnlyDictionary<string, string>? CoverOverrides { get; init; }
}

public sealed class ScanResult
{
    public required string SourceFolder { get; init; }
    public required IReadOnlyList<WallpaperItem> Items { get; init; }
    public required IReadOnlyList<string> Warnings { get; init; }

    public int WallpaperEngineCount => Items.Count(i => i.IsWallpaperEngine);
}
