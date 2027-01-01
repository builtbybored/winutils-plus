using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Microsoft.Windows.Storage.Pickers;
using Windows.Foundation;
using WinUtilsPlus.Core;
using WinUtilsPlus.Core.Converting;
using WinUtilsPlus.Core.Pdf;

namespace WinUtilsPlus.App.Controls;

/// <summary>One page, large, with tools to add text, pictures and drawings.</summary>
public sealed partial class PdfPageView : UserControl
{
    private const int Sharpness = 1800;
    private const int MostSharpness = 4800;
    private const double SpaceAround = 32;
    private const double ZoomStep = 1.25;
    private const double SmallestZoom = 0.25;
    private const double LargestZoom = 4;

    // At 100%, a page is as large as on paper: 72 points and 96 screen units are both one inch.
    private const double UnitsPerPoint = 96.0 / 72;
    private const double UsualTextSize = 14;
    private const double PenWidth = 1.8;
    private const double StepAside = 20;

    private static readonly double[] Sizes = [8, 10, 12, 14, 18, 24, 36, 48];

    private readonly List<PdfInk> _strokes = [];
    private PdfPage? _page;
    private PdfMarkView? _selected;
    private Polyline? _line;
    private bool _isShowing;
    private int _sharpness;

    // Null fits the whole page in the window.
    private double? _zoom;

    public PdfPageView()
    {
        InitializeComponent();
        SizeBox.ItemsSource = Sizes;
        SizeBox.SelectedItem = UsualTextSize;
        BlackChoice.IsChecked = true;
    }

    /// <summary>Raised with the changed page, or null when nothing should change.</summary>
    public event EventHandler<PdfPage?>? Closed;

    public event EventHandler? ZoomChanged;

    public double Zoom => _zoom ?? Fit;

    public bool CanZoomIn => Zoom < LargestZoom;

    public bool CanZoomOut => Zoom > SmallestZoom;

    private double Fit => Paper.Width > 0 && Scroller.ActualWidth > 0
        ? Math.Clamp(
            Math.Min((Scroller.ActualWidth - (2 * SpaceAround)) / Paper.Width, (Scroller.ActualHeight - (2 * SpaceAround)) / Paper.Height) / UnitsPerPoint,
            SmallestZoom,
            LargestZoom)
        : 1;

    private PdfColor Color => BlueChoice.IsChecked == true ? new(0x1D, 0x4F, 0xC4)
        : RedChoice.IsChecked == true ? new(0xC6, 0x28, 0x28)
        : new(0, 0, 0);

    public async Task ShowAsync(PdfPage page)
    {
        _page = page;
        Problem.Text = "";
        (double width, double height) = page.Source.SizeOf(page.Index, page.Turns);
        Paper.Width = Marks.Width = Pad.Width = width;
        Paper.Height = Marks.Height = Pad.Height = height;
        Marks.Children.Clear();
        Select(null);

        // Marks from before the page was turned can't be changed here, so they show as part of the page.
        List<PdfInk> ink = [];
        foreach (PdfMark mark in page.Marks.Where(mark => mark.Turns == page.Turns))
        {
            switch (mark)
            {
                case PdfText text:
                    Add(new PdfMarkView(text));
                    break;
                case PdfImage image:
                    Add(new PdfMarkView(image));
                    break;
                case PdfInk line:
                    ink.Add(line);
                    break;
                default:
                    break;
            }
        }

        if (ink.Count > 0)
        {
            Add(new PdfMarkView(ink));
        }

        Picture.Source = null;
        _zoom = null;
        Resize();
        await DrawAsync(page, Sharpness);
    }

    /// <summary>Keeps the same part of the page under the mouse, or in the middle when the mouse wasn't used.</summary>
    public void ZoomBy(ZoomRequest request)
    {
        double before = Zoom;
        _zoom = request.Step == 0 ? null : Math.Clamp(before * Math.Pow(ZoomStep, request.Step), SmallestZoom, LargestZoom);
        Point center = request.Mouse?.GetCurrentPoint(Scroller).Position ?? new Point(Scroller.ActualWidth / 2, Scroller.ActualHeight / 2);
        Point onPaper = Scroller.TransformToVisual(Paper).TransformPoint(center);
        Resize();
        Scroller.UpdateLayout();
        Point moved = Paper.TransformToVisual(Scroller).TransformPoint(onPaper);
        Scroller.ChangeView(
            Scroller.HorizontalOffset + moved.X - center.X, Scroller.VerticalOffset + moved.Y - center.Y, null, disableAnimation: true);
        _ = SharpenAsync();
    }

