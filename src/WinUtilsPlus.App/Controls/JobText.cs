using WinUtilsPlus.Core;

namespace WinUtilsPlus.App.Controls;

/// <summary>Says in plain words how jobs are going.</summary>
internal static class JobText
{
    public static string For(Job job)
    {
        return job.State switch
        {
            JobState.Waiting => Text.Get("JobWaiting"),
            JobState.Running => Text.Format("JobRunning", job.Target),
            JobState.Done => Text.Format($"JobDone{job.Note}", Path.GetFileName(job.ResultPath)!),
            JobState.Skipped => Text.Format("JobSkipped", job.Target),
            JobState.Cancelled => Text.Get("JobCancelled"),
            _ => Text.Get($"Problem{job.Problem}"),
        };
    }

    /// <summary>Such as "3 of 8 done" while running, then "7 saved, 1 failed".</summary>
    public static string Summary(JobQueue jobs)
    {
        if (jobs.IsRunning)
        {
            return Text.Format("BatchRunning", jobs.FinishedInBatch, jobs.Batch.Count);
        }

        (JobState State, string Words)[] parts =
        [
            (JobState.Done, "BatchSaved"),
            (JobState.Skipped, "BatchSkipped"),
            (JobState.Failed, "BatchFailed"),
            (JobState.Cancelled, "BatchCancelled"),
        ];
        return string.Join(", ", parts
            .Select(part => (part.Words, Count: jobs.Batch.Count(job => job.State == part.State)))
            .Where(part => part.Count > 0)
            .Select(part => Text.Format(part.Words, part.Count)));
    }
}
