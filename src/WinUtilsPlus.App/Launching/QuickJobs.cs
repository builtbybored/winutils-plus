using Microsoft.UI.Dispatching;
using WinUtilsPlus.App.Tools;
using WinUtilsPlus.Core;

namespace WinUtilsPlus.App.Launching;

/// <summary>Does what the right-click menu asks for, one action after another, without opening the app.</summary>
internal sealed class QuickJobs(Action<LaunchRequest> openApp)
{
    private static readonly TimeSpan TimeBeforeCard = TimeSpan.FromSeconds(2);

    private readonly Queue<(LaunchRequest Request, QuickWork Work)> _waiting = [];
    private bool _isRunning;

    /// <summary>Raised when nothing is left to do or to read.</summary>
    public event EventHandler? Finished;

    public bool IsBusy => _isRunning || QuickCard.IsAnyOpen;

    public async void Add(LaunchRequest request, QuickWork work)
    {
        _waiting.Enqueue((request, work));
        if (_isRunning)
        {
            return;
        }

        _isRunning = true;
        while (_waiting.TryDequeue(out (LaunchRequest Request, QuickWork Work) next))
        {
            await RunAsync(next.Request, next.Work);
        }

        _isRunning = false;
        FinishIfDone();
    }

    private async Task RunAsync(LaunchRequest request, QuickWork work)
    {
        SelectedFile[] files = await Task.Run(request.ReadFiles);
        JobQueue jobs = new();
        QuickCard? card = null;
        QuickCard Show()
        {
            QuickCard shown = new(jobs);
            shown.Closed += (_, _) => FinishIfDone();
            shown.OpenAppRequested += (_, left) => openApp(request with { StartsNow = false, Files = left });
            return shown;
        }

        // Most files are done before anyone would wonder, and then nothing needs to show.
        DispatcherQueueTimer timer = DispatcherQueue.GetForCurrentThread().CreateTimer();
        timer.Interval = TimeBeforeCard;
        timer.IsRepeating = false;
        timer.Tick += (_, _) => card = Show();
        timer.Start();
        await jobs.RunAsync(files.Select(file => new Job(file, work.Target, cancel => work.Run(file, cancel)) { Tool = request.Tool! }));
        timer.Stop();

        if (!jobs.WasCancelled && jobs.Batch.Any(job => job.State != JobState.Done))
        {
            (card ?? Show()).ShowProblems();
        }
        else
        {
            card?.Close();
        }
    }

    private void FinishIfDone()
    {
        if (!IsBusy)
        {
            Finished?.Invoke(this, EventArgs.Empty);
        }
    }
}
