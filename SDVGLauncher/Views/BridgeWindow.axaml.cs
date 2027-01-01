using Avalonia.Controls;
using SDVGLauncher.ViewModels;

namespace SDVGLauncher.Views;

public partial class BridgeWindow : Window
{
    public BridgeWindow() => InitializeComponent();

    public BridgeWindow(MainViewModel model) : this()
    {
        MainViewModel.OwnerWindow = this;
        Opened += async (_, _) =>
        {
            try { await model.ServeDesktopAsync(); }
            finally { await model.ShutdownAsync(); Close(); }
        };
    }
}
