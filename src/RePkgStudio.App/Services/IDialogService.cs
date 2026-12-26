namespace RePkgStudio.App.Services;

public interface IDialogService
{
    string? PickExecutable(string title, string? initialPath);

    string? PickImage(string title, string? initialPath);

    string? PickFolder(string title, string? initialPath);

    bool Confirm(string title, string message, string primaryText = "确定", string secondaryText = "取消");

    /// <summary>在软件内浏览一个目录；用于系统资源管理器无法被拉起（例如被安全软件拦截）时的回退。</summary>
    void ShowFolderBrowser(string folderPath, string title, string? selectFileName = null, string? note = null);
}
