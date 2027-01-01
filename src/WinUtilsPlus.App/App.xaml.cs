using Microsoft.UI.Xaml;
using WinUtilsPlus.App.Launching;
using WinUtilsPlus.Core;

namespace WinUtilsPlus.App;

public partial class App : Application
{
    private MainWindow? _window;

    public App()
    {
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        MainWindow window = new();
        _window = window;
        window.Activate();
        window.Receive(LaunchRequest.Parse(Environment.GetCommandLineArgs()[1..]));
        SingleInstance.Listen(arguments =>
            window.DispatcherQueue.TryEnqueue(() => window.Receive(LaunchRequest.Parse(arguments))));
        _ = FileExplorerMenu.ApplyAsync();
    }
}
