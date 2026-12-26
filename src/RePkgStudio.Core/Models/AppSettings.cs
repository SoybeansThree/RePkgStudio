namespace RePkgStudio.Core.Models;

public enum ThemePreference
{
    System,
    Light,
    Dark,
}

/// <summary>应用设置，以 JSON 保存在用户数据目录。</summary>
public sealed class AppSettings
{
    /// <summary>用户指定的 RePKG.exe 完整路径。</summary>
    public string RePkgPath { get; set; } = string.Empty;

    /// <summary>可选的 FFmpeg 路径；留空时自动在程序目录和 PATH 中查找，用于视频贴图取帧。</summary>
    public string FfmpegPath { get; set; } = string.Empty;

    /// <summary>当前扫描的源文件夹。</summary>
    public string SourceFolder { get; set; } = string.Empty;

    /// <summary>提取输出根目录。</summary>
    public string OutputRoot { get; set; } = string.Empty;

    public ThemePreference Theme { get; set; } = ThemePreference.System;

    /// <summary>扫描源文件夹时是否包含子文件夹。</summary>
    public bool RecursiveScan { get; set; } = true;

    /// <summary>选中壁纸后自动调用 RePKG 提取静态图。</summary>
    public bool AutoExtractOnSelect { get; set; } = true;

    /// <summary>视频贴图后处理时是否调用 FFmpeg 截取静帧；关闭后仍导出内嵌视频。</summary>
    public bool ExtractVideoStill { get; set; } = true;

    /// <summary>清除提取产物前是否弹出二次确认；关闭后点击「清除产物」会直接删除所选壁纸的产物目录。</summary>
    public bool ConfirmBeforeClearingOutput { get; set; } = true;

}
