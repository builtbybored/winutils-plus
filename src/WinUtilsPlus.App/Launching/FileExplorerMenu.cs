using System.Runtime.InteropServices;
using Microsoft.Win32;
using WinUtilsPlus.Core;
using WinUtilsPlus.Core.Compressing;
using WinUtilsPlus.Core.Converting;

namespace WinUtilsPlus.App.Launching;

/// <summary>Puts the tools that work today in File Explorer's right-click menu, or takes them out.</summary>
internal static partial class FileExplorerMenu
{
    private const int AssociationsChanged = 0x08000000;

    private static readonly Lock OneAtATime = new();

    /// <summary>Makes the menu match the setting.</summary>
    public static Task ApplyAsync()
    {
        IReadOnlyList<FileMenu> menus = Menus();
        string title = Text.Get("AppName");
        return Task.Run(() =>
        {
            lock (OneAtATime)
            {
                Apply(menus, title);
            }
        });
    }

    private static void Apply(IReadOnlyList<FileMenu> menus, string title)
    {
        try
        {
            using RegistryKey classes = Registry.CurrentUser.CreateSubKey(@"Software\Classes");
            RightClickMenu menu = new(classes, title, Environment.ProcessPath!);
            if (Workspace.Settings.ShowInRightClickMenu ? menu.Add(menus) : menu.Remove())
            {
                SHChangeNotify(AssociationsChanged, 0, 0, 0);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            // Some workplaces lock these settings. The app itself still works.
        }
    }

    /// <summary>The most useful actions come first. The ones that open the app come last.</summary>
    private static List<FileMenu> Menus()
    {
        MenuEntry[] compress =
        [
            new(Text.Get("MenuCompressMax"), Compress(nameof(CompressLevel.Smallest)), HasLineAbove: true),
            new(Text.Get("MenuCompressBalanced"), Compress(nameof(CompressLevel.Balanced))),
            new(Text.Get("MenuCompressMin"), Compress(nameof(CompressLevel.Best))),
            new(Text.Get("MenuCompressCustom"), LaunchRequest.Arguments("Compress", "Custom")),
        ];
        MenuEntry edit = new(Text.Get("MenuEditPdf"), LaunchRequest.Arguments("EditPdf"));
        MenuEntry other = new(Text.Get("MenuToOther"), LaunchRequest.Arguments("Convert"));
        MenuEntry open = new(Text.Get("MenuOpen"), LaunchRequest.Arguments());

        List<FileMenu> menus = [];
        foreach (FileFormat format in Formats.All)
        {
            FileFormat[] targets = [.. Formats.MenuFor(format).Where(target => CanConvert(format, target))];
            bool isPicture = format.Group != FormatGroup.Documents;
            List<MenuEntry> entries = [.. targets.Where(target => !isPicture || target != Formats.Pdf).Select(target => ConvertTo(target))];
            if (format == Formats.Pdf)
            {
                entries.Insert(0, edit);
            }

            if (FileCompressor.CanCompress(format.Extension))
            {
                entries.AddRange(compress);
            }

            if (isPicture && targets.Contains(Formats.Pdf))
            {
                entries.Add(ConvertTo(Formats.Pdf, hasLineAbove: true));
            }

            if (entries.Count > 0)
            {
                // Without a PDF entry before it, this one starts the last part.
                menus.Add(new(format.Id, format.Extensions, [.. entries, isPicture ? other : other with { HasLineAbove = true }, open]));
            }
        }

        return menus;
    }

    private static string Compress(string level)
    {
        return LaunchRequest.Arguments("Compress", level, startsNow: true);
    }

    private static MenuEntry ConvertTo(FileFormat target, bool hasLineAbove = false)
    {
        return new(Text.Format("MenuTo", target.Name), LaunchRequest.Arguments("Convert", target.Id, startsNow: true), hasLineAbove);
    }

    private static bool CanConvert(FileFormat from, FileFormat to)
    {
        return FileConverter.Default.Map.Find(from, to)?.All(step => step.Converter.IsAvailable) == true;
    }

    [LibraryImport("shell32.dll")]
    private static partial void SHChangeNotify(int change, uint flags, nint first, nint second);
}
