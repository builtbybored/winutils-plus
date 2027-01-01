using System.Text;
using ImageMagick;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using WinUtilsPlus.Core.Pdf;

namespace WinUtilsPlus.Core.Tests;

[TestClass]
public class PdfTests
{
    private static readonly PdfColor Black = new(0, 0, 0);

    [TestMethod]
    public void Merges_files_in_the_chosen_order_and_leaves_them_unchanged()
    {
        using TemporaryFolder folder = new();
        string first = PdfSamples.WriteText(folder, "日本 & 1.pdf", "One", "Two two");
        string second = PdfSamples.WriteText(folder, "b.pdf", "Three three three");
        byte[] before = File.ReadAllBytes(first);
        using PdfSource a = PdfSource.Open(first);
        using PdfSource b = PdfSource.Open(second);

        string result = Save(folder, [new(b, 0), new(a, 1), new(a, 0)]);

        using PdfSource saved = PdfSource.Open(result);
        Assert.AreEqual(3, saved.PageCount);
        Assert.AreEqual(0, PdfSamples.Difference(new(b, 0), new(saved, 0)));
        Assert.AreEqual(0, PdfSamples.Difference(new(a, 1), new(saved, 1)));
        Assert.AreEqual(0, PdfSamples.Difference(new(a, 0), new(saved, 2)));
        CollectionAssert.AreEqual(before, File.ReadAllBytes(first));
    }

    [TestMethod]
    public void A_removed_page_leaves_nothing_behind_in_the_new_file()
    {
        using TemporaryFolder folder = new();
        using PdfSource source = PdfSource.Open(PdfSamples.WriteText(folder, "a.pdf", "Public", "Secret", "Public"));

        string result = Save(folder, [new(source, 0), new(source, 2)]);

        string inside = PdfSamples.EverythingIn(result);
        StringAssert.Contains(inside, "Public");
        Assert.DoesNotContain("Secret", inside);
    }

    [TestMethod]
    public void A_file_used_whole_keeps_its_settings()
    {
        using TemporaryFolder folder = new();
        using PdfSource source = PdfSource.Open(PdfSamples.WriteText(folder, "a.pdf", "One", "Two"));

        string result = Save(folder, [new(source, 1), new(source, 0)]);

        StringAssert.Contains(Encoding.Latin1.GetString(File.ReadAllBytes(result)), "/UseOutlines");
        using PdfSource saved = PdfSource.Open(result);
        Assert.AreEqual(0, PdfSamples.Difference(new(source, 1), new(saved, 0)));
    }

    [TestMethod]
    public void The_same_page_can_be_used_twice()
    {
        using TemporaryFolder folder = new();
        using PdfSource source = PdfSource.Open(PdfSamples.WriteText(folder, "a.pdf", "One"));

        using PdfSource saved = PdfSource.Open(Save(folder, [new(source, 0), new(source, 0)]));

        Assert.AreEqual(2, saved.PageCount);
        Assert.AreEqual(0, PdfSamples.Difference(new(source, 0), new(saved, 1)));
    }

