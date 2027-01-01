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
        View.Target = () => IsCustom ? $"Custom {LargestSize}" : Level.ToString();
        View.FolderName = () => Text.Get("CompressedFolder");
        View.Work = (file, folder, isNewFolder) =>
        {
            string name = Path.GetFileNameWithoutExtension(file.Name);

            // In a folder of their own, the copies can keep their names.
            string saveAs = isNewFolder ? name : Text.Format("CompressedName", name);
            if (IsCustom)
            {
                long largest = LargestSize;
                return cancel => FileCompressor.CompressTo(file.FullPath, largest, saveAs, cancel, folder);
            }

            CompressLevel level = Level;
            return cancel => FileCompressor.Compress(file.FullPath, level, saveAs, cancel, folder);
        };
    }

    private const double UsualSize = 500;
    private const int Kilobyte = 1024;

    private string Choice => (string)Choices.Children.Cast<RadioButton>().First(choice => choice.IsChecked == true).Tag;

    private CompressLevel Level => Enum.Parse<CompressLevel>(Choice);

    private bool IsCustom => CustomChoice.IsChecked == true;

    private long LargestSize => (long)(SizeBox.Value * (UnitBox.SelectedIndex == 0 ? Kilobyte : Kilobyte * Kilobyte));

    public void Use(string? choice)
    {
        if (Choices.Children.Cast<RadioButton>().FirstOrDefault(button => (string)button.Tag == choice) is RadioButton picked)
        {
            picked.IsChecked = true;
        }
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        View.Show((ToolInfo)e.Parameter);
    }

    private void OnLevelChecked(object sender, RoutedEventArgs args)
    {
        Hint.Text = Text.Get($"CompressHint{Choice}");
        CustomSize.Visibility = IsCustom ? Visibility.Visible : Visibility.Collapsed;
        View.Refresh();
    }

    private void OnSizeChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (double.IsNaN(sender.Value))
        {
            sender.Value = UsualSize;
        }

        View.Refresh();
    }

    private void OnUnitChanged(object sender, SelectionChangedEventArgs args)
    {
        View.Refresh();
    }
}
