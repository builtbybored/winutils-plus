using Microsoft.UI.Xaml;
using Microsoft.Windows.Storage.Pickers;

namespace WinUtilsPlus.App;

internal static class FolderPrompt
{
    /// <summary>Asks for a folder. Returns null when the person cancels.</summary>
    public static async Task<string?> AskAsync(XamlRoot root)
    {
        FolderPicker picker = new(root.ContentIslandEnvironment.AppWindowId);
        return (await picker.PickSingleFolderAsync())?.Path is { Length: > 0 } path ? path : null;
    }
}
