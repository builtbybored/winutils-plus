using System.Collections.Specialized;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;
using Windows.ApplicationModel.DataTransfer;
using WinUtilsPlus.Core;

namespace WinUtilsPlus.App.Controls;

/// <summary>Where files are dropped, listed, added and removed. Every page shows the same files.</summary>
public sealed partial class FileTray : UserControl
{
    private static FileSelection Files => Workspace.Files;

    public FileTray()
    {
        InitializeComponent();
        Refresh();
    }

    /// <summary>The tool whose jobs show beside the files, if any.</summary>
    public string? Tool { get; set; }

    /// <summary>How much room the drop area takes while there are no files.</summary>
    public double EmptyHeight
    {
        get => EmptyView.Height;
        set => EmptyView.Height = Math.Max(value, EmptyView.MinHeight);
    }

    public static string GlyphFor(FileKind kind)
    {
        return kind switch
        {
            FileKind.Image => "\uE8B9",
            FileKind.Pdf => "\uEA90",
            FileKind.Video => "\uE714",
            FileKind.Audio => "\uE8D6",
            FileKind.Document => "\uE8A5",
            FileKind.Folder => "\uE8B7",
            _ => "\uE7C3",
        };
    }

    public static string DetailFor(long? size, FileKind kind)
    {
        return size is long bytes ? FileSize.Format(bytes) : Text.Get(kind == FileKind.Folder ? "Folder" : "CannotRead");
    }

    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        // Only a list on screen may follow the files. Changing them under a list that has left the screen crashes the app.
        FileRows.ItemsSource = Files.Items;
        ((INotifyCollectionChanged)Files.Items).CollectionChanged += OnFilesChanged;
        Refresh();
    }

    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        ((INotifyCollectionChanged)Files.Items).CollectionChanged -= OnFilesChanged;
        FileRows.ItemsSource = null;
    }

    private void OnFilesChanged(object? sender, NotifyCollectionChangedEventArgs args)
    {
        Refresh();
    }

    private void Refresh()
    {
        int count = Files.Items.Count;
        EmptyView.Visibility = count == 0 ? Visibility.Visible : Visibility.Collapsed;
        FilledView.Visibility = count == 0 ? Visibility.Collapsed : Visibility.Visible;
        Summary.Text = Text.Format(count == 1 ? "SummaryOne" : "SummaryMany", count, FileSize.Format(Files.TotalSize));
    }

    private async void OnChooseFiles(object sender, RoutedEventArgs args)
    {
        Button button = (Button)sender;
        button.IsEnabled = false;
        try
        {
            FileOpenPicker picker = new(XamlRoot.ContentIslandEnvironment.AppWindowId);
            picker.FileTypeFilter.Add("*");
            await AddAsync((await picker.PickMultipleFilesAsync()).Select(file => file.Path));
        }
        finally
        {
            button.IsEnabled = true;
            FocusMainAction();
        }
    }

    private async Task AddAsync(IEnumerable<string> paths)
    {
        string[] list = [.. paths.Where(path => path.Length > 0)];
        Files.Add(await Task.Run(() => list.Select(SelectedFile.Read).ToArray()));
        Announce();
    }

    private void OnRowPrepared(ItemsRepeater sender, ItemsRepeaterElementPreparedEventArgs args)
    {
        ((FileRow)args.Element).Tool = Tool;
    }

    private void OnRemove(object? sender, EventArgs args)
    {
        if (((FileRow)sender!).File is not SelectedFile file)
        {
            return;
        }

        Workspace.Jobs.CancelWaiting(file);
        Files.Remove(file);
        FocusMainAction();
        Announce();
    }

    private void OnClear(object sender, RoutedEventArgs args)
    {
        foreach (SelectedFile file in Files.Items)
        {
            Workspace.Jobs.CancelWaiting(file);
        }

        Files.Clear();
        FocusMainAction();
    }

    private void FocusMainAction()
    {
        // The button that was used may be gone now, so give keyboard users a clear place to continue.
        (Files.Items.Count == 0 ? ChooseButton : AddButton).Focus(FocusState.Programmatic);
    }

    private void Announce()
    {
        FrameworkElementAutomationPeer.FromElement(Summary)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    private void OnDragOver(object sender, DragEventArgs args)
    {
        bool hasFiles = args.DataView.Contains(StandardDataFormats.StorageItems);
        args.AcceptedOperation = hasFiles ? DataPackageOperation.Copy : DataPackageOperation.None;
        DropHighlight.Visibility = hasFiles ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnDragLeave(object sender, DragEventArgs args)
    {
        DropHighlight.Visibility = Visibility.Collapsed;
    }

    private async void OnDrop(object sender, DragEventArgs args)
    {
        DropHighlight.Visibility = Visibility.Collapsed;
        if (args.DataView.Contains(StandardDataFormats.StorageItems))
        {
            await AddAsync((await args.DataView.GetStorageItemsAsync()).Select(item => item.Path));
        }
    }
}
