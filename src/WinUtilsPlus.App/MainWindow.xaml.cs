using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Graphics;
using WinUtilsPlus.App.Controls;
using WinUtilsPlus.App.Pages;
using WinUtilsPlus.App.Tools;

namespace WinUtilsPlus.App;

public sealed partial class MainWindow : Window
{
    private const int StartWidth = 1180;
    private const int StartHeight = 780;
    private const int MinWidth = 720;
    private const int MinHeight = 520;

    public MainWindow()
    {
        InitializeComponent();
        AppWindow.TitleBar.PreferredTheme = TitleBarTheme.UseDefaultAppMode;
        Menu.SelectedItem = HomeItem;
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

    private void OnMenuSelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (Menu.SelectedItem is not MenuItem item)
        {
            return;
        }

        if (item.Tag is string category)
        {
            PageFrame.Navigate(typeof(CategoryPage), Enum.Parse<ToolCategory>(category));
        }
        else
        {
            PageFrame.Navigate(typeof(HomePage));
        }
    }
}
