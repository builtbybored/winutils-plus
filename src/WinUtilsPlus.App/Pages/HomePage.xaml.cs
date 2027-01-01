using System.Collections.Specialized;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinUtilsPlus.App.Tools;
using WinUtilsPlus.Core;

namespace WinUtilsPlus.App.Pages;

/// <summary>A place to drop files. Once there are some, it shows what can be done with them.</summary>
public sealed partial class HomePage : Page
{
    private const double SpaceAroundTray = 72;

    private static FileSelection Files => Workspace.FilesOf(null);

    public HomePage()
    {
        InitializeComponent();
        Refresh();
    }

    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        ((INotifyCollectionChanged)Files.Items).CollectionChanged += OnFilesChanged;
        Refresh();
    }

    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        ((INotifyCollectionChanged)Files.Items).CollectionChanged -= OnFilesChanged;
    }

    private void OnFilesChanged(object? sender, NotifyCollectionChangedEventArgs args)
    {
        Refresh();
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs args)
    {
        // The drop area is all there is on an empty page, so let it fill the page.
        Tray.EmptyHeight = Math.Max(0, args.NewSize.Height - SpaceAroundTray);
    }

    private void Refresh()
    {
        IReadOnlyList<ToolChoice> choices = ToolCatalog.For(Files.Items);
        Tiles.ItemsSource = choices;
        Question.Text = Text.Get(choices.Count > 0 ? "HomeQuestion" : "HomeNoTools");
        Choices.Visibility = Files.Items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnOpenTool(object sender, RoutedEventArgs args)
    {
        ToolInfo tool = (ToolInfo)((Button)sender).Tag;
        Workspace.Give(tool.Id, Files.Items.Where(tool.IsFor));
        Frame.Navigate(tool.Page, tool);
    }
}
