using System.IO;
using System.Windows;
using Microsoft.Win32;
using RePkgStudio.App.Views;

namespace RePkgStudio.App.Services;

public sealed class DialogService : IDialogService
{
    private readonly IShellService _shell;

    public DialogService(IShellService shell)
    {
        _shell = shell;
    }

    public string? PickExecutable(string title, string? initialPath)
    {
        var dialog = new OpenFileDialog
        {
            Title = title,
            Filter = "RePKG 程序 (RePKG.exe)|RePKG.exe|可执行文件 (*.exe)|*.exe|所有文件 (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false,
        };
        ApplyInitialDirectory(dialog, initialPath, isFilePath: true);
        return dialog.ShowDialog(GetOwner()) == true ? dialog.FileName : null;
    }

    public string? PickImage(string title, string? initialPath)
    {
        var dialog = new OpenFileDialog
        {
            Title = title,
            Filter = "图片文件|*.jpg;*.jpeg;*.png;*.gif;*.bmp;*.webp|所有文件 (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false,
        };
        ApplyInitialDirectory(dialog, initialPath, isFilePath: false);
        return dialog.ShowDialog(GetOwner()) == true ? dialog.FileName : null;
    }

    public string? PickFolder(string title, string? initialPath)
    {
        var dialog = new OpenFolderDialog
        {
            Title = title,
            Multiselect = false,
        };
        ApplyInitialDirectory(dialog, initialPath, isFilePath: false);
        return dialog.ShowDialog(GetOwner()) == true ? dialog.FolderName : null;
    }

    public bool Confirm(string title, string message, string primaryText = "确定", string secondaryText = "取消")
    {
        var dialog = new ConfirmDialog(title, message, primaryText, secondaryText);
        var owner = GetOwner();
        if (owner is not null && owner.IsVisible)
        {
            dialog.Owner = owner;
        }

        return dialog.ShowDialog() == true;
    }

    public void ShowFolderBrowser(string folderPath, string title, string? selectFileName = null, string? note = null)
    {
        if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
        {
            return;
        }

        var window = new FolderBrowserWindow(folderPath, title, selectFileName, note, _shell);
        var owner = GetOwner();
        if (owner is not null && owner.IsVisible)
        {
            window.Owner = owner;
        }

        window.ShowDialog();
    }

    private static Window? GetOwner() => Application.Current?.MainWindow;

    private static void ApplyInitialDirectory(FileDialog dialog, string? initialPath, bool isFilePath)
    {
        var directory = isFilePath && !string.IsNullOrWhiteSpace(initialPath)
            ? Path.GetDirectoryName(initialPath)
            : initialPath;
        if (!string.IsNullOrWhiteSpace(directory) && Directory.Exists(directory))
        {
            dialog.InitialDirectory = directory;
        }
    }

    private static void ApplyInitialDirectory(OpenFolderDialog dialog, string? initialPath, bool isFilePath)
    {
        if (!string.IsNullOrWhiteSpace(initialPath) && Directory.Exists(initialPath))
        {
            dialog.InitialDirectory = initialPath;
        }
    }
}
