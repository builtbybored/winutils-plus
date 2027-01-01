using System.ComponentModel;

namespace WinUtilsPlus.Core;

public enum JobState
{
    Waiting,
    Running,
    Done,
    Skipped,
    Failed,
    Cancelled,
}

public enum JobProblem
{
    None,
    AlreadyInFormat,
    NotSupported,
    Damaged,
    Missing,
    CannotOpen,
    CannotSave,
    DiskFull,
    Unknown,
}

/// <summary>Something worth knowing about a result that did work.</summary>
public enum JobNote
{
    None,
    FirstFrame,
    FirstPage,
}

public sealed record JobResult(string Path, JobNote Note = JobNote.None);

/// <summary>Thrown by a tool to say why it can't finish a file.</summary>
public sealed class JobException(JobProblem problem, Exception? cause = null) : Exception(problem.ToString(), cause)
{
    public JobProblem Problem { get; } = problem;
}

/// <summary>One file going through one tool.</summary>
/// <param name="target">What the file is turned into, such as "JPG".</param>
/// <param name="work">Does the work and returns the result.</param>
public sealed class Job(SelectedFile file, string target, Func<CancellationToken, JobResult> work) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public SelectedFile File { get; } = file;

    public string Target { get; } = target;

    public JobState State { get; private set; }

    public JobProblem Problem { get; private set; }

    public string? ResultPath { get; private set; }

    public JobNote Note { get; private set; }

    public bool IsFinished => State is not (JobState.Waiting or JobState.Running);

    internal void Cancel()
    {
        Set(JobState.Cancelled);
    }

    internal async Task RunAsync(CancellationToken cancel)
    {
        Set(JobState.Running);
        try
        {
            (ResultPath, Note) = await Task.Run(() => work(cancel), cancel);
            Set(JobState.Done);
        }
        catch (OperationCanceledException)
        {
            Set(JobState.Cancelled);
        }
        catch (JobException error)
        {
            Problem = error.Problem;
            Set(Problem == JobProblem.AlreadyInFormat ? JobState.Skipped : JobState.Failed);
        }
        catch (Exception)
        {
            // One file must never stop the rest of the batch.
            Problem = JobProblem.Unknown;
            Set(JobState.Failed);
        }
    }

    private void Set(JobState state)
    {
        State = state;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
    }
}
