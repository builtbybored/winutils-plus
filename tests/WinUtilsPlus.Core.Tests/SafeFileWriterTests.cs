using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WinUtilsPlus.Core.Tests;

[TestClass]
public class SafeFileWriterTests
{
    [TestMethod]
    public void A_taken_name_gets_a_number_and_the_old_file_is_kept()
    {
        using TemporaryFolder folder = new();
        File.WriteAllText(folder.PathOf("日本 & (1).jpg"), "old");

        string second = Save(folder, "日本 & (1)", "new");
        string third = Save(folder, "日本 & (1)", "newer");

        Assert.AreEqual("日本 & (1) (2).jpg", Path.GetFileName(second));
        Assert.AreEqual("日本 & (1) (3).jpg", Path.GetFileName(third));
        Assert.AreEqual("old", File.ReadAllText(folder.PathOf("日本 & (1).jpg")));
        Assert.AreEqual("new", File.ReadAllText(second));
    }

    [TestMethod]
    public void Saving_the_same_name_at_the_same_time_keeps_every_file()
    {
        using TemporaryFolder folder = new();

        Parallel.For(0, 20, number => Save(folder, "photo", number.ToString()));

        string[] contents = [.. folder.FileNames.Select(name => File.ReadAllText(folder.PathOf(name)))];
        Assert.HasCount(20, contents.Distinct().ToArray());
    }

    [TestMethod]
    public void A_failure_halfway_leaves_nothing_behind()
    {
        using TemporaryFolder folder = new();

        Assert.ThrowsExactly<InvalidOperationException>(() => SafeFileWriter.Save(
            folder.FullPath,
            "photo",
            ".jpg",
            stream =>
            {
                stream.WriteByte(1);
                throw new InvalidOperationException();
            },
            CancellationToken.None));

        Assert.IsEmpty(folder.FileNames);
    }

    [TestMethod]
    public void Cancelling_leaves_nothing_behind()
    {
        using TemporaryFolder folder = new();
        using CancellationTokenSource cancel = new();

        Assert.ThrowsExactly<OperationCanceledException>(() => SafeFileWriter.Save(
            folder.FullPath, "photo", ".jpg", _ => cancel.Cancel(), cancel.Token));

        Assert.IsEmpty(folder.FileNames);
    }

    [TestMethod]
    [SupportedOSPlatform("windows")]
    public void A_folder_that_does_not_allow_saving_gives_an_error()
    {
        using TemporaryFolder folder = new();
        DirectoryInfo directory = new(folder.FullPath);
        FileSystemAccessRule noNewFiles = new(
            WindowsIdentity.GetCurrent().User!, FileSystemRights.CreateFiles, AccessControlType.Deny);
        DirectorySecurity security = directory.GetAccessControl();
        security.AddAccessRule(noNewFiles);
        directory.SetAccessControl(security);
        try
        {
            Assert.ThrowsExactly<UnauthorizedAccessException>(() => Save(folder, "photo", "new"));
            Assert.IsEmpty(folder.FileNames);
        }
        finally
        {
            security.RemoveAccessRule(noNewFiles);
            directory.SetAccessControl(security);
        }
    }

    private static string Save(TemporaryFolder folder, string name, string text)
    {
        return SafeFileWriter.Save(
            folder.FullPath, name, ".jpg", stream => stream.Write(System.Text.Encoding.UTF8.GetBytes(text)), CancellationToken.None);
    }
}
