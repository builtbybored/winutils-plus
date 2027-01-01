namespace WinUtilsPlus.Core;

/// <summary>
/// Runs jobs one after another in the background and remembers them until the app closes.
/// Call it from one thread. <see cref="Changed"/> is raised on that same thread, so a screen can use it directly.
/// </summary>
public sealed class JobQueue
{
    private readonly List<Job> _jobs = [];
    private List<Job> _batch = [];
    private CancellationTokenSource? _cancel;

    public event EventHandler? Changed;

    /// <summary>Every job, oldest first. A file appears once for each tool, with its latest job.</summary>
    public IReadOnlyList<Job> Jobs => _jobs;

    public bool IsRunning => _cancel is not null;

    /// <summary>Whether the latest batch was stopped with <see cref="Cancel"/>.</summary>
    public bool WasCancelled { get; private set; }

    /// <summary>The tool that was used most recently.</summary>
    public string Tool => _batch.Count == 0 ? "" : _batch[0].Tool;

    /// <summary>The jobs started together most recently.</summary>
    public IReadOnlyList<Job> Batch => _batch;

    public int FinishedInBatch => _batch.Count(job => job.IsFinished);

    /// <summary>The job for this entry in the list. A file that was removed and added again starts fresh.</summary>
    public Job? Find(SelectedFile file, string tool)
    {
        return _jobs.Find(job => ReferenceEquals(job.File, file) && job.Tool == tool);
    }

    public async Task RunAsync(IEnumerable<Job> jobs)
    {
        if (IsRunning)
        {
            throw new InvalidOperationException("Jobs are already running.");
        }

        List<Job> batch = [.. jobs];
        if (batch.Count == 0)
        {
            return;
        }

        _jobs.RemoveAll(old => batch.Exists(job => job.Tool == old.Tool && IsSameFile(job.File, old.File)));
        _jobs.AddRange(batch);
        _batch = batch;
        WasCancelled = false;
        using CancellationTokenSource cancel = new();
        _cancel = cancel;
        foreach (Job job in batch)
        {
            job.PropertyChanged += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
        }

        Changed?.Invoke(this, EventArgs.Empty);
        try
        {
            foreach (Job job in batch)
            {
                if (job.State == JobState.Waiting)
                {
                    await job.RunAsync(cancel.Token);
                }
            }
        }
        finally
        {
            _cancel = null;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Stops the current job and every waiting one. Finished results are kept.</summary>
    public void Cancel()
    {
        WasCancelled = IsRunning;
        _cancel?.Cancel();
        foreach (Job job in _batch.Where(job => job.State == JobState.Waiting))
        {
            job.Cancel();
        }
    }

    /// <summary>Takes a file out of the queue if its job has not started.</summary>
    public void CancelWaiting(SelectedFile file, string tool)
    {
        if (Find(file, tool) is { State: JobState.Waiting } job)
        {
            job.Cancel();
        }
    }

    private static bool IsSameFile(SelectedFile one, SelectedFile other)
    {
        return string.Equals(one.FullPath, other.FullPath, StringComparison.OrdinalIgnoreCase);
    }
}
