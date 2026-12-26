using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using RePkgStudio.Core.Models;

namespace RePkgStudio.Core.Services;

public sealed class SettingsLoadResult
{
    public required AppSettings Settings { get; init; }
    public string? Warning { get; init; }
}

/// <summary>settings.json 的读取、容错恢复与原子写入。</summary>
public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() },
    };

    private static readonly JsonSerializerOptions ReadOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly AppPaths _paths;

    public SettingsStore(AppPaths paths)
    {
        _paths = paths;
    }

    public SettingsLoadResult Load()
    {
        string? warning = null;

        if (File.Exists(_paths.SettingsFile))
        {
            if (TryRead(_paths.SettingsFile, out var settings, out _))
            {
                return new SettingsLoadResult { Settings = Normalize(settings!) };
            }

            warning = "设置文件损坏，已尝试从备份恢复。";
            try
            {
                File.Copy(_paths.SettingsFile, _paths.SettingsCorruptCopy(DateTime.Now.ToString("yyyyMMdd-HHmmss")), overwrite: true);
            }
            catch
            {
                // 备份损坏文件失败不影响启动
            }
        }

        if (File.Exists(_paths.SettingsBackupFile) && TryRead(_paths.SettingsBackupFile, out var backup, out _))
        {
            return new SettingsLoadResult { Settings = Normalize(backup!), Warning = warning };
        }

        return new SettingsLoadResult
        {
            Settings = Normalize(new AppSettings()),
            Warning = warning is null ? null : "设置文件损坏且没有可用备份，已恢复默认设置。",
        };
    }

    public void Save(AppSettings settings)
    {
        Directory.CreateDirectory(_paths.DataDirectory);
        var json = JsonSerializer.Serialize(settings, WriteOptions);
        var temp = _paths.SettingsFile + ".tmp";
        File.WriteAllText(temp, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

        if (File.Exists(_paths.SettingsFile))
        {
            try
            {
                File.Copy(_paths.SettingsFile, _paths.SettingsBackupFile, overwrite: true);
            }
            catch
            {
                // 备份失败时仍然保存主文件
            }
        }

        File.Move(temp, _paths.SettingsFile, overwrite: true);
    }

    private static bool TryRead(string path, out AppSettings? settings, out string? error)
    {
        settings = null;
        error = null;
        try
        {
            var json = File.ReadAllText(path, Encoding.UTF8);
            var parsed = JsonSerializer.Deserialize<AppSettings>(json, ReadOptions);
            if (parsed is null)
            {
                error = "设置文件为空。";
                return false;
            }

            settings = parsed;
            return true;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            error = ex.Message;
            return false;
        }
    }

    private AppSettings Normalize(AppSettings settings)
    {
        settings.RePkgPath = PathUtil.NormalizeFullPath(settings.RePkgPath);
        settings.FfmpegPath = PathUtil.NormalizeFullPath(settings.FfmpegPath);
        settings.SourceFolder = PathUtil.NormalizeFullPath(settings.SourceFolder);
        settings.OutputRoot = PathUtil.NormalizeFullPath(settings.OutputRoot);
        if (string.IsNullOrWhiteSpace(settings.OutputRoot))
        {
            settings.OutputRoot = _paths.DefaultOutputRoot;
        }
        else if (string.Equals(
                     PathUtil.NormalizeKey(settings.OutputRoot),
                     PathUtil.NormalizeKey(AppPaths.LegacyDefaultOutputRoot),
                     StringComparison.Ordinal))
        {
            // 上一版本默认输出到“图片\RePKG Studio”。未手动改过输出目录的用户
            // 升级后自动改用软件目录下的 output，旧产物由 LegacyLayoutMigrator 搬移。
            settings.OutputRoot = _paths.DefaultOutputRoot;
        }

        if (!Enum.IsDefined(typeof(ThemePreference), settings.Theme))
        {
            settings.Theme = ThemePreference.System;
        }

        return settings;
    }
}
