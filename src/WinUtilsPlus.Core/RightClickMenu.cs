using System.Runtime.Versioning;
using Microsoft.Win32;

namespace WinUtilsPlus.Core;

/// <param name="Arguments">What the app is started with, before the file name.</param>
/// <param name="HasLineAbove">Whether a line sets it apart from the entries above.</param>
public sealed record MenuEntry(string Text, string Arguments, bool HasLineAbove = false);

/// <summary>The entries people see for some kinds of file.</summary>
/// <param name="Id">Letters only. It becomes part of a registry key.</param>
/// <param name="Extensions">With the dot, such as ".png".</param>
public sealed record FileMenu(string Id, IReadOnlyList<string> Extensions, IReadOnlyList<MenuEntry> Entries);

/// <summary>
/// The app's entry in the menu that File Explorer opens with "Show more options". It only writes settings for
/// this user that Windows reads, so none of our code runs inside File Explorer.
/// </summary>
/// <param name="classes">Where Windows keeps them, which is "Software\Classes" for the current user.</param>
[SupportedOSPlatform("windows")]
public sealed class RightClickMenu(RegistryKey classes, string title, string program)
{
    private const string Name = "WinUtilsPlus";
    private const string FileTypes = "SystemFileAssociations";
    private const string Marker = $"{Name}.Menu";
    private const int LineAbove = 0x20;

    /// <returns>False when everything was already in place.</returns>
    public bool Add(IReadOnlyList<FileMenu> menus)
    {
        string version = string.Join('\n', menus.SelectMany(menu =>
            menu.Extensions.Concat(menu.Entries.Select(entry => $"{menu.Id}|{entry}"))).Prepend($"{title}|{program}"));
        using (RegistryKey? marker = classes.OpenSubKey(Marker))
        {
            if (marker?.GetValue("Version") as string == version)
            {
                return false;
            }
        }

        Remove();
        foreach (FileMenu menu in menus)
        {
            string entries = $"{Name}.Menu.{menu.Id}";
            for (int i = 0; i < menu.Entries.Count; i++)
            {
                MenuEntry entry = menu.Entries[i];
                using RegistryKey item = classes.CreateSubKey($@"{entries}\shell\{i + 1:00}");
                item.SetValue("MUIVerb", entry.Text);

                // Without this, Windows hides the entry when more than 15 files are selected.
                item.SetValue("MultiSelectModel", "Player");
                if (entry.HasLineAbove)
                {
                    item.SetValue("CommandFlags", LineAbove, RegistryValueKind.DWord);
                }

                using RegistryKey command = item.CreateSubKey("command");
                command.SetValue("", $"\"{program}\" {entry.Arguments} \"%1\"");
            }

            foreach (string extension in menu.Extensions)
            {
                using RegistryKey type = classes.CreateSubKey($@"{FileTypes}\{extension}\shell\{Name}");
                type.SetValue("MUIVerb", title);
                type.SetValue("MultiSelectModel", "Player");
                type.SetValue("ExtendedSubCommandsKey", entries);
            }
        }

        using RegistryKey done = classes.CreateSubKey(Marker);
        done.SetValue("Version", version);
        return true;
    }

    /// <summary>Takes away everything <see cref="Add"/> wrote, and nothing else.</summary>
    /// <returns>False when there was nothing to take away.</returns>
    public bool Remove()
    {
        bool found = false;
        using (RegistryKey? types = classes.OpenSubKey(FileTypes, writable: true))
        {
            foreach (string extension in types?.GetSubKeyNames() ?? [])
            {
                string shell = $@"{extension}\shell";
                using RegistryKey? entry = types!.OpenSubKey($@"{shell}\{Name}");
                if (entry is null)
                {
                    continue;
                }

                found = true;
                types.DeleteSubKeyTree($@"{shell}\{Name}");

                // These were made by us if nothing else is in them.
                DeleteIfEmpty(types, shell);
                DeleteIfEmpty(types, extension);
            }
        }

        foreach (string key in classes.GetSubKeyNames().Where(key => key == Marker || key.StartsWith(Marker + ".", StringComparison.Ordinal)))
        {
            found = true;
            classes.DeleteSubKeyTree(key);
        }

        return found;
    }

    private static void DeleteIfEmpty(RegistryKey parent, string name)
    {
        bool isEmpty;
        using (RegistryKey? key = parent.OpenSubKey(name))
        {
            isEmpty = key is { SubKeyCount: 0, ValueCount: 0 };
        }

        if (isEmpty)
        {
            parent.DeleteSubKey(name);
        }
    }
}
