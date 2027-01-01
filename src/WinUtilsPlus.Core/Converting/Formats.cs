namespace WinUtilsPlus.Core.Converting;

/// <summary>Every format the app knows, in the order people see them.</summary>
public static class Formats
{
    public static readonly FileFormat Jpg = new("Jpg", "JPG", FormatGroup.Pictures, ".jpg", ".jpeg", ".jfif");
    public static readonly FileFormat Png = new("Png", "PNG", FormatGroup.Pictures, ".png");
    public static readonly FileFormat WebP = new("WebP", "WebP", FormatGroup.Pictures, ".webp");
    public static readonly FileFormat Avif = new("Avif", "AVIF", FormatGroup.Pictures, ".avif");
    public static readonly FileFormat Gif = new("Gif", "GIF", FormatGroup.Pictures, ".gif");
    public static readonly FileFormat Bmp = new("Bmp", "BMP", FormatGroup.Pictures, ".bmp", ".dib");
    public static readonly FileFormat Ico = new("Ico", "ICO", FormatGroup.Pictures, ".ico");
    public static readonly FileFormat Jxl = new("Jxl", "JXL", FormatGroup.Pictures, ".jxl");
    public static readonly FileFormat Jp2 = new("Jp2", "JP2", FormatGroup.Pictures, ".jp2");
    public static readonly FileFormat Pcx = new("Pcx", "PCX", FormatGroup.Pictures, ".pcx");
    public static readonly FileFormat Ppm = new("Ppm", "PPM", FormatGroup.Pictures, ".ppm");
    public static readonly FileFormat Pdf = new("Pdf", "PDF", FormatGroup.Documents, ".pdf");
    public static readonly FileFormat Docx = new("Docx", "Word", FormatGroup.Documents, ".docx", ".docm");
    public static readonly FileFormat Doc = new("Doc", "DOC", FormatGroup.Documents, ".doc");
    public static readonly FileFormat Odt = new("Odt", "ODT", FormatGroup.Documents, ".odt");
    public static readonly FileFormat Rtf = new("Rtf", "RTF", FormatGroup.Documents, ".rtf");
    public static readonly FileFormat Txt = new("Txt", "TXT", FormatGroup.Documents, ".txt");
    public static readonly FileFormat Html = new("Html", "HTML", FormatGroup.Documents, ".html", ".htm");
    public static readonly FileFormat Pptx = new("Pptx", "PowerPoint", FormatGroup.Documents, ".pptx", ".pptm", ".ppsx");
    public static readonly FileFormat Ppt = new("Ppt", "PPT", FormatGroup.Documents, ".ppt");
    public static readonly FileFormat Odp = new("Odp", "ODP", FormatGroup.Documents, ".odp");
    public static readonly FileFormat Xlsx = new("Xlsx", "Excel", FormatGroup.Documents, ".xlsx", ".xlsm");
    public static readonly FileFormat Xls = new("Xls", "XLS", FormatGroup.Documents, ".xls");
    public static readonly FileFormat Ods = new("Ods", "ODS", FormatGroup.Documents, ".ods");
    public static readonly FileFormat Csv = new("Csv", "CSV", FormatGroup.Documents, ".csv");
    public static readonly FileFormat Tiff = new("Tiff", "TIFF", FormatGroup.Editing, ".tiff", ".tif");
    public static readonly FileFormat Psd = new("Psd", "PSD", FormatGroup.Editing, ".psd");
    public static readonly FileFormat Tga = new("Tga", "TGA", FormatGroup.Games, ".tga");
    public static readonly FileFormat Dds = new("Dds", "DDS", FormatGroup.Games, ".dds");
    public static readonly FileFormat Qoi = new("Qoi", "QOI", FormatGroup.Games, ".qoi");
    public static readonly FileFormat Exr = new("Exr", "EXR", FormatGroup.Games, ".exr");
    public static readonly FileFormat Hdr = new("Hdr", "HDR", FormatGroup.Games, ".hdr");
    public static readonly FileFormat Dpx = new("Dpx", "DPX", FormatGroup.Games, ".dpx");

    // These can be opened but not made.
    public static readonly FileFormat Heic = new("Heic", "HEIC", FormatGroup.Pictures, ".heic", ".heif");
    public static readonly FileFormat Svg = new("Svg", "SVG", FormatGroup.Pictures, ".svg");
    public static readonly FileFormat Raw = new(
        "Raw", "RAW", FormatGroup.Pictures, ".dng", ".cr2", ".cr3", ".nef", ".arw", ".raf", ".orf", ".rw2");

    public static IReadOnlyList<FileFormat> All { get; } =
    [
        Jpg, Png, WebP, Avif, Gif, Bmp, Ico, Jxl, Jp2, Pcx, Ppm,
        Pdf, Docx, Doc, Odt, Rtf, Txt, Html, Pptx, Ppt, Odp, Xlsx, Xls, Ods, Csv,
        Tiff, Psd, Tga, Dds, Qoi, Exr, Hdr, Dpx, Heic, Svg, Raw,
    ];

    private static readonly FileFormat[] Texts = [Txt, Html, Csv];
    private static readonly FileFormat[] Zipped = [Docx, Odt, Pptx, Odp, Xlsx, Ods];
    private static readonly FileFormat[] OldOffice = [Doc, Ppt, Xls];