    [TestMethod]
    public void Turning_a_page_changes_only_that_page()
    {
        using TemporaryFolder folder = new();
        using PdfSource source = PdfSource.Open(PdfSamples.WriteText(folder, "a.pdf", "One", "Two"));
        PdfPage turned = new PdfPage(source, 0).Turn(-1);

        using PdfSource saved = PdfSource.Open(Save(folder, [turned, new(source, 1)]));

        Assert.AreEqual(3, turned.Turns);
        Assert.AreEqual((400d, 300d), saved.SizeOf(0));
        Assert.AreEqual((300d, 400d), saved.SizeOf(1));
        Assert.AreEqual(0, PdfSamples.Difference(turned, new(saved, 0)));
        Assert.AreEqual((300d, 400d), source.SizeOf(0));
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    public void Marks_land_where_they_were_put_on_a_turned_page(int turns)
    {
        using TemporaryFolder folder = new();
        using PdfSource source = PdfSource.Open(PdfSamples.WriteText(folder, "a.pdf", ""));
        (double width, double height) = source.SizeOf(0, turns);
        PdfPage page = new(source, 0, turns,
        [
            new PdfText(turns, width / 2, height / 2, "Hi\nthere", 20, Black),
            new PdfInk(turns, [new(width / 2, height / 2), new(width * 0.75, height / 2)], 2, Black),
        ]);

        (double left, double top, double right, double bottom) = PdfSamples.InkOf(page)!.Value;

        Assert.AreEqual(0.5, left, 0.02);
        Assert.AreEqual(0.5, top, 0.02);
        Assert.AreEqual(0.75, right, 0.02);
        Assert.AreEqual(0.5 + (43 / height), bottom, 0.03);

        using PdfSource saved = PdfSource.Open(Save(folder, [page]));
        Assert.IsLessThan(0.5, PdfSamples.Difference(page, new(saved, 0)));
    }

    [TestMethod]
    public void Marks_stay_on_the_page_when_it_turns_later()
    {
        using TemporaryFolder folder = new();
        using PdfSource source = PdfSource.Open(PdfSamples.WriteText(folder, "a.pdf", ""));
        PdfPage page = new(source, 0, 0, [new PdfInk(0, [new(10, 10), new(60, 10)], 4, Black)]);

        // The top left corner moves to the top right.
        (double left, double top, _, double bottom) = PdfSamples.InkOf(page.Turn(1))!.Value;

        Assert.IsGreaterThan(0.9, left);
        Assert.AreEqual(10 / 300d, top, 0.02);
        Assert.AreEqual(60 / 300d, bottom, 0.02);
    }

    [TestMethod]
    public void A_mark_is_right_even_when_the_page_changed_its_own_scale()
    {
        using TemporaryFolder folder = new();
        string path = PdfSamples.Write(folder, "scaled.pdf",
        [
            ("<</Type/Catalog/Pages 2 0 R>>", null),
            ("<</Type/Pages/Kids[3 0 R]/Count 1>>", null),
            ("<</Type/Page/Parent 2 0 R/MediaBox[0 0 300 300]/Contents 4 0 R>>", null),
            ("<<>>", "0.1 0 0 0.1 50 50 cm"u8.ToArray()),
        ]);
        using PdfSource source = PdfSource.Open(path);
        PdfPage page = new(source, 0, 0, [new PdfInk(0, [new(150, 150), new(250, 150)], 4, Black)]);

        using PdfSource saved = PdfSource.Open(Save(folder, [page]));

        (double left, double top, double right, _) = PdfSamples.InkOf(new(saved, 0))!.Value;
        Assert.AreEqual(0.5, left, 0.02);
        Assert.AreEqual(0.5, top, 0.02);
        Assert.AreEqual(250 / 300d, right, 0.02);
    }

    [TestMethod]
    public void A_picture_can_be_placed_and_keeps_its_see_through_parts()
    {
        using TemporaryFolder folder = new();
        string png = folder.PathOf("logo.png");
        using (MagickImage image = new(MagickColors.Transparent, 40, 40))
        {
            using MagickImage dot = new(MagickColors.Black, 20, 40);
            image.Composite(dot, 20, 0, CompositeOperator.Over);
            image.Write(png);
        }

        using PdfSource source = PdfSource.Open(PdfSamples.WriteText(folder, "a.pdf", ""));
        PdfPicture picture = PdfPicture.Read(png, CancellationToken.None);
        PdfPage page = new(source, 0, 0, [new PdfImage(0, 100, 100, 100, 100, picture)]);

        using PdfSource saved = PdfSource.Open(Save(folder, [page]));

        (double left, double top, double right, double bottom) = PdfSamples.InkOf(new(saved, 0))!.Value;
        Assert.AreEqual(0.5, left, 0.02);
        Assert.AreEqual(0.25, top, 0.02);
        Assert.AreEqual(200 / 300d, right, 0.02);
        Assert.AreEqual(0.5, bottom, 0.02);
    }

    [TestMethod]
    public void A_photo_becomes_a_page()
    {
        using TemporaryFolder folder = new();
        string photo = folder.PathOf("photo.jpg");
        using (MagickImage image = new(MagickColors.Teal, 200, 100))
        {
            image.Write(photo);
        }

        using PdfSource source = PdfSource.Open(photo);

        Assert.AreEqual(1, source.PageCount);
        (double width, double height) = source.SizeOf(0);
        Assert.AreEqual(2, width / height, 0.05);
    }

    [TestMethod]
    public void Says_when_a_file_is_damaged_missing_or_protected()
    {
        using TemporaryFolder folder = new();
        string damaged = folder.PathOf("damaged.pdf");
        File.WriteAllText(damaged, "%PDF-1.7 nothing here");
        string locked = PdfSamples.Write(
            folder,
            "locked.pdf",
            [("<</Type/Catalog/Pages 2 0 R>>", null), ("<</Type/Pages/Kids[]/Count 0>>", null), ($"<</Filter/Standard/V 1/R 2/P -4/O<{new string('1', 64)}>/U<{new string('2', 64)}>>>", null)],
            "/Encrypt 3 0 R/ID[<00><00>]");

        Assert.AreEqual(JobProblem.Damaged, ProblemOf(damaged));
        Assert.AreEqual(JobProblem.Missing, ProblemOf(folder.PathOf("missing.pdf")));
        Assert.AreEqual(JobProblem.Protected, ProblemOf(locked));

        // The file must not stay in use afterwards.
        File.Delete(damaged);
    }

    [TestMethod]
    public void Cancelling_leaves_nothing_behind()
    {
        using TemporaryFolder folder = new();
        using PdfSource source = PdfSource.Open(PdfSamples.WriteText(folder, "a.pdf", "One"));
        Assert.ThrowsExactly<OperationCanceledException>(
            () => PdfWriter.Save([new(source, 0)], new ResultFolder(folder.FullPath, "New"), "b", new CancellationToken(canceled: true)));
        Assert.HasCount(1, Directory.GetFileSystemEntries(folder.FullPath));
    }

    [TestMethod]
    public void Knows_which_text_the_built_in_font_can_show()
    {
        Assert.IsTrue(PdfText.IsSimple("Café\n100%"));
        Assert.IsFalse(PdfText.IsSimple("नमस्ते"));
        Assert.IsFalse(PdfText.IsSimple("5 €"));
    }

    private static JobProblem ProblemOf(string path)
    {
        return Assert.ThrowsExactly<JobException>(() => PdfSource.Open(path)).Problem;
    }

    private static string Save(TemporaryFolder folder, PdfPage[] pages)
    {
        return PdfWriter.Save(pages, new ResultFolder(folder.FullPath), "result", CancellationToken.None).Path;
    }
}
