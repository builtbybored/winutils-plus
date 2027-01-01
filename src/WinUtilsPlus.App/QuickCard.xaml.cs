using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.Graphics;
using WinUtilsPlus.App.Controls;
using WinUtilsPlus.Core;

namespace WinUtilsPlus.App;

/// <summary>A small window at the bottom right that shows how a right-click action is going, and what went wrong.</summary>
public sealed partial class QuickCard : Window
{
    private const int CardWidth = 380;
    private const int FirstHeight = 150;
    private const int Gap = 12;
    private const int MostProblems = 3;

    private static readonly List<QuickCard> AllOpen = [];

    private readonly JobQueue _jobs;

    public QuickCard(JobQueue jobs)
    {
        InitializeComponent();
        _jobs = jobs;
        Title = Text.Get("AppName");
        Root.RequestedTheme = Workspace.Theme;
        OverlappedPresenter presenter = OverlappedPresenter.Create();
        presenter.SetBorderAndTitleBar(hasBorder: true, hasTitleBar: false);
        presenter.IsResizable = presenter.IsMaximizable = presenter.IsMinimizable = false;
        presenter.IsAlwaysOnTop = true;
        AppWindow.SetPresenter(presenter);
        AllOpen.Add(this);
        jobs.Changed += OnJobsChanged;
        Closed += OnClosed;
        Refresh();
        Place(FirstHeight);

        // Typing goes on in the window the person is using.
        AppWindow.Show(activateWindow: false);
    }

    /// <summary>Carries the files that have no result yet.</summary>
    public event EventHandler<IReadOnlyList<string>>? OpenAppRequested;

    public static bool IsAnyOpen => AllOpen.Count > 0;

    public void ShowProblems()
    {
        Job[] left = [.. _jobs.Batch.Where(job => job.State != JobState.Done)];
        Heading.Text = JobText.Summary(_jobs);
        Count.Text = "";
        FileName.Visibility = Progress.Visibility = CancelButton.Visibility = Visibility.Collapsed;
        Problems.Visibility = CloseButton.Visibility = OpenButton.Visibility = Visibility.Visible;
        foreach (Job job in left.Take(MostProblems))
        {
            Problems.Children.Add(LineOf(Text.Format("QuickProblem", job.File.Name, JobText.For(job))));
        }

        if (left.Length > MostProblems)
        {
            Problems.Children.Add(LineOf(Text.Format("QuickMore", left.Length - MostProblems)));
        }

        // The card never takes the keyboard, so tell screen readers about it.
        string words = string.Join(". ", Problems.Children.Cast<TextBlock>().Select(line => line.Text).Prepend(Heading.Text));
        FrameworkElementAutomationPeer.CreatePeerForElement(Heading).RaiseNotificationEvent(
            AutomationNotificationKind.ActionAborted, AutomationNotificationProcessing.ImportantMostRecent, words, "QuickProblems");
    }

    private static TextBlock LineOf(string words)
    {
        return new TextBlock
        {
            Text = words,
            TextWrapping = TextWrapping.Wrap,
            Style = (Style)Application.Current.Resources["SecondaryText"],
        };
    }

    private void OnJobsChanged(object? sender, EventArgs args)
    {
        Refresh();
    }

    private void Refresh()
    {
        if (_jobs.Batch.FirstOrDefault(job => job.State == JobState.Running) is not Job job)
        {
            return;
        }

        int count = _jobs.Batch.Count;
        Heading.Text = JobText.For(job);
        Count.Text = count > 1 ? Text.Format("BatchRunning", _jobs.FinishedInBatch, count) : "";
        FileName.Text = job.File.Name;
        Progress.IsIndeterminate = count == 1;
        Progress.Maximum = count;
        Progress.Value = _jobs.FinishedInBatch;
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs args)
    {
        Place(Math.Ceiling(args.NewSize.Height));
    }

    /// <summary>Puts the card at the bottom right, above any others.</summary>
    private void Place(double height)
    {
        // Window sizes are in screen pixels, so allow for display scaling.
        double scale = Root.XamlRoot?.RasterizationScale ?? 1;
        RectInt32 screen = DisplayArea.Primary.WorkArea;
        int gap = (int)(Gap * scale);
        int below = AllOpen.TakeWhile(card => card != this).Sum(card => card.AppWindow.Size.Height + gap);

        // ResizeClient leaves room for a title bar even when there is none.
        SizeInt32 outer = AppWindow.Size;
        SizeInt32 inner = AppWindow.ClientSize;
        SizeInt32 size = new(
            (int)(CardWidth * scale) + outer.Width - inner.Width,
            (int)Math.Ceiling(height * scale) + outer.Height - inner.Height);
        AppWindow.Resize(size);
        AppWindow.Move(new PointInt32(
            screen.X + screen.Width - size.Width - gap,
            Math.Max(screen.Y, screen.Y + screen.Height - size.Height - gap - below)));
    }

    private void OnCancel(object sender, RoutedEventArgs args)
    {
        // The file being worked on can take a moment to stop.
        CancelButton.IsEnabled = false;
        _jobs.Cancel();
    }

    private void OnClose(object sender, RoutedEventArgs args)
    {
        Close();
    }

    private void OnOpen(object sender, RoutedEventArgs args)
    {
        OpenAppRequested?.Invoke(this, [.. _jobs.Batch.Where(job => job.State != JobState.Done).Select(job => job.File.FullPath)]);
        Close();
    }

    private void OnEscape(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        if (_jobs.IsRunning)
        {
            _jobs.Cancel();
        }
        else
        {
            Close();
        }
    }

    private void OnClosed(object sender, WindowEventArgs args)
    {
        _jobs.Changed -= OnJobsChanged;
        AllOpen.Remove(this);

        // Closing it some other way, such as with Alt + F4, means stop.
        _jobs.Cancel();
    }
}
