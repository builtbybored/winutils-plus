using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WinUtilsPlus.Core.Tests;

[TestClass]
public class SettingsStoreTests
{
    [TestMethod]
    public void Choices_are_remembered()
    {
        using TemporaryFolder folder = new();
        string path = folder.PathOf(@"WinUtilsPlus\settings.json");
        AppSettings chosen = new()
        {
            Theme = ThemeChoice.Dark,
            SaveTo = SaveChoice.Folder,
            SaveFolder = @"D:\日本 & photos",
            GroupResults = false,
            OpenWhenDone = false,
        };

        new SettingsStore(path).Save(new AppSettings());
        new SettingsStore(path).Save(chosen);

        Assert.AreEqual(chosen, new SettingsStore(path).Load());
        Assert.HasCount(1, Directory.GetFiles(folder.PathOf("WinUtilsPlus")));
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("null")]
    [DataRow("{ broken")]
    [DataRow("{\"Theme\":\"Purple\"}")]
    [DataRow("{\"Theme\":7}")]
    public void A_missing_or_damaged_file_gives_the_defaults(string? contents)
    {
        using TemporaryFolder folder = new();
        string path = folder.PathOf("settings.json");
        if (contents is not null)
        {
            File.WriteAllText(path, contents);
        }

        Assert.AreEqual(new AppSettings(), new SettingsStore(path).Load());
    }
}
