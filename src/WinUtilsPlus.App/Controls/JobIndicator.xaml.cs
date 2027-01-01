using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using WinUtilsPlus.Core;

namespace WinUtilsPlus.App.Controls;

/// <summary>
/// The progress circle at the bottom of the left bar. It appears when someone leaves the tool page
/// during a job, and stays until they come back and see the result.
/// </summary>
public sealed partial class JobIndicator : UserControl
{
    private IReadOnlyList<Job> _seen = [];
    private string? _openTool;
    private bool _wasRunning;

    public JobIndicator()
    {
        InitializeComponent();
        Workspace.Jobs.Changed += (_, _) => Refresh();
        Refresh();
    }

    public event EventHandler? OpenRequested;

    /// <summary>The tool on screen. Its own page already shows how its jobs are going.</summary>
    public string? OpenTool
    {
        get => _openTool;
        set
        {
            _openTool = value;
            Refresh();
        }
    }

    private bool IsToolOpen => _openTool == Workspace.Jobs.Tool;

    private void Refresh()
    {
        JobQueue jobs = Workspace.Jobs;
        bool running = jobs.IsRunning;
        if (!running && IsToolOpen)
        {
            _seen = jobs.Batch;
        }

        bool visible = !IsToolOpen && jobs.Batch.Count > 0 && !ReferenceEquals(_seen, jobs.Batch);
        Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        if (!visible)
        {
            Ring.IsActive = false;
            _wasRunning = running;
            return;
        }

        int finished = jobs.FinishedInBatch;
        int failed = jobs.Batch.Count(job => job.State == JobState.Failed);
        Ring.IsActive = running;
        Ring.IsIndeterminate = finished == 0;
        Ring.Maximum = Math.Max(1, jobs.Batch.Count);
        Ring.Value = finished;
        Ring.Visibility = running ? Visibility.Visible : Visibility.Collapsed;
        DoneIcon.Visibility = !running && failed == 0 ? Visibility.Visible : Visibility.Collapsed;
        FailedIcon.Visibility = !running && failed > 0 ? Visibility.Visible : Visibility.Collapsed;
        Label.Text = running ? Text.Format("IndicatorRunning", finished, jobs.Batch.Count)
            : failed > 0 ? Text.Format("BatchFailed", failed)
            : Text.Get("IndicatorDone");
        AutomationProperties.SetName(OpenButton, Text.Format("IndicatorName", JobText.Summary(jobs), Text.Get($"Tool{jobs.Tool}")));

        if (_wasRunning && !running)
        {
            FrameworkElementAutomationPeer.FromElement(OpenButton)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }

        _wasRunning = running;
    }

    private void OnClick(object sender, RoutedEventArgs args)
    {
        OpenRequested?.Invoke(this, EventArgs.Empty);
    }
}
