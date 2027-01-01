using System.Text;
using ImageMagick;
using WinUtilsPlus.Core.Converting.Office;
using WinUtilsPlus.Core.Pdf;

namespace WinUtilsPlus.Core.Converting;

/// <summary>Takes the pages of a PDF out as pictures, or the words as text.</summary>
public sealed class PdfConverter : Converter
{
    private const double DotsPerInch = 200;
    private const double PointsPerInch = 72;
    private const int LongestSide = 10_000;
    private const uint Quality = 92;

    public override IReadOnlyCollection<FileFormat> Reads { get; } = [Formats.Pdf];

    public override IReadOnlyCollection<FileFormat> Writes { get; } = [Formats.Jpg, Formats.Png, Formats.Txt];

    public override bool CanFollow(Converter before)
    {
        return before is WordConverter or PowerPointConverter;
    }

    internal override bool MakesParts(FileFormat to)
    {
        return to != Formats.Txt;
    }

    internal override JobNote Convert(string source, FileFormat from, FileFormat to, Stream result, CancellationToken cancel)
    {
        using PdfSource pdf = PdfSource.Open(source, cancel);
        if (to != Formats.Txt)
        {
            Draw(pdf, 0, to, result);
            return pdf.PageCount == 1 ? JobNote.None : JobNote.FirstPage;
        }

        StringBuilder words = new();
        for (int page = 0; page < pdf.PageCount; page++)
        {
            cancel.ThrowIfCancellationRequested();
            words.AppendLine(PdfWords.Read(pdf, page).TrimEnd()).AppendLine();
        }

        string text = words.ToString().Trim();
        if (text.Length == 0)
        {
            throw new JobException(JobProblem.NoText);
        }

        result.Write(Encoding.UTF8.GetBytes(text + Environment.NewLine));
        return JobNote.None;
    }

    internal override IReadOnlyList<ResultPart> ConvertToParts(string source, FileFormat from, FileFormat to, string folder, CancellationToken cancel)
    {
        using PdfSource pdf = PdfSource.Open(source, cancel);
        List<ResultPart> parts = [];
        for (int page = 0; page < pdf.PageCount; page++)
        {
            cancel.ThrowIfCancellationRequested();
            string path = Path.Combine(folder, $"page{page}{to.Extension}");
            using FileStream stream = new(path, FileMode.CreateNew);
            Draw(pdf, page, to, stream);
            parts.Add(new ResultPart(path));
        }

        return parts;
    }

    private static void Draw(PdfSource pdf, int index, FileFormat to, Stream result)
    {
        (double width, double height) = pdf.SizeOf(index);
        double scale = Math.Min(DotsPerInch / PointsPerInch, LongestSide / Math.Max(width, height));
        PdfPicture page = PdfDrawing.Draw(
            new PdfPage(pdf, index), Math.Max(1, (int)Math.Round(width * scale)), Math.Max(1, (int)Math.Round(height * scale)));
        using MagickImage picture = new();
        picture.ReadPixels(page.Pixels, new PixelReadSettings((uint)page.Width, (uint)page.Height, StorageType.Char, PixelMapping.BGRA));
        picture.HasAlpha = false;
        picture.Density = new Density(scale * PointsPerInch);
        picture.Quality = to == Formats.Png ? 75 : Quality;
        picture.Write(result, to == Formats.Png ? MagickFormat.Png : MagickFormat.Jpeg);
    }
}
