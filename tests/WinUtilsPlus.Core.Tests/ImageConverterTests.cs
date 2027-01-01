using ImageMagick;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WinUtilsPlus.Core.Tests;

[TestClass]
public class ImageConverterTests
{
    [TestMethod]
    [DataRow(MagickFormat.Png, ImageTarget.Jpg, MagickFormat.Jpeg, ".jpg")]
    [DataRow(MagickFormat.Jpeg, ImageTarget.Png, MagickFormat.Png, ".png")]
    [DataRow(MagickFormat.Jpeg, ImageTarget.WebP, MagickFormat.WebP, ".webp")]
    [DataRow(MagickFormat.WebP, ImageTarget.Jpg, MagickFormat.Jpeg, ".jpg")]
    public void Converts_beside_the_original_and_leaves_it_unchanged(
        MagickFormat from, ImageTarget target, MagickFormat expected, string extension)
    {
        using TemporaryFolder folder = new();
        string source = folder.PathOf("日本 & 100% [0].source");
        using (MagickImage image = new(MagickColors.Orange, 60, 40))
        {
            image.Write(source, from);
        }

        byte[] before = File.ReadAllBytes(source);

        string result = ImageConverter.Convert(source, target, CancellationToken.None);

        Assert.AreEqual(folder.PathOf("日本 & 100% [0]" + extension), result);
        CollectionAssert.AreEqual(before, File.ReadAllBytes(source));
        MagickImageInfo info = new(File.ReadAllBytes(result));
        Assert.AreEqual((expected, 60u, 40u), (info.Format, info.Width, info.Height));
        Assert.HasCount(2, folder.FileNames);
    }

    [TestMethod]
    public void Several_results_share_one_new_folder_and_keep_every_file()
    {
        using TemporaryFolder folder = new();
        using TemporaryFolder other = new();
        Directory.CreateDirectory(folder.PathOf("Results"));
        ResultFolder results = new(folder.FullPath, "Results");

        string first = ImageConverter.Convert(
            WriteImage(folder, "photo.png", MagickColors.Orange), ImageTarget.Jpg, CancellationToken.None, results);
        string second = ImageConverter.Convert(
            WriteImage(other, "photo.png", MagickColors.Teal), ImageTarget.Jpg, CancellationToken.None, results);

        Assert.AreEqual(folder.PathOf(@"Results (2)\photo.jpg"), first);
        Assert.AreEqual(folder.PathOf(@"Results (2)\photo (2).jpg"), second);
        Assert.IsEmpty(Directory.GetFileSystemEntries(folder.PathOf("Results")));
    }

    [TestMethod]
    public void No_empty_folder_is_left_when_nothing_is_saved()
    {
        using TemporaryFolder folder = new();
        string damaged = folder.PathOf("damaged.png");
        File.WriteAllBytes(damaged, [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3]);
        ResultFolder results = new(folder.FullPath, "Results");
        Assert.ThrowsExactly<JobException>(
            () => ImageConverter.Convert(damaged, ImageTarget.Jpg, CancellationToken.None, results));
        Assert.IsFalse(Directory.Exists(folder.PathOf("Results")));

        results.Open();
        results.RemoveIfEmpty();
        Assert.IsFalse(Directory.Exists(folder.PathOf("Results")));
    }

    [TestMethod]
    public void A_chosen_folder_is_used_as_it_is_and_never_removed()
    {
        using TemporaryFolder folder = new();
        using TemporaryFolder chosen = new();
        ResultFolder results = new(chosen.FullPath);

        results.RemoveIfEmpty();
        string result = ImageConverter.Convert(
            WriteImage(folder, "photo.png", MagickColors.Orange), ImageTarget.Jpg, CancellationToken.None, results);

        Assert.AreEqual(chosen.PathOf("photo.jpg"), result);
        Assert.HasCount(1, folder.FileNames);
    }

    [TestMethod]
    public void A_folder_with_something_in_it_is_never_removed()
    {
        using TemporaryFolder folder = new();
        ResultFolder results = new(folder.FullPath, "Results");
        string file = Path.Combine(results.Open(), "keep.txt");
        File.WriteAllText(file, "keep");

        results.RemoveIfEmpty();

        Assert.IsTrue(File.Exists(file));
    }

    [TestMethod]
    public void Makes_a_pdf()
    {
        using TemporaryFolder folder = new();
        string source = WriteImage(folder, "photo.png", MagickColors.Orange);

        string result = ImageConverter.Convert(source, ImageTarget.Pdf, CancellationToken.None);

        Assert.AreEqual("photo.pdf", Path.GetFileName(result));
        Assert.IsTrue(File.ReadAllBytes(result).AsSpan().StartsWith("%PDF-"u8));
    }

    [TestMethod]
    public void A_sideways_photo_is_turned_the_right_way_up_once()
    {
        using TemporaryFolder folder = new();
        string source = folder.PathOf("phone.jpg");
        using (MagickImage image = new(MagickColors.Orange, 60, 40))
        {
            ExifProfile details = new();
            details.SetValue(ExifTag.Orientation, (ushort)6);
            details.SetValue(ExifTag.Model, "Test Camera");
            image.SetProfile(details);
            image.Orientation = Orientation.RightTop;
            image.Write(source);
        }

        string result = ImageConverter.Convert(source, ImageTarget.WebP, CancellationToken.None);

        using MagickImage turned = new(result);
        Assert.AreEqual((40u, 60u), (turned.Width, turned.Height));
        Assert.AreEqual("Test Camera", turned.GetExifProfile()?.GetValue(ExifTag.Model)?.Value);
        turned.AutoOrient();
        Assert.AreEqual((40u, 60u), (turned.Width, turned.Height));
    }

