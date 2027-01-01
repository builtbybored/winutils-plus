using System.Collections.Specialized;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using WinUtilsPlus.App.Controls;
using WinUtilsPlus.App.Tools;
using WinUtilsPlus.Core;
using WinUtilsPlus.Core.Converting;

namespace WinUtilsPlus.App.Pages;

public sealed partial class ConvertPage : Page
{
    public ConvertPage()
    {
        InitializeComponent();
        JpgChoice.Content = Formats.Jpg;
        PngChoice.Content = Formats.Png;
        WebPChoice.Content = Formats.WebP;
        PdfChoice.Content = Formats.Pdf;
        JpgChoice.IsChecked = true;
    }

    private FileFormat Target => (FileFormat)Choices.Children.OfType<RadioButton>().First(choice => choice.IsChecked == true).Content;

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

    private void OnMoreOpening(object? sender, object args)
    {
        Picker.Show(FileConverter.Default.Map.TargetsFor(Workspace.Files.Items));
    }

    private void OnFormatPicked(object? sender, FileFormat format)
    {
        MoreFlyout.Hide();
        RadioButton? choice = Choices.Children.OfType<RadioButton>()
            .FirstOrDefault(choice => choice != OtherChoice && format.Equals(choice.Content));
        if (choice is null)
        {
            // Formats from the list get a button of their own beside the everyday ones.
            choice = OtherChoice;
            OtherChoice.Content = format;
            OtherChoice.Visibility = Visibility.Visible;
        }

        choice.IsChecked = true;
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
        foreach (Control choice in Choices.Children.Cast<Control>())
        {
            choice.IsEnabled = !running;
        }

        Hint.Text = Target == Formats.Gif ? Text.Get("HintGif") : Target == Formats.Ico ? Text.Get("HintIco") : "";

        Summary.Text = running || Workspace.Files.Items.Count > 0 ? JobText.Summary(Workspace.Jobs) : "";
    }

    /// <summary>
    /// False when this file already has a result in the chosen format, so pressing twice makes no copies,
    /// or when trying again can't help.
    /// </summary>
    private bool NeedsWork(SelectedFile file)
    {
        Job? job = Workspace.Jobs.Find(file);
        if (job?.Problem is JobProblem.NotSupported or JobProblem.Damaged)
        {
            return false;
        }

        return job is null || job.Target != Target.Name || job.State switch
        {
            JobState.Skipped => false,
            JobState.Done => !File.Exists(job.ResultPath),
            _ => true,
        };
    }

    private async void OnConvert(object sender, RoutedEventArgs args)
    {
        FileFormat target = Target;
        AppSettings settings = Workspace.Settings;
        string? chosen = null;
        if (settings.SaveTo != SaveChoice.Original)
        {
            // Ask as well when the saved folder is gone, such as on a USB drive that was taken out.
            ConvertButton.IsEnabled = false;
            chosen = settings.SaveTo == SaveChoice.Folder && Directory.Exists(settings.SaveFolder)
                ? settings.SaveFolder
                : await FolderPrompt.AskAsync(XamlRoot);
            Refresh();
            if (chosen is null)
            {
                return;
            }
        }

        SelectedFile[] files = [.. Workspace.Files.Items.Where(NeedsWork)];
        if (files.Length == 0)
        {
            return;
        }

        bool grouped = files.Length > 1 && settings.GroupResults;
        string parent = chosen ?? Path.GetDirectoryName(files[0].FullPath) ?? files[0].FullPath;
        ResultFolder? folder = grouped ? new ResultFolder(parent, Text.Format("ResultFolderName", target.Name))
            : chosen is not null ? new ResultFolder(chosen)
            : null;
        Job[] jobs =
        [
            .. files.Select(file =>
                new Job(file, target.Name, cancel => FileConverter.Default.Convert(file.FullPath, target, cancel, folder))),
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

        if (settings.OpenWhenDone && !Workspace.Jobs.WasCancelled
            && jobs.FirstOrDefault(job => job.State == JobState.Done)?.ResultPath is string result)
        {
            await (grouped
                ? ResultViewer.ShowFolderAsync(Path.GetDirectoryName(result)!)
                : ResultViewer.ShowFileAsync(result));
        }
    }

    private void OnCancel(object sender, RoutedEventArgs args)
    {
        // The file being worked on can take a moment to stop.
        CancelButton.IsEnabled = false;
        Workspace.Jobs.Cancel();
    }
}
