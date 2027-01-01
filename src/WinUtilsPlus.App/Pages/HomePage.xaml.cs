using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinUtilsPlus.App.Tools;

namespace WinUtilsPlus.App.Pages;

public sealed partial class HomePage : Page
{
    public HomePage()
    {
        InitializeComponent();
        Tiles.ItemsSource = ToolCatalog.Popular;
    }

    private void OnOpenTool(object sender, RoutedEventArgs args)
    {
        ToolInfo tool = (ToolInfo)((Button)sender).Tag;
        Frame.Navigate(tool.Page, tool);
    }
}
