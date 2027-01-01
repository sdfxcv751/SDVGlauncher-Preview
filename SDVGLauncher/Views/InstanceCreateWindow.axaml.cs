using Avalonia.Controls;
using Avalonia.Interactivity;
using SDVGLauncher.ViewModels;

namespace SDVGLauncher.Views;

public partial class InstanceCreateWindow : Window
{
    private readonly InstanceCreateViewModel? _vm;

    public InstanceCreateWindow()
    {
        InitializeComponent();
    }

    public InstanceCreateWindow(InstanceCreateViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
    }

    private void Create_Click(object? sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        if (!_vm.Validate()) return;
        Close(_vm);
    }

    private void Cancel_Click(object? sender, RoutedEventArgs e)
    {
        Close(null);
    }
}
