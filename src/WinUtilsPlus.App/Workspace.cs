using WinUtilsPlus.Core;

namespace WinUtilsPlus.App;

/// <summary>What every page shares while the app is open: the chosen files, the work done on them and the settings.</summary>
internal static class Workspace
{
    private static readonly SettingsStore Store = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WinUtilsPlus", "settings.json"));

    public static event EventHandler? SettingsChanged;

    public static FileSelection Files { get; } = new();

    public static JobQueue Jobs { get; } = new();

    public static AppSettings Settings { get; private set; } = Store.Load();

    /// <summary>Whether someone is putting a PDF together that isn't saved yet.</summary>
    public static bool HasUnsavedPages { get; set; }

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
