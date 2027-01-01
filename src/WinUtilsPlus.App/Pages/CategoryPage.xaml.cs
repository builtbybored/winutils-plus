using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using WinUtilsPlus.App.Tools;

namespace WinUtilsPlus.App.Pages;

public sealed partial class CategoryPage : Page
{
    public CategoryPage()
    {
        InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        ToolCategory category = (ToolCategory)e.Parameter;
        PageTitle.Text = Text.Get($"Category{category}");
        Tools.Show(ToolCatalog.In(category));
    }
}