    /// <summary>The ones people most often want from a file, best first. Some may not be possible.</summary>
    public static IReadOnlyList<FileFormat> EverydayFor(FileFormat? from)
    {
        return from == Pdf ? [Docx, Jpg, Png, Txt]
            : from == Docx || from == Doc || from == Odt || from == Rtf || from == Txt || from == Html ? [Pdf, Docx, Txt, Odt, Html]
            : from == Pptx || from == Ppt || from == Odp ? [Pdf, Jpg, Png, Pptx, Odp]
            : from == Xlsx || from == Xls || from == Ods || from == Csv ? [Pdf, Xlsx, Csv, Ods]
            : [Jpg, Png, WebP, Pdf];
    }

    /// <summary>The ones in the right-click menu, best first. Some may not be possible.</summary>
    public static IReadOnlyList<FileFormat> MenuFor(FileFormat from)
    {
        IReadOnlyList<FileFormat> everyday = EverydayFor(from);
        FileFormat[] more = from.Group != FormatGroup.Documents ? [Gif, Bmp, Tiff, Avif, Ico]
            : everyday.Contains(Html) ? [Rtf]
            : [];
        return [.. everyday.Concat(more).Where(format => format != from)];
    }

    /// <summary>Guesses from the name alone, without opening the file. Null when the name says nothing.</summary>
    public static FileFormat? FromName(string name)
    {
        string extension = Path.GetExtension(name);
        return All.FirstOrDefault(format => format.Extensions.Contains(extension, StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>Looks at the first bytes, because a name can be wrong. The name only settles what the bytes leave open.</summary>
    /// <returns>Null when the file is none of the known formats.</returns>
    internal static FileFormat? Detect(ReadOnlySpan<byte> start, string name)
    {
        FileFormat? named = FromName(name);
        if (named is not null && Texts.Contains(named) && IsText(start))
        {
            // Words can begin with the same letters as the marker of a picture.
            return named;
        }

        return start switch
        {
            [(byte)'P', (byte)'K', 3, 4, ..] => named is not null && Zipped.Contains(named) ? named : null,

            // New files with a password look like old ones. Office says more about them.
            [0xD0, 0xCF, 0x11, 0xE0, ..] => named is not null && (OldOffice.Contains(named) || Zipped.Contains(named)) ? named : null,
            [(byte)'{', (byte)'\\', (byte)'r', (byte)'t', (byte)'f', ..] when named == Rtf || named == Doc => Rtf,
            [0xFF, 0xD8, 0xFF, ..] => Jpg,
            [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A, ..] => Png,
            [(byte)'R', (byte)'I', (byte)'F', (byte)'F', _, _, _, _, (byte)'W', (byte)'E', (byte)'B', (byte)'P', ..] => WebP,
            [(byte)'G', (byte)'I', (byte)'F', (byte)'8', ..] => Gif,
            [(byte)'B', (byte)'M', ..] when start.Length > 26 => Bmp,
            [0, 0, 1, 0, ..] when named == Ico => Ico,
            [0xFF, 0x0A, ..] or [0, 0, 0, 0x0C, (byte)'J', (byte)'X', (byte)'L', ..] => Jxl,
            [0, 0, 0, 0x0C, (byte)'j', (byte)'P', ..] => Jp2,
            [0x0A, <= 5, 1, ..] when named == Pcx => Pcx,
            [(byte)'P', (byte)'3' or (byte)'6', ..] when named == Ppm => Ppm,
            [(byte)'%', (byte)'P', (byte)'D', (byte)'F', ..] => Pdf,
            [(byte)'8', (byte)'B', (byte)'P', (byte)'S', 0, 1, ..] => Psd,
            [(byte)'D', (byte)'D', (byte)'S', (byte)' ', ..] => Dds,
            [(byte)'q', (byte)'o', (byte)'i', (byte)'f', ..] => Qoi,
            [0x76, 0x2F, 0x31, 0x01, ..] => Exr,
            [(byte)'#', (byte)'?', ..] when named == Hdr => Hdr,
            [(byte)'S', (byte)'D', (byte)'P', (byte)'X', ..] or [(byte)'X', (byte)'P', (byte)'D', (byte)'S', ..] => Dpx,

            // Most cameras build their own format on TIFF, so only the name tells them apart.
            [(byte)'I', (byte)'I', 0x2A, 0, ..] or [(byte)'M', (byte)'M', 0, 0x2A, ..] => named == Raw ? Raw : Tiff,
            [(byte)'I', (byte)'I', (byte)'R' or (byte)'U', ..] or [(byte)'M', (byte)'M', (byte)'O', (byte)'R', ..] when named == Raw => Raw,
            [(byte)'F', (byte)'U', (byte)'J', (byte)'I', (byte)'F', (byte)'I', (byte)'L', (byte)'M', ..] when named == Raw => Raw,
            [_, _, _, _, (byte)'f', (byte)'t', (byte)'y', (byte)'p', _, _, _, _, ..] => FromBrand(start.Slice(8, 4), named),

            // TGA has no marker at all.
            _ when named == Tga && start.Length > 18 => Tga,
            _ when named == Svg && start.IndexOf("<svg"u8) >= 0 => Svg,
            _ => null,
        };
    }

    private static bool IsText(ReadOnlySpan<byte> start)
    {
        // Some Windows apps write two bytes for each letter, and say so at the start.
        return start is [0xFF, 0xFE, ..] or [0xFE, 0xFF, ..] || !start.Contains((byte)0);
    }

    private static FileFormat? FromBrand(ReadOnlySpan<byte> brand, FileFormat? named)
    {
        if (brand.StartsWith("avi"u8))
        {
            return Avif;
        }

        if (brand.StartsWith("crx"u8))
        {
            return Raw;
        }

        return brand.StartsWith("hei"u8) || brand.SequenceEqual("hevc"u8) ? Heic
            : brand.SequenceEqual("mif1"u8) ? (named == Avif ? Avif : Heic)
            : null;
    }
}
