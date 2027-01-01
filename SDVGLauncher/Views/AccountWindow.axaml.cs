using Avalonia.Controls;
using Avalonia.Interactivity;
using SDVGLauncher.ViewModels;

namespace SDVGLauncher.Views;

public partial class AccountWindow : Window
{
    public AccountWindow()
    {
        InitializeComponent();
    }

    public AccountWindow(AccountViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
    }

    private void Close_Click(object? sender, RoutedEventArgs e) => Close();
}
