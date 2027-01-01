using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.System;
using Windows.UI.Core;

namespace WinUtilsPlus.App.Controls;

/// <summary>Selects everything inside a box that is drawn with the left mouse button, like in File Explorer.</summary>
/// <param name="surface">Where the box can start.</param>
/// <param name="scroller">What scrolls when the mouse reaches its top or bottom.</param>
/// <param name="content">What scrolls inside it. The box stays in place on this.</param>
/// <param name="overlay">Where the box is drawn.</param>
/// <param name="items">Every item, with its element if it is on screen.</param>
internal sealed class DragSelection(
    FrameworkElement surface,
    ScrollViewer scroller,
    UIElement content,
    Canvas overlay,
    Func<IEnumerable<(object Item, FrameworkElement? Element)>> items)
{
    private const double Threshold = 5;
    private const double ScrollEdge = 28;
    private const double ScrollStep = 14;

    private readonly Border _box = new()
    {
        Style = (Style)Application.Current.Resources["SelectionBox"],
        Visibility = Visibility.Collapsed,
    };

    private readonly HashSet<object> _inside = new(ReferenceEqualityComparer.Instance);
    private PointerEventHandler? _pressed;
    private PointerEventHandler? _moved;
    private PointerEventHandler? _released;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _timer;
    private HashSet<object> _before = [];
    private Point? _start;
    private Point _mouse;
    private bool _isDragging;

    /// <summary>Whether an item is selected now.</summary>
    public required Func<object, bool> IsSelected { get; init; }

    public required Action<object, bool> Select { get; init; }

    /// <summary>A press without a drag, on an item or on nothing.</summary>
    public Action<object?>? Clicked { get; init; }

    /// <summary>The box is done. The item is the one nearest to the mouse, where the keyboard should continue.</summary>
    public Action<object>? Finished { get; init; }

    public static bool IsDown(VirtualKey key)
    {
        return InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);
    }

    public void Attach()
    {
        // Empty space only notices the mouse when it has a background.
        scroller.Background ??= new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        overlay.Children.Add(_box);
        _pressed = OnPressed;
        _moved = OnMoved;
        _released = OnReleased;
        surface.AddHandler(UIElement.PointerPressedEvent, _pressed, handledEventsToo: true);
        surface.AddHandler(UIElement.PointerMovedEvent, _moved, handledEventsToo: true);
        surface.AddHandler(UIElement.PointerReleasedEvent, _released, handledEventsToo: true);
        surface.PointerCaptureLost += OnCaptureLost;
        _timer = surface.DispatcherQueue.CreateTimer();
        _timer.Interval = TimeSpan.FromMilliseconds(30);
        _timer.Tick += (_, _) => ScrollAtEdge();
    }

    public void Detach()
    {
        Stop();
        surface.RemoveHandler(UIElement.PointerPressedEvent, _pressed);
        surface.RemoveHandler(UIElement.PointerMovedEvent, _moved);
        surface.RemoveHandler(UIElement.PointerReleasedEvent, _released);
        surface.PointerCaptureLost -= OnCaptureLost;
        overlay.Children.Remove(_box);
    }

    private void OnPressed(object sender, PointerRoutedEventArgs args)
    {
        PointerPoint point = args.GetCurrentPoint(surface);
        if (args.Pointer.PointerDeviceType != PointerDeviceType.Mouse
            || !point.Properties.IsLeftButtonPressed
            || HasOwnUse(args.OriginalSource as DependencyObject))
        {
            return;
        }

        _mouse = point.Position;
        _start = OnContent(_mouse);
    }

    private void OnMoved(object sender, PointerRoutedEventArgs args)
    {
        if (_start is not Point start)
        {
            return;
        }

        PointerPoint point = args.GetCurrentPoint(surface);
        if (!point.Properties.IsLeftButtonPressed)
        {
            Stop();
            return;
        }

        _mouse = point.Position;
        if (!_isDragging)
        {
            Point now = OnContent(_mouse);
            if (Math.Abs(now.X - start.X) < Threshold && Math.Abs(now.Y - start.Y) < Threshold)
            {
                return;
            }

            if (!items().Any() || !surface.CapturePointer(args.Pointer))
            {
                _start = null;
                return;
            }

            _isDragging = true;
            _inside.Clear();

            // Ctrl or Shift adds to what is selected already.
            _before = IsDown(VirtualKey.Control) || IsDown(VirtualKey.Shift)
                ? new(items().Select(entry => entry.Item).Where(IsSelected), ReferenceEqualityComparer.Instance)
                : new(ReferenceEqualityComparer.Instance);
            _timer?.Start();
        }

        Update();
    }

    private void OnReleased(object sender, PointerRoutedEventArgs args)
    {
        if (_start is not Point start)
        {
            return;
        }

        bool wasDragging = _isDragging;
        Stop();
        surface.ReleasePointerCapture(args.Pointer);
        (object Item, FrameworkElement? Element)[] shown = [.. items().Where(entry => entry.Element is not null)];
        if (!wasDragging)
        {
            Clicked?.Invoke(shown.FirstOrDefault(entry => BoundsOf(entry.Element!).Contains(start)).Item);
            return;
        }

        Point end = OnContent(_mouse);
        object? nearest = shown.Where(entry => IsSelected(entry.Item)).MinBy(entry => Distance(BoundsOf(entry.Element!), end)).Item;
        if (nearest is not null)
        {
            Finished?.Invoke(nearest);
        }
    }

    private void OnCaptureLost(object sender, PointerRoutedEventArgs args)
    {
        // Pressing can move the capture between elements before a box is drawn, and that is fine.
        if (_isDragging)
        {
            Stop();
        }
    }

    private void Stop()
    {
        _start = null;
        _isDragging = false;
        _timer?.Stop();
        _box.Visibility = Visibility.Collapsed;
    }

    private void ScrollAtEdge()
    {
        double edge = surface.TransformToVisual(scroller).TransformPoint(_mouse).Y;
        double step = edge < ScrollEdge ? -ScrollStep : edge > scroller.ActualHeight - ScrollEdge ? ScrollStep : 0;
        double target = Math.Clamp(scroller.VerticalOffset + step, 0, scroller.ScrollableHeight);
        if (target != scroller.VerticalOffset)
        {
            scroller.ChangeView(null, target, null, disableAnimation: true);
            Update();
        }
    }

    private void Update()
    {
        if (_start is not Point start)
        {
            return;
        }

        Rect box = new(start, OnContent(_mouse));
        foreach ((object item, FrameworkElement? element) in items())
        {
            // An item that scrolled out of sight stays the way it was.
            if (element is not null)
            {
                Rect overlap = BoundsOf(element);
                overlap.Intersect(box);
                if (overlap.IsEmpty)
                {
                    _inside.Remove(item);
                }
                else
                {
                    _inside.Add(item);
                }
            }

            bool isSelected = _inside.Contains(item) || _before.Contains(item);
            if (IsSelected(item) != isSelected)
            {
                Select(item, isSelected);
            }
        }

        Rect drawn = content.TransformToVisual(overlay).TransformBounds(box);
        Canvas.SetLeft(_box, drawn.X);
        Canvas.SetTop(_box, drawn.Y);
        _box.Width = drawn.Width;
        _box.Height = drawn.Height;
        _box.Visibility = Visibility.Visible;
    }

    private Point OnContent(Point point)
    {
        return surface.TransformToVisual(content).TransformPoint(point);
    }

    private Rect BoundsOf(FrameworkElement element)
    {
        return element.TransformToVisual(content).TransformBounds(new Rect(0, 0, element.ActualWidth, element.ActualHeight));
    }

    private static double Distance(Rect bounds, Point point)
    {
        double x = bounds.X + (bounds.Width / 2) - point.X;
        double y = bounds.Y + (bounds.Height / 2) - point.Y;
        return (x * x) + (y * y);
    }

    /// <summary>Buttons, scroll bars and pages that can be dragged do something else with the mouse.</summary>
    private bool HasOwnUse(DependencyObject? element)
    {
        while (element is not null && element != surface)
        {
            if (element is ButtonBase or ScrollBar or SelectorItem)
            {
                return true;
            }

            element = VisualTreeHelper.GetParent(element);
        }

        return false;
    }
}
