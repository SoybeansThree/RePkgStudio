using System.Diagnostics;
using RePkgStudio.Core.Models;

namespace RePkgStudio.Core.Services;

/// <summary>一次提取的完整事务：暂存目录提取 → 分类清点 → 写清单 → 原子替换输出目录。</summary>
public sealed class ExtractionService
{
    private readonly RePkgClient _client;

    public ExtractionService(RePkgClient? client = null)
    {
        _client = client ?? new RePkgClient();
    }

    public async Task<ExtractionResult> ExtractAsync(
        ExtractionRequest request,
        Action<ExtractionProgress>? onProgress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var stopwatch = Stopwatch.StartNew();
        var outputRoot = PathUtil.NormalizeFullPath(request.OutputRoot);
        var outputDirectory = PathUtil.NormalizeFullPath(request.OutputDirectory);

        if (outputRoot.Length == 0 || outputDirectory.Length == 0)
        {
            return Failure("输出目录不能为空。", 0, null, stopwatch);
        }

        if (!PathUtil.IsStrictlyUnder(outputDirectory, outputRoot))
        {
            return Failure("输出目录必须位于输出根目录之内。", 0, null, stopwatch);
        }

        if (!File.Exists(request.PkgPath))
        {
            return Failure($"源文件不存在：{request.PkgPath}", 0, null, stopwatch);
        }

        if (!File.Exists(request.RePkgPath))
        {
            return Failure("找不到 RePKG 程序，请先在设置中指定有效的 RePKG.exe。", 0, null, stopwatch);
        }

        var token = Guid.NewGuid().ToString("N")[..8];
        var staging = $"{outputDirectory}.extracting-{token}";
        var backup = $"{outputDirectory}.previous-{token}";
        var createdStaging = false;
        var movedOldToBackup = false;

        try
        {
            Raise(onProgress, new ExtractionProgress { Status = "正在清理上次的临时目录…" });
            DeleteDirectoryBestEffort(staging);
            DeleteDirectoryBestEffort(backup);

            Raise(onProgress, new ExtractionProgress { Status = "正在调用 RePKG 提取…" });
            Directory.CreateDirectory(staging);
            createdStaging = true;

            var run = await _client.ExtractAsync(
                request.RePkgPath,
                request.PkgPath,
                staging,
                line => Raise(onProgress, new ExtractionProgress { Status = "RePKG 正在提取…", Detail = line }),
                cancellationToken).ConfigureAwait(false);

            if (!run.Success)
            {
                return Failure(run.ErrorMessage ?? "RePKG 提取失败。", run.ExitCode, run.Log, stopwatch, onProgress, run.Canceled);
            }

            Raise(onProgress, new ExtractionProgress { Status = "正在检查并处理视频贴图…" });
            VideoProcessingSummary videoSummary;
            try
            {
                videoSummary = await VideoTextureProcessor.ProcessAsync(
                    staging,
                    request.FfmpegPath,
                    request.ExtractVideoStill,
                    onProgress,
                    cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                videoSummary = new VideoProcessingSummary
                {
                    Notes = [$"视频贴图后处理失败：{ex.Message}"],
                    LogLine = $"[RePKG Studio] 视频贴图后处理失败：{ex}",
                };
            }

            var fullLog = string.IsNullOrWhiteSpace(videoSummary.LogLine)
                ? run.Log
                : $"{run.Log}{Environment.NewLine}{Environment.NewLine}{videoSummary.LogLine}";
            var warnings = videoSummary.Notes.ToList();

            Raise(onProgress, new ExtractionProgress { Status = "正在分类整理提取产物…" });
            var files = OutputClassifier.CollectFiles(staging);
            if (files.Count == 0)
            {
                return Failure("RePKG 已结束，但没有生成任何文件，请查看日志。", 0, fullLog, stopwatch, onProgress);
            }

            var mainImage = OutputClassifier.SelectMainImage(files);
            if (mainImage is not null)
            {
                mainImage.IsMainImage = true;
            }

            var sourceInfo = new FileInfo(request.PkgPath);
            var manifest = new OutputManifest
            {
                SchemaVersion = 1,
                PkgPath = request.PkgPath,
                PkgSize = sourceInfo.Length,
                PkgLastWriteUtc = sourceInfo.LastWriteTimeUtc,
                Title = request.Title,
                WorkshopId = request.WorkshopId,
                OutputFolderName = request.OutputFolderName ?? Path.GetFileName(outputDirectory),
                ExtractedAtUtc = DateTime.UtcNow,
                DurationMs = stopwatch.ElapsedMilliseconds,
                ExitCode = 0,
                RePkgVersion = request.RePkgVersion,
                ImageCount = files.Count(f => f.Category == OutputCategory.Images),
                FileCount = files.Count,
                MainImageRelativePath = mainImage?.RelativePath,
                Warnings = warnings,
            };
            OutputManifestStore.Write(staging, manifest);

            Raise(onProgress, new ExtractionProgress { Status = "正在写入输出目录…" });
            Directory.CreateDirectory(Path.GetDirectoryName(outputDirectory)!);
            if (Directory.Exists(outputDirectory))
            {
                MoveDirectoryWithRetry(outputDirectory, backup);
                movedOldToBackup = true;
            }

            try
            {
                MoveDirectoryWithRetry(staging, outputDirectory);
                createdStaging = false;
            }
            catch
            {
                if (movedOldToBackup && !Directory.Exists(outputDirectory) && Directory.Exists(backup))
                {
                    MoveDirectoryWithRetry(backup, outputDirectory);
                    movedOldToBackup = false;
                }

                throw;
            }

            if (movedOldToBackup)
            {
                DeleteDirectoryBestEffort(backup);
                movedOldToBackup = false;
            }

            stopwatch.Stop();
            manifest.DurationMs = stopwatch.ElapsedMilliseconds;
            try
            {
                OutputManifestStore.Write(outputDirectory, manifest);
            }
            catch
            {
                // 清单已经写入暂存目录，这里失败不影响产物
            }

            Raise(onProgress, new ExtractionProgress { Status = "提取完成。", IsTerminal = true });
            // 产物已从暂存目录移动到最终目录，必须按最终路径重新清点。
            // 否则返回的 FullPath 仍指向已删除的暂存目录，界面里的缩略图/预览会全部加载失败。
            var finalFiles = OutputClassifier.CollectFiles(outputDirectory);
            foreach (var file in finalFiles)
            {
                file.IsMainImage = mainImage is not null &&
                    string.Equals(file.RelativePath, mainImage.RelativePath, StringComparison.OrdinalIgnoreCase);
            }

            return new ExtractionResult
            {
                Success = true,
                ExitCode = 0,
                Log = fullLog,
                Duration = stopwatch.Elapsed,
                OutputDirectory = outputDirectory,
                Manifest = manifest,
                Files = finalFiles,
                Warnings = warnings,
            };
        }
        catch (OperationCanceledException)
        {
            stopwatch.Stop();
            Raise(onProgress, new ExtractionProgress { Status = "已取消提取。", IsTerminal = true });
            return new ExtractionResult
            {
                Success = false,
                Canceled = true,
                ExitCode = -1,
                ErrorMessage = "已取消提取。",
                Duration = stopwatch.Elapsed,
                OutputDirectory = outputDirectory,
            };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            stopwatch.Stop();
            var message = $"写入输出目录失败（文件可能正被其他程序占用）：{ex.Message}";
            return Failure(message, 1, null, stopwatch, onProgress);
        }
        finally
        {
            if (createdStaging)
            {
                DeleteDirectoryBestEffort(staging);
            }

            // 若替换失败且旧目录仍在备份位置，尽量恢复
            if (movedOldToBackup && Directory.Exists(backup) && !Directory.Exists(outputDirectory))
            {
                try
                {
                    MoveDirectoryWithRetry(backup, outputDirectory);
                }
                catch
                {
                    // 保留备份目录，避免进一步破坏数据
                }
            }
        }
    }

    private static ExtractionResult Failure(
        string message,
        int exitCode,
        string? log,
        Stopwatch stopwatch,
        Action<ExtractionProgress>? onProgress = null,
        bool canceled = false)
    {
        stopwatch.Stop();
        Raise(onProgress, new ExtractionProgress { Status = canceled ? "已取消提取。" : "提取失败。", Detail = message, IsTerminal = true });
        return new ExtractionResult
        {
            Success = false,
            Canceled = canceled,
            ExitCode = exitCode,
            ErrorMessage = message,
            Log = log ?? string.Empty,
            Duration = stopwatch.Elapsed,
        };
    }

    private static void Raise(Action<ExtractionProgress>? onProgress, ExtractionProgress progress) => onProgress?.Invoke(progress);

    /// <summary>短暂重试目录移动，兼容杀毒软件扫描或文件句柄延迟释放造成的瞬时拒绝访问。</summary>
    private static void MoveDirectoryWithRetry(string source, string destination)
    {
        const int maxAttempts = 5;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                Directory.Move(source, destination);
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && attempt < maxAttempts)
            {
                Thread.Sleep(100 * attempt);
            }
        }
    }

    private static void DeleteDirectoryBestEffort(string directory)
    {
        try
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
        catch
        {
            // 临时目录或旧产物被占用时忽略，下次覆盖时会再处理
        }
    }
}
