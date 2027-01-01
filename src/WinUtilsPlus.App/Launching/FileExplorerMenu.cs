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

    private static List<FileMenu> Menus()
    {
        MenuEntry toJpg = new(Text.Get("MenuToJpg"), LaunchRequest.Arguments("Convert", "Jpg", startsNow: true));
        MenuEntry toPdf = new(Text.Get("MenuToPdf"), LaunchRequest.Arguments("Convert", "Pdf", startsNow: true));
        MenuEntry toWord = new(Text.Get("MenuToWord"), LaunchRequest.Arguments("Convert", "Docx", startsNow: true));
        MenuEntry toOther = new(Text.Get("MenuToOther"), LaunchRequest.Arguments("Convert"));
        MenuEntry compress = new(Text.Get("MenuCompress"), LaunchRequest.Arguments("Compress", startsNow: true));
        MenuEntry edit = new(Text.Get("MenuEditPdf"), LaunchRequest.Arguments("EditPdf"));
        MenuEntry open = new(Text.Get("MenuOpen"), LaunchRequest.Arguments(), HasLineAbove: true);

        RouteMap map = FileConverter.Default.Map;
        bool Can(FileFormat from, FileFormat to)
        {
            return map.Find(from, to)?.All(step => step.Converter.IsAvailable) == true;
        }

        List<FileMenu> menus =
        [
            new("Pdf", Formats.Pdf.Extensions, Can(Formats.Pdf, Formats.Docx)
                ? [edit, compress, toWord, toOther, open]
                : [edit, compress, toOther, open]),
        ];
        foreach (FileFormat format in Formats.All.Where(format => format != Formats.Pdf))
        {
            if (!Can(format, Formats.Pdf))
            {
                continue;
            }

            List<MenuEntry> entries = [toPdf, toOther, open];
            if (format != Formats.Jpg && format.Group != FormatGroup.Documents)
            {
                entries.Insert(0, toJpg);
            }

            if (FileCompressor.CanCompress(format.Extension))
            {
                entries.Insert(entries.Count - 1, compress);
            }

            menus.Add(new(format.Id, format.Extensions, entries));
        }

        return menus;
    }

    [LibraryImport("shell32.dll")]
    private static partial void SHChangeNotify(int change, uint flags, nint first, nint second);
}