    private void Resize()
    {
        double size = Zoom * UnitsPerPoint;
        Sheet.Width = Paper.Width * size;
        Sheet.Height = Paper.Height * size;
        Desk.MinWidth = Math.Max(Scroller.ActualWidth, Sheet.Width + (2 * SpaceAround));
        Desk.MinHeight = Math.Max(Scroller.ActualHeight, Sheet.Height + (2 * SpaceAround));
        ZoomChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnRoomChanged(object sender, SizeChangedEventArgs args)
    {
        if (_page is not null)
        {
            Resize();
        }
    }

    /// <summary>Draws the page again with more dots when it is shown larger than it was drawn.</summary>
    private async Task SharpenAsync()
    {
        double needed = Math.Max(Sheet.Width, Sheet.Height) * XamlRoot.RasterizationScale;
        if (_page is not PdfPage page || needed <= _sharpness || _sharpness >= MostSharpness)
        {
            return;
        }

        try
        {
            await DrawAsync(page, (int)Math.Clamp(needed * ZoomStep, Sharpness, MostSharpness));
        }
        catch (Exception error) when (error is JobException or ObjectDisposedException)
        {
            // The picture that is there already still shows the page.
        }
    }

    private async Task DrawAsync(PdfPage page, int sharpness)
    {
        _sharpness = sharpness;
        PdfMark[] fixedMarks = [.. page.Marks.Where(mark => mark.Turns != page.Turns)];
        PdfPicture drawn = await Task.Run(() => PdfDrawing.Draw(page with { Marks = fixedMarks }, sharpness, sharpness));
        if (_page == page && _sharpness == sharpness)
        {
            Picture.Source = PdfPictures.Show(drawn);
        }
    }

    private void Add(PdfMarkView mark)
    {
        mark.Selected += (sender, _) => Select((PdfMarkView)sender!);
        mark.DeleteRequested += (_, _) => Delete();
        Marks.Children.Add(mark);
    }

    private void Select(PdfMarkView? mark)
    {
        _selected?.IsSelected = false;
        _selected = mark;
        _isShowing = true;
        if (mark is not null)
        {
            mark.IsSelected = true;
            if (mark.IsText)
            {
                SizeBox.SelectedItem = mark.TextSize;
            }

            if (mark.CanColor)
            {
                RadioButton choice = mark.Color.Blue > mark.Color.Red ? BlueChoice : mark.Color.Red > 0 ? RedChoice : BlackChoice;
                choice.IsChecked = true;
            }
        }

        _isShowing = false;
        DeleteButton.IsEnabled = mark is not null;
    }

    private void OnAddText(object sender, RoutedEventArgs args)
    {
        DrawButton.IsChecked = false;
        Point place = FreePlace();
        PdfMarkView mark = new(new PdfText(0, place.X, place.Y, Text.Get("NewText"), (double)SizeBox.SelectedItem, Color));
        Add(mark);
        mark.Loaded += (_, _) => mark.FocusInside();
        Select(mark);
    }

    /// <summary>A new mark must not hide the last one.</summary>
    private Point FreePlace()
    {
        Point first = new(Paper.Width * 0.1, Paper.Height * 0.1);
        for (double x = first.X; x < Paper.Width / 2; x += 3 * StepAside)
        {
            for (double step = 0; first.Y + step < Paper.Height / 2; step += StepAside)
            {
                Point place = new(x + step, first.Y + step);
                if (place.X < Paper.Width * 0.7 && !Marks.Children.Any(mark =>
                    Math.Abs(Canvas.GetLeft(mark) - place.X) < StepAside && Math.Abs(Canvas.GetTop(mark) - place.Y) < StepAside))
                {
                    return place;
                }
            }
        }

        return first;
    }

    private async void OnAddPicture(object sender, RoutedEventArgs args)
    {
        DrawButton.IsChecked = false;
        PictureButton.IsEnabled = false;
        try
        {
            FileOpenPicker picker = new(XamlRoot.ContentIslandEnvironment.AppWindowId);
            foreach (string extension in Formats.All.Where(format => format != Formats.Pdf).SelectMany(format => format.Extensions))
            {
                picker.FileTypeFilter.Add(extension);
            }

            PdfPage? page = _page;
            string[] paths = [.. (await picker.PickMultipleFilesAsync()).Select(file => file.Path).Where(path => path.Length > 0)];
            if (paths.Length == 0 || page != _page)
            {
                return;
            }

            Problem.Text = "";
            foreach (string path in paths)
            {
                try
                {
                    PdfPicture picture = await Task.Run(() => PdfPicture.Read(path, CancellationToken.None));
                    if (page != _page)
                    {
                        return;
                    }

                    AddPicture(picture);
                }
                catch (JobException error)
                {
                    // The other pictures can still be added.
                    Problem.Text = Text.Format("FileProblem", System.IO.Path.GetFileName(path), Text.Get($"Problem{error.Problem}"));
                }
            }
        }
        finally
        {
            PictureButton.IsEnabled = true;
        }
    }

    private void AddPicture(PdfPicture picture)
    {
        double width = Math.Min(Paper.Width * 0.4, picture.Width);
        double height = width * picture.Height / picture.Width;
        if (height > Paper.Height * 0.6)
        {
            width *= Paper.Height * 0.6 / height;
            height = Paper.Height * 0.6;
        }

        Point place = FreePlace();
        PdfMarkView mark = new(new PdfImage(0, place.X, place.Y, width, height, picture));
        Add(mark);
        mark.Loaded += (_, _) => mark.FocusInside();
        Select(mark);
    }
    private void OnDrawChanged(object sender, RoutedEventArgs args)
    {
        bool isDrawing = DrawButton.IsChecked == true;
        Pad.Visibility = isDrawing ? Visibility.Visible : Visibility.Collapsed;
        if (isDrawing)
        {
            Select(null);
        }
        else
        {
            FinishDrawing();
        }
    }

    /// <summary>Everything drawn in one go, such as a signature, moves as one.</summary>
    private void FinishDrawing()
    {
        Pad.Children.Clear();
        _line = null;
        if (_strokes.Count > 0)
        {
            PdfMarkView mark = new([.. _strokes]);
            _strokes.Clear();
            Add(mark);
            Select(mark);
        }
    }

    private void OnPadPressed(object sender, PointerRoutedEventArgs args)
    {
        args.Handled = true;
        Pad.CapturePointer(args.Pointer);
        PdfColor color = Color;
        _line = new Polyline
        {
            Stroke = new SolidColorBrush(Windows.UI.Color.FromArgb(byte.MaxValue, color.Red, color.Green, color.Blue)),
            StrokeThickness = PenWidth,
            StrokeLineJoin = PenLineJoin.Round,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
        };
        Pad.Children.Add(_line);
        _line.Points.Add(OnPaper(args.GetCurrentPoint(Pad).Position));
    }

    private void OnPadMoved(object sender, PointerRoutedEventArgs args)
    {
        if (_line is null)
        {
            return;
        }

        // The mouse or pen can move several times between two events.
        foreach (Microsoft.UI.Input.PointerPoint point in args.GetIntermediatePoints(Pad).Reverse())
        {
            _line.Points.Add(OnPaper(point.Position));
        }
    }

    private void OnPadReleased(object sender, PointerRoutedEventArgs args)
    {
        Pad.ReleasePointerCapture(args.Pointer);
        if (_line is not null)
        {
            _strokes.Add(new PdfInk(0, [.. _line.Points.Select(point => new PdfPoint(point.X, point.Y))], PenWidth, Color));
            _line = null;
        }
    }

    private Point OnPaper(Point point)
    {
        return new Point(Math.Clamp(point.X, 0, Paper.Width), Math.Clamp(point.Y, 0, Paper.Height));
    }

    private void OnColorChecked(object sender, RoutedEventArgs args)
    {
        if (!_isShowing && _selected is { CanColor: true })
        {
            _selected.Color = Color;
        }
    }

    private void OnSizeChanged(object sender, SelectionChangedEventArgs args)
    {
        if (!_isShowing && SizeBox.SelectedItem is double size)
        {
            _selected?.TextSize = size;
        }
    }

    private void OnOutsidePressed(object sender, PointerRoutedEventArgs args)
    {
        Select(null);
        DoneButton.Focus(FocusState.Programmatic);
    }

    private void OnDelete(object sender, RoutedEventArgs args)
    {
        Delete();
    }

    private void Delete()
    {
        if (_selected is PdfMarkView mark)
        {
            Select(null);
            Marks.Children.Remove(mark);
            DoneButton.Focus(FocusState.Programmatic);
        }
    }

    private void OnCancel(object sender, RoutedEventArgs args)
    {
        _strokes.Clear();
        Close(null);
    }

    private async void OnDone(object sender, RoutedEventArgs args)
    {
        if (_page is not PdfPage page)
        {
            return;
        }

        DrawButton.IsChecked = false;
        Select(null);
        DoneButton.IsEnabled = false;
        try
        {
            List<PdfMark> marks = [.. page.Marks.Where(mark => mark.Turns != page.Turns)];
            foreach (PdfMarkView mark in Marks.Children.Cast<PdfMarkView>())
            {
                marks.AddRange(await mark.ToMarksAsync(page.Turns));
            }

            Close(marks.Count == 0 && page.Marks.Count == 0 ? null : page with { Marks = marks });
        }
        finally
        {
            DoneButton.IsEnabled = true;
        }
    }

    private void Close(PdfPage? changed)
    {
        DrawButton.IsChecked = false;
        _page = null;
        Marks.Children.Clear();
        Picture.Source = null;
        Closed?.Invoke(this, changed);
    }
}
