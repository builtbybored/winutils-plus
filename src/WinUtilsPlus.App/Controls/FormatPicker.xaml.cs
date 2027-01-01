using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using WinUtilsPlus.Core.Converting;

namespace WinUtilsPlus.App.Controls;

/// <summary>A heading with its formats.</summary>
public sealed class FormatSection(string title, IEnumerable<FileFormat> formats) : List<FileFormat>(formats)
{
    public string Title { get; } = title;
}

/// <summary>A searchable list of every format the chosen files can become.</summary>
public sealed partial class FormatPicker : UserControl
{
    private IReadOnlyList<FileFormat> _formats = [];

    public FormatPicker()
    {
        InitializeComponent();
    }

    public event EventHandler<FileFormat>? Picked;

    public static string LongNameOf(FileFormat format)
    {
        return Text.Get($"Format{format.Id}");
    }

    public static string FullNameOf(FileFormat format)
    {
        return $"{format.Name}, {LongNameOf(format)}";
    }

    public void Show(IReadOnlyList<FileFormat> formats)
    {
        _formats = formats;
        SearchBox.Text = "";
        Refresh();
    }

    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        SearchBox.Focus(FocusState.Programmatic);
    }

    private void OnSearchChanged(object sender, TextChangedEventArgs args)
    {
        Refresh();
    }

    private void Refresh()
    {
        FileFormat[] found = Search();
        Groups.Source = found
            .GroupBy(format => format.Group)
            .OrderBy(group => group.Key)
            .Select(group => new FormatSection(Text.Get($"Group{group.Key}"), group))
            .ToArray();
        NoMatch.Visibility = found.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private FileFormat[] Search()
    {
        string words = SearchBox.Text.Trim();
        return [.. _formats
            .Where(format => FullNameOf(format).Contains(words, StringComparison.CurrentCultureIgnoreCase)
                || Text.Get($"Group{format.Group}").Contains(words, StringComparison.CurrentCultureIgnoreCase)
                || format.Extensions.Any(extension => extension.Contains(words, StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(format => format.Name.StartsWith(words, StringComparison.CurrentCultureIgnoreCase))];
    }

    private void OnSearchKeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (args.Key == VirtualKey.Enter && Search().FirstOrDefault() is FileFormat first)
        {
            args.Handled = true;
            Picked?.Invoke(this, first);
        }
    }

    private void OnItemClick(object sender, ItemClickEventArgs args)
    {
        Picked?.Invoke(this, (FileFormat)args.ClickedItem);
    }
}
