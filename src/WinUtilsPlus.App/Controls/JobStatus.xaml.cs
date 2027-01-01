using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinUtilsPlus.Core;

namespace WinUtilsPlus.App.Controls;

/// <summary>An icon and a few words that say how one file is going, with a moving bar while it is worked on.</summary>
public sealed partial class JobStatus : UserControl
{
    public static readonly DependencyProperty JobProperty = DependencyProperty.Register(
        nameof(Job), typeof(Job), typeof(JobStatus), new PropertyMetadata(null, OnJobChanged));

    public JobStatus()
    {
        InitializeComponent();
        Refresh();
    }

    public Job? Job
    {
        get => (Job?)GetValue(JobProperty);
        set => SetValue(JobProperty, value);
    }

    public void Refresh()
    {
        Visibility = Job is null ? Visibility.Collapsed : Visibility.Visible;
        bool running = Job?.State == JobState.Running;
        Bar.IsIndeterminate = running;
        Bar.Visibility = running ? Visibility.Visible : Visibility.Collapsed;
        if (Job is null)
        {
            return;
        }

        Words.Text = JobText.For(Job);
        (string glyph, string style) = Job.State switch
        {
            JobState.Done => ("\uE73E", "StatusGood"),
            JobState.Failed => ("\uE7BA", "StatusBad"),
            JobState.Skipped => ("\uE946", "StatusNeutral"),
            JobState.Cancelled => ("\uE711", "StatusNeutral"),
            JobState.Running => ("\uE895", "StatusNeutral"),
            _ => ("\uE823", "StatusNeutral"),
        };
        Icon.Glyph = glyph;
        Style = (Style)Application.Current.Resources[style];
    }

    private static void OnJobChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        ((JobStatus)sender).Refresh();
    }
}
