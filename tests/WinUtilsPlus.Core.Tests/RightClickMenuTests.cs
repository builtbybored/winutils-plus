using System.Runtime.Versioning;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Microsoft.Win32;

namespace WinUtilsPlus.Core.Tests;

[TestClass]
[SupportedOSPlatform("windows")]
public class RightClickMenuTests
{
    private const string TypeKey = @"SystemFileAssociations\.png\shell\WinUtilsPlus";

    private static readonly FileMenu[] Menus =
    [
        new("Picture", [".png", ".bmp"], [new("Convert to JPG", "--tool Convert --choose Jpg"), new("Open", "", HasLineAbove: true)]),
        new("Pdf", [".pdf"], [new("Edit", "--tool EditPdf")]),
    ];

    private readonly string _path = $@"Software\WinUtilsPlusTests-{Guid.NewGuid():N}";
    private RegistryKey _classes = null!;

    [TestInitialize]
    public void Start()
    {
        // Never the real place, so a test can't change this PC's menus.
        _classes = Registry.CurrentUser.CreateSubKey(_path);
    }

    [TestCleanup]
    public void Stop()
    {
        _classes.Dispose();
        Registry.CurrentUser.DeleteSubKeyTree(_path);
    }

    [TestMethod]
    public void Adds_entries_that_start_the_app_with_the_file()
    {
        Assert.IsTrue(MenuFor(@"C:\My apps\app.exe").Add(Menus));

        using RegistryKey type = _classes.OpenSubKey(TypeKey)!;
        Assert.AreEqual("WinUtils Plus", type.GetValue("MUIVerb"));
        string entries = (string)type.GetValue("ExtendedSubCommandsKey")!;
        using RegistryKey command = _classes.OpenSubKey($@"{entries}\shell\01\command")!;
        Assert.AreEqual("\"C:\\My apps\\app.exe\" --tool Convert --choose Jpg \"%1\"", command.GetValue(""));
    }

    [TestMethod]
    public void Writes_again_only_when_something_changed()
    {
        Assert.IsTrue(MenuFor(@"C:\old\app.exe").Add(Menus));
        Assert.IsFalse(MenuFor(@"C:\old\app.exe").Add(Menus));
        Assert.IsTrue(MenuFor(@"C:\new\app.exe").Add(Menus));
        Assert.IsTrue(MenuFor(@"C:\new\app.exe").Add(Menus[..1]));

        Assert.IsNull(_classes.OpenSubKey(@"SystemFileAssociations\.pdf"));
    }

    [TestMethod]
    public void Removes_its_own_entries_and_nothing_else()
    {
        _classes.CreateSubKey(@"SystemFileAssociations\.png\shell\OtherApp").Dispose();
        _classes.CreateSubKey("OtherApp").Dispose();
        RightClickMenu menu = MenuFor(@"C:\app.exe");
        menu.Add(Menus);

        Assert.IsTrue(menu.Remove());

        CollectionAssert.AreEquivalent(new[] { "SystemFileAssociations", "OtherApp" }, _classes.GetSubKeyNames());
        using RegistryKey types = _classes.OpenSubKey("SystemFileAssociations")!;
        CollectionAssert.AreEqual(new[] { ".png" }, types.GetSubKeyNames());
        Assert.IsNotNull(types.OpenSubKey(@".png\shell\OtherApp"));
        Assert.IsFalse(menu.Remove());
    }

    private RightClickMenu MenuFor(string program)
    {
        return new RightClickMenu(_classes, "WinUtils Plus", program);
    }
}
