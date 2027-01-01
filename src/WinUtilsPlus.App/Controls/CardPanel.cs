using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace WinUtilsPlus.App.Controls;

/// <summary>Fits as many equal columns as it can. Each row is as tall as its tallest card, so large text is not cut off.</summary>
public sealed partial class CardPanel : Panel
{
    private const double MinColumnWidth = 200;
    private const double Gap = 12;

    protected override Size MeasureOverride(Size availableSize)
    {
        double width = double.IsInfinity(availableSize.Width) ? MinColumnWidth : availableSize.Width;
        (int columns, double columnWidth) = GetColumns(width);
        foreach (UIElement child in Children)
        {
            child.Measure(new Size(columnWidth, double.PositiveInfinity));
        }

        double[] rows = GetRowHeights(columns);
        return new Size(width, rows.Sum() + (Gap * Math.Max(0, rows.Length - 1)));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        (int columns, double columnWidth) = GetColumns(finalSize.Width);
        double[] rows = GetRowHeights(columns);
        double top = 0;
        for (int i = 0; i < Children.Count; i++)
        {
            int column = i % columns;
            if (i > 0 && column == 0)
            {
                top += rows[(i / columns) - 1] + Gap;
            }

            Children[i].Arrange(new Rect(column * (columnWidth + Gap), top, columnWidth, rows[i / columns]));
        }

        return finalSize;
    }

    private static (int Count, double Width) GetColumns(double width)
    {
        int count = Math.Max(1, (int)((width + Gap) / (MinColumnWidth + Gap)));
        return (count, Math.Max(0, (width - (Gap * (count - 1))) / count));
    }

    private double[] GetRowHeights(int columns)
    {
        return Children.Chunk(columns).Select(row => row.Max(card => card.DesiredSize.Height)).ToArray();
    }
}
