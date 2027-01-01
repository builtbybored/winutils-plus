using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using WinUtilsPlus.Core;

namespace WinUtilsPlus.App.Controls;

/// <summary>One file in the list, with how its job is going on pages that show jobs.</summary>
public sealed partial class FileRow : UserControl
{
    public static readonly DependencyProperty FileProperty = DependencyProperty.Register(
        nameof(File), typeof(SelectedFile), typeof(FileRow), new PropertyMetadata(null, OnChanged));

    public static readonly DependencyProperty ToolProperty = DependencyProperty.Register(
        nameof(Tool), typeof(string), typeof(FileRow), new PropertyMetadata(null, OnChanged));

    public FileRow()
    {
        InitializeComponent();
    }

    public event EventHandler? RemoveRequested;

    public SelectedFile? File
    {
        get => (SelectedFile?)GetValue(FileProperty);
        set => SetValue(FileProperty, value);
    }

    /// <summary>The tool whose job shows here, if any.</summary>
    public string? Tool
    {
        get => (string?)GetValue(ToolProperty);
        set => SetValue(ToolProperty, value);
    }

    private static void OnChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        ((FileRow)sender).Refresh();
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
        if (File is not SelectedFile file)
        {
            return;
        }

        Job? job = Workspace.Jobs.Find(file) is Job latest && latest.Tool == Tool ? latest : null;
        Status.Job = job;
        Status.Refresh();
        Size.Text = FileTray.DetailFor(file.Size, file.Kind);
        ShowButton.Visibility = job?.State == JobState.Done ? Visibility.Visible : Visibility.Collapsed;
        AutomationProperties.SetName(Details, job is null ? file.Name : $"{file.Name}, {JobText.For(job)}");
        AutomationProperties.SetName(ShowButton, Text.Format("ShowResultOf", file.Name));
        AutomationProperties.SetName(RemoveButton, Text.Format("RemoveFile", file.Name));
    }

    private void OnRemove(object sender, RoutedEventArgs args)
    {
        RemoveRequested?.Invoke(this, EventArgs.Empty);
    }

    private async void OnShowResult(object sender, RoutedEventArgs args)
    {
        if (Status.Job?.ResultPath is string path)
        {
            await ResultViewer.ShowFileAsync(path);
        }
    }
}
