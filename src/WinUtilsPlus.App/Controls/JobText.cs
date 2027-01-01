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
            JobState.Running => Text.Format($"JobRunning{job.Tool}", job.Target),
            JobState.Done when job.ResultSize is long after && job.File.Size is long before and > 0 => Text.Format(
                "JobDoneSmaller", Path.GetFileName(job.ResultPath)!, FileSize.Format(after), (int)Math.Round(100 - (100d * after / before))),
            JobState.Done when job.ResultFiles > 1 => Text.Format(
                "SavedFiles", job.ResultFiles, Path.GetFileName(Path.GetDirectoryName(job.ResultPath))!),
            JobState.Done => Text.Format($"JobDone{job.Note}", Path.GetFileName(job.ResultPath)!),
            JobState.Skipped when job.Problem != JobProblem.AlreadyInFormat => Text.Get($"Problem{job.Problem}"),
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
