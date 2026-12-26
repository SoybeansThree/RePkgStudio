using System.IO;
using System.Runtime.InteropServices;
using System.Windows;

namespace RePkgStudio.App.Services;

/// <summary>
/// 文件/目录/网址统一通过 Windows Shell API 打开，不自行拉起 explorer.exe 或拼接命令行参数，
/// 既避免路径转义问题，也减少被安全软件按“启动系统程序”行为误拦的概率。
/// </summary>
public sealed class ShellService : IShellService
{
    private const int SwShowNormal = 1;

    public bool OpenFile(string path) =>
        !string.IsNullOrWhiteSpace(path) && File.Exists(path) && ShellOpen(path);

    public bool OpenFolder(string path) =>
        !string.IsNullOrWhiteSpace(path) && Directory.Exists(path) && ShellOpen(path);

    public bool RevealInExplorer(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            return false;
        }

        var pidl = IntPtr.Zero;
        try
        {
            if (SHParseDisplayName(filePath, IntPtr.Zero, out pidl, 0, out _) == 0 &&
                pidl != IntPtr.Zero &&
                SHOpenFolderAndSelectItems(pidl, 0, IntPtr.Zero, 0) >= 0)
            {
                return true;
            }
        }
        catch
        {
            // 下面回退到打开所在目录
        }
        finally
        {
            if (pidl != IntPtr.Zero)
            {
                ILFree(pidl);
            }
        }

        var parent = Path.GetDirectoryName(filePath);
        return !string.IsNullOrEmpty(parent) && Directory.Exists(parent) && ShellOpen(parent);
    }

    public bool OpenUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url) ||
            !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return false;
        }

        return ShellOpen(uri.AbsoluteUri);
    }

    public bool CopyText(string text)
    {
        try
        {
            Clipboard.SetText(text ?? string.Empty);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>交给系统 Shell 打开目标（目录、文件或网址），不创建子进程、不指定可执行文件。</summary>
    private static bool ShellOpen(string target)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(target))
            {
                return false;
            }

            var result = ShellExecuteW(IntPtr.Zero, "open", target, null, null, SwShowNormal);
            return result.ToInt64() > 32;
        }
        catch
        {
            return false;
        }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr ShellExecuteW(
        IntPtr hwnd,
        string? lpOperation,
        string lpFile,
        string? lpParameters,
        string? lpDirectory,
        int nShowCmd);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHParseDisplayName(
        string pszName,
        IntPtr pbc,
        out IntPtr ppidl,
        uint sfgaoIn,
        out uint psfgaoOut);

    [DllImport("shell32.dll")]
    private static extern int SHOpenFolderAndSelectItems(
        IntPtr pidlFolder,
        uint cidl,
        IntPtr apidl,
        uint dwFlags);

    [DllImport("shell32.dll")]
    private static extern void ILFree(IntPtr pidl);
}
