using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using RePkgStudio.App.Services;
using RePkgStudio.Core.Services;
using Wpf.Ui.Controls;

namespace RePkgStudio.App.Views;

/// <summary>
/// 软件内目录浏览窗口。正常情况优先调用系统资源管理器；当 Shell 打开被安全软件拦截时，
/// 该窗口只做普通文件读取与路径复制，不启动任何外部程序，保证仍可查看、定位输出文件。
/// </summary>
public partial class FolderBrowserWindow : FluentWindow
{
    private readonly ObservableCollection<FolderEntry> _entries = [];
    private readonly IShellService _shell;
    private readonly string? _initialNote;
    private readonly string _startPath;
    private string _currentPath;

    public FolderBrowserWindow(string folderPath, string title, string? selectFileName, string? note, IShellService shell)
    {
        _shell = shell;
        _initialNote = note;
        _currentPath = folderPath;
        _startPath = Path.GetFullPath(folderPath);
        InitializeComponent();
        Title = title;
        HeadingText.Text = title;
        EntriesList.ItemsSource = _entries;
        if (!string.IsNullOrWhiteSpace(note))
        {
            HintText.Text = note;
        }

        Loaded += (_, _) => OpenDirectory(folderPath, selectFileName);
    }

    private void OpenDirectory(string path, string? selectName = null)
    {
        try
        {
            var directory = new DirectoryInfo(path);
            if (!directory.Exists)
            {
                HintText.Text = $"目录不存在：{path}";
                return;
            }

            var entries = directory
                .EnumerateFileSystemInfos()
                .Select(info => new FolderEntry(info))
                .OrderByDescending(entry => entry.IsDirectory)
                .ThenBy(entry => entry.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList();

            _entries.Clear();
            foreach (var entry in entries)
            {
                _entries.Add(entry);
            }

            _currentPath = directory.FullName;
            PathText.Text = _currentPath;
            UpButton.IsEnabled = directory.Parent is not null;
            var folderCount = entries.Count(entry => entry.IsDirectory);
            var fileCount = entries.Count - folderCount;
            CountText.Text = $"{folderCount} 个文件夹 · {fileCount} 个文件";

            var match = !string.IsNullOrEmpty(selectName)
                ? entries.FirstOrDefault(entry => string.Equals(entry.Name, selectName, StringComparison.OrdinalIgnoreCase))
                : null;
            EntriesList.SelectedItem = match ?? entries.FirstOrDefault();
            if (match is not null)
            {
                EntriesList.ScrollIntoView(match);
            }

            if (_initialNote is null || !string.Equals(directory.FullName, _startPath, StringComparison.OrdinalIgnoreCase))
            {
                HintText.Text = entries.Count == 0
                    ? "这个文件夹是空的。"
                    : "双击文件夹进入；双击文件尝试用系统打开，也可复制路径后到资源管理器地址栏粘贴。";
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            HintText.Text = $"无法读取目录：{ex.Message}";
        }
    }

    private void OnUpClick(object sender, RoutedEventArgs e)
    {
        var parent = Directory.GetParent(_currentPath);
        if (parent is not null)
        {
            var previousName = Path.GetFileName(_currentPath);
            OpenDirectory(parent.FullName, previousName);
        }
    }

    private void OnRefreshClick(object sender, RoutedEventArgs e)
    {
        var selectedName = (EntriesList.SelectedItem as FolderEntry)?.Name;
        OpenDirectory(_currentPath, selectedName);
    }

    private void OnListDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source && ItemsControl.ContainerFromElement(EntriesList, source) is System.Windows.Controls.ListViewItem)
        {
            ActivateSelected();
        }
    }

    private void OnListKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            ActivateSelected();
            e.Handled = true;
        }
    }

    private void ActivateSelected()
    {
        if (EntriesList.SelectedItem is not FolderEntry entry)
        {
            return;
        }

        if (entry.IsDirectory)
        {
            OpenDirectory(entry.FullPath);
            return;
        }

        if (_shell.OpenFile(entry.FullPath))
        {
            HintText.Text = $"已交给系统打开：{entry.Name}";
        }
        else
        {
            HintText.Text = "系统无法打开这个文件（可能是被安全软件拦截）。可以点击“复制所选路径”，再到文件资源管理器的地址栏粘贴并回车。";
        }
    }

    private void OnCopyClick(object sender, RoutedEventArgs e)
    {
        if (EntriesList.SelectedItem is FolderEntry entry)
        {
            HintText.Text = _shell.CopyText(entry.FullPath) ? $"路径已复制：{entry.Name}" : "复制失败，剪贴板暂时不可用。";
        }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        CopyButton.IsEnabled = EntriesList.SelectedItem is FolderEntry;
    }

    private sealed class FolderEntry
    {
        public FolderEntry(FileSystemInfo info)
        {
            Name = info.Name;
            FullPath = info.FullName;
            IsDirectory = info is DirectoryInfo;
            Icon = IsDirectory ? SymbolRegular.Folder24 : SymbolRegular.Document24;
            TypeLabel = info switch
            {
                DirectoryInfo => "文件夹",
                FileInfo file => string.IsNullOrEmpty(file.Extension) ? "文件" : $"{file.Extension.TrimStart('.').ToUpperInvariant()} 文件",
                _ => "未知",
            };
            SizeText = info is FileInfo fileInfo ? DisplayFormat.Bytes(fileInfo.Length) : "—";
            ModifiedText = info.LastWriteTime.ToString("yyyy-MM-dd HH:mm");
        }

        public string Name { get; }
        public string FullPath { get; }
        public bool IsDirectory { get; }
        public SymbolRegular Icon { get; }
        public string TypeLabel { get; }
        public string SizeText { get; }
        public string ModifiedText { get; }
    }
}
