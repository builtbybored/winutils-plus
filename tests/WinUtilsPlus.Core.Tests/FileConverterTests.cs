using ImageMagick;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using WinUtilsPlus.Core.Converting;

namespace WinUtilsPlus.Core.Tests;

[TestClass]
public class FileConverterTests
{
    [TestMethod]
    [DataRow(MagickFormat.Png, "Jpg", MagickFormat.Jpeg, ".jpg")]
    [DataRow(MagickFormat.Jpeg, "Png", MagickFormat.Png, ".png")]
    [DataRow(MagickFormat.Jpeg, "WebP", MagickFormat.WebP, ".webp")]
    [DataRow(MagickFormat.WebP, "Jpg", MagickFormat.Jpeg, ".jpg")]
    public void Converts_beside_the_original_and_leaves_it_unchanged(
        MagickFormat from, string target, MagickFormat expected, string extension)
    {
        using TemporaryFolder folder = new();
        string source = folder.PathOf("日本 & 100% [0].source");
        using (MagickImage image = new(MagickColors.Orange, 60, 40))
        {
            image.Write(source, from);
        }

        byte[] before = File.ReadAllBytes(source);

        string result = Convert(source, Formats.All.Single(format => format.Id == target));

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

        string first = Convert(
            WriteImage(folder, "photo.png", MagickColors.Orange), Formats.Jpg, results);
        string second = Convert(
            WriteImage(other, "photo.png", MagickColors.Teal), Formats.Jpg, results);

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
            () => Convert(damaged, Formats.Jpg, results));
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
        string result = Convert(
            WriteImage(folder, "photo.png", MagickColors.Orange), Formats.Jpg, results);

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

        string result = Convert(source, Formats.Pdf);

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

        string result = Convert(source, Formats.WebP);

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

        string result = Convert(source, Formats.Jpg);

