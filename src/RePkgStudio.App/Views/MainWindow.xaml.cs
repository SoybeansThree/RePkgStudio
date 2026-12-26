using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using RePkgStudio.App.ViewModels;
using Wpf.Ui.Controls;

namespace RePkgStudio.App.Views;

public partial class MainWindow : FluentWindow
{
    private bool _closingApproved;
    private bool _shutdownStarted;

    public MainWindow()
    {
        InitializeComponent();
        Closing += OnClosing;
        PreviewKeyDown += OnPreviewKeyDown;
    }

    private MainViewModel? ViewModel => DataContext as MainViewModel;

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (ViewModel is null)
        {
            return;
        }

        if (e.Key == Key.F5 || (e.Key == Key.R && Keyboard.Modifiers == ModifierKeys.Control))
        {
            if (ViewModel.ScanCommand.CanExecute(null))
            {
                ViewModel.ScanCommand.Execute(null);
            }

            e.Handled = true;
        }
    }

    private async void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_closingApproved || ViewModel is null)
        {
            return;
        }

        e.Cancel = true;
        if (_shutdownStarted)
        {
            return;
        }

        _shutdownStarted = true;
        try
        {
            await ViewModel.ShutdownAsync();
        }
        catch (Exception ex)
        {
            // 关闭阶段不再弹窗打扰用户，只记录清理失败。
            MainViewModel.Log($"关闭窗口时清理失败：{ex.Message}");
        }
        finally
        {
            _closingApproved = true;
            // 当前仍在 Closing 事件调用栈内：直接 Close() 会被 WPF 判为“窗口关闭期间再次关闭”
            // 并抛出 InvalidOperationException；排队到下一个调度周期再真正关闭。
            _ = Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(Close));
        }
    }
}
