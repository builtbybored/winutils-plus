namespace WinUtilsPlus.App.Tools;

public enum Section
{
    Home,
    Images,
    Pdf,
    Media,
    Storage,
    Files,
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

public sealed class ToolInfo(string id, Section section, string glyph)
{
    public string Id { get; } = id;

    public Section Section { get; } = section;

    public string Glyph { get; } = glyph;

    public string DisplayName => Text.Get($"Tool{Id}");

    public string SectionName => Text.Get($"Section{Section}");

    public string AccessibleName => Text.Format("ComingSoonAccessibleName", DisplayName);

    /// <summary>Screen readers use this as the name of the list item.</summary>
    public override string ToString()
    {
        return AccessibleName;
    }
}
