using RePkgStudio.Core.Models;
using RePkgStudio.Core.Services;
using Xunit;

namespace RePkgStudio.Core.Tests;

public class SettingsStoreTests
{
    [Fact]
    public void SaveAndLoad_RoundTripsSettings_AndRecoversFromBackupWhenCorrupt()
    {
        using var temp = new TestPaths();
        var previous = Environment.GetEnvironmentVariable("REPKGSTUDIO_DATA_DIR");
        try
        {
            Environment.SetEnvironmentVariable("REPKGSTUDIO_DATA_DIR", temp.Combine("data"));
            var paths = AppPaths.Create();
            paths.EnsureCreated();
            var store = new SettingsStore(paths);
            var settings = new AppSettings
            {
                RePkgPath = @"D:\repkg\RePKG.exe",
                SourceFolder = temp.Combine("workshop"),
                OutputRoot = temp.Combine("output"),
                Theme = ThemePreference.Dark,
                RecursiveScan = false,
                AutoExtractOnSelect = false,
                ExtractVideoStill = false,
                ConfirmBeforeClearingOutput = false,
            };

            store.Save(settings);
            store.Save(settings); // 第二次保存会把第一次的有效文件复制为 .bak
            var loaded = store.Load();
            Assert.Null(loaded.Warning);
            Assert.Equal(@"D:\repkg\RePKG.exe", loaded.Settings.RePkgPath);
            Assert.Equal(settings.SourceFolder, loaded.Settings.SourceFolder);
            Assert.Equal(settings.OutputRoot, loaded.Settings.OutputRoot);
            Assert.Equal(ThemePreference.Dark, loaded.Settings.Theme);
            Assert.False(loaded.Settings.RecursiveScan);
            Assert.False(loaded.Settings.AutoExtractOnSelect);
            Assert.False(loaded.Settings.ExtractVideoStill);
            Assert.False(loaded.Settings.ConfirmBeforeClearingOutput);

            File.WriteAllText(paths.SettingsFile, "{ this is not valid json");
            var recovered = store.Load();
            Assert.NotNull(recovered.Warning);
            Assert.Equal(@"D:\repkg\RePKG.exe", recovered.Settings.RePkgPath);
            Assert.Equal(ThemePreference.Dark, recovered.Settings.Theme);
            Assert.True(File.Exists(paths.SettingsBackupFile));
        }
        finally
        {
            Environment.SetEnvironmentVariable("REPKGSTUDIO_DATA_DIR", previous);
        }
    }

    [Fact]
    public void Load_WithoutSettings_ReturnsDefaultsWithDefaultOutputRoot()
    {
        using var temp = new TestPaths();
        var previous = Environment.GetEnvironmentVariable("REPKGSTUDIO_DATA_DIR");
        try
        {
            Environment.SetEnvironmentVariable("REPKGSTUDIO_DATA_DIR", temp.Combine("fresh-data"));
            var paths = AppPaths.Create();
            var store = new SettingsStore(paths);

            var loaded = store.Load();

            Assert.Null(loaded.Warning);
            Assert.Equal(ThemePreference.System, loaded.Settings.Theme);
            Assert.True(loaded.Settings.RecursiveScan);
            Assert.True(loaded.Settings.AutoExtractOnSelect);
            Assert.True(loaded.Settings.ExtractVideoStill);
            Assert.True(loaded.Settings.ConfirmBeforeClearingOutput);
            Assert.Equal(paths.DefaultOutputRoot, loaded.Settings.OutputRoot);
            Assert.Empty(loaded.Settings.RePkgPath);
            Assert.Empty(loaded.Settings.SourceFolder);
        }
        finally
        {
            Environment.SetEnvironmentVariable("REPKGSTUDIO_DATA_DIR", previous);
        }
    }
}
