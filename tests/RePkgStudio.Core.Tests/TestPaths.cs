namespace RePkgStudio.Core.Tests;

internal sealed class TestPaths : IDisposable
{
    public TestPaths(string prefix = "RePkgStudio.Tests")
    {
        Root = Path.Combine(GetWorkspaceTestRoot(), prefix, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
    }

    public string Root { get; }

    public string Combine(params string[] parts) => Path.Combine([Root, .. parts]);

    private static string GetWorkspaceTestRoot()
    {
        var overrideRoot = Environment.GetEnvironmentVariable("REPKGSTUDIO_TEST_TMP");
        if (!string.IsNullOrWhiteSpace(overrideRoot))
        {
            return overrideRoot;
        }

        // 受限环境下系统 TEMP 可能不可写，优先使用仓库内被忽略的 .test-data 目录。
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "RePkgStudio.sln")))
            {
                return Path.Combine(current.FullName, ".test-data", "tests");
            }

            current = current.Parent;
        }

        return Path.Combine(Path.GetTempPath(), "RePkgStudio.Tests");
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(Root))
            {
                Directory.Delete(Root, recursive: true);
            }
        }
        catch
        {
            // 测试清理失败不影响测试结论
        }
    }
}
