using System.Buffers.Binary;
using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using RePkgStudio.Core.Models;

namespace RePkgStudio.Core.Services;

/// <summary>一条 TEXB0004 视频贴图的定位信息：视频从 PayloadOffset 开始，长度为 PayloadLength。</summary>
public sealed record EmbeddedVideoInfo(string TexPath, string Brand, string Extension, long PayloadOffset, long PayloadLength);

public sealed class VideoProcessingSummary
{
    public int VideoCount { get; init; }
    public int StillCount { get; init; }
    public bool FfmpegAvailable { get; init; }
    public bool StillExtractionEnabled { get; init; } = true;
    /// <summary>给用户看的简短提示（仅包含需要关注的问题）。</summary>
    public IReadOnlyList<string> Notes { get; init; } = [];
    /// <summary>写入提取日志的详细说明。</summary>
    public string LogLine { get; init; } = string.Empty;
}

/// <summary>
/// 视频贴图后处理：RePKG 0.4.0 只会直通部分 MP4 品牌（isom/msnv/mp42），遇到 QuickTime（qt）等品牌会报
/// “Expected mp4 magic header”，仅留下原始 .tex。这里从 TEXB0004 纹理中解析出内嵌的 MP4/MOV 并另存，
/// 再在找到 FFmpeg 时截取一帧保存为 *_still.jpg，供界面按“图片贴图/视频”分类展示。
/// </summary>
public static class VideoTextureProcessor
{
    private const int MaxHeaderBytes = 8192;
    private static readonly string[] ExistingVideoExtensions = [".mp4", ".mov", ".m4v", ".webm", ".mkv"];
    private static readonly string[] ExistingStillExtensions = [".png", ".jpg", ".jpeg", ".webp", ".bmp"];

