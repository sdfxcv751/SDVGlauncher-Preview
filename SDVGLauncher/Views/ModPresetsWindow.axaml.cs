using Avalonia.Controls;
using Avalonia.Interactivity;
using SDVGLauncher.ViewModels;

namespace SDVGLauncher.Views;

public partial class ModPresetsWindow : Window
{
    public ModPresetsWindow()
    {
        InitializeComponent();
    }

    public ModPresetsWindow(ModPresetsViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
    }

    private void Close_Click(object? sender, RoutedEventArgs e) => Close();
}
