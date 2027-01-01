using ImageMagick;
using ImageMagick.Drawing;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using WinUtilsPlus.Core.Compressing;
using WinUtilsPlus.Core.Converting;
using WinUtilsPlus.Core.Pdf;

namespace WinUtilsPlus.Core.Tests;

[TestClass]
public class FileCompressorTests
{
    [TestMethod]
    [DataRow("photo.jpg", MagickFormat.Jpeg)]
    [DataRow("photo.JPEG", MagickFormat.Jpeg)]
    [DataRow("photo.png", MagickFormat.Png)]
    [DataRow("photo.webp", MagickFormat.WebP)]
    [DataRow("photo.avif", MagickFormat.Avif)]
    [DataRow("photo.jxl", MagickFormat.Jxl)]
    public void Makes_a_smaller_picture_of_the_same_kind_and_size(string name, MagickFormat format)
    {
        using TemporaryFolder folder = new();
        string source = WritePhoto(folder, name, format);
        byte[] before = File.ReadAllBytes(source);

        JobResult result = Compress(source, CompressLevel.Balanced);

        Assert.AreEqual(folder.PathOf("photo small" + Path.GetExtension(name)), result.Path);
        Assert.AreEqual(new FileInfo(result.Path).Length, result.Size);
        Assert.IsLessThan(before.Length, result.Size!.Value);
        CollectionAssert.AreEqual(before, File.ReadAllBytes(source));
        using MagickImage one = new(source);
        using MagickImage other = new(result.Path);
        Assert.AreEqual((one.Width, one.Height, one.Format), (other.Width, other.Height, other.Format));
        Assert.IsLessThan(0.06, one.Compare(other, ErrorMetric.RootMeanSquared));
    }

    [TestMethod]
    [DataRow("photo.jpg", MagickFormat.Jpeg)]
    [DataRow("photo.png", MagickFormat.Png)]
    public void Each_step_is_smaller_than_the_one_before(string name, MagickFormat format)
    {
        using TemporaryFolder folder = new();
        string source = WritePhoto(folder, name, format);

        long best = Compress(source, CompressLevel.Best).Size!.Value;
        long balanced = Compress(source, CompressLevel.Balanced).Size!.Value;
        long smallest = Compress(source, CompressLevel.Smallest).Size!.Value;

        Assert.IsLessThan(best, balanced);
        Assert.IsLessThan(balanced, smallest);
    }

    [TestMethod]
    [DataRow(CompressLevel.Balanced)]
    [DataRow(CompressLevel.Smallest)]
    public void Drawings_get_smaller_too(CompressLevel level)
    {
        using TemporaryFolder folder = new();
        string source = folder.PathOf("drawing.png");
        using (MagickImage drawing = new(MagickColors.White, 900, 700))
        {
            Random random = new(7);
            for (int i = 0; i < 150; i++)
            {
                byte[] color = new byte[3];
                random.NextBytes(color);
                int x = random.Next(900);
                int y = random.Next(700);
                drawing.Draw(
                    new DrawableFillColor(MagickColor.FromRgba(color[0], color[1], color[2], 140)),
                    new DrawableEllipse(x, y, 30 + (i % 60), 40, 0, 360));
            }

            drawing.Write(source);
        }

        JobResult result = Compress(source, level);

        Assert.IsLessThan(new FileInfo(source).Length * 3 / 4, result.Size!.Value);
    }

    [TestMethod]
    public void Keeps_photo_details_and_see_through_parts()
    {
        using TemporaryFolder folder = new();
        string photo = WritePhoto(folder, "photo.jpg", MagickFormat.Jpeg);
        string logo = folder.PathOf("logo.png");
        using (MagickImage image = new("plasma:red-blue", new MagickReadSettings { Width = 300, Height = 300 }))
        {
            image.HasAlpha = true;
            image.Evaluate(Channels.Alpha, EvaluateOperator.Set, new Percentage(50));
            image.Write(logo);
        }

        using MagickImage smallPhoto = new(Compress(photo, CompressLevel.Balanced).Path);
        using MagickImage smallLogo = new(Compress(logo, CompressLevel.Balanced).Path);

        Assert.AreEqual("Test camera", smallPhoto.GetExifProfile()?.GetValue(ExifTag.Model)?.Value);
        Assert.AreEqual(128, smallLogo.GetPixels().GetPixel(5, 5).ToColor()!.A, 3d);
    }

