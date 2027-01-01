using System.Globalization;
using System.IO.Compression;
using ImageMagick;
using WinUtilsPlus.Core.Pdf;

namespace WinUtilsPlus.Core.Compressing;

/// <summary>Makes the pictures in a PDF smaller. Text, links, forms and bookmarks stay exactly as they are.</summary>
internal static class PdfCompressor
{
    private const int SmallPicture = 10_000;
    private const double MostDotsPerInch = 220;
    private const int LargestFile = 1_500_000_000;

    private static ReadOnlySpan<byte> JpgStart => [0xFF, 0xD8, 0xFF];

    public static void Compress(string path, CompressLevel level, Stream result, CancellationToken cancel)
    {
        (int dotsPerInch, uint quality) = level switch
        {
            CompressLevel.Best => (220, 85u),
            CompressLevel.Balanced => (150, 72u),
            _ => (110, 50u),
        };
        Compress(path, (write, stream) => write(dotsPerInch, quality, stream), result, cancel);
    }

    public static void CompressTo(string path, long largest, Stream result, CancellationToken cancel)
    {
        Compress(
            path,
            (write, stream) => SizeSearch.Write(
                largest, (strength, attempt) => write(MostDotsPerInch * strength.Scale, strength.Quality, attempt), stream, cancel),
            result,
            cancel);
    }

    /// <param name="run">Writes the file once or more, with the dots per inch and quality it picks.</param>
    private static void Compress(
        string path, Action<Action<double, uint, Stream>, Stream> run, Stream result, CancellationToken cancel)
    {
        using PdfSource source = PdfSource.Open(path, cancel);
        byte[] plain;
        lock (Pdfium.Gate)
        {
            using MemoryStream copy = new();
            if (new FileInfo(path).Length > LargestFile)
            {
                throw new JobException(JobProblem.CannotCompress);
            }

            PdfWriter.SaveDocument(source.Document, copy, cancel);
            plain = copy.ToArray();
        }

        try
        {
            // No picture can be shown larger than the largest page, so more dots than that are wasted.
            double longestPage = Enumerable.Range(0, source.PageCount)
                .Select(page => source.SizeOf(page)).Max(size => Math.Max(size.Width, size.Height));
            run(
                (dotsPerInch, quality, stream) =>
                {
                    PdfFile file = PdfFile.Read(plain);
                    uint longestSide = (uint)Math.Clamp(longestPage / 72 * dotsPerInch, 100, 20_000);
                    foreach (int number in file.Objects.Keys.ToArray())
                    {
                        cancel.ThrowIfCancellationRequested();
                        if (Shrink(file, file.Objects[number], longestSide, quality) is PdfObject smaller)
                        {
                            file.Objects[number] = smaller;
                        }
                    }

                    file.Write(stream);
                },
                result);
        }
        catch (Exception error) when (error is FormatException or OverflowException or ArgumentException or IndexOutOfRangeException)
        {
            throw new JobException(JobProblem.CannotCompress, error);
        }

        // Never hand over a file that doesn't open again with the same pages.
        result.Flush();
        using MemoryStream check = new();
        result.Position = 0;
        result.CopyTo(check);
        using PdfSource saved = PdfSource.Open(check);
        if (saved.PageCount != source.PageCount)
        {
            throw new JobException(JobProblem.CannotCompress);
        }
    }

    /// <summary>Returns null when this is not a picture, or can't get smaller safely.</summary>
    private static PdfObject? Shrink(PdfFile file, PdfObject item, uint longestSide, uint quality)
    {
        string text = item.Text;
        if (item.Content is not { Length: > SmallPicture } content
            || PdfSyntax.Get(text, "Subtype") != "/Image"
            || PdfSyntax.Get(text, "ImageMask") == "true"
            || PdfSyntax.Get(text, "Decode") is not null
            || PdfSyntax.Get(text, "SMaskInData") is not null
            || PdfSyntax.Get(text, "F") is not null
            || file.Resolve(PdfSyntax.Get(text, "Mask")) is ['[', ..]
            || (file.Find(PdfSyntax.Get(text, "SMask")) is PdfObject mask && PdfSyntax.Get(mask.Text, "Matte") is not null)
            || ChannelsOf(file, PdfSyntax.Get(text, "ColorSpace")) is not int channels)
        {
            return null;
        }

        try
        {
            using MagickImage? picture = Open(file, text, content, channels);
            if (picture is null)
            {
                return null;
            }

            picture.Resize(new MagickGeometry(longestSide, longestSide) { Greater = true });
            picture.Strip();
            picture.Quality = Math.Min(quality, picture.Quality == 0 ? quality : picture.Quality);
            picture.ColorType = channels == 1 ? ColorType.Grayscale : ColorType.TrueColor;
            picture.Settings.SetDefine(MagickFormat.Jpeg, "optimize-coding", "true");
            if (quality < 80)
            {
                picture.Settings.SetDefine(MagickFormat.Jpeg, "sampling-factor", "4:2:0");
            }

            byte[] smaller = picture.ToByteArray(MagickFormat.Jpeg);
            if (smaller.Length > content.Length * 0.9 || new MagickImageInfo(smaller).ColorSpace == ColorSpace.Gray != (channels == 1))
            {
                return null;
            }

            text = PdfSyntax.Set(PdfSyntax.Remove(text, "DecodeParms"), "Filter", "/DCTDecode");
            text = PdfSyntax.Set(text, "Width", picture.Width.ToString(CultureInfo.InvariantCulture));
            text = PdfSyntax.Set(text, "Height", picture.Height.ToString(CultureInfo.InvariantCulture));
            return new PdfObject(PdfSyntax.Set(text, "BitsPerComponent", "8"), smaller);
        }
        catch (Exception error) when (error is MagickException or InvalidDataException)
        {
            // One odd picture must not stop the rest. It stays as it is.
            return null;
        }
    }

