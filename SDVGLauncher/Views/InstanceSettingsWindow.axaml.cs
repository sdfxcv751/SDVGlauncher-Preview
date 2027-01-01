using Avalonia.Controls;
using Avalonia.Interactivity;
using SDVGLauncher.ViewModels;

namespace SDVGLauncher.Views;

public partial class InstanceSettingsWindow : Window
{
    private readonly InstanceSettingsViewModel? _vm;

    public InstanceSettingsWindow()
    {
        InitializeComponent();
    }

    public InstanceSettingsWindow(InstanceSettingsViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
    }

    private void Save_Click(object? sender, RoutedEventArgs e)
    {
        _vm?.Apply();
        Close(true);
    }

    private void Cancel_Click(object? sender, RoutedEventArgs e)
    {
        Close(false);
    }
}
