using RePkgStudio.Core.Models;
using RePkgStudio.Core.Services;
using Xunit;

namespace RePkgStudio.Core.Tests;

public class PortableLayoutTests
{
    [Fact]
    public void Create_WithoutOverrides_KeepsDataAndDefaultOutputUnderSoftwareDirectory()
    {
        using var temp = new TestPaths();
        var previousBase = Environment.GetEnvironmentVariable(AppPaths.BaseDirectoryEnvVar);
        var previousData = Environment.GetEnvironmentVariable(AppPaths.DataDirectoryEnvVar);
        try
        {
            var appDirectory = temp.Combine("app");
            Environment.SetEnvironmentVariable(AppPaths.BaseDirectoryEnvVar, appDirectory);
            Environment.SetEnvironmentVariable(AppPaths.DataDirectoryEnvVar, null);

            var paths = AppPaths.Create();
            paths.EnsureCreated();

            Assert.Equal(appDirectory, paths.BaseDirectory, ignoreCase: true);
            Assert.Equal(Path.Combine(appDirectory, "data"), paths.DataDirectory, ignoreCase: true);
            Assert.Equal(Path.Combine(appDirectory, "output"), paths.DefaultOutputRoot, ignoreCase: true);
            Assert.StartsWith(paths.DataDirectory, paths.SettingsFile, StringComparison.OrdinalIgnoreCase);
            Assert.StartsWith(paths.DataDirectory, paths.LogFile, StringComparison.OrdinalIgnoreCase);
            Assert.True(Directory.Exists(paths.DataDirectory));
            Assert.True(Directory.Exists(paths.LogDirectory));
            Assert.True(Directory.Exists(paths.DefaultOutputRoot));
        }
        finally
        {
            Environment.SetEnvironmentVariable(AppPaths.BaseDirectoryEnvVar, previousBase);
            Environment.SetEnvironmentVariable(AppPaths.DataDirectoryEnvVar, previousData);
        }
    }

    [Fact]
    public void Create_WithDataOverride_KeepsDefaultOutputUnderSoftwareDirectory()
    {
        using var temp = new TestPaths();
        var previousBase = Environment.GetEnvironmentVariable(AppPaths.BaseDirectoryEnvVar);
        var previousData = Environment.GetEnvironmentVariable(AppPaths.DataDirectoryEnvVar);
        try
        {
            var appDirectory = temp.Combine("app");
            var customData = temp.Combine("custom-data");
            Environment.SetEnvironmentVariable(AppPaths.BaseDirectoryEnvVar, appDirectory);
            Environment.SetEnvironmentVariable(AppPaths.DataDirectoryEnvVar, customData);

            var paths = AppPaths.Create();

            Assert.Equal(customData, paths.DataDirectory, ignoreCase: true);
            Assert.Equal(Path.Combine(appDirectory, "output"), paths.DefaultOutputRoot, ignoreCase: true);
            Assert.True(AppPaths.HasStorageOverride);
        }
        finally
        {
            Environment.SetEnvironmentVariable(AppPaths.BaseDirectoryEnvVar, previousBase);
            Environment.SetEnvironmentVariable(AppPaths.DataDirectoryEnvVar, previousData);
        }
    }

    [Fact]
    public void SettingsStore_RemapsLegacyDefaultOutput_ToSoftwareOutput_ButKeepsCustomOutput()
    {
        using var temp = new TestPaths();
        var previousBase = Environment.GetEnvironmentVariable(AppPaths.BaseDirectoryEnvVar);
        var previousData = Environment.GetEnvironmentVariable(AppPaths.DataDirectoryEnvVar);
        try
        {
            Environment.SetEnvironmentVariable(AppPaths.BaseDirectoryEnvVar, temp.Combine("app"));
            Environment.SetEnvironmentVariable(AppPaths.DataDirectoryEnvVar, temp.Combine("data"));
            var paths = AppPaths.Create();
            paths.EnsureCreated();
            var store = new SettingsStore(paths);

            store.Save(new AppSettings { OutputRoot = AppPaths.LegacyDefaultOutputRoot });
            var remapped = store.Load().Settings;
            Assert.Equal(paths.DefaultOutputRoot, remapped.OutputRoot, ignoreCase: true);

            var customOutput = temp.Combine("custom-output");
            store.Save(new AppSettings { OutputRoot = customOutput });
            var kept = store.Load().Settings;
            Assert.Equal(customOutput, kept.OutputRoot, ignoreCase: true);
        }
        finally
        {
            Environment.SetEnvironmentVariable(AppPaths.BaseDirectoryEnvVar, previousBase);
            Environment.SetEnvironmentVariable(AppPaths.DataDirectoryEnvVar, previousData);
        }
    }

