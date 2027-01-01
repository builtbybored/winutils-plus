using WinUtilsPlus.Core;

namespace WinUtilsPlus.App.Pages;

public sealed record ChosenFile(string Name, string Info)
{
    public static ChosenFile From(string path)
    {
        string name = Path.GetFileName(Path.TrimEndingDirectorySeparator(path));
        try
        {
            return Directory.Exists(path)
                ? new ChosenFile(name, Text.Get("ChosenFolder"))
                : new ChosenFile(name, FileSize.Format(new FileInfo(path).Length));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return new ChosenFile(name, Text.Get("ChosenUnreadable"));
        }
    }
}