    /// <summary>读取 TEX 头部并定位内嵌视频。只读取前 8KB，不加载整个纹理。</summary>
    public static bool TryReadVideoInfo(string texPath, out EmbeddedVideoInfo? info)
    {
        info = null;
        try
        {
            if (!File.Exists(texPath))
            {
                return false;
            }

            using var stream = new FileStream(texPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (stream.Length < 64)
            {
                return false;
            }

            var header = new byte[(int)Math.Min(stream.Length, MaxHeaderBytes)];
            var read = 0;
            while (read < header.Length)
            {
                var count = stream.Read(header, read, header.Length - read);
                if (count <= 0)
                {
                    break;
                }

                read += count;
            }

            if (read < 64 ||
                !header.AsSpan(0, 8).SequenceEqual("TEXV0005"u8) ||
                !header.AsSpan(9, 8).SequenceEqual("TEXI0001"u8))
            {
                return false;
            }

            // TEXB0004 中视频数据前依次是 4 字节长度、4 字节 MP4 盒长度，然后是 "ftyp" 与 4 字节品牌。
            for (var i = 0x2E; i <= read - 12; i++)
            {
                if (header[i] != (byte)'f' || header[i + 1] != (byte)'t' ||
                    header[i + 2] != (byte)'y' || header[i + 3] != (byte)'p')
                {
                    continue;
                }

                // TEXB0004 的负载体长度是小端，内嵌 ISO BMFF 盒（size + "ftyp"）按 MP4 规范是大端。
                var payloadLength = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(i - 8, 4));
                var boxSize = BinaryPrimitives.ReadUInt32BigEndian(header.AsSpan(i - 4, 4));
                var payloadOffset = (long)i - 4;
                if (payloadLength < 12 || boxSize < 8 || boxSize > payloadLength ||
                    payloadOffset + payloadLength > stream.Length)
                {
                    continue;
                }

                var brand = Encoding.ASCII.GetString(header, i + 4, 4);
                var extension = brand.Trim().Equals("qt", StringComparison.OrdinalIgnoreCase) ? ".mov" : ".mp4";
                info = new EmbeddedVideoInfo(Path.GetFullPath(texPath), brand, extension, payloadOffset, payloadLength);
                return true;
            }

            return false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// 把 TEX 内嵌的视频复制到同目录同名文件（.mov/.mp4）。RePKG 已经生成同名视频时直接复用，不重复写。
    /// </summary>
    public static bool TryExtractEmbeddedVideo(string texPath, out string? videoPath)
    {
        videoPath = null;
        if (!TryReadVideoInfo(texPath, out var info) || info is null)
        {
            return false;
        }

        var directory = Path.GetDirectoryName(info.TexPath)!;
        var baseName = Path.GetFileNameWithoutExtension(info.TexPath);
        foreach (var extension in ExistingVideoExtensions)
        {
            var existing = Path.Combine(directory, baseName + extension);
            if (File.Exists(existing))
            {
                videoPath = existing;
                return true;
            }
        }

        var target = Path.Combine(directory, baseName + info.Extension);
        var temporary = target + ".part";
        try
        {
            using (var source = new FileStream(info.TexPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var destination = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                source.Seek(info.PayloadOffset, SeekOrigin.Begin);
                CopyExactly(source, destination, info.PayloadLength);
            }

            File.Move(temporary, target, overwrite: true);
            videoPath = target;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            TryDelete(temporary);
            return false;
        }
    }

    /// <summary>
    /// 查找视频文件对应的静态图：优先本程序生成的 &lt;名称&gt;_still.jpg，其次 RePKG 生成的同名图片。
    /// 找不到时返回 null。
    /// </summary>
    public static string? FindPoster(string videoPath)
    {
        try
        {
            var directory = Path.GetDirectoryName(videoPath);
            var baseName = Path.GetFileNameWithoutExtension(videoPath);
            if (string.IsNullOrEmpty(directory) || string.IsNullOrEmpty(baseName))
            {
                return null;
            }

            var generated = Path.Combine(directory, baseName + "_still.jpg");
            if (File.Exists(generated))
            {
                return generated;
            }

            foreach (var extension in ExistingStillExtensions)
            {
                var candidate = Path.Combine(directory, baseName + extension);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            // 路径非法时视为没有静态图
        }

        return null;
    }

    /// <summary>
    /// 扫描输出目录中的所有 .tex，导出其中的视频贴图；开启静帧截取且找到 FFmpeg 时，再为每个视频截取一张静态图。
    /// 关闭静帧截取后只导出视频文件，不会启动 FFmpeg，也不会产生缺少 FFmpeg 的提示。单个文件失败不会中断整体流程，只会在 Notes 中给出提示。
    /// </summary>
    public static async Task<VideoProcessingSummary> ProcessAsync(
        string outputDirectory,
        string? configuredFfmpegPath,
        bool extractStill = true,
        Action<ExtractionProgress>? onProgress = null,
        CancellationToken cancellationToken = default)
    {
        if (!Directory.Exists(outputDirectory))
        {
            return new VideoProcessingSummary();
        }

        var texFiles = Directory.EnumerateFiles(outputDirectory, "*.tex", new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.ReparsePoint,
        }).OrderBy(path => path, StringComparer.OrdinalIgnoreCase).ToList();

        var videos = new List<EmbeddedVideoInfo>();
        foreach (var texFile in texFiles)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (TryReadVideoInfo(texFile, out var info) && info is not null)
            {
                videos.Add(info);
            }
        }

        if (videos.Count == 0)
        {
            return new VideoProcessingSummary();
        }

        var ffmpegPath = extractStill ? FfmpegLocator.Find(configuredFfmpegPath) : null;
        var exported = 0;
        var stills = 0;
        var exportFailures = 0;
        var stillFailures = 0;
        var missingStill = 0;
        var notes = new List<string>();
        var log = new StringBuilder();
        log.AppendLine($"[RePKG Studio] 视频贴图后处理：检测到 {videos.Count} 个视频贴图。");
        if (!extractStill)
        {
            log.AppendLine("[RePKG Studio] 已在设置中关闭静帧截取，仅导出内嵌视频。");
        }

        foreach (var info in videos)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var name = Path.GetFileName(info.TexPath);
            onProgress?.Invoke(new ExtractionProgress { Status = "正在处理视频贴图…", Detail = name });
            if (!TryExtractEmbeddedVideo(info.TexPath, out var videoPath) || videoPath is null)
            {
                exportFailures++;
                log.AppendLine($"[RePKG Studio] 视频贴图导出失败：{name}");
                continue;
            }

            exported++;
            if (!extractStill)
            {
                continue;
            }

            var directory = Path.GetDirectoryName(info.TexPath)!;
            var baseName = Path.GetFileNameWithoutExtension(info.TexPath);
            if (HasExistingStill(directory, baseName))
            {
                log.AppendLine($"[RePKG Studio] 已存在静态图，跳过：{Path.GetFileName(videoPath)}");
                continue;
            }

            if (ffmpegPath is null)
            {
                missingStill++;
                log.AppendLine($"[RePKG Studio] 未找到 FFmpeg，跳过静态帧：{Path.GetFileName(videoPath)}");
                continue;
            }

            var stillPath = Path.Combine(directory, baseName + "_still.jpg");
            onProgress?.Invoke(new ExtractionProgress { Status = "正在为视频贴图截取静态帧…", Detail = name });
            if (await TryCreateStillAsync(ffmpegPath, videoPath, stillPath, cancellationToken).ConfigureAwait(false))
            {
                stills++;
                log.AppendLine($"[RePKG Studio] 已截取静态帧：{Path.GetRelativePath(outputDirectory, stillPath)}");
            }
            else
            {
                stillFailures++;
                log.AppendLine($"[RePKG Studio] 静态帧截取失败：{name}");
            }
        }

        if (missingStill > 0)
        {
            notes.Add($"检测到视频贴图但未找到 FFmpeg，未生成静态图（已导出视频；可将 FFmpeg 加入 PATH 或在设置文件填写 ffmpegPath）。");
        }

        if (stillFailures > 0)
        {
            notes.Add($"{stillFailures} 个视频贴图的静态帧截取失败，已保留导出的视频。");
        }

        if (exportFailures > 0)
        {
            notes.Add($"{exportFailures} 个视频贴图解析失败，已保留原始 TEX。");
        }

        if (stills > 0 || exported > 0)
        {
            var stillSummary = extractStill ? $"截取 {stills} 张静态图" : "已关闭静帧截取";
            log.Insert(0, $"[RePKG Studio] 视频贴图：导出 {exported} 个视频，{stillSummary}。{Environment.NewLine}");
        }

        return new VideoProcessingSummary
        {
            VideoCount = exported,
            StillCount = stills,
            FfmpegAvailable = extractStill && ffmpegPath is not null,
            StillExtractionEnabled = extractStill,
            Notes = notes,
            LogLine = log.ToString().TrimEnd(),
        };
    }

    private static bool HasExistingStill(string directory, string baseName)
    {
        foreach (var extension in ExistingStillExtensions)
        {
            if (File.Exists(Path.Combine(directory, baseName + extension)))
            {
                return true;
            }
        }

        return false;
    }

    private static async Task<bool> TryCreateStillAsync(
        string ffmpegPath,
        string videoPath,
        string stillPath,
        CancellationToken cancellationToken)
    {
        // 先尝试第 1 秒（避开可能存在的黑场/淡入）；极短视频或无画面时退回第一帧。
        foreach (var seek in new[] { "1", "0" })
        {
            cancellationToken.ThrowIfCancellationRequested();
            var temporary = Path.Combine(
                Path.GetDirectoryName(stillPath)!,
                $".{Path.GetFileNameWithoutExtension(stillPath)}.{Guid.NewGuid():N}.jpg");
            try
            {
                var arguments = new List<string> { "-hide_banner", "-loglevel", "error", "-y" };
                if (seek != "0")
                {
                    arguments.Add("-ss");
                    arguments.Add(seek);
                }

                arguments.AddRange(["-i", videoPath, "-frames:v", "1", "-q:v", "1", "-update", "1", temporary]);
                var (exitCode, timedOut) = await RunProcessAsync(ffmpegPath, arguments, TimeSpan.FromSeconds(45), cancellationToken)
                    .ConfigureAwait(false);
                if (!timedOut && exitCode == 0 && File.Exists(temporary) && new FileInfo(temporary).Length > 0)
                {
                    File.Move(temporary, stillPath, overwrite: true);
                    return true;
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Win32Exception or InvalidOperationException)
            {
                // 尝试下一帧位置
            }
            finally
            {
                TryDelete(temporary);
            }
        }

        return false;
    }

    private static async Task<(int ExitCode, bool TimedOut)> RunProcessAsync(
        string executable,
        IReadOnlyList<string> arguments,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = executable,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = new Process { StartInfo = startInfo };
        if (!process.Start())
        {
            return (-1, false);
        }

        // 异步读取两个管道，避免 FFmpeg 输出较多时阻塞。
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        using var timeoutCts = new CancellationTokenSource(timeout);
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);
        try
        {
            await process.WaitForExitAsync(linkedCts.Token).ConfigureAwait(false);
            await Task.WhenAll(stdout, stderr).ConfigureAwait(false);
            return (process.ExitCode, false);
        }
        catch (OperationCanceledException)
        {
            try
            {
                if (!process.HasExited)
                {
                    // 只结束自己启动的 FFmpeg 子进程，不做进程树强杀。
                    process.Kill();
                    process.WaitForExit(3000);
                }
            }
            catch
            {
                // 取消时进程可能刚好退出
            }

            if (cancellationToken.IsCancellationRequested)
            {
                throw;
            }

            return (-1, true);
        }
    }

    private static void CopyExactly(Stream source, Stream destination, long count)
    {
        var buffer = new byte[81920];
        var remaining = count;
        while (remaining > 0)
        {
            var wanted = (int)Math.Min(buffer.Length, remaining);
            var read = source.Read(buffer, 0, wanted);
            if (read <= 0)
            {
                throw new IOException("纹理数据不完整。");
            }

            destination.Write(buffer, 0, read);
            remaining -= read;
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // 忽略清理失败
        }
    }
}
