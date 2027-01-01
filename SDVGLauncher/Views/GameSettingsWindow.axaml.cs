using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Interactivity;
using SDVGLauncher.ViewModels;

namespace SDVGLauncher.Views;

public partial class GameSettingsWindow : Window
{
    private readonly GameSettingsViewModel _vm;

    public GameSettingsWindow()
    {
        InitializeComponent();
        _vm = new GameSettingsViewModel();
        DataContext = _vm;
        Closing += OnClosing;
    }

    public GameSettingsWindow(GameSettingsViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        Closing += OnClosing;
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        _vm.Apply();
    }

    private void Close_Click(object? sender, RoutedEventArgs e)
    {
        _vm.Apply();
        Close();
    }
}
