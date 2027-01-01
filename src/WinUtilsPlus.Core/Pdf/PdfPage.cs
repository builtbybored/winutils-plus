using ImageMagick;
using WinUtilsPlus.Core.Converting;

namespace WinUtilsPlus.Core.Pdf;

/// <summary>One page of the PDF someone is putting together. Changing it never touches the file it came from.</summary>
/// <param name="Turns">Quarter turns to the right, on top of how the page is already turned.</param>
/// <param name="Marks">What was added to the page, from back to front.</param>
public sealed record PdfPage(PdfSource Source, int Index, int Turns, IReadOnlyList<PdfMark> Marks)
{
    public PdfPage(PdfSource source, int index)
        : this(source, index, 0, [])
    {
    }

    public PdfPage Turn(int quarterTurns)
    {
        return this with { Turns = (Turns + quarterTurns + 4) % 4 };
    }
}

/// <summary>Something added to a page. Places and sizes are in points, from the top left of the page as it was shown.</summary>
/// <param name="Turns">How far the page was turned when this was added, so it stays in place if the page turns later.</param>
public abstract record PdfMark(int Turns);

/// <param name="Picture">A picture of the words, for alphabets the built-in PDF font doesn't have.</param>
/// <param name="PictureHeight">How tall that picture is on the page.</param>
public sealed record PdfText(int Turns, double X, double Y, string Text, double Size, PdfColor Color, PdfPicture? Picture = null, double PictureHeight = 0)
    : PdfMark(Turns)
{
    // The shape of the built-in PDF font, Helvetica. Arial has the same.
    internal const double Ascent = 0.905;
    internal const double LineHeight = 1.149;

    /// <summary>Whether the built-in PDF font has every letter in this text.</summary>
    public static bool IsSimple(string text)
    {
        return text.All(letter => letter is '\r' or '\n' or (>= ' ' and <= '~') or (>= '\u00A1' and <= '\u00FF' and not '\u00AD'));
    }
}

public sealed record PdfImage(int Turns, double X, double Y, double Width, double Height, PdfPicture Picture) : PdfMark(Turns);

public sealed record PdfInk(int Turns, IReadOnlyList<PdfPoint> Points, double Width, PdfColor Color) : PdfMark(Turns);

public readonly record struct PdfPoint(double X, double Y);

public readonly record struct PdfColor(byte Red, byte Green, byte Blue);

/// <param name="Pixels">Four bytes for each pixel: blue, green, red and how solid it is.</param>
public sealed record PdfPicture(int Width, int Height, byte[] Pixels)
{
    private const uint LongestSide = 2000;

    /// <exception cref="JobException">The file isn't a picture this app can open.</exception>
    public static PdfPicture Read(string path, CancellationToken cancel)
    {
        using MemoryStream png = new();
        try
        {
            FileConverter.Default.ConvertTo(path, Formats.Png, png, cancel);
        }
        catch (JobException error) when (error.Problem == JobProblem.AlreadyInFormat)
        {
            using FileStream file = FileConverter.Open(path);
            file.CopyTo(png);
        }

        try
        {
            png.Position = 0;
            using MagickImage picture = new(png, MagickFormat.Png);
            picture.AutoOrient();
            picture.ColorSpace = ColorSpace.sRGB;
            picture.Resize(new MagickGeometry(LongestSide, LongestSide) { Greater = true });
            return new PdfPicture((int)picture.Width, (int)picture.Height, picture.GetPixelsUnsafe().ToByteArray(PixelMapping.BGRA)!);
        }
        catch (MagickException error)
        {
            throw new JobException(JobProblem.Damaged, error);
        }
    }
}
