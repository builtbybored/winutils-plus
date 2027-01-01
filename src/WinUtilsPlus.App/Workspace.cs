using Microsoft.UI.Xaml;
using WinUtilsPlus.Core;

namespace WinUtilsPlus.App;

/// <summary>What the app remembers while it is open: the files chosen in each place, the work done on them and the settings.</summary>
internal static class Workspace
{
    private static readonly SettingsStore Store = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WinUtilsPlus", "settings.json"));

    private static readonly Dictionary<string, FileSelection> Lists = [];

    public static event EventHandler? SettingsChanged;

    public static JobQueue Jobs { get; } = new();

    public static AppSettings Settings { get; private set; } = Store.Load();

    /// <summary>Whether someone is putting a PDF together that isn't saved yet.</summary>
    public static bool HasUnsavedPages { get; set; }

    public static ElementTheme Theme => Settings.Theme switch
    {
        ThemeChoice.Light => ElementTheme.Light,
        ThemeChoice.Dark => ElementTheme.Dark,
        _ => ElementTheme.Default,
    };

    /// <summary>Every tool has its own files, and so does Home, which has no tool.</summary>
    public static FileSelection FilesOf(string? tool)
    {
        if (!Lists.TryGetValue(tool ?? "", out FileSelection? files))
        {
            files = new FileSelection();
            Lists.Add(tool ?? "", files);
        }

        return files;
    }

    /// <summary>Gives a tool these files to work on, in place of the ones it had unless it isn't finished with them.</summary>
    public static void Give(string? tool, IEnumerable<SelectedFile> files)
    {
        SelectedFile[] given = [.. files];
        FileSelection list = FilesOf(tool);
        bool isBusy = (Jobs.IsRunning && Jobs.Tool == tool) || (HasUnsavedPages && tool == "EditPdf");
        if (!isBusy)
        {
            foreach (SelectedFile old in list.Items.Except(given).ToArray())
            {
                list.Remove(old);
            }
        }

        list.Add(given);
    }

    public static void Change(AppSettings settings)
    {
        Settings = settings;
        SettingsChanged?.Invoke(null, EventArgs.Empty);
        try
        {
            Store.Save(settings);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // The choice still works until the app closes.
        }
    }
}
