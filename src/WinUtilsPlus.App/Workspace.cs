using WinUtilsPlus.Core;

namespace WinUtilsPlus.App;

/// <summary>What every page shares while the app is open: the chosen files and the work done on them.</summary>
internal static class Workspace
{
    public static FileSelection Files { get; } = new();

    public static JobQueue Jobs { get; } = new();
}
