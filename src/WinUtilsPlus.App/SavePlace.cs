using Microsoft.UI.Xaml;
using WinUtilsPlus.Core;

namespace WinUtilsPlus.App;

/// <summary>Where the next results go, following the choices in Settings.</summary>
/// <param name="Folder">Null means beside each original.</param>
/// <param name="IsNewFolder">Whether the results share a new folder of their own.</param>
internal sealed record SavePlace(ResultFolder? Folder, bool IsNewFolder)
{
    /// <summary>Asks for a folder when Settings say so. Returns null when the person cancels.</summary>
    /// <param name="beside">The file to save beside, unless another place was chosen.</param>
    public static async Task<SavePlace?> ChooseAsync(XamlRoot root, SelectedFile beside, int results, string newFolderName)
    {
        AppSettings settings = Workspace.Settings;
        string? parent = settings.SaveTo switch
        {
            SaveChoice.Original => Path.GetDirectoryName(beside.FullPath) ?? beside.FullPath,

            // Ask as well when the saved folder is gone, such as on a USB drive that was taken out.
            SaveChoice.Folder when Directory.Exists(settings.SaveFolder) => settings.SaveFolder,
            _ => await FolderPrompt.AskAsync(root),
        };
        if (parent is null)
        {
            return null;
        }

        bool isNewFolder = results > 1 && settings.GroupResults;
        ResultFolder? folder = isNewFolder ? new ResultFolder(parent, newFolderName)
            : settings.SaveTo == SaveChoice.Original ? null
            : new ResultFolder(parent);
        return new SavePlace(folder, isNewFolder);
    }

    /// <summary>Opens the results in File Explorer, if Settings say so and there are any.</summary>
    public async Task OpenAsync(IEnumerable<Job> jobs)
    {
        if (Workspace.Settings.OpenWhenDone && !Workspace.Jobs.WasCancelled
            && jobs.FirstOrDefault(job => job.State == JobState.Done)?.ResultPath is string result)
        {
            await (IsNewFolder
                ? ResultViewer.ShowFolderAsync(Path.GetDirectoryName(result)!)
                : ResultViewer.ShowFileAsync(result));
        }
    }
}
