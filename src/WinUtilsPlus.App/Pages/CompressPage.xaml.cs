using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using WinUtilsPlus.App.Tools;
using WinUtilsPlus.Core;
using WinUtilsPlus.Core.Compressing;

namespace WinUtilsPlus.App.Pages;

public sealed partial class CompressPage : Page, IQuickTool
{
    public CompressPage()
    {
        InitializeComponent();
        BalancedChoice.IsChecked = true;
        View.Target = () => Level.ToString();
        View.FolderName = () => Text.Get("CompressedFolder");
        View.Work = (file, folder, isNewFolder) =>
        {
            CompressLevel level = Level;
            string name = Path.GetFileNameWithoutExtension(file.Name);

            // In a folder of their own, the copies can keep their names.
            string saveAs = isNewFolder ? name : Text.Format("CompressedName", name);
            return cancel => FileCompressor.Compress(file.FullPath, level, saveAs, cancel, folder);
        };
    }

    private CompressLevel Level =>
        Enum.Parse<CompressLevel>((string)Choices.Children.Cast<RadioButton>().First(choice => choice.IsChecked == true).Tag);

    public void Use(string? choice, bool startsNow)
    {
        if (startsNow)
        {
            View.Start();
        }
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        View.Show((ToolInfo)e.Parameter);
    }

    private void OnLevelChecked(object sender, RoutedEventArgs args)
    {
        Hint.Text = Text.Get($"CompressHint{Level}");
        View.Refresh();
    }
}