    [TestMethod]
    public void See_through_areas_turn_white_in_jpg()
    {
        using TemporaryFolder folder = new();
        string source = WriteImage(folder, "logo.png", MagickColors.Transparent);

        string result = ImageConverter.Convert(source, ImageTarget.Jpg, CancellationToken.None);

        using MagickImage image = new(result);
        using IPixelCollection<byte> pixels = image.GetPixels();
        Assert.AreEqual(MagickColors.White, pixels.GetPixel(5, 5).ToColor());
    }

    [TestMethod]
    public void See_through_areas_are_kept_in_webp()
    {
        using TemporaryFolder folder = new();
        string source = WriteImage(folder, "logo.png", MagickColors.Transparent);

        string result = ImageConverter.Convert(source, ImageTarget.WebP, CancellationToken.None);

        using MagickImage image = new(result);
        Assert.IsTrue(image.HasAlpha);
    }

    [TestMethod]
    public void The_color_profile_is_kept()
    {
        using TemporaryFolder folder = new();
        string source = folder.PathOf("wide.jpg");
        using (MagickImage image = new(MagickColors.Orange, 60, 40))
        {
            image.SetProfile(ColorProfiles.AdobeRGB1998);
            image.Write(source);
        }

        string result = ImageConverter.Convert(source, ImageTarget.Png, CancellationToken.None);

        using MagickImage converted = new(result);
        Assert.AreEqual(
            ColorProfiles.AdobeRGB1998.Description, converted.GetColorProfile()?.Description);
    }

    [TestMethod]
    public void A_damaged_file_is_reported_and_leaves_nothing_behind()
    {
        using TemporaryFolder folder = new();
        string source = folder.PathOf("damaged.png");
        File.WriteAllBytes(source, [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3]);

        Assert.AreEqual(JobProblem.Damaged, ProblemWith(source, ImageTarget.Jpg));
        CollectionAssert.AreEqual(new[] { "damaged.png" }, folder.FileNames);
    }

    [TestMethod]
    public void Other_kinds_of_file_are_not_opened_as_pictures()
    {
        using TemporaryFolder folder = new();
        string disguised = folder.PathOf("picture.jpg");
        File.WriteAllText(disguised, "<svg xmlns='http://www.w3.org/2000/svg' width='10' height='10'/>");
        string empty = folder.PathOf("empty.png");
        File.WriteAllBytes(empty, []);

        Assert.AreEqual(JobProblem.NotSupported, ProblemWith(disguised, ImageTarget.Png));
        Assert.AreEqual(JobProblem.NotSupported, ProblemWith(empty, ImageTarget.Jpg));
        Assert.AreEqual(JobProblem.NotSupported, ProblemWith(folder.FullPath, ImageTarget.Jpg));
        Assert.AreEqual(JobProblem.Missing, ProblemWith(folder.PathOf("gone.png"), ImageTarget.Jpg));
    }

    [TestMethod]
    public void A_file_already_in_the_format_is_skipped_even_with_the_wrong_name()
    {
        using TemporaryFolder folder = new();
        string source = folder.PathOf("really-a-jpg.png");
        using (MagickImage image = new(MagickColors.Orange, 60, 40))
        {
            image.Write(source, MagickFormat.Jpeg);
        }

        Assert.AreEqual(JobProblem.AlreadyInFormat, ProblemWith(source, ImageTarget.Jpg));
        Assert.HasCount(1, folder.FileNames);
    }

    [TestMethod]
    public void Cancelling_leaves_nothing_behind()
    {
        using TemporaryFolder folder = new();
        string source = WriteImage(folder, "photo.png", MagickColors.Orange);
        using CancellationTokenSource cancel = new();
        cancel.Cancel();

        Assert.ThrowsExactly<OperationCanceledException>(
            () => ImageConverter.Convert(source, ImageTarget.Jpg, cancel.Token));
        Assert.HasCount(1, folder.FileNames);
    }

    [TestMethod]
    [DataRow("heic")]
    [DataRow("heix")]
    [DataRow("mif1")]
    public void Recognizes_heic(string brand)
    {
        byte[] header = [0, 0, 0, 24, .. "ftyp"u8, .. System.Text.Encoding.ASCII.GetBytes(brand)];

        Assert.AreEqual(MagickFormat.Heic, ImageConverter.DetectFormat(header));
    }

    [TestMethod]
    public void Says_when_a_webp_is_animated()
    {
        byte[] header = [.. "RIFF"u8, 0, 0, 0, 0, .. "WEBPVP8X"u8, 10, 0, 0, 0, 0x02, 0, 0, 0];

        JobException error = Assert.ThrowsExactly<JobException>(() => ImageConverter.DetectFormat(header));

        Assert.AreEqual(JobProblem.Animated, error.Problem);
    }

    private static JobProblem ProblemWith(string source, ImageTarget target)
    {
        return Assert.ThrowsExactly<JobException>(
            () => ImageConverter.Convert(source, target, CancellationToken.None)).Problem;
    }

    private static string WriteImage(TemporaryFolder folder, string name, MagickColor color)
    {
        string path = folder.PathOf(name);
        using MagickImage image = new(color, 60, 40);
        image.Write(path);
        return path;
    }
}
