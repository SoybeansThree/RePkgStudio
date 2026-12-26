namespace RePkgStudio.Core.Services;

/// <summary>
/// 应用的便携目录布局：设置、日志、封面映射等数据位于“软件目录\data”，
/// 默认提取输出位于“软件目录\output”。软件目录在安装版中即安装目录，
/// 在免安装版中即 RePkgStudio.exe 所在目录。
/// </summary>
public sealed class AppPaths
{
    public const string DataDirectoryEnvVar = "REPKGSTUDIO_DATA_DIR";
    public const string BaseDirectoryEnvVar = "REPKGSTUDIO_BASE_DIR";
    public const string SkipLegacyMigrationEnvVar = "REPKGSTUDIO_SKIP_LEGACY_MIGRATION";

    private AppPaths(string baseDirectory, string dataDirectory)
    {
        BaseDirectory = baseDirectory;
        DataDirectory = dataDirectory;
    }

    /// <summary>软件自身的目录。安装版为安装目录，免安装版为可执行文件所在目录。</summary>
    public string BaseDirectory { get; }

    public string DataDirectory { get; }

    public string SettingsFile => Path.Combine(DataDirectory, "settings.json");

    public string SettingsBackupFile => Path.Combine(DataDirectory, "settings.json.bak");

    public string CoverOverridesFile => Path.Combine(DataDirectory, "cover-overrides.json");

    public string LogDirectory => Path.Combine(DataDirectory, "logs");

    public string LogFile => Path.Combine(LogDirectory, "app.log");

    public string DefaultOutputRoot => Path.Combine(BaseDirectory, "output");

    /// <summary>是否通过环境变量重定向了目录（自动化测试或隔离运行）。</summary>
    public static bool HasStorageOverride =>
        !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(DataDirectoryEnvVar)) ||
        !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(BaseDirectoryEnvVar));

    /// <summary>仅用于开发/冒烟测试时跳过旧版本目录迁移。</summary>
    public static bool IsLegacyMigrationDisabled
    {
        get
        {
            var value = Environment.GetEnvironmentVariable(SkipLegacyMigrationEnvVar);
            return value == "1" || string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>上一版本默认的数据目录：%LocalAppData%\RePkgStudio。</summary>
    public static string LegacyDataDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "RePkgStudio");

    /// <summary>上一版本默认的输出根目录：图片\RePKG Studio。</summary>
    public static string LegacyDefaultOutputRoot => Path.Combine(GetUserMediaBaseDirectory(), "RePKG Studio");

    public static AppPaths Create()
    {
        var baseOverride = Environment.GetEnvironmentVariable(BaseDirectoryEnvVar);
        var baseDirectory = !string.IsNullOrWhiteSpace(baseOverride)
            ? PathUtil.NormalizeFullPath(baseOverride)
            : PathUtil.NormalizeFullPath(GetApplicationDirectory());

        if (string.IsNullOrWhiteSpace(baseDirectory))
        {
            baseDirectory = PathUtil.NormalizeFullPath(AppContext.BaseDirectory);
        }

        var customData = Environment.GetEnvironmentVariable(DataDirectoryEnvVar);
        var dataDirectory = !string.IsNullOrWhiteSpace(customData)
            ? PathUtil.NormalizeFullPath(customData)
            : Path.Combine(baseDirectory, "data");

        if (string.IsNullOrWhiteSpace(dataDirectory))
        {
            dataDirectory = Path.Combine(baseDirectory, "data");
        }

        return new AppPaths(baseDirectory, dataDirectory);
    }

    public void EnsureCreated()
    {
        Directory.CreateDirectory(DataDirectory);
        Directory.CreateDirectory(LogDirectory);
        Directory.CreateDirectory(DefaultOutputRoot);
    }

    public string SettingsCorruptCopy(string timestamp) =>
        Path.Combine(DataDirectory, $"settings.corrupt-{timestamp}.json");

    private static string GetApplicationDirectory()
    {
        var processPath = Environment.ProcessPath;
        if (!string.IsNullOrWhiteSpace(processPath))
        {
            var processName = Path.GetFileNameWithoutExtension(processPath);
            if (!string.Equals(processName, "dotnet", StringComparison.OrdinalIgnoreCase))
            {
                var directory = Path.GetDirectoryName(processPath);
                if (!string.IsNullOrWhiteSpace(directory))
                {
                    return directory;
                }
            }
        }

        return AppContext.BaseDirectory;
    }

    private static string GetUserMediaBaseDirectory()
    {
        var pictures = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
        if (string.IsNullOrWhiteSpace(pictures))
        {
            pictures = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        }

        if (string.IsNullOrWhiteSpace(pictures))
        {
            pictures = Environment.CurrentDirectory;
        }

        return pictures;
    }
}
