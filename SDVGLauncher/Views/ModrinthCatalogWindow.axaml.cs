using Avalonia.Controls;
using Avalonia.Input;
using SDVGLauncher.ViewModels;

namespace SDVGLauncher.Views;

public partial class ModrinthCatalogWindow : Window
{
    private readonly ModrinthCatalogViewModel? _vm;

    public ModrinthCatalogWindow()
    {
        InitializeComponent();
    }

    public ModrinthCatalogWindow(ModrinthCatalogViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        Opened += async (_, _) =>
        {
            if (_vm is not null) await _vm.InitializeAsync();
        };
    }

    private void SearchBox_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && _vm is not null)
        {
            _vm.SearchCommand.Execute(null);
            e.Handled = true;
        }
    }
}