        using MagickImage image = new(result);
        using IPixelCollection<byte> pixels = image.GetPixels();
        Assert.AreEqual(MagickColors.White, pixels.GetPixel(5, 5).ToColor());
    }

    [TestMethod]
    public void See_through_areas_are_kept_in_webp()
    {
        using TemporaryFolder folder = new();
        string source = WriteImage(folder, "logo.png", MagickColors.Transparent);

        string result = Convert(source, Formats.WebP);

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

        string result = Convert(source, Formats.Png);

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

        Assert.AreEqual(JobProblem.Damaged, ProblemWith(source, Formats.Jpg));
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

        Assert.AreEqual(JobProblem.NotSupported, ProblemWith(disguised, Formats.Png));
        Assert.AreEqual(JobProblem.NotSupported, ProblemWith(empty, Formats.Jpg));
        Assert.AreEqual(JobProblem.NotSupported, ProblemWith(folder.FullPath, Formats.Jpg));
        Assert.AreEqual(JobProblem.Missing, ProblemWith(folder.PathOf("gone.png"), Formats.Jpg));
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

        Assert.AreEqual(JobProblem.AlreadyInFormat, ProblemWith(source, Formats.Jpg));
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
            () => FileConverter.Default.Convert(source, Formats.Jpg, cancel.Token));
        Assert.HasCount(1, folder.FileNames);
    }

    [TestMethod]
    public void An_animation_stays_animated_when_the_format_allows_it()
    {
        using TemporaryFolder folder = new();
        string source = WriteFrames(folder, "party.gif", MagickFormat.Gif);

        string moving = Convert(source, Formats.WebP);
        JobResult still = FileConverter.Default.Convert(source, Formats.Png, CancellationToken.None);

        using MagickImageCollection frames = new(moving);
        Assert.HasCount(3, frames);
        Assert.AreEqual(JobNote.FirstFrame, still.Note);
    }

    [TestMethod]
    public void Every_page_of_a_tiff_goes_into_a_pdf()
    {
        using TemporaryFolder folder = new();
        string source = WriteFrames(folder, "scan.tiff", MagickFormat.Tiff);

        JobResult pdf = FileConverter.Default.Convert(source, Formats.Pdf, CancellationToken.None);
        JobResult first = FileConverter.Default.Convert(source, Formats.Jpg, CancellationToken.None);

        Assert.AreEqual(JobNote.None, pdf.Note);
        StringAssert.Contains(File.ReadAllText(pdf.Path, System.Text.Encoding.Latin1), "/Count 3");
        Assert.AreEqual(JobNote.FirstPage, first.Note);
    }

    [TestMethod]
    public void An_icon_holds_every_size_windows_uses()
    {
        using TemporaryFolder folder = new();
        string source = WriteImage(folder, "logo.png", MagickColors.Orange);

        string result = Convert(source, Formats.Ico);

        using MagickImageCollection sizes = new(result, MagickFormat.Ico);
        CollectionAssert.AreEquivalent(new uint[] { 256, 64, 48, 32, 16 }, sizes.Select(size => size.Width).ToArray());
        Assert.IsTrue(sizes.All(size => size.Width == size.Height));
    }

    [TestMethod]
    public void A_small_drawing_becomes_a_sharp_picture()
    {
        using TemporaryFolder folder = new();
        string source = folder.PathOf("icon.svg");
        File.WriteAllText(source, "<svg xmlns='http://www.w3.org/2000/svg' width='24' height='12'><rect width='12' height='12' fill='red'/></svg>");

        string result = Convert(source, Formats.Png);

        using MagickImage image = new(result);
        Assert.AreEqual((2048u, 1024u), (image.Width, image.Height));
        using IPixelCollection<byte> pixels = image.GetPixels();
        Assert.AreEqual(MagickColors.Red, pixels.GetPixel(500, 500).ToColor());
        Assert.AreEqual(0, pixels.GetPixel(1500, 500).ToColor()!.A);
    }

    [TestMethod]
    [DataRow("<image width='60' height='40' href='{file}'/>")]
    [DataRow("<image width='60' height='40' xlink:href=' {file}'/>")]
    [DataRow("<image width='60' height='40' xlink:href='private.png'/>")]
    [DataRow("<image width='60' height='40' xlink:href='{web}/a.png'/>")]
    [DataRow("<use xlink:href='{other}#all'/>")]
    [DataRow("<g xml:base='{folder}/'><image width='60' height='40' xlink:href='private.png'/></g>")]
    [DataRow("<xi:include xmlns:xi='http://www.w3.org/2001/XInclude' href='{other}'/>")]
    [DataRow("<style>@import '{style}';</style><rect width='60' height='40' fill='none'/>")]
    [DataRow("<style>@\\69mport '{style}';</style><rect width='60' height='40' fill='none'/>")]
    [DataRow("<rect width='60' height='40' style='fill:url({other}#paint)'/>")]
    [DataRow("<image width='60' height='40' xlink:href='data:image/svg+xml;base64,{nested}'/>")]
    [DataRow("<image width='60' height='40' xlink:href='data:image/png;base64,{nested}'/>")]
    public void A_drawing_cannot_load_other_files_or_reach_the_internet(string trap)
    {
        using TemporaryFolder folder = new();
        WriteImage(folder, "private.png", MagickColors.Red);
        const string start = "<svg xmlns='http://www.w3.org/2000/svg' xmlns:xlink='http://www.w3.org/1999/xlink' width='60' height='40'>";
        string file = new Uri(folder.PathOf("private.png")).AbsoluteUri;
        File.WriteAllText(
            folder.PathOf("other.svg"),
            start + "<linearGradient id='paint'><stop stop-color='red'/></linearGradient><rect id='all' width='60' height='40' fill='red'/></svg>");
        File.WriteAllText(folder.PathOf("other.css"), "rect { fill: red !important; }");
        using System.Net.Sockets.TcpListener web = new(System.Net.IPAddress.Loopback, 0);
        web.Start();
        string nested = System.Convert.ToBase64String(
            System.Text.Encoding.UTF8.GetBytes($"{start}<image width='60' height='40' xlink:href='{file}'/></svg>"));
        trap = trap.Replace("{file}", file).Replace("{web}", $"http://{web.LocalEndpoint}").Replace("{nested}", nested)
            .Replace("{folder}", new Uri(folder.FullPath).AbsoluteUri).Replace("{other}", new Uri(folder.PathOf("other.svg")).AbsoluteUri)
            .Replace("{style}", new Uri(folder.PathOf("other.css")).AbsoluteUri);
        string source = folder.PathOf("trap.svg");
        File.WriteAllText(source, start + trap + "</svg>");

        string result = Convert(source, Formats.Png);

        Assert.IsFalse(web.Pending());
        using MagickImage image = new(result);
        Assert.IsFalse(
            image.Histogram().Keys.Any(color => color.A > 0 && color.R > 200 && color.G < 100 && color.B < 100), "The private picture shows.");
    }

    [TestMethod]
    public void A_normal_drawing_keeps_its_own_parts()
    {
        using TemporaryFolder folder = new();
        using MagickImage dot = new(MagickColors.Blue, 4, 4);
        string inside = System.Convert.ToBase64String(dot.ToByteArray(MagickFormat.Png));
        string source = folder.PathOf("drawing.svg");
        File.WriteAllText(source, $"""
            <?xml version="1.0"?>
            <!DOCTYPE svg PUBLIC "-//W3C//DTD SVG 1.1//EN" "http://www.w3.org/Graphics/SVG/1.1/DTD/svg11.dtd" [<!ENTITY ns "http://www.w3.org/2000/svg">]>
            <svg xmlns="&ns;" xmlns:xlink="http://www.w3.org/1999/xlink" width="60" height="20">
            <defs><linearGradient id="g"><stop stop-color="lime"/></linearGradient><rect id="r" width="20" height="20"/></defs>
            <style>.a {"{ fill: url(#g); }"}</style>
            <use class="a" xlink:href="#r"/><image x="20" width="20" height="20" xlink:href="data:image/png;base64,{inside}"/></svg>
            """);

        string result = Convert(source, Formats.Png);

        using MagickImage image = new(result);
        using IPixelCollection<byte> pixels = image.GetPixels();
        int middle = (int)image.Height / 2;
        Assert.AreEqual(MagickColors.Lime, pixels.GetPixel(middle, middle).ToColor());
        Assert.AreEqual(MagickColors.Blue, pixels.GetPixel(middle * 3, middle).ToColor());
        Assert.AreEqual(0, pixels.GetPixel(middle * 5, middle).ToColor()!.A);
    }
    [TestMethod]
    public void A_route_with_a_stop_in_between_leaves_no_extra_files()
    {
        using TemporaryFolder folder = new();
        string source = WriteImage(folder, "photo.png", MagickColors.Orange);
        FileConverter converter = new(new RouteMap([new CopyConverter(Formats.Png, Formats.Bmp), new CopyConverter(Formats.Bmp, Formats.Qoi)]));
        string[] before = Directory.GetFiles(Path.GetTempPath(), "winutils-plus-*");

        JobResult result = converter.Convert(source, Formats.Qoi, CancellationToken.None);

        CollectionAssert.AreEqual(File.ReadAllBytes(source), File.ReadAllBytes(result.Path));
        CollectionAssert.AreEqual(before, Directory.GetFiles(Path.GetTempPath(), "winutils-plus-*"));
        CollectionAssert.AreEqual(new[] { "photo.png", "photo.qoi" }, folder.FileNames);
    }

    private static string Convert(string source, FileFormat target, ResultFolder? folder = null)
    {
        return FileConverter.Default.Convert(source, target, CancellationToken.None, folder).Path;
    }

    private static string WriteFrames(TemporaryFolder folder, string name, MagickFormat format)
    {
        string path = folder.PathOf(name);
        using MagickImageCollection frames =
        [
            new MagickImage(MagickColors.Red, 60, 40),
            new MagickImage(MagickColors.Lime, 60, 40),
            new MagickImage(MagickColors.Blue, 60, 40),
        ];
        foreach (IMagickImage<byte> frame in frames)
        {
            frame.AnimationDelay = 20;
        }

        frames.Write(path, format);
        return path;
    }
    private static JobProblem ProblemWith(string source, FileFormat target)
    {
        return Assert.ThrowsExactly<JobException>(
            () => Convert(source, target)).Problem;
    }

    private static string WriteImage(TemporaryFolder folder, string name, MagickColor color)
    {
        string path = folder.PathOf(name);
        using MagickImage image = new(color, 60, 40);
        image.Write(path);
        return path;
    }
}
