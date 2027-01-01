using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WinUtilsPlus.Core.Tests;

[TestClass]
public class JobQueueTests
{
    [TestMethod]
    public async Task One_failed_file_does_not_stop_the_rest()
    {
        JobQueue queue = new();
        Job broken = NewJob("a", _ => throw new JobException(JobProblem.Damaged));
        Job surprise = NewJob("b", _ => throw new InvalidOperationException());
        Job skipped = NewJob("c", _ => throw new JobException(JobProblem.AlreadyInFormat));
        Job good = NewJob("d", _ => "result");

        await queue.RunAsync([broken, surprise, skipped, good]);

        Assert.AreEqual((JobState.Failed, JobProblem.Damaged), (broken.State, broken.Problem));
        Assert.AreEqual((JobState.Failed, JobProblem.Unknown), (surprise.State, surprise.Problem));
        Assert.AreEqual(JobState.Skipped, skipped.State);
        Assert.AreEqual((JobState.Done, "result"), (good.State, good.ResultPath));
        Assert.AreEqual(4, queue.FinishedInBatch);
        Assert.IsFalse(queue.IsRunning);
    }

    [TestMethod]
    public async Task Cancelling_keeps_finished_files_and_stops_the_rest()
    {
        JobQueue queue = new();
        using ManualResetEventSlim started = new();
        Job finished = NewJob("a", _ => "result");
        Job running = NewJob("b", cancel =>
        {
            started.Set();
            cancel.WaitHandle.WaitOne();
            cancel.ThrowIfCancellationRequested();
            return "";
        });
        Job waiting = NewJob("c", _ => "never");

        Task run = queue.RunAsync([finished, running, waiting]);
        await Task.Run(() => started.Wait(TimeSpan.FromSeconds(10)));
        Assert.IsTrue(queue.IsRunning);
        queue.Cancel();
        await run;

        Assert.AreEqual(JobState.Done, finished.State);
        Assert.AreEqual(JobState.Cancelled, running.State);
        Assert.AreEqual(JobState.Cancelled, waiting.State);
        Assert.IsNull(waiting.ResultPath);
    }

    [TestMethod]
    public async Task A_file_taken_out_while_waiting_is_not_processed()
    {
        JobQueue queue = new();
        Job second = NewJob("b", _ => "never");
        Job first = NewJob("a", _ => "result");
        first.PropertyChanged += (_, _) => queue.CancelWaiting(second.File, second.Tool);

        await queue.RunAsync([first, second]);

        Assert.AreEqual(JobState.Done, first.State);
        Assert.AreEqual(JobState.Cancelled, second.State);
    }

    [TestMethod]
    public async Task Earlier_jobs_are_remembered_and_a_repeated_file_is_listed_once()
    {
        JobQueue queue = new();
        await queue.RunAsync([NewJob("a", _ => "1"), NewJob("b", _ => "2")]);
        Job again = NewJob("A", _ => "3");

        await queue.RunAsync([again]);

        Assert.HasCount(2, queue.Jobs);
        Assert.AreSame(again, queue.Find(again.File, again.Tool));
        Assert.IsNull(queue.Find(File("a"), again.Tool), "A file that was added again starts fresh.");
        Assert.HasCount(1, queue.Batch);
    }

    [TestMethod]
    public async Task Each_tool_keeps_its_own_result_for_a_file()
    {
        JobQueue queue = new();
        Job compressed = NewJob("a", _ => "1", "Compress");
        Job converted = new(compressed.File, "JPG", _ => new JobResult("2")) { Tool = "Convert" };

        await queue.RunAsync([compressed]);
        await queue.RunAsync([converted]);

        Assert.AreSame(compressed, queue.Find(compressed.File, "Compress"));
        Assert.AreSame(converted, queue.Find(compressed.File, "Convert"));
        Assert.IsNull(queue.Find(compressed.File, "EditPdf"));
    }

    private static Job NewJob(string name, Func<CancellationToken, string> work, string tool = "Convert")
    {
        return new Job(File(name), "JPG", cancel => new JobResult(work(cancel))) { Tool = tool };
    }

    private static SelectedFile File(string name)
    {
        return new SelectedFile($@"C:\files\{name}", name, 1, FileKind.Image);
    }
}
