using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.Windows.Storage.Pickers;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;
using WinUtilsPlus.App.Controls;
using WinUtilsPlus.App.Tools;
using WinUtilsPlus.Core;
using WinUtilsPlus.Core.Pdf;

namespace WinUtilsPlus.App.Pages;

/// <summary>Every page of the chosen PDFs and pictures in one grid, to put in order, change and save as new PDFs.</summary>
public sealed partial class EditPdfPage : Page
{
    // The width of a page in the grid. Zoom shows these as 75%, 100% and so on.
    private static readonly double[] Widths = [117, 156, 234, 312, 468, 624];
    private const int UsualWidth = 1;

    private readonly ObservableCollection<PdfPageItem> _pages = [];
    private readonly Dictionary<SelectedFile, PdfSource?> _open = new(ReferenceEqualityComparer.Instance);
    private readonly Stack<PdfPageItem[]> _before = [];
    private readonly Stack<PdfPage[]> _pagesBefore = [];
    private ToolInfo? _tool;
    private DragSelection? _drag;
    private (PdfPageItem[] Items, PdfPage[] Pages)? _beforeDrag;
    private PdfPageItem? _inView;
    private string? _savedPath;
    private bool _isOpening;
    private int _width = UsualWidth;

    public EditPdfPage()
    {
        InitializeComponent();
        OneChoice.IsChecked = true;
        Zoom.Follow(Grid);
        Zoom.Follow(PageView);
    }

    private static FileSelection Files => Workspace.FilesOf("EditPdf");

    private static bool IsSaving => Workspace.Jobs.IsRunning && Workspace.Jobs.Tool == "EditPdf";

