using Avalonia.Controls;
using SDVGLauncher.ViewModels;

namespace SDVGLauncher.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        MainViewModel.OwnerWindow = this;
        Closing += OnWindowClosing;
    }

    private async void OnWindowClosing(object? sender, WindowClosingEventArgs e)
    {
        if (DataContext is MainViewModel viewModel)
            await viewModel.ShutdownAsync();
    }
}