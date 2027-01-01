using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WinUtilsPlus.Core.Tests;

[TestClass]
public class FileSelectionTests
{
    private static readonly SelectedFile Photo = new(@"C:\files\photo.jpg", "photo.jpg", 100, FileKind.Image);
    private static readonly SelectedFile Report = new(@"C:\files\report.pdf", "report.pdf", 50, FileKind.Pdf);

    [TestMethod]
    public void Adding_again_keeps_the_files_already_chosen()
    {
        FileSelection selection = new();

        selection.Add([Photo]);
        selection.Add([Report]);

        CollectionAssert.AreEqual(new[] { Photo, Report }, selection.Items.ToArray());
        Assert.AreEqual(150, selection.TotalSize);
    }

    [TestMethod]
    public void The_same_file_is_listed_once()
    {
        FileSelection selection = new();

        selection.Add([Photo, Photo with { FullPath = @"c:\FILES\Photo.jpg" }]);
        selection.Add([Photo]);

        Assert.HasCount(1, selection.Items);
    }

    [TestMethod]
    public void Removing_one_file_keeps_the_rest()
    {
        FileSelection selection = new();
        selection.Add([Photo, Report]);

        selection.Remove(Photo);

        CollectionAssert.AreEqual(new[] { Report }, selection.Items.ToArray());
    }

    [TestMethod]
    public void A_removed_file_can_be_added_again()
    {
        FileSelection selection = new();
        selection.Add([Photo]);
        selection.Clear();

        selection.Add([Photo]);

        Assert.HasCount(1, selection.Items);
    }

    [TestMethod]
    public void Removing_from_the_list_leaves_the_file_on_disk()
    {
        string folder = Directory.CreateTempSubdirectory("winutils-plus-tests").FullName;
        try
        {
            string path = Path.Combine(folder, "日本 & (1).PNG");
            File.WriteAllBytes(path, [1, 2, 3]);
            FileSelection selection = new();
            SelectedFile file = SelectedFile.Read(path);
            selection.Add([file]);

            selection.Remove(file);

            Assert.AreEqual(new SelectedFile(path, "日本 & (1).PNG", 3, FileKind.Image), file);
            CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, File.ReadAllBytes(path));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [TestMethod]
    public void A_folder_and_a_missing_file_have_no_size()
    {
        string folder = Directory.CreateTempSubdirectory("winutils-plus-tests").FullName;
        try
        {
            SelectedFile chosenFolder = SelectedFile.Read(folder + Path.DirectorySeparatorChar);
            SelectedFile missing = SelectedFile.Read(Path.Combine(folder, "missing.mp4"));

            Assert.AreEqual(FileKind.Folder, chosenFolder.Kind);
            Assert.IsNull(chosenFolder.Size);
            Assert.AreEqual(FileKind.Video, missing.Kind);
            Assert.IsNull(missing.Size);
        }
        finally
        {
            Directory.Delete(folder);
        }
    }
}
