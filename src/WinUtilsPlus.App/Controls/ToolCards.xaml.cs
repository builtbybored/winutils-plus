using Microsoft.UI.Xaml.Controls;
using WinUtilsPlus.App.Tools;

namespace WinUtilsPlus.App.Controls;

public sealed partial class ToolCards : UserControl
{
    public ToolCards()
    {
        InitializeComponent();
    }

    public void Show(IEnumerable<ToolInfo> tools)
    {
        Cards.ItemsSource = tools.ToList();
    }
}
