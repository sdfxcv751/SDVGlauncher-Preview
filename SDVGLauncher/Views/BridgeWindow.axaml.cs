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
            catch (System.Exception ex) {
                if (System.Environment.GetEnvironmentVariable("CI") == "true" &&
                    !string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("SDVG_CI_SMOKE_RESULT")))
                    System.Console.Error.WriteLine(ex);
                throw;
            }
            finally { await model.ShutdownAsync(); Close(); }
        };
    }
}
