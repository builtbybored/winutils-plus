using WinUtilsPlus.App.Tools;
using WinUtilsPlus.Core;

namespace WinUtilsPlus.App.Launching;

/// <summary>Does what the right-click menu asks for, one action after another, without opening the app.</summary>
internal sealed class QuickJobs(Action<LaunchRequest> openApp)
{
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
        QuickCard card = new(jobs);
        card.Closed += (_, _) => FinishIfDone();
        card.OpenAppRequested += (_, left) => openApp(request with { StartsNow = false, Files = left });
        await jobs.RunAsync(files.Select(file => new Job(file, work.Target, cancel => work.Run(file, cancel)) { Tool = request.Tool! }));
        if (jobs.WasCancelled)
        {
            card.Close();
        }
        else if (jobs.Batch.All(job => job.State == JobState.Done))
        {
            card.ShowSaved();
        }
        else
        {
            card.ShowProblems();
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
