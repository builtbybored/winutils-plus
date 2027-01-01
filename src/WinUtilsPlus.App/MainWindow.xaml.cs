using System.Globalization;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
using Windows.Graphics;
using WinUtilsPlus.App.Launching;
using WinUtilsPlus.App.Pages;
using WinUtilsPlus.App.Tools;
using WinUtilsPlus.Core;

namespace WinUtilsPlus.App;

public sealed partial class MainWindow : Window
{
    private const int StartWidth = 1240;
    private const int StartHeight = 800;
    private const int MinWidth = 860;
    private const int MinHeight = 660;

    private static readonly TimeSpan TimeForMoreFiles = TimeSpan.FromMilliseconds(400);

    private readonly DispatcherQueueTimer _wait;
    private LaunchRequest? _request;
    private bool _showingPage;

    public MainWindow()
    {
        InitializeComponent();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
        AppWindow.Closing += OnClosing;
        SectionBar.ItemsSource = ToolCatalog.Sections;
        SettingsBar.ItemsSource = new[] { ToolCatalog.Settings };
        Workspace.SettingsChanged += (_, _) => ApplyTheme();
        ApplyTheme();
        PageFrame.Navigate(typeof(HomePage));
        _wait = DispatcherQueue.CreateTimer();
        _wait.Interval = TimeForMoreFiles;
        _wait.IsRepeating = false;
        _wait.Tick += (_, _) => Answer();
    }

    /// <summary>Does what the app was started for. Starts for the same action on other files are put together first.</summary>
    public void Receive(LaunchRequest request)
    {
        if (_request is not null && !_request.CanJoin(request))
        {
            Answer();
        }

        _request = _request is null ? request : _request with { Files = [.. _request.Files, .. request.Files] };
        _wait.Start();
    }

    private async void Answer()
    {
        _wait.Stop();
        if (_request is not LaunchRequest request)
        {
            return;
        }

        _request = null;
        Activate();
        SingleInstance.BringToFront(WinRT.Interop.WindowNative.GetWindowHandle(this));
        if (request.Files.Count == 0)
        {
            return;
        }

        // Windows starts the app for each file in no clear order.
        SelectedFile[] files = await Task.Run(() => request.Files
            .Order(StringComparer.Create(CultureInfo.CurrentCulture, CompareOptions.IgnoreCase | CompareOptions.NumericOrdering))
            .Select(SelectedFile.Read)
            .ToArray());

        // Work on just these files, unless that would disturb something that isn't finished.
        bool isBusy = Workspace.Jobs.IsRunning || Workspace.HasUnsavedPages;
        if (!isBusy)
        {
            Workspace.Files.Clear();
        }

        Workspace.Files.Add(files);
        if (ToolCatalog.All.FirstOrDefault(tool => tool.Id == request.Tool) is not ToolInfo tool)
        {
            PageFrame.Navigate(typeof(HomePage));
            return;
        }

        Open(tool);
        (PageFrame.Content as IQuickTool)?.Use(request.Choice, request.StartsNow && !isBusy);
    }

    private void ApplyTheme()
    {
        (Root.RequestedTheme, AppWindow.TitleBar.PreferredTheme) = Workspace.Settings.Theme switch
        {
            ThemeChoice.Light => (ElementTheme.Light, TitleBarTheme.Light),
            ThemeChoice.Dark => (ElementTheme.Dark, TitleBarTheme.Dark),
            _ => (ElementTheme.Default, TitleBarTheme.UseDefaultAppMode),
        };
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
        bool isSettings = args.SourcePageType == typeof(SettingsPage);
        Section section = tool?.Section ?? Section.Home;
        SectionInfo current = ToolCatalog.Sections.Single(item => item.Section == section);

        _showingPage = true;
        if (PaneTitle.Text != current.Label)
        {
            PaneTitle.Text = current.Label;
            ToolList.ItemsSource = ToolCatalog.In(section);
        }

        SectionBar.SelectedItem = isSettings ? null : current;
        SettingsBar.SelectedItem = isSettings ? ToolCatalog.Settings : null;
        ToolList.SelectedItem = tool;
        _showingPage = false;

        // A section with one tool needs no list.
        bool hasList = tool is not null && ToolCatalog.In(section).Count > 1;
        ToolPane.Visibility = hasList ? Visibility.Visible : Visibility.Collapsed;
        AppTitleBar.IsBackButtonEnabled = PageFrame.CanGoBack;
        Jobs.OpenTool = tool?.Id;
    }

    private void Open(ToolInfo tool)
    {
        PageFrame.Navigate(tool.Page, tool);
    }

    private void OnOpenJobs(object? sender, EventArgs args)
    {
        Open(ToolCatalog.All.Single(tool => tool.Id == Workspace.Jobs.Tool));
    }

    /// <summary>Stops a running job cleanly first, so no half-written file is left behind.</summary>
    private void OnClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (!Workspace.Jobs.IsRunning)
        {
            return;
        }

        args.Cancel = true;
        sender.Hide();
        Workspace.Jobs.Changed += (_, _) =>
        {
            if (!Workspace.Jobs.IsRunning)
            {
                Close();
            }
        };
        Workspace.Jobs.Cancel();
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
            Open(ToolCatalog.In(current.Section)[0]);
        }
    }

    private void OnSettingsSelected(object sender, SelectionChangedEventArgs args)
    {
        if (!_showingPage && SettingsBar.SelectedItem is not null)
        {
            PageFrame.Navigate(typeof(SettingsPage));
        }
    }

    private void OnToolChanged(object sender, SelectionChangedEventArgs args)
    {
        if (!_showingPage && ToolList.SelectedItem is ToolInfo tool)
        {
            Open(tool);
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
            Open(tool);
        }
    }

    private void OnSearchShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = SearchBox.Focus(FocusState.Keyboard);
    }
}
