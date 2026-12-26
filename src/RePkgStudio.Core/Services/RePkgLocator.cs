using System.Diagnostics;
using System.Text;
using RePkgStudio.Core.Models;

namespace RePkgStudio.Core.Services;

/// <summary>RePKG 命令行封装：版本校验、提取、超时与取消。</summary>
public sealed class RePkgClient
{
    public async Task<RePkgValidationResult> ValidateAsync(string? exePath, CancellationToken cancellationToken = default)
    {
        var normalized = NormalizeCandidate(exePath);
        if (normalized is null)
        {
            return new RePkgValidationResult(false, exePath ?? string.Empty, null, "请选择 RePKG 可执行文件。");
        }

        if (!normalized.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            return new RePkgValidationResult(false, normalized, null, "RePKG 程序应为 .exe 文件。");
        }

        if (!File.Exists(normalized))
        {
            return new RePkgValidationResult(false, normalized, null, "未找到 RePKG 程序，请检查路径。");
        }

        try
        {
            var run = await RunAsync(normalized, ["--version"], null, TimeSpan.FromSeconds(12), cancellationToken)
                .ConfigureAwait(false);
            var text = FirstNonEmptyLine(run.Log);
            var looksLikeRePkg = run.Log.Contains("REPKG", StringComparison.OrdinalIgnoreCase);
            if (!run.TimedOut && run.ExitCode == 0 && looksLikeRePkg)
            {
                return new RePkgValidationResult(true, normalized, text ?? "RePKG", string.Empty);
            }

            var reason = run.TimedOut
                ? "校验超时：程序没有响应 --version。"
                : "该文件不是可用的 RePKG 程序（--version 未返回 RePKG 版本信息）。";
            return new RePkgValidationResult(false, normalized, null, reason);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new RePkgValidationResult(false, normalized, null, $"无法启动 RePKG：{ex.Message}");
        }
    }

    public async Task<ExtractionResult> ExtractAsync(
        string exePath,
        string pkgPath,
        string targetDirectory,
        Action<string>? onLog,
        CancellationToken cancellationToken = default)
    {
        var arguments = new List<string> { "extract", pkgPath, "-o", targetDirectory, "-r" };

        Directory.CreateDirectory(targetDirectory);
        var run = await RunAsync(exePath, arguments, onLog, timeout: null, cancellationToken).ConfigureAwait(false);
        var combinedLog = run.Log.Trim();
        if (run.TimedOut)
        {
            return new ExtractionResult
            {
                Success = false,
                ExitCode = -1,
                ErrorMessage = "RePKG 运行超时。",
                Log = combinedLog,
            };
        }

        if (run.ExitCode != 0)
        {
            return new ExtractionResult
            {
                Success = false,
                ExitCode = run.ExitCode,
                ErrorMessage = $"RePKG 提取失败（退出码 {run.ExitCode}）：{SummarizeError(combinedLog)}",
                Log = combinedLog,
            };
        }

        return new ExtractionResult
        {
            Success = true,
            ExitCode = 0,
            Log = combinedLog,
        };
    }

    internal async Task<ProcessRunResult> RunAsync(
        string exePath,
        IReadOnlyList<string> arguments,
        Action<string>? onLog,
        TimeSpan? timeout,
        CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = exePath,
            // RePKG 只是一个外部提取工具：工作目录固定为软件自身目录，
            // 避免任何相对路径行为把临时文件写进 RePKG.exe 所在目录。
            WorkingDirectory = AppContext.BaseDirectory,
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
        var gate = new object();
        var log = new StringBuilder();
        void Append(string? line)
        {
            if (line is null)
            {
                return;
            }

            lock (gate)
            {
                log.AppendLine(line);
            }

            onLog?.Invoke(line);
        }

        process.OutputDataReceived += (_, e) => Append(e.Data);
        process.ErrorDataReceived += (_, e) => Append(e.Data);

        if (!process.Start())
        {
            throw new InvalidOperationException("无法启动 RePKG 进程。");
        }

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        using var timeoutCts = timeout is null ? null : new CancellationTokenSource(timeout.Value);
        using var linkedCts = timeoutCts is null
            ? CancellationTokenSource.CreateLinkedTokenSource(cancellationToken)
            : CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);

