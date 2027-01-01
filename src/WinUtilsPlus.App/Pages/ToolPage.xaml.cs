using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using WinUtilsPlus.App.Tools;

namespace WinUtilsPlus.App.Pages;

public sealed partial class ToolPage : Page
{
    public ToolPage()
    {
        InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        ToolInfo tool = (ToolInfo)e.Parameter;
        Tray.Tool = tool.Id;
        ToolIcon.Glyph = tool.Glyph;
        ToolTitle.Text = tool.DisplayName;
        RunButton.Content = tool.DisplayName;
    }
}
