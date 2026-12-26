namespace RePkgStudio.Core.Models;

public sealed record RePkgValidationResult(bool IsValid, string FilePath, string? Version, string Message);

public sealed class ExtractionProgress
{
    public required string Status { get; init; }
    public string? Detail { get; init; }
    public bool IsTerminal { get; init; }
    public int Entries { get; init; }
}

public sealed class ExtractionRequest
{
    public required string RePkgPath { get; init; }
    public string? RePkgVersion { get; init; }
    public required string PkgPath { get; init; }
    public required string OutputRoot { get; init; }
    public required string OutputDirectory { get; init; }
    public required string Title { get; init; }
    public string? WorkshopId { get; init; }
    public string? OutputFolderName { get; init; }
    /// <summary>可选的 FFmpeg 路径；为空时自动探测。</summary>
    public string? FfmpegPath { get; init; }
    /// <summary>是否为视频贴图截取静帧；关闭后仍会导出内嵌视频文件。</summary>
    public bool ExtractVideoStill { get; init; } = true;
}

public sealed class ExtractionResult
{
    public bool Success { get; init; }
    public bool Canceled { get; init; }
    public int ExitCode { get; init; }
    public string ErrorMessage { get; init; } = string.Empty;
    public string Log { get; init; } = string.Empty;
    public TimeSpan Duration { get; init; }
    public string OutputDirectory { get; init; } = string.Empty;
    public OutputManifest? Manifest { get; init; }
    public IReadOnlyList<OutputFile> Files { get; init; } = [];
    /// <summary>提取成功但需要让用户知晓的提示（例如视频贴图缺少 FFmpeg）。</summary>
    public IReadOnlyList<string> Warnings { get; init; } = [];
}

public sealed class WallpaperEngineLocation
{
    public string? WorkshopDirectory { get; init; }
    public int ProjectCount { get; init; }
    public int PkgCount { get; init; }
    public string? WallpaperEngineDirectory { get; init; }
    public IReadOnlyList<string> SteamLibraries { get; init; } = [];
    public string? Note { get; init; }
}
