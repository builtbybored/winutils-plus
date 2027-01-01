using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
using Windows.Graphics;
using WinUtilsPlus.App.Pages;
using WinUtilsPlus.App.Tools;

namespace WinUtilsPlus.App;

public sealed partial class MainWindow : Window
{
    private const int StartWidth = 1240;
    private const int StartHeight = 800;
    private const int MinWidth = 860;
    private const int MinHeight = 560;

    private bool _showingPage;

    public MainWindow()
    {
        InitializeComponent();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
        AppWindow.TitleBar.PreferredTheme = TitleBarTheme.UseDefaultAppMode;
        SectionBar.ItemsSource = ToolCatalog.Sections;
        PageFrame.Navigate(typeof(HomePage));
    }

    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        // Window sizes are in screen pixels, so allow for display scaling.
        double scale = Root.XamlRoot.RasterizationScale;
        RectInt32 screen = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
        int width = Math.Min((int)(StartWidth * scale), screen.Width);
        int height = Math.Min((int)(StartHeight * scale), screen.Height);
        AppWindow.MoveAndResize(new RectInt32(
            screen.X + ((screen.Width - width) / 2), screen.Y + ((screen.Height - height) / 2), width, height));

        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.PreferredMinimumWidth = (int)(MinWidth * scale);
            presenter.PreferredMinimumHeight = (int)(MinHeight * scale);
        }
    }

    /// <summary>Makes the menus match the page, however the person got there.</summary>
    private void OnNavigated(object sender, NavigationEventArgs args)
    {
        ToolInfo? tool = args.Parameter as ToolInfo;
        Section section = tool?.Section ?? Section.Home;
        SectionInfo current = ToolCatalog.Sections.Single(item => item.Section == section);

        _showingPage = true;
        if (PaneTitle.Text != current.Label)
        {
            PaneTitle.Text = current.Label;
            ToolList.ItemsSource = ToolCatalog.In(section);
        }

        SectionBar.SelectedItem = current;
        ToolList.SelectedItem = tool;
        _showingPage = false;

        ToolPane.Visibility = tool is null ? Visibility.Collapsed : Visibility.Visible;
        AppTitleBar.IsBackButtonEnabled = PageFrame.CanGoBack;
    }

    private void OnSectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (_showingPage || SectionBar.SelectedItem is not SectionInfo current)
        {
            return;
        }

        if (current.Section == Section.Home)
        {
            PageFrame.Navigate(typeof(HomePage));
        }
        else
        {
            PageFrame.Navigate(typeof(ToolPage), ToolCatalog.In(current.Section)[0]);
        }
    }

    private void OnToolChanged(object sender, SelectionChangedEventArgs args)
    {
        if (!_showingPage && ToolList.SelectedItem is ToolInfo tool)
        {
            PageFrame.Navigate(typeof(ToolPage), tool);
        }
    }

    private void OnBackRequested(TitleBar sender, object args)
    {
        if (PageFrame.CanGoBack)
        {
            PageFrame.GoBack();
        }
    }

    private void OnSearchTextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason == AutoSuggestionBoxTextChangeReason.UserInput)
        {
            sender.ItemsSource = string.IsNullOrWhiteSpace(sender.Text) ? null : ToolCatalog.Search(sender.Text);
        }
    }

    private void OnSearchSubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        ToolInfo? tool = args.ChosenSuggestion as ToolInfo;
        if (tool is null && !string.IsNullOrWhiteSpace(args.QueryText))
        {
            tool = ToolCatalog.Search(args.QueryText).FirstOrDefault();
        }

        if (tool is not null)
        {
            sender.Text = "";
            PageFrame.Navigate(typeof(ToolPage), tool);
        }
    }

    private void OnSearchShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = SearchBox.Focus(FocusState.Keyboard);
    }
}