        var timedOut = false;
        try
        {
            await process.WaitForExitAsync(linkedCts.Token).ConfigureAwait(false);
            process.WaitForExit(); // 确保异步输出缓冲区读取完毕
        }
        catch (OperationCanceledException)
        {
            TryKill(process);
            if (timeoutCts is not null && timeoutCts.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
            {
                timedOut = true;
            }
            else
            {
                throw;
            }
        }

        string text;
        lock (gate)
        {
            text = log.ToString();
        }

        return new ProcessRunResult(timedOut ? -1 : process.ExitCode, text, timedOut);
    }

    private static void TryKill(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                // 只结束自己启动的这一个子进程，不使用进程树强杀。
                process.Kill();
                process.WaitForExit(3000);
            }
        }
        catch
        {
            // 取消时进程可能刚好退出
        }
    }

    private static string? NormalizeCandidate(string? exePath)
    {
        if (string.IsNullOrWhiteSpace(exePath))
        {
            return null;
        }

        try
        {
            return Path.GetFullPath(exePath.Trim().Trim('"'));
        }
        catch
        {
            return null;
        }
    }

    private static string? FirstNonEmptyLine(string text)
    {
        foreach (var line in text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (!string.IsNullOrWhiteSpace(line))
            {
                return line.Trim();
            }
        }

        return null;
    }

    private static string SummarizeError(string log)
    {
        var lines = log.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.Trim())
            .Where(l => l.Length > 0)
            .ToList();
        if (lines.Count == 0)
        {
            return "没有更多错误信息。";
        }

        var last = lines[^1];
        return last.Length > 200 ? last[..200] + "…" : last;
    }

    internal sealed record ProcessRunResult(int ExitCode, string Log, bool TimedOut);
}

public static class RePkgLocator
{
    /// <summary>在程序目录、PATH 和常见位置寻找 RePKG.exe。</summary>
    public static IReadOnlyList<string> EnumerateCandidates(params string?[] additionalCandidates)
    {
        var results = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Add(string? candidate, bool requireExists = true)
        {
            if (string.IsNullOrWhiteSpace(candidate))
            {
                return;
            }

            string full;
            try
            {
                full = Path.GetFullPath(candidate.Trim().Trim('"'));
            }
            catch
            {
                return;
            }

            if ((!requireExists || File.Exists(full)) && seen.Add(full))
            {
                results.Add(full);
            }
        }

        foreach (var candidate in additionalCandidates)
        {
            Add(candidate);
        }

        var baseDirectory = AppContext.BaseDirectory;
        Add(Path.Combine(baseDirectory, "RePKG.exe"));
        Add(Path.Combine(baseDirectory, "repkg", "RePKG.exe"));
        Add(Path.Combine(baseDirectory, "tools", "repkg", "RePKG.exe"));
        var parent = Directory.GetParent(baseDirectory)?.FullName;
        if (parent is not null)
        {
            Add(Path.Combine(parent, "repkg", "RePKG.exe"));
        }

        var pathVariable = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var directory in pathVariable.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            Add(Path.Combine(directory.Trim(), "RePKG.exe"));
        }

        Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RePKG", "RePKG.exe"));
        Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "RePKG", "RePKG.exe"));
        Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "RePKG", "RePKG.exe"));

        // 只检查软件自身所在盘的常见目录，不再遍历全部固定磁盘查找可执行文件，
        // 避免被安全软件识别为“全盘扫描并启动外部程序”。
        var appRoot = Path.GetPathRoot(baseDirectory);
        if (!string.IsNullOrWhiteSpace(appRoot))
        {
            Add(Path.Combine(appRoot, "repkg", "RePKG.exe"));
            Add(Path.Combine(appRoot, "RePKG", "RePKG.exe"));
            Add(Path.Combine(appRoot, "Tools", "repkg", "RePKG.exe"));
            Add(Path.Combine(appRoot, "Tools", "RePKG", "RePKG.exe"));
        }

        return results;
    }
}
