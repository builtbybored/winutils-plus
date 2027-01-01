using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinUtilsPlus.App.Launching;
using WinUtilsPlus.Core;

namespace WinUtilsPlus.App.Pages;

public sealed partial class SettingsPage : Page
{
    private bool _showing;

    public SettingsPage()
    {
        InitializeComponent();
        Show();
    }

    private static void Select(StackPanel choices, string tag)
    {
        choices.Children.Cast<RadioButton>().Single(choice => (string)choice.Tag == tag).IsChecked = true;
    }

    private static T ChoiceOf<T>(object sender)
        where T : struct, Enum
    {
        return Enum.Parse<T>((string)((RadioButton)sender).Tag);
    }

    /// <summary>Makes the page match the saved settings.</summary>
    private void Show()
    {
        AppSettings settings = Workspace.Settings;
        _showing = true;
        Select(Themes, settings.Theme.ToString());
        Select(Places, settings.SaveTo.ToString());
        FolderPath.Text = settings.SaveFolder ?? "";
        FolderLine.Visibility = settings.SaveTo == SaveChoice.Folder ? Visibility.Visible : Visibility.Collapsed;
        GroupSwitch.IsOn = settings.GroupResults;
        OpenSwitch.IsOn = settings.OpenWhenDone;
        MenuSwitch.IsOn = settings.ShowInRightClickMenu;
        _showing = false;
    }

    private void OnThemeChecked(object sender, RoutedEventArgs args)
    {
        if (!_showing)
        {
            Workspace.Change(Workspace.Settings with { Theme = ChoiceOf<ThemeChoice>(sender) });
        }
    }

    private async void OnPlaceChecked(object sender, RoutedEventArgs args)
    {
        if (_showing)
        {
            return;
        }

        SaveChoice place = ChoiceOf<SaveChoice>(sender);
        if (place == SaveChoice.Folder && !Directory.Exists(Workspace.Settings.SaveFolder))
        {
            await ChooseFolderAsync();
            return;
        }

        Workspace.Change(Workspace.Settings with { SaveTo = place });
        Show();
    }

    private async void OnChangeFolder(object sender, RoutedEventArgs args)
    {
        await ChooseFolderAsync();
    }

    private async Task ChooseFolderAsync()
    {
        if (await FolderPrompt.AskAsync(XamlRoot) is string folder)
        {
            Workspace.Change(Workspace.Settings with { SaveTo = SaveChoice.Folder, SaveFolder = folder });
        }

        // After a cancel, this goes back to the choice that was there before.
        Show();
    }

    private void OnToggled(object sender, RoutedEventArgs args)
    {
        if (!_showing)
        {
            Workspace.Change(Workspace.Settings with { GroupResults = GroupSwitch.IsOn, OpenWhenDone = OpenSwitch.IsOn });
        }
    }

    private async void OnMenuToggled(object sender, RoutedEventArgs args)
    {
        if (!_showing)
        {
            Workspace.Change(Workspace.Settings with { ShowInRightClickMenu = MenuSwitch.IsOn });
            await FileExplorerMenu.ApplyAsync();
        }
    }
}
