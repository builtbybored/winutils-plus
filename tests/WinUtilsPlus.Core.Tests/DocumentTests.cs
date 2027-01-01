using System.IO.Compression;
using ImageMagick;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using WinUtilsPlus.Core.Converting;
using WinUtilsPlus.Core.Converting.Office;

namespace WinUtilsPlus.Core.Tests;

/// <summary>What happens to documents before and after Office, and PDF to pictures and text.</summary>
[TestClass]
public class DocumentTests
{
    [TestMethod]
    public void Every_page_of_a_pdf_becomes_a_picture_in_one_new_folder()
    {
        using TemporaryFolder folder = new();
        string pdf = PdfSamples.WriteText(folder, "report.pdf", "One", "Two");

        JobResult result = FileConverter.Default.Convert(pdf, Formats.Jpg, CancellationToken.None, null, new PartNames("Converted to JPG", "page"));

        Assert.AreEqual(2, result.Files);
        Assert.AreEqual(folder.PathOf(@"Converted to JPG\report page 1.jpg"), result.Path);
        MagickImageInfo info = new(result.Path);
        Assert.AreEqual((MagickFormat.Jpeg, 833u, 1111u), (info.Format, info.Width, info.Height));
        Assert.IsTrue(File.Exists(folder.PathOf(@"Converted to JPG\report page 2.jpg")));
    }

    [TestMethod]
    public void One_page_is_saved_beside_the_pdf()
    {
        using TemporaryFolder folder = new();
        string pdf = PdfSamples.WriteText(folder, "report.pdf", "One");

        JobResult result = FileConverter.Default.Convert(pdf, Formats.Png, CancellationToken.None, null, new PartNames("Converted to PNG"));

        Assert.AreEqual(folder.PathOf("report.png"), result.Path);
    }

    [TestMethod]
    public void Words_come_out_of_a_pdf_and_a_scan_says_it_has_none()
    {
        using TemporaryFolder folder = new();
        string words = PdfSamples.WriteText(folder, "words.pdf", "First page", "Second page");
        string scan = PdfSamples.WritePicture(folder, "scan.pdf", asJpg: true);

        string text = File.ReadAllText(FileConverter.Default.Convert(words, Formats.Txt, CancellationToken.None).Path);

        Assert.IsLessThan(text.IndexOf("Second page", StringComparison.Ordinal), text.IndexOf("First page", StringComparison.Ordinal));
        JobException error = Assert.ThrowsExactly<JobException>(() => FileConverter.Default.Convert(scan, Formats.Txt, CancellationToken.None));
        Assert.AreEqual(JobProblem.NoText, error.Problem);
    }

    [TestMethod]
    [DataRow("BMW and other cars, a list", "cars.txt", "Txt")]
    [DataRow("P6,x", "a.csv", "Csv")]
    [DataRow("{\\rtf1", "letter.doc", "Rtf")]
    [DataRow("PK\u0003\u0004", "a.docx", "Docx")]
    [DataRow("PK\u0003\u0004", "a.zip", null)]
    [DataRow("a\0b", "a.txt", null)]
    public void Documents_are_told_apart(string start, string name, string? expected)
    {
        Assert.AreEqual(expected, Formats.Detect(System.Text.Encoding.Latin1.GetBytes(start), name)?.Id);
    }

    [TestMethod]
    [DataRow("<img src=\"https://x.test/a.png\">")]
    [DataRow("<img src='&#104;ttps://x.test/a.png'>")]
    [DataRow("<img src=//x.test/a.png>")]
    [DataRow("<img src=\"\\\\x.test\\a.png\">")]
    [DataRow("<img src=\"file://x.test/a.png\">")]
    [DataRow("<link rel=stylesheet href=\"http://x.test/a.css\">")]
    [DataRow("<p style=\"background:url(http://x.test/a.png)\">")]
    [DataRow("<base href=\"http://x.test/\">")]
    public void A_page_can_not_fetch_anything(string page)
    {
        Assert.DoesNotContain("x.test", SafeCopy.CleanPage(page, "file:///C:/pages/"));
    }

    [TestMethod]
    [DataRow("<img src=\"cat.png\">")]
    [DataRow("<img src=\"file:///C:/pages/cat.png\">")]
    [DataRow("<img src=\"data:image/png;base64,AAAA\">")]
    [DataRow("<a href=\"https://x.test/\">")]
    public void A_page_keeps_its_own_pictures_and_links(string page)
    {
        StringAssert.Contains(SafeCopy.CleanPage(page, "file:///C:/pages/"), page);
    }

    [TestMethod]
    public void Outside_links_are_removed_from_the_copy_only()
    {
        const string Links = """
            <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
            <Relationship Id="a" Type="http://x/attachedTemplate" Target="http://x.test/t.dotm" TargetMode="External"/>
            <Relationship Id="b" Type="http://x/hyperlink" Target="http://y.test/" TargetMode="External"/>
            </Relationships>
            """;
        using TemporaryFolder folder = new();
        using TemporaryFolder work = new();
        string source = folder.PathOf("a.docx");
        using (ZipArchive zip = ZipFile.Open(source, ZipArchiveMode.Create))
        using (StreamWriter writer = new(zip.CreateEntry("word/_rels/settings.xml.rels").Open()))
        {
            writer.Write(Links);
        }

        byte[] before = File.ReadAllBytes(source);

        string copy = SafeCopy.Make(source, Formats.Docx, work.FullPath);

        using ZipArchive made = ZipFile.OpenRead(copy);
        using StreamReader reader = new(made.Entries[0].Open());
        string links = reader.ReadToEnd();
        Assert.DoesNotContain("x.test", links);
        StringAssert.Contains(links, "y.test");
        CollectionAssert.AreEqual(before, File.ReadAllBytes(source));
    }

    [TestMethod]
    public void Csv_finds_numbers_and_leaves_the_rest_alone()
    {
        CsvTable table = CsvTable.Read("id,size,zip,card\n1,2.5,01234,1234567890123456\n2,,9,1\n\"a \"\"b\"\"\nc\"");

        Assert.AreEqual("a \"b\"\nc", table.Rows[3][0]);
        Assert.IsFalse(table.IsNumber(0));
        Assert.AreEqual(2.5, table.Value(1, 1));
        Assert.AreEqual("01234", table.Value(1, 2));
        Assert.AreEqual("1234567890123456", table.Value(1, 3));
    }
}