    /// <summary>One for gray, three for color, null for anything a JPG can't hold the same way.</summary>
    private static int? ChannelsOf(PdfFile file, string? space)
    {
        string? value = file.Resolve(space)?.Trim();
        if (value is "/DeviceRGB")
        {
            return 3;
        }

        if (value is "/DeviceGray")
        {
            return 1;
        }

        if (value is not ['[', .., ']'])
        {
            return null;
        }

        string inside = value[1..^1].Trim();
        return inside.StartsWith("/ICCBased", StringComparison.Ordinal)
            ? PdfSyntax.Get(file.Resolve(inside["/ICCBased".Length..]) ?? "", "N") switch { "1" => 1, "3" => 3, _ => null }
            : inside.StartsWith("/CalRGB", StringComparison.Ordinal) ? 3
            : inside.StartsWith("/CalGray", StringComparison.Ordinal) ? 1
            : null;
    }

    private static MagickImage? Open(PdfFile file, string text, byte[] content, int channels)
    {
        switch (file.Resolve(PdfSyntax.Get(text, "Filter"))?.Trim('[', ']', ' '))
        {
            case "/DCTDecode" when content.AsSpan().StartsWith(JpgStart):
                bool isGray = new MagickImageInfo(content).ColorSpace == ColorSpace.Gray;
                MagickImage photo = new(content, MagickFormat.Jpeg);
                if (photo.ColorSpace == ColorSpace.CMYK || isGray != (channels == 1))
                {
                    photo.Dispose();
                    return null;
                }

                return photo;
            case "/FlateDecode" when PdfSyntax.Get(text, "BitsPerComponent") == "8":
                int width = Number(PdfSyntax.Get(text, "Width"));
                int height = Number(PdfSyntax.Get(text, "Height"));
                byte[]? pixels = Unpack(content, file.Resolve(PdfSyntax.Get(text, "DecodeParms")), width, height, channels);
                return pixels is null
                    ? null
                    : new MagickImage(pixels, new PixelReadSettings(
                        (uint)width, (uint)height, StorageType.Char, channels == 1 ? "I" : "RGB"));
            default:
                return null;
        }
    }

    private static byte[]? Unpack(byte[] content, string? settings, int width, int height, int channels)
    {
        string predictor = (settings is null ? null : PdfSyntax.Get(settings.Trim('[', ']', ' '), "Predictor")) ?? "1";
        bool isFiltered = Number(predictor) >= 10;
        if (!isFiltered && predictor != "1")
        {
            return null;
        }

        int row = checked(width * channels);
        byte[] pixels = new byte[checked(row * height)];
        using ZLibStream zip = new(new MemoryStream(content), CompressionMode.Decompress);
        for (int y = 0; y < height; y++)
        {
            int filter = isFiltered ? zip.ReadByte() : 0;
            Span<byte> line = pixels.AsSpan(y * row, row);
            if (filter < 0 || zip.ReadAtLeast(line, row, throwOnEndOfStream: false) < row)
            {
                return null;
            }

            Unfilter(filter, line, y == 0 ? default : pixels.AsSpan((y - 1) * row, row), channels);
        }

        return pixels;
    }

    /// <summary>Each row is saved as its difference from the pixels around it, the same way as in a PNG.</summary>
    private static void Unfilter(int filter, Span<byte> line, ReadOnlySpan<byte> above, int step)
    {
        for (int i = 0; i < line.Length && filter != 0; i++)
        {
            int left = i >= step ? line[i - step] : 0;
            int up = above.IsEmpty ? 0 : above[i];
            int corner = i >= step && !above.IsEmpty ? above[i - step] : 0;
            line[i] += (byte)(filter switch
            {
                1 => left,
                2 => up,
                3 => (left + up) / 2,
                4 => Nearest(left, up, corner),
                _ => throw new InvalidDataException(),
            });
        }
    }

    private static int Nearest(int left, int up, int corner)
    {
        int guess = left + up - corner;
        int toLeft = Math.Abs(guess - left);
        int toUp = Math.Abs(guess - up);
        int toCorner = Math.Abs(guess - corner);
        return toLeft <= toUp && toLeft <= toCorner ? left : toUp <= toCorner ? up : corner;
    }

    private static int Number(string? text)
    {
        return int.Parse(text ?? "", NumberStyles.None, CultureInfo.InvariantCulture);
    }
}
