namespace WinUtilsPlus.App.Pages;

/// <summary>A tool page that the right-click menu can set up.</summary>
internal interface IQuickTool
{
    /// <param name="choice">What to pick, or null for the usual choice.</param>
    void Use(string? choice);
}
