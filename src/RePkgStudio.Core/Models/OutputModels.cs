using System.Text.Json.Serialization;

namespace RePkgStudio.Core.Models;

public enum OutputCategory
{
    Images,
    Scene,
    Materials,
    Models,
    Shaders,
    Particles,
    Video,
    RawTextures,
    Other,
}

public enum NoticeSeverity
{
    Informational,
    Success,
    Warning,
    Error,
}

public sealed record OutputCategoryMeta(OutputCategory Category, string DisplayName, string Description);

/// <summary>输出分类的显示顺序、名称和说明。</summary>
public static class OutputCategories
{
    public static readonly IReadOnlyList<OutputCategoryMeta> All =
    [
        new(OutputCategory.Images, "图片贴图", "由 TEX 自动转换出的静态图像，可直接作为壁纸或素材使用。"),
        new(OutputCategory.Scene, "场景配置", "scene.json、project.json 等根目录下的场景描述文件。"),
        new(OutputCategory.Materials, "材质", "materials 目录下的材质定义、参数与贴图元数据。"),
        new(OutputCategory.Models, "模型", "models 目录下的模型定义。"),
        new(OutputCategory.Shaders, "着色器", "shaders 目录下的顶点、片元等着色器源码。"),
        new(OutputCategory.Particles, "粒子与特效", "particles、effects 目录下的粒子预设和特效配置。"),
        new(OutputCategory.Video, "视频", "从视频贴图中提取出的视频文件，RePKG 未将其转换为静态图时由本程序补充导出。"),
        new(OutputCategory.RawTextures, "原始 TEX", "未转换的 RePKG 原始纹理数据与元数据。"),
        new(OutputCategory.Other, "其他", "其余未归入上述分类的文件。"),
    ];

    public static OutputCategoryMeta Get(OutputCategory category) =>
        All.FirstOrDefault(m => m.Category == category) ?? All[^1];
}

public sealed class OutputFile
{
    public required string FullPath { get; init; }
    /// <summary>相对输出目录的路径，统一使用正斜杠，便于显示。</summary>
    public required string RelativePath { get; init; }
    public required string Name { get; init; }
    public required string ExtensionLabel { get; init; }
    public required long Size { get; init; }
    public required DateTime ModifiedUtc { get; init; }
    public required OutputCategory Category { get; init; }
    public int PixelWidth { get; init; }
    public int PixelHeight { get; init; }
    public bool IsMainImage { get; set; }

    public bool HasDimensions => PixelWidth > 0 && PixelHeight > 0;

    public string DirectoryLabel
    {
        get
        {
            var slash = RelativePath.LastIndexOf('/');
            return slash > 0 ? RelativePath[..slash] : string.Empty;
        }
    }
}

/// <summary>写在输出目录内的隐藏清单，用于判断是否已成功提取以及输出是否过期。</summary>
public sealed class OutputManifest
{
    public const string FileName = ".repkgstudio.json";

    public int SchemaVersion { get; set; } = 1;
    public string PkgPath { get; set; } = string.Empty;
    public long PkgSize { get; set; }
    public DateTime PkgLastWriteUtc { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? WorkshopId { get; set; }
    public string OutputFolderName { get; set; } = string.Empty;
    public DateTime ExtractedAtUtc { get; set; }
    public long DurationMs { get; set; }
    public int ExitCode { get; set; }
    public string? RePkgVersion { get; set; }
    public int ImageCount { get; set; }
    public int FileCount { get; set; }
    public string? MainImageRelativePath { get; set; }
    /// <summary>视频贴图后处理产生的提示，便于重新打开输出目录时排查。</summary>
    public List<string> Warnings { get; set; } = [];

    [JsonIgnore]
    public TimeSpan Duration => TimeSpan.FromMilliseconds(DurationMs);

    public bool MatchesSource(long pkgSize, DateTime pkgLastWriteUtc) =>
        PkgSize == pkgSize && PkgLastWriteUtc.Ticks == pkgLastWriteUtc.Ticks;
}