    [Fact]
    public void Migrate_MovesLegacyDataAndDefaultOutput_IntoSoftwareDirectory()
    {
        using var temp = new TestPaths();
        var previousBase = Environment.GetEnvironmentVariable(AppPaths.BaseDirectoryEnvVar);
        var previousData = Environment.GetEnvironmentVariable(AppPaths.DataDirectoryEnvVar);
        try
        {
            Environment.SetEnvironmentVariable(AppPaths.BaseDirectoryEnvVar, temp.Combine("app"));
            Environment.SetEnvironmentVariable(AppPaths.DataDirectoryEnvVar, null);
            var paths = AppPaths.Create();
            paths.EnsureCreated();

            var legacyData = temp.Combine("legacy-data");
            Directory.CreateDirectory(Path.Combine(legacyData, "logs"));
            File.WriteAllText(Path.Combine(legacyData, "settings.json"), "{\"theme\":\"Dark\"}");
            File.WriteAllText(Path.Combine(legacyData, "cover-overrides.json"), "{}");
            File.WriteAllText(Path.Combine(legacyData, "logs", "app.log"), "old log");

            var legacyOutput = temp.Combine("legacy-output");
            var oldScene = Path.Combine(legacyOutput, "RainyRoad [1283197874]", "scene.json");
            Directory.CreateDirectory(Path.GetDirectoryName(oldScene)!);
            File.WriteAllText(oldScene, "{\"scene\":true}");
            File.WriteAllText(Path.Combine(legacyOutput, "single.json"), "single");

            var result = LegacyLayoutMigrator.Migrate(paths, legacyData, legacyOutput);

            Assert.False(result.HasWarnings);
            Assert.Equal(2, result.Notes.Count);
            Assert.Equal("{\"theme\":\"Dark\"}", File.ReadAllText(paths.SettingsFile));
            Assert.Equal("{}", File.ReadAllText(paths.CoverOverridesFile));
            Assert.Equal("old log", File.ReadAllText(Path.Combine(paths.LogDirectory, "app.log")));
            Assert.False(Directory.Exists(legacyData));

            Assert.Equal("{\"scene\":true}", File.ReadAllText(
                Path.Combine(paths.DefaultOutputRoot, "RainyRoad [1283197874]", "scene.json")));
            Assert.Equal("single", File.ReadAllText(Path.Combine(paths.DefaultOutputRoot, "single.json")));
            Assert.False(Directory.Exists(legacyOutput));
        }
        finally
        {
            Environment.SetEnvironmentVariable(AppPaths.BaseDirectoryEnvVar, previousBase);
            Environment.SetEnvironmentVariable(AppPaths.DataDirectoryEnvVar, previousData);
        }
    }

    [Fact]
    public void Migrate_WhenOutputNameConflicts_PreservesBothCopiesAndReportsWarning()
    {
        using var temp = new TestPaths();
        var previousBase = Environment.GetEnvironmentVariable(AppPaths.BaseDirectoryEnvVar);
        var previousData = Environment.GetEnvironmentVariable(AppPaths.DataDirectoryEnvVar);
        try
        {
            Environment.SetEnvironmentVariable(AppPaths.BaseDirectoryEnvVar, temp.Combine("app"));
            Environment.SetEnvironmentVariable(AppPaths.DataDirectoryEnvVar, null);
            var paths = AppPaths.Create();
            paths.EnsureCreated();
            Directory.CreateDirectory(paths.DefaultOutputRoot);

            var conflictingName = "Same [1]";
            Directory.CreateDirectory(Path.Combine(paths.DefaultOutputRoot, conflictingName));
            File.WriteAllText(Path.Combine(paths.DefaultOutputRoot, conflictingName, "scene.json"), "new");

            var legacyOutput = temp.Combine("legacy-output");
            Directory.CreateDirectory(Path.Combine(legacyOutput, conflictingName));
            File.WriteAllText(Path.Combine(legacyOutput, conflictingName, "scene.json"), "old");
            Directory.CreateDirectory(Path.Combine(legacyOutput, "OnlyLegacy [2]"));
            File.WriteAllText(Path.Combine(legacyOutput, "OnlyLegacy [2]", "scene.json"), "moved");

            var result = LegacyLayoutMigrator.Migrate(paths, temp.Combine("no-legacy-data"), legacyOutput);

            Assert.True(result.HasWarnings);
            Assert.Single(result.Notes);
            Assert.Equal("new", File.ReadAllText(
                Path.Combine(paths.DefaultOutputRoot, conflictingName, "scene.json")));
            Assert.Equal("old", File.ReadAllText(
                Path.Combine(legacyOutput, conflictingName, "scene.json")));
            Assert.Equal("moved", File.ReadAllText(
                Path.Combine(paths.DefaultOutputRoot, "OnlyLegacy [2]", "scene.json")));
            Assert.False(Directory.Exists(Path.Combine(legacyOutput, "OnlyLegacy [2]")));
        }
        finally
        {
            Environment.SetEnvironmentVariable(AppPaths.BaseDirectoryEnvVar, previousBase);
            Environment.SetEnvironmentVariable(AppPaths.DataDirectoryEnvVar, previousData);
        }
    }
}
