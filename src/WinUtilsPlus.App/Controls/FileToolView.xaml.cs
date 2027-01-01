using System.Collections.Specialized;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using WinUtilsPlus.App.Tools;
using WinUtilsPlus.Core;

namespace WinUtilsPlus.App.Controls;

/// <summary>How a tool that works on one file after another looks and runs. The tool adds its own options and work.</summary>
public sealed partial class FileToolView : UserControl
{
    public static readonly DependencyProperty OptionsProperty = DependencyProperty.Register(
        nameof(Options), typeof(UIElement), typeof(FileToolView), new PropertyMetadata(null));

    private ToolInfo? _tool;
    private bool _startsWhenLoaded;

    private FileSelection Files => Workspace.FilesOf(_tool?.Id);

    public FileToolView()
    {
        InitializeComponent();
    }

    public UIElement? Options
    {
        get => (UIElement?)GetValue(OptionsProperty);
        set => SetValue(OptionsProperty, value);
    }

    /// <summary>What the current options turn a file into. A file that already has that result is not done twice.</summary>
    public Func<string> Target { get; set; } = () => "";

    /// <summary>The name of the folder that several results share.</summary>
    public Func<string> FolderName { get; set; } = () => "";

    /// <summary>Makes one file's result. The last value says whether it goes in a folder of its own.</summary>
    public Func<SelectedFile, ResultFolder?, bool, Func<CancellationToken, JobResult>> Work { get; set; } =
        (_, _, _) => throw new InvalidOperationException();

    public void Show(ToolInfo tool)
    {
        _tool = tool;
        Tray.Tool = tool.Id;
        ToolIcon.Glyph = tool.Glyph;
        ToolTitle.Text = tool.DisplayName;
        RunButton.Content = tool.DisplayName;
    }

    /// <summary>Begins without waiting for the button, as soon as the page is on screen.</summary>
    public void Start()
    {
        if (IsLoaded)
        {
            _ = RunAsync();
        }
        else
        {
            _startsWhenLoaded = true;
        }
    }

    public void Refresh()
    {
        if (_tool is null)
        {
            return;
        }

        // Another tool can be at work. Its progress shows in the left bar, and this one waits for it.
        bool isAnyRunning = Workspace.Jobs.IsRunning;
        bool running = isAnyRunning && Workspace.Jobs.Tool == _tool.Id;
        RunButton.Visibility = running ? Visibility.Collapsed : Visibility.Visible;
        CancelButton.Visibility = running ? Visibility.Visible : Visibility.Collapsed;
        RunButton.IsEnabled = !isAnyRunning && Files.Items.Any(NeedsWork);
        OptionsHost.IsEnabled = !running;
        Summary.Text = running || (Workspace.Jobs.Tool == _tool.Id && Files.Items.Any(file => Workspace.Jobs.Find(file, _tool.Id) is not null))
            ? JobText.Summary(Workspace.Jobs)
            : "";
    }

    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        Workspace.Jobs.Changed += OnJobsChanged;
        ((INotifyCollectionChanged)Files.Items).CollectionChanged += OnFilesChanged;
        Refresh();
        if (_startsWhenLoaded)
        {
            _startsWhenLoaded = false;
            _ = RunAsync();
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        Workspace.Jobs.Changed -= OnJobsChanged;
        ((INotifyCollectionChanged)Files.Items).CollectionChanged -= OnFilesChanged;
    }

    private void OnJobsChanged(object? sender, EventArgs args)
    {
        Refresh();
    }

    private void OnFilesChanged(object? sender, NotifyCollectionChangedEventArgs args)
    {
        Refresh();
    }

    /// <summary>
    /// False when this file already has a result with these options, so pressing twice makes no copies,
    /// or when trying again can't help.
    /// </summary>
    private bool NeedsWork(SelectedFile file)
    {
        Job? job = Workspace.Jobs.Find(file, _tool!.Id);
        if (job is null)
        {
            return true;
        }

        if (job.Problem is JobProblem.NotSupported or JobProblem.Damaged or JobProblem.CannotCompress or JobProblem.Protected or JobProblem.OfficeFailed)
        {
            return false;
        }

        return job.Target != Target() || job.State switch
        {
            JobState.Skipped => false,
            JobState.Failed when job.Problem is JobProblem.CannotReachSize or JobProblem.NoText or JobProblem.TooLarge => false,
            JobState.Done => !File.Exists(job.ResultPath),
            _ => true,
        };
    }

    private async void OnRun(object sender, RoutedEventArgs args)
    {
        await RunAsync();
    }

    private async Task RunAsync()
    {
        SelectedFile[] files = [.. Files.Items.Where(NeedsWork)];
        if (files.Length == 0 || Workspace.Jobs.IsRunning)
        {
            return;
        }

        string target = Target();
        RunButton.IsEnabled = false;
        SavePlace? place = await SavePlace.ChooseAsync(XamlRoot, files[0], files.Length, FolderName());
        Refresh();
        if (place is null || Workspace.Jobs.IsRunning)
        {
            return;
        }

        Job[] jobs = [.. files.Select(file => new Job(file, target, Work(file, place.Folder, place.IsNewFolder)) { Tool = _tool!.Id })];
        CancelButton.IsEnabled = true;
        Task run = Workspace.Jobs.RunAsync(jobs);

        // The main button is gone while this runs, so keyboard users continue from Cancel.
        CancelButton.Focus(FocusState.Programmatic);
        await run;
        if (IsLoaded)
        {
            FrameworkElementAutomationPeer.FromElement(Summary)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }

        await place.OpenAsync(jobs);
    }

    private void OnCancel(object sender, RoutedEventArgs args)
    {
        // The file being worked on can take a moment to stop.
        CancelButton.IsEnabled = false;
        Workspace.Jobs.Cancel();
    }
}