    private PdfPageItem[] Chosen => [.. _pages.Where(Grid.SelectedItems.Contains)];

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        _tool = (ToolInfo)e.Parameter;
        Tray.Tool = _tool.Id;
        ToolIcon.Glyph = _tool.Glyph;
        ToolTitle.Text = _tool.DisplayName;
    }

    private async void OnLoaded(object sender, RoutedEventArgs args)
    {
        // Only a grid on screen may follow the pages. Changing them under one that has left the screen crashes the app.
        Grid.ItemsSource = _pages;
        ((INotifyCollectionChanged)Files.Items).CollectionChanged += OnFilesChanged;
        Workspace.Jobs.Changed += OnJobsChanged;
        Grid.LayoutUpdated += OnGridLaidOut;
        await FollowFilesAsync();
    }

    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        ((INotifyCollectionChanged)Files.Items).CollectionChanged -= OnFilesChanged;
        Workspace.Jobs.Changed -= OnJobsChanged;
        Grid.LayoutUpdated -= OnGridLaidOut;
        _drag?.Detach();
        _drag = null;
        Grid.ItemsSource = null;
        foreach (PdfPageItem page in _pages)
        {
            page.Leave();
        }
    }

    /// <summary>The parts inside the grid exist only after it has been on screen.</summary>
    private void OnGridLaidOut(object? sender, object args)
    {
        if (Grid.ItemsPanelRoot is not Panel panel || FindScroller(Grid) is not ScrollViewer scroller)
        {
            return;
        }

        Grid.LayoutUpdated -= OnGridLaidOut;
        _drag = new DragSelection(
            Grid, scroller, panel, Overlay, () => _pages.Select(page => ((object)page, Grid.ContainerFromItem(page) as FrameworkElement)))
        {
            IsSelected = Grid.SelectedItems.Contains,
            Select = (item, isSelected) =>
            {
                if (isSelected)
                {
                    Grid.SelectedItems.Add(item);
                }
                else
                {
                    Grid.SelectedItems.Remove(item);
                }
            },
            Clicked = _ =>
            {
                if (!DragSelection.IsDown(VirtualKey.Control))
                {
                    Grid.SelectedItems.Clear();
                }
            },
            Finished = item => (Grid.ContainerFromItem(item) as GridViewItem)?.Focus(FocusState.Pointer),
        };
        _drag.Attach();
    }

    private static ScrollViewer? FindScroller(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(parent, i);
            if ((child as ScrollViewer ?? FindScroller(child)) is ScrollViewer scroller)
            {
                return scroller;
            }
        }

        return null;
    }

    private async void OnFilesChanged(object? sender, NotifyCollectionChangedEventArgs args)
    {
        await FollowFilesAsync();
    }

    private void OnJobsChanged(object? sender, EventArgs args)
    {
        Refresh();
    }

    /// <summary>Opens files that were added to the shared list, and drops the pages of files that were removed.</summary>
    private async Task FollowFilesAsync()
    {
        RemoveClosed();
        Refresh();
        if (_isOpening)
        {
            // The loop below looks at the list again after each file.
            return;
        }

        _isOpening = true;
        List<string> problems = [];
        try
        {
            while (Files.Items.FirstOrDefault(file => !_open.ContainsKey(file)) is SelectedFile file)
            {
                _open[file] = null;
                if (file.Kind is not (FileKind.Pdf or FileKind.Image))
                {
                    continue;
                }

                Refresh();
                PdfSource source;
                try
                {
                    source = await Task.Run(() => PdfSource.Open(file.FullPath));
                }
                catch (JobException error)
                {
                    problems.Add(Text.Format("FileProblem", file.Name, Text.Get($"Problem{error.Problem}")));
                    continue;
                }

                if (!_open.ContainsKey(file))
                {
                    // Removed while it was opening.
                    source.Dispose();
                    continue;
                }

                _open[file] = source;
                foreach (PdfPage page in source.AllPages())
                {
                    _pages.Add(new PdfPageItem(page, file.Name) { Width = Widths[_width] });
                }

                Number();
            }
        }
        finally
        {
            _isOpening = false;
            if (problems.Count > 0)
            {
                Problems.Message = string.Join('\n', problems);
                Problems.IsOpen = true;
            }

            Refresh();
        }
    }

    private void RemoveClosed()
    {
        SelectedFile[] gone = [.. _open.Keys.Where(file => !Files.Items.Any(item => ReferenceEquals(item, file)))];
        if (gone.Length == 0)
        {
            return;
        }

        foreach (SelectedFile file in gone)
        {
            _open.Remove(file, out PdfSource? source);
            if (source is null)
            {
                continue;
            }

            foreach (PdfPageItem page in _pages.Where(page => page.Page.Source == source).ToArray())
            {
                _pages.Remove(page);
            }

            // A save that is still running needs the file. It closes by itself once nothing uses it.
            if (!Workspace.Jobs.IsRunning)
            {
                source.Dispose();
            }
        }

        // Going back could bring pages of a closed file.
        _before.Clear();
        _pagesBefore.Clear();
        _beforeDrag = null;
        Problems.IsOpen = false;
        Workspace.HasUnsavedPages &= _pages.Count > 0;
        Number();
    }

    private void Refresh()
    {
        bool isRunning = IsSaving;
        int count = _pages.Count;
        int chosen = Grid.SelectedItems.Count;
        bool canChange = count > 0 && !isRunning;
        bool canChangeChosen = canChange && chosen > 0;

        // While one page is open, the keyboard and screen readers must not reach the grid behind it.
        bool isInView = _inView is not null;
        PageView.Visibility = isInView ? Visibility.Visible : Visibility.Collapsed;
        Tools.Visibility = Grid.Visibility = count > 0 && !isInView ? Visibility.Visible : Visibility.Collapsed;
        TrayView.Visibility = count == 0 && !isInView ? Visibility.Visible : Visibility.Collapsed;
        Zoom.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
        ShowZoom();
        SaveBar.Visibility = isInView ? Visibility.Collapsed : Visibility.Visible;
        Grid.CanReorderItems = Grid.CanDragItems = canChange;
        AddButton.IsEnabled = !isRunning;
        EditButton.IsEnabled = canChange && chosen == 1;
        LeftButton.IsEnabled = RightButton.IsEnabled = canChangeChosen;
        EarlierButton.IsEnabled = LaterButton.IsEnabled = canChangeChosen;
        DeleteButton.IsEnabled = canChangeChosen;
        UndoButton.IsEnabled = canChange && _before.Count > 0;
        AllButton.IsEnabled = ClearButton.IsEnabled = canChange;

        bool isSplit = SplitChoice.IsChecked == true;
        SplitSize.Visibility = isSplit ? Visibility.Visible : Visibility.Collapsed;
        int files = count == 0 ? 0 : Split().Count;
        SplitResult.Text = Text.Format(files == 1 ? "SplitIntoOne" : "SplitIntoMany", files);
        OneChoice.IsEnabled = SelectedChoice.IsEnabled = SplitChoice.IsEnabled = PagesEach.IsEnabled = !isRunning;
        SaveButton.Visibility = isRunning ? Visibility.Collapsed : Visibility.Visible;
        CancelButton.Visibility = isRunning ? Visibility.Visible : Visibility.Collapsed;
        SaveButton.IsEnabled = canChange && !Workspace.Jobs.IsRunning && !_isOpening && (SelectedChoice.IsChecked != true || chosen > 0);

        Summary.Text = isRunning ? JobText.Summary(Workspace.Jobs)
            : _isOpening ? Text.Get("PagesOpening")
            : count == 0 ? ""
            : Text.Format(count == 1 ? "PageCountOne" : "PageCountMany", count)
                + (chosen > 0 ? Text.Format("PagesChosen", chosen) : "");
    }

    private void ShowZoom()
    {
        if (_inView is not null)
        {
            Zoom.Show(PageView.Zoom, PageView.CanZoomOut, PageView.CanZoomIn);
        }
        else
        {
            Zoom.Show(Widths[_width] / Widths[UsualWidth], _width > 0, _width < Widths.Length - 1);
        }
    }

    private void OnPageZoomed(object? sender, EventArgs args)
    {
        ShowZoom();
    }

    private void OnZoomRequested(object? sender, ZoomRequest request)
    {
        if (_inView is not null)
        {
            PageView.ZoomBy(request);
            return;
        }

        int width = request.Step == 0 ? UsualWidth : Math.Clamp(_width + request.Step, 0, Widths.Length - 1);
        if (width == _width || _pages.Count == 0)
        {
            return;
        }

        // Keep the same pages in sight.
        PdfPageItem? anchor = Chosen.FirstOrDefault() ?? (Grid.ItemsPanelRoot as ItemsWrapGrid is { FirstVisibleIndex: >= 0 and int first } ? _pages[first] : null);
        _width = width;
        foreach (PdfPageItem item in _pages)
        {
            item.Width = Widths[width];
        }

        if (anchor is not null)
        {
            Grid.UpdateLayout();
            Grid.ScrollIntoView(anchor);
        }

        ShowZoom();
    }

    private void Number()
    {
        for (int i = 0; i < _pages.Count; i++)
        {
            _pages[i].Number = i + 1;
        }
    }

    /// <summary>Call this before a change, so it can be undone.</summary>
    private void Remember((PdfPageItem[] Items, PdfPage[] Pages)? state = null)
    {
        (PdfPageItem[] items, PdfPage[] pages) = state ?? Now();
        _before.Push(items);
        _pagesBefore.Push(pages);
        Workspace.HasUnsavedPages = true;
        Saved.IsOpen = false;
    }

    private (PdfPageItem[] Items, PdfPage[] Pages) Now()
    {
        return ([.. _pages], [.. _pages.Select(item => item.Page)]);
    }

    private void OnUndo(object sender, RoutedEventArgs args)
    {
        if (!_before.TryPop(out PdfPageItem[]? items) || !_pagesBefore.TryPop(out PdfPage[]? pages))
        {
            return;
        }

        for (int i = 0; i < items.Length; i++)
        {
            if (items[i].Page != pages[i])
            {
                items[i].Change(pages[i]);
            }
        }

        Arrange(items);
        Workspace.HasUnsavedPages = _before.Count > 0;
        Refresh();
    }

    /// <summary>Puts the pages in this order with as few moves as possible, so the grid doesn't jump.</summary>
    private void Arrange(IReadOnlyList<PdfPageItem> order)
    {
        foreach (PdfPageItem extra in _pages.Except(order).ToArray())
        {
            _pages.Remove(extra);
        }

        for (int i = 0; i < order.Count; i++)
        {
            if (i < _pages.Count && _pages[i] == order[i])
            {
                continue;
            }

            int place = _pages.IndexOf(order[i]);
            if (place >= 0)
            {
                _pages.RemoveAt(place);
            }

            _pages.Insert(i, order[i]);
        }

        Number();
    }

    private void OnTurnLeft(object sender, RoutedEventArgs args)
    {
        Turn(-1);
    }

    private void OnTurnRight(object sender, RoutedEventArgs args)
    {
        Turn(1);
    }

    private void Turn(int quarterTurns)
    {
        Remember();
        foreach (PdfPageItem item in Chosen)
        {
            item.Change(item.Page.Turn(quarterTurns));
        }

        Refresh();
    }

    private void OnDelete(object sender, RoutedEventArgs args)
    {
        DeleteChosen();
    }

    private void DeleteChosen()
    {
        if (!DeleteButton.IsEnabled)
        {
            return;
        }

        PdfPageItem[] chosen = Chosen;
        if (chosen.Length == _pages.Count)
        {
            Clear();
            return;
        }

        Remember();
        int next = Math.Min(_pages.IndexOf(chosen[0]), _pages.Count - chosen.Length - 1);
        foreach (PdfPageItem item in chosen)
        {
            _pages.Remove(item);
        }

        Number();
        Grid.SelectedIndex = next;
        Grid.Focus(FocusState.Programmatic);
        Refresh();
    }

    private void OnEarlier(object sender, RoutedEventArgs args)
    {
        MoveChosen(-1);
    }

    private void OnLater(object sender, RoutedEventArgs args)
    {
        MoveChosen(1);
    }

    private void MoveChosen(int by)
    {
        PdfPageItem[] chosen = Chosen;
        if (chosen.Length == 0 || _pages.IndexOf(chosen[0]) + by < 0 || _pages.IndexOf(chosen[^1]) + by >= _pages.Count)
        {
            return;
        }

        Remember();
        List<PdfPageItem> order = [.. _pages];
        foreach (PdfPageItem item in by < 0 ? chosen : chosen.Reverse())
        {
            int place = order.IndexOf(item);
            (order[place], order[place + by]) = (order[place + by], order[place]);
        }

        Arrange(order);
        foreach (PdfPageItem item in chosen.Where(item => !Grid.SelectedItems.Contains(item)))
        {
            Grid.SelectedItems.Add(item);
        }

        Refresh();
    }

    private void OnSelectAll(object sender, RoutedEventArgs args)
    {
        Grid.SelectAll();
    }

    private void OnClear(object sender, RoutedEventArgs args)
    {
        Clear();
    }

    private void Clear()
    {
        Saved.IsOpen = false;
        Workspace.HasUnsavedPages = false;
        Files.Clear();
    }

    private void OnGridKeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (args.Key == VirtualKey.Delete)
        {
            args.Handled = true;
            DeleteChosen();
        }
        else if (args.Key == VirtualKey.Enter && EditButton.IsEnabled)
        {
            args.Handled = true;
            OnEdit(sender, args);
        }
    }

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        Refresh();
    }

    private void OnPageShown(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        PdfPageItem item = (PdfPageItem)args.Item;
        if (args.InRecycleQueue)
        {
            item.Leave(args.ItemContainer);
        }
        else
        {
            item.Enter(args.ItemContainer);
        }
    }

    private void OnDragStarting(object sender, DragItemsStartingEventArgs args)
    {
        _beforeDrag = Now();
    }

    private void OnDragCompleted(ListViewBase sender, DragItemsCompletedEventArgs args)
    {
        if (_beforeDrag is { } before && !before.Items.SequenceEqual(_pages))
        {
            Remember(before);
            Number();
            Refresh();
        }

        _beforeDrag = null;
    }

    private void OnDragOver(object sender, DragEventArgs args)
    {
        if (_beforeDrag is null && args.DataView.Contains(StandardDataFormats.StorageItems))
        {
            args.AcceptedOperation = DataPackageOperation.Copy;
        }
    }

    private async void OnDrop(object sender, DragEventArgs args)
    {
        if (_beforeDrag is null && args.DataView.Contains(StandardDataFormats.StorageItems))
        {
            await AddAsync((await args.DataView.GetStorageItemsAsync()).Select(item => item.Path));
        }
    }

    private async void OnAdd(object sender, RoutedEventArgs args)
    {
        AddButton.IsEnabled = false;
        try
        {
            FileOpenPicker picker = new(XamlRoot.ContentIslandEnvironment.AppWindowId);
            picker.FileTypeFilter.Add("*");
            await AddAsync((await picker.PickMultipleFilesAsync()).Select(file => file.Path));
        }
        finally
        {
            Refresh();
        }
    }

    private static async Task AddAsync(IEnumerable<string> paths)
    {
        string[] list = [.. paths.Where(path => path.Length > 0)];
        Files.Add(await Task.Run(() => list.Select(SelectedFile.Read).ToArray()));
    }

    private void OnPageDoubleTapped(object sender, DoubleTappedRoutedEventArgs args)
    {
        if (EditButton.IsEnabled && (args.OriginalSource as FrameworkElement)?.DataContext is PdfPageItem)
        {
            OnEdit(sender, args);
        }
    }

    private async void OnEdit(object sender, RoutedEventArgs args)
    {
        if (Chosen is not [PdfPageItem item])
        {
            return;
        }

        _inView = item;
        Refresh();
        try
        {
            await PageView.ShowAsync(item.Page);
        }
        catch (Exception error) when (error is JobException or ObjectDisposedException)
        {
            OnPageClosed(PageView, null);
            Problems.Message = Text.Get("ProblemDamaged");
            Problems.IsOpen = true;
        }
    }

    private void OnPageClosed(object? sender, PdfPage? changed)
    {
        if (changed is not null && _inView is not null && _pages.Contains(_inView))
        {
            Remember();
            _inView.Change(changed);
        }

        _inView = null;
        Refresh();
        Grid.Focus(FocusState.Programmatic);
    }

    private void OnWayChecked(object sender, RoutedEventArgs args)
    {
        if (IsLoaded)
        {
            Refresh();
        }
    }

    private void OnPagesEachChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (double.IsNaN(sender.Value))
        {
            sender.Value = 1;
        }

        if (IsLoaded)
        {
            Refresh();
        }
    }

    private List<PdfPageItem[]> Split()
    {
        int each = double.IsNaN(PagesEach.Value) ? 1 : (int)Math.Clamp(PagesEach.Value, 1, int.MaxValue);
        return [.. _pages.Chunk(each)];
    }

    /// <summary>The new files to make, each with a name.</summary>
    private List<(string Name, PdfPageItem[] Pages)> Plan(string name, bool isMerged)
    {
        if (SelectedChoice.IsChecked == true)
        {
            return [(Text.Format("NameSelected", name), Chosen)];
        }

        if (SplitChoice.IsChecked != true)
        {
            return [(Text.Format(isMerged ? "NameMerged" : "NameEdited", name), [.. _pages])];
        }

        // Zeros in front keep the files in order in File Explorer.
        string digits = "D" + _pages.Count.ToString(CultureInfo.InvariantCulture).Length;
        string Show(PdfPageItem page)
        {
            return page.Number.ToString(digits, CultureInfo.CurrentCulture);
        }

        return [.. Split().Select(pages => (
            pages.Length == 1
                ? Text.Format("NamePage", name, Show(pages[0]))
                : Text.Format("NamePages", name, Show(pages[0]), Show(pages[^1])),
            pages))];
    }

    private async void OnSave(object sender, RoutedEventArgs args)
    {
        if (_pages.Count == 0 || Workspace.Jobs.IsRunning)
        {
            return;
        }

        SelectedFile FileOf(PdfPageItem item)
        {
            return _open.First(pair => pair.Value == item.Page.Source).Key;
        }

        // The names come from the first page, which is the file people think of.
        SelectedFile first = FileOf(_pages[0]);
        string name = Path.GetFileNameWithoutExtension(first.Name);
        bool isMerged = _pages.Select(item => item.Page.Source).Distinct().Skip(1).Any();
        List<(string Name, PdfPageItem[] Pages)> plan = Plan(name, isMerged);
        bool isEverything = SelectedChoice.IsChecked != true;
        SaveButton.IsEnabled = false;
        Saved.IsOpen = false;
        SavePlace? place = await SavePlace.ChooseAsync(XamlRoot, first, plan.Count, Text.Format("SplitFolder", name));
        if (place is null || Workspace.Jobs.IsRunning)
        {
            Refresh();
            return;
        }

        ResultFolder folder = place.Folder ?? new ResultFolder(Path.GetDirectoryName(first.FullPath) ?? first.FullPath);
        Job[] jobs =
        [
            .. plan.Select(part =>
            {
                PdfPage[] pages = [.. part.Pages.Select(item => item.Page)];
                return new Job(FileOf(part.Pages[0]), "PDF", cancel => PdfWriter.Save(pages, folder, part.Name, cancel)) { Tool = _tool!.Id };
            }),
        ];
        CancelButton.IsEnabled = true;
        Task run = Workspace.Jobs.RunAsync(jobs);
        CancelButton.Focus(FocusState.Programmatic);
        await run;
        ShowOutcome(jobs);
        if (isEverything && jobs.All(job => job.State == JobState.Done))
        {
            Workspace.HasUnsavedPages = false;
        }

        await place.OpenAsync(jobs);
    }

    private void ShowOutcome(Job[] jobs)
    {
        Job? failed = jobs.FirstOrDefault(job => job.State == JobState.Failed);
        Problems.IsOpen = failed is not null;
        Problems.Message = failed is null ? "" : JobText.For(failed);

        Job[] done = [.. jobs.Where(job => job.State == JobState.Done)];
        _savedPath = done.FirstOrDefault()?.ResultPath;
        Saved.Message = done.Length == 1
            ? JobText.For(done[0])
            : Text.Format("SavedFiles", done.Length, Path.GetFileName(Path.GetDirectoryName(_savedPath)) ?? "");
        Saved.IsOpen = done.Length > 0;
        Refresh();
    }

    private async void OnShowSaved(object sender, RoutedEventArgs args)
    {
        if (_savedPath is not null)
        {
            await ResultViewer.ShowFileAsync(_savedPath);
        }
    }

    private void OnCancel(object sender, RoutedEventArgs args)
    {
        CancelButton.IsEnabled = false;
        Workspace.Jobs.Cancel();
    }
}
