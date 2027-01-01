using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using SDVGLauncher.ViewModels;
using SDVGLauncher.Views;

namespace SDVGLauncher;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var model = new MainViewModel();
            desktop.MainWindow = desktop.Args is ["--electron"]
                ? new BridgeWindow(model)
                : new MainWindow { DataContext = model };
        }

        base.OnFrameworkInitializationCompleted();
    }
}
