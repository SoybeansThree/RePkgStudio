using System.Windows;
using Wpf.Ui.Controls;

namespace RePkgStudio.App.Views;

public partial class ConfirmDialog : FluentWindow
{
    public ConfirmDialog(string title, string message, string primaryText = "确定", string secondaryText = "取消")
    {
        InitializeComponent();
        Title = title;
        MessageText.Text = message;
        PrimaryButton.Content = primaryText;
        SecondaryButton.Content = secondaryText;
    }

    private void OnPrimaryClick(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }

    private void OnSecondaryClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
