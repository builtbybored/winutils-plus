using System.Collections.Specialized;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using WinUtilsPlus.App.Controls;
using WinUtilsPlus.App.Tools;
using WinUtilsPlus.Core;

namespace WinUtilsPlus.App.Pages;

public sealed partial class ConvertPage : Page
{
    public ConvertPage()
    {
        InitializeComponent();
    }

    private RadioButton Format => Formats.Children.Cast<RadioButton>().First(button => button.IsChecked == true);

    private string TargetName => (string)Format.Content;

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        ToolInfo tool = (ToolInfo)e.Parameter;
        ToolIcon.Glyph = tool.Glyph;
        ToolTitle.Text = tool.DisplayName;
        ConvertButton.Content = tool.DisplayName;
    }

    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        Workspace.Jobs.Changed += OnJobsChanged;
        ((INotifyCollectionChanged)Workspace.Files.Items).CollectionChanged += OnFilesChanged;
        Refresh();
    }

    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        Workspace.Jobs.Changed -= OnJobsChanged;
        ((INotifyCollectionChanged)Workspace.Files.Items).CollectionChanged -= OnFilesChanged;
    }

    private void OnJobsChanged(object? sender, EventArgs args)
    {
        Refresh();
    }

    private void OnFilesChanged(object? sender, NotifyCollectionChangedEventArgs args)
    {
        Refresh();
    }

    private void OnFormatChecked(object sender, RoutedEventArgs args)
    {
        if (IsLoaded)
        {
            Refresh();
        }
    }

    private void Refresh()
    {
        bool running = Workspace.Jobs.IsRunning;
        ConvertButton.Visibility = running ? Visibility.Collapsed : Visibility.Visible;
        CancelButton.Visibility = running ? Visibility.Visible : Visibility.Collapsed;
        ConvertButton.IsEnabled = !running && Workspace.Files.Items.Any(NeedsWork);
        foreach (RadioButton button in Formats.Children.Cast<RadioButton>())
        {
            button.IsEnabled = !running;
        }

        Summary.Text = running || Workspace.Files.Items.Count > 0 ? JobText.Summary(Workspace.Jobs) : "";
    }

    /// <summary>
    /// False when this file already has a result in the chosen format, so pressing twice makes no copies,
    /// or when trying again can't help.
    /// </summary>
    private bool NeedsWork(SelectedFile file)
    {
        Job? job = Workspace.Jobs.Find(file);
        if (job?.Problem is JobProblem.NotSupported or JobProblem.Animated or JobProblem.Damaged)
        {
            return false;
        }

        return job is null || job.Target != TargetName || job.State switch
        {
            JobState.Skipped => false,
            JobState.Done => !File.Exists(job.ResultPath),
            _ => true,
        };
    }

    private async void OnConvert(object sender, RoutedEventArgs args)
    {
        ImageTarget target = Enum.Parse<ImageTarget>((string)Format.Tag);
        string name = TargetName;
        SelectedFile[] files = [.. Workspace.Files.Items.Where(NeedsWork)];
        if (files.Length == 0)
        {
            return;
        }

        // Several results go into one new folder beside the first file.
        ResultFolder? folder = files.Length > 1
            ? new ResultFolder(Path.GetDirectoryName(files[0].FullPath) ?? files[0].FullPath, Text.Format("ResultFolderName", name))
            : null;
        Job[] jobs =
        [
            .. files.Select(file =>
                new Job(file, name, cancel => ImageConverter.Convert(file.FullPath, target, cancel, folder))),
        ];

        CancelButton.IsEnabled = true;
        Task run = Workspace.Jobs.RunAsync(jobs);

        // The Convert button is gone while this runs, so keyboard users continue from Cancel.
        CancelButton.Focus(FocusState.Programmatic);
        await run;
        if (IsLoaded)
        {
            FrameworkElementAutomationPeer.FromElement(Summary)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }

        if (!Workspace.Jobs.WasCancelled && jobs.FirstOrDefault(job => job.State == JobState.Done)?.ResultPath is string result)
        {
            await (folder is null
                ? ResultViewer.ShowFileAsync(result)
                : ResultViewer.ShowFolderAsync(Path.GetDirectoryName(result)!));
        }
    }

    private void OnCancel(object sender, RoutedEventArgs args)
    {
        // The file being worked on can take a moment to stop.
        CancelButton.IsEnabled = false;
        Workspace.Jobs.Cancel();
    }
}
