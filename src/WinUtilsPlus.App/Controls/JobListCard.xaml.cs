using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinUtilsPlus.Core;

namespace WinUtilsPlus.App.Controls;

/// <summary>Every job since the app opened, shown when someone points at the progress circle.</summary>
public sealed partial class JobListCard : UserControl
{
    // A card can't scroll and has to fit the smallest window.
    private const int MaxRows = 8;

    public JobListCard()
    {
        InitializeComponent();
    }

    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        Workspace.Jobs.Changed += OnJobsChanged;
        Refresh();
    }

    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        Workspace.Jobs.Changed -= OnJobsChanged;
    }

    private void OnJobsChanged(object? sender, EventArgs args)
    {
        Refresh();
    }

    private void Refresh()
    {
        IReadOnlyList<Job> jobs = Workspace.Jobs.Jobs;
        Summary.Text = JobText.Summary(Workspace.Jobs);
        Rows.ItemsSource = jobs.OrderBy(Importance).Take(MaxRows).ToArray();
        int hidden = jobs.Count - MaxRows;
        More.Text = hidden > 0 ? Text.Format("MoreJobs", hidden) : "";
        More.Visibility = hidden > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private static int Importance(Job job)
    {
        return job.State switch
        {
            JobState.Running => 0,
            JobState.Failed => 1,
            JobState.Waiting => 2,
            _ => 3,
        };
    }
}
