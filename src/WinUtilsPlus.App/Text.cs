using System.Globalization;
using Microsoft.Windows.ApplicationModel.Resources;

namespace WinUtilsPlus.App;

/// <summary>Reads user-facing words from Strings/en-US/Resources.resw.</summary>
internal static class Text
{
    private static readonly ResourceLoader Loader = new();

    public static string Get(string name)
    {
        return Loader.GetString(name);
    }

    public static string Format(string name, params object[] values)
    {
        return string.Format(CultureInfo.CurrentCulture, Get(name), values);
    }
}
