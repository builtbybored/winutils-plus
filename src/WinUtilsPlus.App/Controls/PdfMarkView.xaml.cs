using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.System;
using WinUtilsPlus.Core.Pdf;

namespace WinUtilsPlus.App.Controls;

/// <summary>Text, a picture or a drawing on a page, which can be moved. One unit is one point on paper.</summary>
public sealed partial class PdfMarkView : UserControl
{
    private const double SmallestPicture = 12;
    private const double KeyStep = 4;

    // Three dots for each point is sharp on paper.
    private const int DotsPerPoint = 3;

    private readonly TextBox? _text;
    private readonly PdfPicture? _picture;
    private readonly List<(Polyline Line, PdfInk Ink)> _lines = [];
    private PdfColor _color;
    private Point? _from;
    private bool _isSizing;

    private PdfMarkView(double x, double y)
    {
        InitializeComponent();
        Canvas.SetLeft(this, x);
        Canvas.SetTop(this, y);
    }

    public PdfMarkView(PdfText text)
        : this(text.X, text.Y)
    {
        _text = new TextBox
        {
            Style = (Style)Application.Current.Resources["PaperText"],
            Text = text.Text,
            FontSize = text.Size,
        };
        AutomationProperties.SetName(_text, Text.Get("MarkText"));
        IsTabStop = false;
        Color = text.Color;
        Body.Children.Add(_text);
    }

    public PdfMarkView(PdfImage image)
        : this(image.X, image.Y)
    {
        _picture = image.Picture;
        Width = image.Width;
        Height = image.Height;
        Body.Children.Add(new Image { Source = PdfPictures.Show(image.Picture), Stretch = Stretch.Fill });
        AutomationProperties.SetName(this, Text.Get("MarkPicture"));
    }

    public PdfMarkView(IReadOnlyList<PdfInk> ink)
        : this(ink.SelectMany(line => line.Points).Min(point => point.X), ink.SelectMany(line => line.Points).Min(point => point.Y))
    {
        double left = Canvas.GetLeft(this);
        double top = Canvas.GetTop(this);
        foreach (PdfInk line in ink)
        {
            Polyline shape = new()
            {
                StrokeThickness = line.Width,
                StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
            };
            foreach (PdfPoint point in line.Points)
            {
                shape.Points.Add(new Point(point.X - left, point.Y - top));
            }

            _lines.Add((shape, line));
            Body.Children.Add(shape);
        }

        Color = ink[0].Color;
        AutomationProperties.SetName(this, Text.Get("MarkDrawing"));
    }

    public event EventHandler? Selected;

    public event EventHandler? DeleteRequested;

    public bool IsText => _text is not null;

    public bool CanColor => _picture is null;

    public double TextSize
    {
        get => _text?.FontSize ?? 0;
        set
        {
            if (_text is not null)
            {
                _text.FontSize = value;
            }
        }
    }

    public PdfColor Color
    {
        get => _color;
        set
        {
            _color = value;
            SolidColorBrush brush = new(Windows.UI.Color.FromArgb(byte.MaxValue, value.Red, value.Green, value.Blue));
            if (_text is not null)
            {
                _text.Foreground = brush;
            }

            foreach ((Polyline line, _) in _lines)
            {
                line.Stroke = brush;
            }
        }
    }

