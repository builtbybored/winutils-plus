using System.Collections.Specialized;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.Windows.Storage.Pickers;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;
using WinUtilsPlus.Core;

namespace WinUtilsPlus.App.Controls;

/// <summary>Where files are dropped, listed, selected, added and removed. Each tool has its own files.</summary>
public sealed partial class FileTray : UserControl
{
    private readonly HashSet<SelectedFile> _selected = new(ReferenceEqualityComparer.Instance);
    private DragSelection? _drag;
    private SelectedFile? _anchor;

    public FileTray()
    {
        InitializeComponent();
        Refresh();
    }

    /// <summary>The tool these files are for, or null on Home. Set it before the page is on screen.</summary>
    public string? Tool
    {
        get;
        set
        {
            field = value;
            Refresh();
        }
    }

    private FileSelection Files => Workspace.FilesOf(Tool);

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
        if (FindScroller() is ScrollViewer scroller)
        {
            // The box can start anywhere on the page, not only on a file.
            _drag = new DragSelection(scroller, scroller, Area, Overlay, Rows)
            {
                IsSelected = item => _selected.Contains((SelectedFile)item),
                Select = (item, isSelected) => Select((SelectedFile)item, isSelected),
                Clicked = item => OnClicked(item as SelectedFile),
                Finished = item => FocusRow((SelectedFile)item),
            };
            _drag.Attach();
        }

        Refresh();
    }

    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        ((INotifyCollectionChanged)Files.Items).CollectionChanged -= OnFilesChanged;
        FileRows.ItemsSource = null;
        _drag?.Detach();
        _drag = null;
    }

    private ScrollViewer? FindScroller()
    {
        DependencyObject? parent = this;
        while (parent is not null and not ScrollViewer)
        {
            parent = VisualTreeHelper.GetParent(parent);
        }

        return (ScrollViewer?)parent;
    }

    private IEnumerable<(object Item, FrameworkElement? Element)> Rows()
    {
        return Files.Items.Select((file, i) => ((object)file, FileRows.TryGetElement(i) as FrameworkElement));
    }

    private FileRow? RowOf(SelectedFile file)
    {
        return FileRows.TryGetElement(Files.Items.IndexOf(file)) as FileRow;
    }

    private void FocusRow(SelectedFile file)
    {
        _anchor = file;
        RowOf(file)?.FocusDetails();
    }

    private void Select(SelectedFile file, bool isSelected)
    {
        if (isSelected ? _selected.Add(file) : _selected.Remove(file))
        {
            RowOf(file)?.IsSelected = isSelected;
            Refresh();
        }
    }

    /// <summary>Selects exactly these files.</summary>
    private void SelectOnly(IReadOnlyCollection<SelectedFile> files)
    {
        foreach (SelectedFile file in Files.Items)
        {
            Select(file, files.Contains(file));
        }
    }

    private void OnClicked(SelectedFile? file)
    {
        bool isAdding = DragSelection.IsDown(VirtualKey.Control);
        if (file is null)
        {
            if (!isAdding)
            {
                SelectOnly([]);
            }

            return;
        }

        if (DragSelection.IsDown(VirtualKey.Shift) && _anchor is SelectedFile anchor && Files.Items.IndexOf(anchor) is >= 0 and int from)
        {
            int to = Files.Items.IndexOf(file);
            SelectOnly([.. Files.Items.Skip(Math.Min(from, to)).Take(Math.Abs(from - to) + 1)]);
            RowOf(file)?.FocusDetails();
            return;
        }

        if (isAdding)
        {
            Select(file, !_selected.Contains(file));
        }
        else
        {
            SelectOnly([file]);
        }

        FocusRow(file);
    }

    private void OnRowKeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (args.OriginalSource is Button || ((FileRow)sender).File is not SelectedFile file)
        {
            return;
        }

        args.Handled = true;
        switch (args.Key)
        {
            case VirtualKey.Space:
                _anchor = file;
                Select(file, !_selected.Contains(file));
                break;
            case VirtualKey.A when DragSelection.IsDown(VirtualKey.Control):
                SelectOnly(Files.Items);
                break;
            case VirtualKey.Escape when _selected.Count > 0:
                SelectOnly([]);
                break;
            case VirtualKey.Delete:
                Remove(_selected.Count > 0 ? [.. _selected] : [file]);
                break;
            default:
                args.Handled = false;
                break;
        }
    }

    private void OnRemoveSelected(object sender, RoutedEventArgs args)
    {
        Remove([.. _selected]);
    }

    private void OnFilesChanged(object? sender, NotifyCollectionChangedEventArgs args)
    {
        Refresh();
    }

    private void Refresh()
    {
        int count = Files.Items.Count;
        _selected.RemoveWhere(file => !Files.Items.Any(item => ReferenceEquals(item, file)));
        RemoveButton.Visibility = _selected.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyView.Visibility = count == 0 ? Visibility.Visible : Visibility.Collapsed;
        FilledView.Visibility = count == 0 ? Visibility.Collapsed : Visibility.Visible;
        Summary.Text = _selected.Count > 0
            ? Text.Format("SummarySelected", _selected.Count, count)
            : Text.Format(count == 1 ? "SummaryOne" : "SummaryMany", count, FileSize.Format(Files.TotalSize));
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
        FileRow row = (FileRow)args.Element;
        row.Tool = Tool;
        row.IsSelected = _selected.Contains(Files.Items[args.Index]);
    }

    private void OnRemove(object? sender, EventArgs args)
    {
        if (((FileRow)sender!).File is SelectedFile file)
        {
            Remove([file]);
        }
    }

    private void Remove(IReadOnlyList<SelectedFile> files)
    {
        foreach (SelectedFile file in files)
        {
            CancelWaiting(file);
            Files.Remove(file);
        }

        FocusMainAction();
        Announce();
    }

    private void OnClear(object sender, RoutedEventArgs args)
    {
        foreach (SelectedFile file in Files.Items)
        {
            CancelWaiting(file);
        }

        Files.Clear();
        FocusMainAction();
    }

    private void CancelWaiting(SelectedFile file)
    {
        if (Tool is not null)
        {
            Workspace.Jobs.CancelWaiting(file, Tool);
        }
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
