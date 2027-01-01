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
        Jpg, Png, WebP, Avif, Gif, Bmp, Ico, Jxl, Jp2, Pcx, Ppm, Pdf, Tiff, Psd, Tga, Dds, Qoi, Exr, Hdr, Dpx, Heic, Svg, Raw,
    ];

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
        return start switch
        {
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
