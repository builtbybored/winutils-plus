namespace WinUtilsPlus.App.Pages;

/// <summary>A tool page that the right-click menu can set up.</summary>
internal interface IQuickTool
{
    /// <param name="choice">What to pick, or null for the usual choice.</param>
    /// <param name="startsNow">Whether to begin without waiting for the main button.</param>
    void Use(string? choice, bool startsNow);
}