    public bool IsSelected
    {
        set
        {
            Visibility shown = value ? Visibility.Visible : Visibility.Collapsed;
            Frame.Visibility = shown;
            MoveHandle.Visibility = shown;
            SizeHandle.Visibility = value && _picture is not null ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    public void FocusInside()
    {
        if (_text is null)
        {
            Focus(FocusState.Programmatic);
        }
        else
        {
            _text.Focus(FocusState.Programmatic);
            _text.SelectAll();
        }
    }

    /// <summary>What to save. Empty text is left out.</summary>
    public async Task<IReadOnlyList<PdfMark>> ToMarksAsync(int turns)
    {
        double x = Canvas.GetLeft(this);
        double y = Canvas.GetTop(this);
        if (_picture is not null)
        {
            return [new PdfImage(turns, x, y, Width, Height, _picture)];
        }

        if (_text is null)
        {
            return [.. _lines.Select(line => new PdfInk(
                turns, [.. line.Line.Points.Select(point => new PdfPoint(point.X + x, point.Y + y))], line.Ink.Width, Color))];
        }

        string words = _text.Text.ReplaceLineEndings("\n").TrimEnd();
        if (words.Length == 0)
        {
            return [];
        }

        PdfText text = new(turns, x, y, words, _text.FontSize, Color);
        if (PdfText.IsSimple(words))
        {
            return [text];
        }

        // Windows knows how to draw every alphabet, so keep a picture of what it drew.
        _text.Select(0, 0);
        RenderTargetBitmap drawn = new();
        await drawn.RenderAsync(_text, (int)Math.Ceiling(_text.ActualWidth * DotsPerPoint), (int)Math.Ceiling(_text.ActualHeight * DotsPerPoint));
        return [text with { Picture = await PdfPictures.CaptureAsync(drawn), PictureHeight = _text.ActualHeight }];
    }

    private void OnGotFocus(object sender, RoutedEventArgs args)
    {
        Selected?.Invoke(this, EventArgs.Empty);
    }

    private void OnMovePressed(object sender, PointerRoutedEventArgs args)
    {
        Press(sender, args, isSizing: false);
    }

    private void OnSizePressed(object sender, PointerRoutedEventArgs args)
    {
        Press(sender, args, isSizing: true);
    }

    private void Press(object sender, PointerRoutedEventArgs args, bool isSizing)
    {
        args.Handled = true;
        _isSizing = isSizing;
        _from = args.GetCurrentPoint((UIElement)Parent).Position;
        ((UIElement)sender).CapturePointer(args.Pointer);
        if (_text is null)
        {
            Focus(FocusState.Pointer);
        }

        Selected?.Invoke(this, EventArgs.Empty);
    }

    private void OnPointerMoved(object sender, PointerRoutedEventArgs args)
    {
        if (_from is not Point from)
        {
            return;
        }

        Point to = args.GetCurrentPoint((UIElement)Parent).Position;
        _from = to;
        if (_isSizing)
        {
            // Keep the shape of the picture.
            double width = Math.Max(SmallestPicture, Width + to.X - from.X);
            Height *= width / Width;
            Width = width;
        }
        else
        {
            MoveBy(to.X - from.X, to.Y - from.Y);
        }
    }

    private void OnPointerReleased(object sender, PointerRoutedEventArgs args)
    {
        _from = null;
        ((UIElement)sender).ReleasePointerCapture(args.Pointer);
    }

    private void MoveBy(double x, double y)
    {
        // Keep a corner on the paper, so it can't get lost.
        Canvas paper = (Canvas)Parent;
        Canvas.SetLeft(this, Math.Clamp(Canvas.GetLeft(this) + x, SmallestPicture - ActualWidth, paper.Width - SmallestPicture));
        Canvas.SetTop(this, Math.Clamp(Canvas.GetTop(this) + y, SmallestPicture - ActualHeight, paper.Height - SmallestPicture));
    }

    private void OnKeyDown(object sender, KeyRoutedEventArgs args)
    {
        // Inside text, these keys belong to the text.
        if (_text is not null)
        {
            return;
        }

        args.Handled = true;
        switch (args.Key)
        {
            case VirtualKey.Left:
                MoveBy(-KeyStep, 0);
                break;
            case VirtualKey.Right:
                MoveBy(KeyStep, 0);
                break;
            case VirtualKey.Up:
                MoveBy(0, -KeyStep);
                break;
            case VirtualKey.Down:
                MoveBy(0, KeyStep);
                break;
            case VirtualKey.Delete:
                DeleteRequested?.Invoke(this, EventArgs.Empty);
                break;
            default:
                args.Handled = false;
                break;
        }
    }
}
