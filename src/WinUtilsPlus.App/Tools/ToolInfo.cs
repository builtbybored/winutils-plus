using WinUtilsPlus.App.Pages;
using WinUtilsPlus.Core;

namespace WinUtilsPlus.App.Tools;

public enum Section
{
    Home,
    Convert,
    Compress,
    Shrink,
    Upscale,
    Background,
    Metadata,
    Pdf,
    Storage,
    Files,
    Settings,
}

/// <summary>One entry in the left bar. Icons come from the Segoe Fluent Icons font in Windows 11.</summary>
public sealed class SectionInfo(Section section, string glyph)
{
    public Section Section { get; } = section;

    public string Glyph { get; } = glyph;

    public string Label => Text.Get($"Section{Section}");

    /// <summary>Screen readers use this as the name of the list item.</summary>
    public override string ToString()
    {
        return Label;
    }
}

/// <param name="kinds">The files this tool is for.</param>
public sealed class ToolInfo(string id, Section section, string glyph, params FileKind[] kinds)
{
    public string Id { get; } = id;

    public Section Section { get; } = section;

    public string Glyph { get; } = glyph;

    /// <summary>The page that runs the tool. Until there is one, a page says that it is coming soon.</summary>
    public Type Page { get; init; } = typeof(ToolPage);

    /// <summary>Which of those files it can handle today.</summary>
    public Func<SelectedFile, bool> WorksOn { get; init; } = _ => false;

    public string DisplayName => Text.Get($"Tool{Id}");

    /// <summary>Where to find it, when that isn't clear from its name.</summary>
    public string Place => ToolCatalog.In(Section).Count > 1 ? Text.Get($"Section{Section}") : "";

    public string AccessibleName => Page == typeof(ToolPage) ? Text.Format("ComingSoonAccessibleName", DisplayName) : DisplayName;

    public bool IsFor(SelectedFile file)
    {
        return kinds.Contains(file.Kind);
    }

    /// <summary>Screen readers use this as the name of the list item.</summary>
    public override string ToString()
    {
        return AccessibleName;
    }
}
