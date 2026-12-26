namespace RePkgStudio.App.Services;

public interface IShellService
{
    bool OpenFile(string path);

    bool OpenFolder(string path);

    bool RevealInExplorer(string filePath);

    bool OpenUrl(string url);

    bool CopyText(string text);
}
