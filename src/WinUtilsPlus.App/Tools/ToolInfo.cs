using WinUtilsPlus.App.Pages;

namespace WinUtilsPlus.App.Tools;

public enum Section
{
    Home,
    Convert,
    Images,
    Pdf,
    Media,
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

/// <param name="page">The page that runs the tool, or null while the tool is coming soon.</param>
public sealed class ToolInfo(string id, Section section, string glyph, Type? page = null)
{
    public string Id { get; } = id;

    public Section Section { get; } = section;

    public string Glyph { get; } = glyph;

    public Type Page { get; } = page ?? typeof(ToolPage);

    public string DisplayName => Text.Get($"Tool{Id}");

    public string SectionName => Text.Get($"Section{Section}");

    public string AccessibleName => Page == typeof(ToolPage) ? Text.Format("ComingSoonAccessibleName", DisplayName) : DisplayName;

    /// <summary>Screen readers use this as the name of the list item.</summary>
    public override string ToString()
    {
        return AccessibleName;
    }
}
