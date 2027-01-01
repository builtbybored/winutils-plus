using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using WinUtilsPlus.App.Launching;
using WinUtilsPlus.App.Tools;
using WinUtilsPlus.Core;

namespace WinUtilsPlus.App;

/// <summary>Opens the window, or works without one when the right-click menu already says everything.</summary>
public partial class App : Application
{
    private static readonly TimeSpan TimeForMoreFiles = TimeSpan.FromMilliseconds(400);

    // The next right-click is often soon, and Office needs a moment to close.
    private static readonly TimeSpan TimeToNextAction = TimeSpan.FromSeconds(5);

    private readonly DispatcherQueue _queue = DispatcherQueue.GetForCurrentThread();
    private readonly DispatcherQueueTimer _wait;
    private readonly DispatcherQueueTimer _rest;
    private readonly QuickJobs _quick;
    private MainWindow? _window;
    private LaunchRequest? _request;
    private bool _isClosing;

    public App()
    {
        InitializeComponent();
        DispatcherShutdownMode = DispatcherShutdownMode.OnExplicitShutdown;
        _wait = _queue.CreateTimer();
        _wait.Interval = TimeForMoreFiles;
        _wait.IsRepeating = false;
        _wait.Tick += (_, _) => Answer();
        _rest = _queue.CreateTimer();
        _rest.Interval = TimeToNextAction;
        _rest.IsRepeating = false;
        _rest.Tick += (_, _) => CloseIfIdle();
        _quick = new QuickJobs(Open);
        _quick.Finished += (_, _) => _rest.Start();
        Workspace.Jobs.Changed += (_, _) => CloseIfIdle();
    }

    private bool IsIdle => _window?.AppWindow.IsVisible != true && _request is null && !_quick.IsBusy && !_rest.IsRunning && !Workspace.Jobs.IsRunning;

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        LaunchRequest request = LaunchRequest.Parse(Environment.GetCommandLineArgs()[1..]);
        if (QuickWork.For(request) is null)
        {
            // Don't make people wait for the window while more files come in.
            Show();
        }

        Receive(request);
        Listen();
    }

    private void Listen()
    {
        SingleInstance.Listen(arguments => _queue.TryEnqueue(() => Receive(LaunchRequest.Parse(arguments))));
    }

    /// <summary>Does what the app was started for. Starts for the same action on other files are put together first.</summary>
    private void Receive(LaunchRequest request)
    {
        if (_request is not null && !_request.CanJoin(request))
        {
            Answer();
        }

        _request = _request is null ? request : _request with { Files = [.. _request.Files, .. request.Files] };
        _wait.Start();
    }

    private void Answer()
    {
        _wait.Stop();
        if (_request is not LaunchRequest request)
        {
            return;
        }

        _request = null;
        if (QuickWork.For(request) is QuickWork work)
        {
            _rest.Stop();
            _quick.Add(request, work);
        }
        else
        {
            Open(request);
        }
    }

    private void Open(LaunchRequest request)
    {
        _ = Show().OpenAsync(request);
    }

    private MainWindow Show()
    {
        if (_window is null)
        {
            _window = new MainWindow();
            _window.Hidden += (_, _) => CloseIfIdle();
            _ = FileExplorerMenu.ApplyAsync();
        }

        _window.Activate();
        return _window;
    }

    private async void CloseIfIdle()
    {
        if (_isClosing || !IsIdle)
        {
            return;
        }

        // Files that were handed over just now are in the queue ahead of this, so none gets lost.
        _isClosing = true;
        await SingleInstance.StopListeningAsync();
        _queue.TryEnqueue(() =>
        {
            _isClosing = false;
            if (IsIdle)
            {
                SingleInstance.Release();
                Exit();
            }
            else
            {
                Listen();
            }
        });
    }
}