    [TestMethod]
    public void A_moving_gif_keeps_moving()
    {
        using TemporaryFolder folder = new();
        string source = folder.PathOf("party.gif");
        using (MagickImageCollection frames = [])
        {
            for (int i = 0; i < 4; i++)
            {
                MagickImage frame = new("plasma:fractal", new MagickReadSettings { Width = 160, Height = 160 }) { AnimationDelay = 20 };
                frames.Add(frame);
            }

            frames.Write(source, MagickFormat.Gif);
        }

        using MagickImageCollection result = new(Compress(source, CompressLevel.Smallest).Path);

        Assert.HasCount(4, result);
        Assert.AreEqual(20u, result[1].AnimationDelay);
    }

    [TestMethod]
    public void Copies_of_pictures_survive_when_memory_is_cleaned_up()
    {
        using TemporaryFolder folder = new();
        string photo = WritePhoto(folder, "photo.jpg", MagickFormat.Jpeg);
        string party = folder.PathOf("party.gif");
        using (MagickImageCollection frames = [])
        {
            frames.Add(new MagickImage("plasma:red-blue", new MagickReadSettings { Width = 300, Height = 300 }));
            frames.Add(new MagickImage("plasma:lime-blue", new MagickReadSettings { Width = 300, Height = 300 }));
            frames.Write(party, MagickFormat.Gif);
        }

        using CancellationTokenSource stop = new();
        Task cleaner = Task.Run(() =>
        {
            while (!stop.IsCancellationRequested)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
        });
        for (int i = 0; i < 3; i++)
        {
            Compress(party, CompressLevel.Smallest);
            FileConverter.Default.Convert(photo, Formats.Ico, CancellationToken.None);
            FileConverter.Default.Convert(party, Formats.WebP, CancellationToken.None);
        }

        stop.Cancel();
        cleaner.Wait();
        Assert.HasCount(11, folder.FileNames);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Makes_the_pictures_in_a_pdf_smaller_and_keeps_how_it_looks(bool asJpg)
    {
        using TemporaryFolder folder = new();
        string source = PdfSamples.WritePicture(folder, "scan.pdf", asJpg);

        JobResult result = Compress(source, CompressLevel.Balanced);

        Assert.IsLessThan(new FileInfo(source).Length / 2, result.Size!.Value);
        using PdfSource before = PdfSource.Open(source);
        using PdfSource after = PdfSource.Open(result.Path);
        Assert.IsLessThan(6, PdfSamples.Difference(new(before, 0), new(after, 0)));

        // The top half is see-through, so it has to stay white.
        PdfPicture drawn = PdfDrawing.Draw(new(after, 0), 100, 100);
        Assert.AreEqual(byte.MaxValue, drawn.Pixels[(20 * drawn.Width * 4) + 200]);
    }

    [TestMethod]
    public void Saves_nothing_when_the_copy_would_not_be_smaller()
    {
        using TemporaryFolder folder = new();
        string photo = WritePhoto(folder, "photo.jpg", MagickFormat.Jpeg);
        string small = Compress(photo, CompressLevel.Smallest).Path;
        string text = PdfSamples.WriteText(folder, "text.pdf", "Hi");
        int count = folder.FileNames.Count();

        Assert.AreEqual(JobProblem.AlreadySmall, ProblemOf(small));
        Assert.AreEqual(JobProblem.AlreadySmall, ProblemOf(text));
        Assert.HasCount(count, folder.FileNames);
    }

    [TestMethod]
    public void Says_why_a_file_cannot_be_compressed()
    {
        using TemporaryFolder folder = new();
        string damaged = folder.PathOf("damaged.png");
        File.WriteAllBytes(damaged, [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3]);
        string moving = folder.PathOf("moving.png");
        File.WriteAllBytes(moving, [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 8, .. "acTL"u8]);
        string other = folder.PathOf("notes.txt");
        File.WriteAllText(other, "notes");

        Assert.AreEqual(JobProblem.Damaged, ProblemOf(damaged));
        Assert.AreEqual(JobProblem.CannotCompress, ProblemOf(moving));
        Assert.AreEqual(JobProblem.CannotCompress, ProblemOf(other));
        Assert.AreEqual(JobProblem.Missing, ProblemOf(folder.PathOf("missing.jpg")));
        Assert.HasCount(3, folder.FileNames);
    }

    [TestMethod]
    [DataRow("photo.jpg", MagickFormat.Jpeg)]
    [DataRow("photo.png", MagickFormat.Png)]
    [DataRow("photo.webp", MagickFormat.WebP)]
    [DataRow("photo.avif", MagickFormat.Avif)]
    [DataRow("photo.jxl", MagickFormat.Jxl)]
    [DataRow("photo.gif", MagickFormat.Gif)]
    public void Gets_a_picture_under_a_chosen_size(string name, MagickFormat format)
    {
        using TemporaryFolder folder = new();
        string source = WritePhoto(folder, name, format);
        long before = new FileInfo(source).Length;
        foreach (long largest in new[] { before * 3 / 4, before / 6 })
        {
            JobResult result = CompressTo(source, largest);

            Assert.IsLessThanOrEqualTo(largest, new FileInfo(result.Path).Length);
            using MagickImage picture = new(result.Path);
            Assert.AreEqual(4.0 / 3, (double)picture.Width / picture.Height, 0.1);
        }
    }

    [TestMethod]
    public void Uses_most_of_the_chosen_size_and_keeps_the_pixels_when_it_can()
    {
        using TemporaryFolder folder = new();
        string source = WritePhoto(folder, "photo.jpg", MagickFormat.Jpeg);
        long largest = new FileInfo(source).Length / 3;

        JobResult result = CompressTo(source, largest);

        Assert.IsGreaterThan(largest / 2, result.Size!.Value);
        Assert.AreEqual(400u, new MagickImageInfo(result.Path).Width);
    }

    [TestMethod]
    public void A_moving_gif_under_a_chosen_size_keeps_moving()
    {
        using TemporaryFolder folder = new();
        string source = folder.PathOf("party.gif");
        using (MagickImageCollection frames = [])
        {
            for (int i = 0; i < 4; i++)
            {
                frames.Add(new MagickImage("plasma:fractal", new MagickReadSettings { Width = 160, Height = 160 }) { AnimationDelay = 20 });
            }

            frames.Write(source, MagickFormat.Gif);
        }

        using MagickImageCollection result = new(CompressTo(source, new FileInfo(source).Length / 5).Path);

        Assert.HasCount(4, result);
        Assert.AreEqual(20u, result[1].AnimationDelay);
    }

    [TestMethod]
    public void Gets_a_pdf_under_a_chosen_size()
    {
        using TemporaryFolder folder = new();
        string source = PdfSamples.WritePicture(folder, "scan.pdf", asJpg: true);
        long largest = new FileInfo(source).Length / 8;

        JobResult result = CompressTo(source, largest);

        Assert.IsLessThanOrEqualTo(largest, result.Size!.Value);
        using PdfSource before = PdfSource.Open(source);
        using PdfSource after = PdfSource.Open(result.Path);
        Assert.IsLessThan(15, PdfSamples.Difference(new(before, 0), new(after, 0)));
    }

    [TestMethod]
    public void Says_when_a_chosen_size_makes_no_sense()
    {
        using TemporaryFolder folder = new();
        string photo = WritePhoto(folder, "photo.jpg", MagickFormat.Jpeg);

        Assert.AreEqual(
            JobProblem.AlreadyFits, Assert.ThrowsExactly<JobException>(() => CompressTo(photo, long.MaxValue)).Problem);
        Assert.AreEqual(JobProblem.CannotReachSize, Assert.ThrowsExactly<JobException>(() => CompressTo(photo, 20)).Problem);
        Assert.HasCount(1, folder.FileNames);
    }

    [TestMethod]
    public void Knows_from_the_name_what_it_can_compress()
    {
        Assert.IsTrue(FileCompressor.CanCompress("a.JPG"));
        Assert.IsTrue(FileCompressor.CanCompress("a.pdf"));
        Assert.IsFalse(FileCompressor.CanCompress("a.heic"));
        Assert.IsFalse(FileCompressor.CanCompress("a.mp4"));
    }

    private static JobProblem ProblemOf(string path)
    {
        return Assert.ThrowsExactly<JobException>(() => Compress(path, CompressLevel.Balanced)).Problem;
    }

    private static JobResult Compress(string path, CompressLevel level)
    {
        return FileCompressor.Compress(path, level, Path.GetFileNameWithoutExtension(path) + " small", CancellationToken.None);
    }

    private static JobResult CompressTo(string path, long largest)
    {
        return FileCompressor.CompressTo(path, largest, Path.GetFileNameWithoutExtension(path) + " small", CancellationToken.None);
    }

    private static string WritePhoto(TemporaryFolder folder, string name, MagickFormat format)
    {
        string path = folder.PathOf(name);
        using MagickImage image = new("plasma:orange-blue", new MagickReadSettings { Width = 400, Height = 300 });
        image.ColorSpace = ColorSpace.sRGB;
        image.Quality = format == MagickFormat.Png ? 10u : 98u;
        ExifProfile details = new();
        details.SetValue(ExifTag.Model, "Test camera");
        image.SetProfile(details);
        image.Write(path, format);
        return path;
    }
}
