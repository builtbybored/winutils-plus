using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;

namespace WinUtilsPlus.App.Tools;

public enum ToolCategory
{
    Images,
    Pdf,
    Media,
    Storage,
    Files,
}

/// <summary>What a tool card shows. The words are in Strings/en-US/Resources.resw under the tool's id.</summary>
public sealed class ToolInfo(string id, ToolCategory category, string iconPath)
{
    public string Id { get; } = id;

    public ToolCategory Category { get; } = category;

    public string DisplayName => Text.Get($"Tool{Id}Name");

    public string Description => Text.Get($"Tool{Id}Description");

    public string AccessibleName => Text.Format("ComingSoonAccessibleName", DisplayName);

    /// <summary>A new shape each time, because a shape can only be used in one place.</summary>
    public Geometry Icon => (Geometry)XamlBindingHelper.ConvertValue(typeof(Geometry), iconPath);
}
