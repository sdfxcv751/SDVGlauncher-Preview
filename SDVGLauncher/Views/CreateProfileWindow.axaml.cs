using Avalonia.Controls;
using Avalonia.Interactivity;
using SDVGLauncher.ViewModels;

namespace SDVGLauncher.Views;

public partial class CreateProfileWindow : Window
{
    private readonly MainViewModel? _vm;

    public CreateProfileWindow()
    {
        InitializeComponent();
    }

    public CreateProfileWindow(MainViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
    }

    private void Close_Click(object? sender, RoutedEventArgs e) => Close();

    private void CreateInstance_Click(object? sender, RoutedEventArgs e)
    {
        Close();
        _vm?.AddCommand.Execute(null);
    }

    private void Modpack_Click(object? sender, RoutedEventArgs e)
    {
        Close();
        _vm?.ImportModpackCommand.Execute(null);
    }

    private void Import_Click(object? sender, RoutedEventArgs e)
    {
        Close();
        _vm?.ImportModpackCommand.Execute(null);
    }

    private void OpenFolder_Click(object? sender, RoutedEventArgs e)
    {
        Close();
        _vm?.OpenRootFolderCommand.Execute(null);
    }

    private void Search_Click(object? sender, RoutedEventArgs e)
    {
        Close();
        _vm?.OpenCatalogSearchCommand.Execute(null);
    }
}
