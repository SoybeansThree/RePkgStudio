using System.IO;
using System.Windows;
using System.Windows.Threading;
using RePkgStudio.App.Services;
using RePkgStudio.App.ViewModels;
using RePkgStudio.App.Views;
using RePkgStudio.Core.Services;

namespace RePkgStudio.App;

public partial class App : Application
{
    private MainViewModel? _viewModel;
    private AppPaths? _paths;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnDispatcherUnhandledException;

        try
        {
            _paths = AppPaths.Create();

            LegacyMigrationResult? migration = null;
            if (!AppPaths.HasStorageOverride && !AppPaths.IsLegacyMigrationDisabled)
            {
                try
                {
                    migration = LegacyLayoutMigrator.Migrate(_paths);
                }
                catch (Exception ex)
                {
                    migration = new LegacyMigrationResult();
                    migration.Warnings.Add($"旧版本数据自动迁移失败：{ex.Message}");
                }
            }

            _paths.EnsureCreated();

            var settingsStore = new SettingsStore(_paths);
            var loaded = settingsStore.Load();
            // 把规范化后的输出目录（包括从旧“图片\RePKG Studio”迁来的路径）写回设置。
            settingsStore.Save(loaded.Settings);
            ThemeService.Apply(loaded.Settings.Theme);

            var coverStore = new CoverOverrideStore(_paths.CoverOverridesFile);
            var rePkgClient = new RePkgClient();
            var extractionService = new ExtractionService(rePkgClient);
            var scanner = new WallpaperScanner();
            var shell = new ShellService();
            var dialogs = new DialogService(shell);

            _viewModel = new MainViewModel(
                loaded,
                settingsStore,
                coverStore,
                rePkgClient,
                extractionService,
                scanner,
                dialogs,
                shell,
                _paths);

            var window = new MainWindow { DataContext = _viewModel };
            MainWindow = window;
            window.Show();

            await _viewModel.InitializeAsync();

            if (migration is { HasAnyMessage: true })
            {
                var message = string.Join(" ", migration.Notes.Concat(migration.Warnings));
                _viewModel.ShowNotice(
                    migration.HasWarnings ? Wpf.Ui.Controls.InfoBarSeverity.Warning : Wpf.Ui.Controls.InfoBarSeverity.Success,
                    "已切换到软件目录",
                    message);
            }
        }
        catch (Exception ex)
        {
            WriteFatalLog(ex);
            MessageBox.Show(
                "RePKG Studio 启动失败：\n" + ex.Message,
                "RePKG Studio",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(_paths?.LogDirectory ?? AppContext.BaseDirectory);
            var log = _paths?.LogFile ?? Path.Combine(AppContext.BaseDirectory, "RePkgStudio-error.log");
            File.AppendAllText(log, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] UI 未处理异常：{e.Exception}{Environment.NewLine}");
        }
        catch
        {
            // 记录日志失败时不再抛出
        }

        MessageBox.Show(
            "发生未处理的错误：\n" + e.Exception.Message + "\n\n操作已取消，程序会继续运行。",
            "RePKG Studio",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
        e.Handled = true;
    }

    private void WriteFatalLog(Exception ex)
    {
        try
        {
            Directory.CreateDirectory(_paths?.LogDirectory ?? AppContext.BaseDirectory);
            var log = _paths?.LogFile ?? Path.Combine(AppContext.BaseDirectory, "RePkgStudio-error.log");
            File.AppendAllText(log, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] 启动失败：{ex}{Environment.NewLine}");
        }
        catch
        {
            // 忽略日志写入失败
        }
    }
}
