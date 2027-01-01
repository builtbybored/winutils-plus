using Windows.Storage;
using Windows.System;

namespace WinUtilsPlus.App;

/// <summary>Opens results in File Explorer.</summary>
internal static class ResultViewer
{
    /// <summary>Opens the folder that holds a result, with the result selected.</summary>
    public static async Task ShowFileAsync(string path)
    {
        FolderLauncherOptions options = new();
        try
        {
            options.ItemsToSelect.Add(await StorageFile.GetFileFromPathAsync(path));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // The result was moved or deleted since, so open its folder with nothing selected.
        }

        await OpenAsync(Path.GetDirectoryName(path)!, options);
    }

    public static Task ShowFolderAsync(string folder)
    {
        return OpenAsync(folder, new FolderLauncherOptions());
    }

    private static async Task OpenAsync(string folder, FolderLauncherOptions options)
    {
        if (Directory.Exists(folder))
        {
            await Launcher.LaunchFolderPathAsync(folder, options);
        }
    }
}
