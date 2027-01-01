using System.Globalization;

namespace WinUtilsPlus.Core;

/// <summary>What the app was started to do, such as from the right-click menu.</summary>
/// <param name="Tool">The tool to open, or null for Home.</param>
/// <param name="Choice">What to pick in that tool, such as a format.</param>
/// <param name="StartsNow">Whether to begin without waiting for the main button.</param>
public sealed record LaunchRequest(string? Tool, string? Choice, bool StartsNow, IReadOnlyList<string> Files)
{
    /// <summary>Reads what <see cref="Arguments"/> wrote, followed by any number of files. Anything unknown is ignored.</summary>
    public static LaunchRequest Parse(IReadOnlyList<string> arguments)
    {
        string? tool = null;
        string? choice = null;
        bool startsNow = false;
        List<string> files = [];
        for (int i = 0; i < arguments.Count; i++)
        {
            switch (arguments[i])
            {
                case "--tool" when i + 1 < arguments.Count:
                    tool = arguments[++i];
                    break;
                case "--choose" when i + 1 < arguments.Count:
                    choice = arguments[++i];
                    break;
                case "--start":
                    startsNow = true;
                    break;
                default:
                    if (Path.IsPathFullyQualified(arguments[i]))
                    {
                        files.Add(arguments[i]);
                    }

                    break;
            }
        }

        return new LaunchRequest(tool, choice, startsNow, files);
    }

    public static string Arguments(string? tool = null, string? choice = null, bool startsNow = false)
    {
        return (tool is null ? "" : $"--tool {tool}") + (choice is null ? "" : $" --choose {choice}") + (startsNow ? " --start" : "");
    }

    /// <summary>The files in the order people see them, because Windows starts the app for each one in no clear order.</summary>
    public SelectedFile[] ReadFiles()
    {
        return [.. Files
            .Order(StringComparer.Create(CultureInfo.CurrentCulture, CompareOptions.IgnoreCase | CompareOptions.NumericOrdering))
            .Select(SelectedFile.Read)];
    }

    /// <summary>Windows starts the app once for each selected file, so put those starts back together.</summary>
    public bool CanJoin(LaunchRequest other)
    {
        return (Tool, Choice, StartsNow) == (other.Tool, other.Choice, other.StartsNow);
    }
}
