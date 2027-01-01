using System.IO.Compression;
using System.Runtime.Versioning;
using ImageMagick;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using WinUtilsPlus.Core.Converting;
using WinUtilsPlus.Core.Converting.Office;
using WinUtilsPlus.Core.Pdf;

namespace WinUtilsPlus.Core.Tests;

/// <summary>These start the real Office, and are skipped on a PC without it.</summary>
[TestClass]
[DoNotParallelize]
[SupportedOSPlatform("windows")]
public class OfficeConverterTests
{
    [TestMethod]
    public void Word_reads_back_everything_it_makes()
    {
        Need(new WordConverter());
        using TemporaryFolder folder = new();
        string text = folder.PathOf("日本 & 100% [0].txt");
        File.WriteAllText(text, "Café 日本\r\nSecond line");
        string docx = Convert(text, Formats.Docx);

        foreach (FileFormat format in new[] { Formats.Doc, Formats.Odt, Formats.Rtf, Formats.Html })
        {
            string made = Convert(docx, format);
            Assert.AreEqual(format, FileConverter.Detect(made));
            StringAssert.Contains(File.ReadAllText(Convert(made, Formats.Txt)), "Café 日本", format.Name);
        }

        string pdf = Convert(docx, Formats.Pdf);
        StringAssert.Contains(File.ReadAllText(Convert(pdf, Formats.Txt)), "Second line");
        StringAssert.Contains(File.ReadAllText(Convert(Convert(pdf, Formats.Docx), Formats.Txt)), "Second line");
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("<head><title>Cats</title></head>")]
    public void Pictures_of_a_web_page_stay_in_both_directions(string head)
    {
        Need(new WordConverter());
        using TemporaryFolder folder = new();
        using (MagickImage picture = new(MagickColors.Orange, 60, 40))
        {
            picture.Write(folder.PathOf("my cat.png"));
        }

        string page = folder.PathOf("page.html");
        File.WriteAllText(page, $"<html>{head}<body><p>Cats</p><img src=\"my%20cat.png\"></body></html>");

        string docx = Convert(page, Formats.Docx);
        using (ZipArchive zip = ZipFile.OpenRead(docx))
        {
            Assert.IsTrue(zip.Entries.Any(entry => entry.FullName.StartsWith("word/media/", StringComparison.Ordinal)));
            using StreamReader links = new(zip.GetEntry("word/_rels/document.xml.rels")!.Open());
            Assert.DoesNotContain("External", links.ReadToEnd());
        }

        StringAssert.Contains(File.ReadAllText(Convert(docx, Formats.Html)), "src=\"data:image/");
    }

    [TestMethod]
    [Timeout(90_000)]
    public void A_document_that_wants_to_fetch_something_does_not_wait_for_an_answer()
    {
        Need(new WordConverter());
        using TemporaryFolder folder = new();
        using (MagickImage picture = new(MagickColors.Orange, 60, 40))
        {
            picture.Write(folder.PathOf("cat.png"));
        }

        string page = folder.PathOf("page.html");
        File.WriteAllText(page, "<html><body><p>Cats</p><img src=\"cat.png\"></body></html>");
        string docx = Convert(page, Formats.Docx);
        Change(docx, "word/document.xml", text => text.Replace("<a:blip ", "<a:blip r:link=\"rId99\" ", StringComparison.Ordinal));
        Change(docx, "word/_rels/document.xml.rels", text => text.Replace(
            "</Relationships>",
            "<Relationship Id=\"rId99\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/image\""
                + " Target=\"file:///C:/nowhere/cat.png\" TargetMode=\"External\"/></Relationships>",
            StringComparison.Ordinal));

        StringAssert.Contains(File.ReadAllText(Convert(docx, Formats.Html)), "Cats");
    }

    [TestMethod]
    public void Excel_keeps_csv_cells_as_written_and_saves_every_sheet()
    {
        Need(new ExcelConverter());
        using TemporaryFolder folder = new();
        string csv = folder.PathOf("list.csv");
        File.WriteAllText(csv, "code;count;note\r\n00123;7;MAR1\r\n00456;2.5;\"=1+1; x\"\r\n");

        string xlsx = Convert(csv, Formats.Xlsx);
        Assert.AreEqual("code,count,note\r\n00123,7,MAR1\r\n00456,2.5,=1+1; x\r\n", File.ReadAllText(Convert(xlsx, Formats.Csv)));
        foreach (FileFormat format in new[] { Formats.Xls, Formats.Ods, Formats.Pdf })
        {
            Assert.AreEqual(format, FileConverter.Detect(Convert(xlsx, format)));
        }
    }

    [TestMethod]
    public void A_broken_document_gives_a_reason_and_leaves_nothing_behind()
    {
        Need(new WordConverter());
        using TemporaryFolder folder = new();
        string broken = folder.PathOf("broken.docx");
        using (ZipArchive zip = ZipFile.Open(broken, ZipArchiveMode.Create))
        {
            zip.CreateEntry("nothing.txt");
        }

        JobException error = Assert.ThrowsExactly<JobException>(() => Convert(broken, Formats.Pdf));

        Assert.AreEqual(JobProblem.OfficeFailed, error.Problem);
        Assert.HasCount(1, folder.FileNames);
    }

    [TestMethod]
    public void Cancelling_stops_quickly()
    {
        Need(new WordConverter());
        using TemporaryFolder folder = new();
        string text = folder.PathOf("long.txt");
        File.WriteAllText(text, string.Join("\r\n", Enumerable.Repeat("A line that fills the page with words.", 200_000)));
        using CancellationTokenSource cancel = new(TimeSpan.FromSeconds(4));

        try
        {
            _ = FileConverter.Default.Convert(text, Formats.Pdf, cancel.Token);
            Assert.Inconclusive("It finished before it was cancelled.");
        }
        catch (OperationCanceledException)
        {
            Assert.HasCount(1, folder.FileNames);
        }
    }

    private static string Convert(string path, FileFormat format)
    {
        return FileConverter.Default.Convert(path, format, CancellationToken.None).Path;
    }

    private static void Change(string file, string name, Func<string, string> change)
    {
        using ZipArchive zip = ZipFile.Open(file, ZipArchiveMode.Update);
        ZipArchiveEntry entry = zip.GetEntry(name)!;
        string text;
        using (StreamReader reader = new(entry.Open()))
        {
            text = reader.ReadToEnd();
        }

        string changed = change(text);
        Assert.AreNotEqual(text, changed);
        entry.Delete();
        using StreamWriter writer = new(zip.CreateEntry(name).Open());
        writer.Write(changed);
    }

    private static void Need(OfficeConverter converter)
    {
        if (!converter.IsAvailable)
        {
            Assert.Inconclusive("Microsoft Office isn't on this PC.");
        }
    }
}
