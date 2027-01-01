using ImageMagick;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using WinUtilsPlus.Core.Converting;

namespace WinUtilsPlus.Core.Tests;

[TestClass]
public class FormatsTests
{
    public static IEnumerable<object[]> Made => new PictureConverter().Writes.Select(format => new object[] { format.Id });

    [TestMethod]
    [DynamicData(nameof(Made))]
    public void Each_format_is_made_recognized_and_read_back_with_the_right_colors(string id)
    {
        using TemporaryFolder folder = new();
        FileFormat format = Formats.All.Single(format => format.Id == id);
        string source = folder.PathOf("photo.heic");
        using (MagickImage image = new("gradient:#201008-#F0C060", new MagickReadSettings { Width = 64, Height = 64 }))
        {
            // PNG inside, so this also shows that the contents decide and not the name.
            image.Write(source, MagickFormat.Png);
        }

        if (format == Formats.Png)
        {
            File.Delete(source);
            using MagickImage image = new("gradient:#201008-#F0C060", new MagickReadSettings { Width = 64, Height = 64 });
            image.Write(source, MagickFormat.Tiff);
        }

        string made = FileConverter.Default.Convert(source, format, CancellationToken.None).Path;
        byte[] start = File.ReadAllBytes(made);

        Assert.AreEqual(format, Formats.Detect(start.AsSpan(0, Math.Min(4096, start.Length)), made));
        if (format == Formats.Pdf)
        {
            return;
        }

        FileFormat back = format == Formats.Bmp ? Formats.Png : Formats.Bmp;
        string result = FileConverter.Default.Convert(made, back, CancellationToken.None).Path;
        using MagickImage before = new(source, format == Formats.Png ? MagickFormat.Tiff : MagickFormat.Png);
        using MagickImage after = new(result);
        after.Resize(64, 64);
        Assert.IsLessThan(0.02, after.Compare(before, ErrorMetric.RootMeanSquared), "Colors changed too much.");
    }

    [TestMethod]
    [DataRow("heic", "a.heic", "Heic")]
    [DataRow("heix", "a.heic", "Heic")]
    [DataRow("mif1", "a.heic", "Heic")]
    [DataRow("mif1", "a.avif", "Avif")]
    [DataRow("avif", "a.heic", "Avif")]
    [DataRow("crx ", "a.cr3", "Raw")]
    [DataRow("mp42", "a.heic", null)]
    public void Tells_phone_photos_from_videos(string brand, string name, string? expected)
    {
        byte[] start = [0, 0, 0, 24, .. "ftyp"u8, .. System.Text.Encoding.ASCII.GetBytes(brand)];

        Assert.AreEqual(expected, Formats.Detect(start, name)?.Id);
    }

    [TestMethod]
    [DataRow("Jpg", "Png WebP Pdf Gif Bmp Tiff Avif Ico")]
    [DataRow("Heic", "Jpg Png WebP Pdf Gif Bmp Tiff Avif Ico")]
    [DataRow("Pdf", "Docx Jpg Png Txt")]
    [DataRow("Docx", "Pdf Txt Odt Html Rtf")]
    [DataRow("Rtf", "Pdf Docx Txt Odt Html")]
    [DataRow("Xlsx", "Pdf Csv Ods")]
    [DataRow("Pptx", "Pdf Jpg Png Odp")]
    public void The_menu_starts_with_the_most_useful_formats(string from, string expected)
    {
        Assert.AreEqual(expected, string.Join(' ', Formats.MenuFor(Formats.All.Single(format => format.Id == from)).Select(format => format.Id)));
    }

    [TestMethod]
    public void Everything_in_the_menu_can_be_made()
    {
        foreach (FileFormat from in Formats.All)
        {
            foreach (FileFormat to in Formats.MenuFor(from))
            {
                Assert.IsNotNull(FileConverter.Default.Map.Find(from, to), $"{from.Name} to {to.Name}");
            }
        }
    }

    [TestMethod]
    public void No_extension_belongs_to_two_formats()
    {
        string[] extensions = [.. Formats.All.SelectMany(format => format.Extensions)];

        CollectionAssert.AllItemsAreUnique(extensions);
        Assert.AreEqual(Formats.Raw, Formats.FromName("IMG_1.CR2"));
        Assert.IsNull(Formats.FromName("song.mp3"));
    }
}
