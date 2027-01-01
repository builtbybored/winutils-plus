using ImageMagick;

namespace WinUtilsPlus.Core.Converting;

/// <summary>Converts pictures. HEIC, SVG and camera RAW files can be read but not made.</summary>
public sealed class PictureConverter : Converter
{
    private const uint Quality = 92;
    private const double LongSideOfA4InInches = 11.69;
    private const double SvgDensity = 96;
    private const double SvgLongSide = 2048;

    private static readonly uint[] IconSizes = [256, 64, 48, 32, 16];

    private static readonly Dictionary<FileFormat, MagickFormat> Written = new()
    {
        [Formats.Jpg] = MagickFormat.Jpeg,
        [Formats.Png] = MagickFormat.Png,
        [Formats.WebP] = MagickFormat.WebP,
        [Formats.Avif] = MagickFormat.Avif,
        [Formats.Gif] = MagickFormat.Gif,
        [Formats.Bmp] = MagickFormat.Bmp,
        [Formats.Ico] = MagickFormat.Ico,
        [Formats.Jxl] = MagickFormat.Jxl,
        [Formats.Jp2] = MagickFormat.Jp2,
        [Formats.Pcx] = MagickFormat.Pcx,
        [Formats.Ppm] = MagickFormat.Ppm,
        [Formats.Pdf] = MagickFormat.Pdf,
        [Formats.Tiff] = MagickFormat.Tiff,
        [Formats.Psd] = MagickFormat.Psd,
        [Formats.Tga] = MagickFormat.Tga,
        [Formats.Dds] = MagickFormat.Dds,
        [Formats.Qoi] = MagickFormat.Qoi,
        [Formats.Exr] = MagickFormat.Exr,
        [Formats.Hdr] = MagickFormat.Hdr,
        [Formats.Dpx] = MagickFormat.Dpx,
    };

    // These can carry a color profile. The others get standard colors instead.
    private static readonly FileFormat[] WithProfile =
        [Formats.Jpg, Formats.Png, Formats.WebP, Formats.Avif, Formats.Jxl, Formats.Jp2, Formats.Tiff, Formats.Psd];

    // These can't be see-through, or many apps get it wrong.
    private static readonly FileFormat[] Solid =
        [Formats.Jpg, Formats.Pdf, Formats.Bmp, Formats.Pcx, Formats.Ppm, Formats.Hdr, Formats.Dpx];

    private static readonly FileFormat[] Animated = [Formats.Gif, Formats.WebP];

    public override IReadOnlyCollection<FileFormat> Reads { get; } =
        [.. Written.Keys.Where(format => format != Formats.Pdf), Formats.Heic, Formats.Svg, Formats.Raw];

    public override IReadOnlyCollection<FileFormat> Writes => Written.Keys;

    public override bool CanFollow(Converter before)
    {
        // Every picture format is one step away, so a longer way only loses quality.
        return false;
    }

    internal override JobNote Convert(string source, FileFormat from, FileFormat to, Stream result, CancellationToken cancel)
    {
        EventHandler<ProgressEventArgs> stop = (_, args) => args.Cancel = cancel.IsCancellationRequested;
        try
        {
            using MagickImageCollection pictures = Read(source, from, stop);
            JobNote note = KeepWhatFits(pictures, from, to);
            foreach (IMagickImage<byte> picture in pictures)
            {
                cancel.ThrowIfCancellationRequested();
                picture.Progress += stop;
                Prepare(picture, to);
                picture.Progress -= stop;
            }

            if (to == Formats.Ico)
            {
                MakeIcon(pictures);
            }

            foreach (IMagickImage<byte> picture in pictures)
            {
                picture.Progress += stop;
            }

            cancel.ThrowIfCancellationRequested();
            if (pictures.Count == 1)
            {
                pictures[0].Write(result, Written[to]);
            }
            else
            {
                pictures.Write(result, Written[to]);
            }

            return note;
        }
        catch (MagickException) when (cancel.IsCancellationRequested)
        {
            throw new OperationCanceledException(cancel);
        }
        catch (MagickException error)
        {
            throw new JobException(JobProblem.Damaged, error);
        }
    }

    private static MagickImageCollection Read(string source, FileFormat from, EventHandler<ProgressEventArgs> stop)
    {
        using FileStream file = FileConverter.Open(source);
        using Stream stream = from == Formats.Svg ? SafeSvg.Read(file) : file;

        // Naming the format stops the library from treating a file as one of the many others it knows.
        MagickReadSettings settings = new() { Format = ReadFormatOf(from, source) };
        if (from == Formats.Svg)
        {
            settings.BackgroundColor = MagickColors.Transparent;
            settings.Density = new Density(SvgDensityFor(stream, settings));
            stream.Position = 0;
        }

        MagickImageCollection pictures = [];
        try
        {
            if (Animated.Contains(from) || from == Formats.Tiff || from == Formats.Ico)
            {
                pictures.Read(stream, settings);
            }
            else
            {
                MagickImage picture = new();
                pictures.Add(picture);
                picture.Progress += stop;
                picture.Read(stream, settings);

                // A copy of a picture keeps calling this after the picture is gone, and that crashes the app.
                picture.Progress -= stop;
            }

            return pictures;
        }
        catch
        {
            pictures.Dispose();
            throw;
        }
    }

    private static MagickFormat ReadFormatOf(FileFormat from, string source)
    {
        if (from == Formats.Raw)
        {
            return Enum.Parse<MagickFormat>(Path.GetExtension(source)[1..], ignoreCase: true);
        }

        return from == Formats.Heic ? MagickFormat.Heic : from == Formats.Svg ? MagickFormat.Svg : Written[from];
    }

    /// <summary>A drawing has no fixed size and is often tiny, so draw it large enough to look sharp.</summary>
    private static double SvgDensityFor(Stream stream, MagickReadSettings settings)
    {
        using MagickImage small = new(stream, settings);
        double longSide = Math.Max(small.Width, small.Height);
        return SvgDensity * Math.Max(1, SvgLongSide / longSide);
    }

    private static JobNote KeepWhatFits(MagickImageCollection pictures, FileFormat from, FileFormat to)
    {
        if (pictures.Count == 1)
        {
            return JobNote.None;
        }

        if (from == Formats.Ico)
        {
            // An icon holds one picture in several sizes.
            KeepOnly(pictures, pictures.MaxBy(picture => picture.Width)!);
            return JobNote.None;
        }

        if (Animated.Contains(from))
        {
            // Frames can hold only what changed, so complete each one.
            pictures.Coalesce();
            if (Animated.Contains(to))
            {
                return JobNote.None;
            }

            KeepOnly(pictures, pictures[0]);
            return JobNote.FirstFrame;
        }

        if (to == Formats.Pdf)
        {
            return JobNote.None;
        }

        KeepOnly(pictures, pictures[0]);
        return JobNote.FirstPage;
    }

    private static void KeepOnly(MagickImageCollection pictures, IMagickImage<byte> kept)
    {
        foreach (IMagickImage<byte> picture in pictures.Where(picture => picture != kept).ToArray())
        {
            pictures.Remove(picture);
            picture.Dispose();
        }
    }

    private static void Prepare(IMagickImage<byte> picture, FileFormat to)
    {
        picture.AutoOrient();
        if (picture.ColorSpace == ColorSpace.CMYK || !WithProfile.Contains(to))
        {
            ToStandardColors(picture);
        }

        if (picture.HasAlpha && Solid.Contains(to))
        {
            picture.ColorAlpha(MagickColors.White);
        }

        // For PNG, this number sets how hard to compress. It never lowers the quality.
        picture.Quality = to == Formats.Png ? 75 : to == Formats.Avif ? 80 : Quality;
        if (to == Formats.Pdf)
        {
            picture.Settings.Compression = CompressionMethod.JPEG;
            picture.Density = new Density(Math.Max(picture.Width, picture.Height) / LongSideOfA4InInches);
        }
        else if (to == Formats.Tiff)
        {
            picture.Settings.Compression = CompressionMethod.LZW;
        }
    }

    private static void ToStandardColors(IMagickImage<byte> picture)
    {
        if (picture.GetColorProfile() is not null)
        {
            picture.TransformColorSpace(ColorProfiles.SRGB);
        }
        else if (picture.ColorSpace != ColorSpace.Gray)
        {
            picture.ColorSpace = ColorSpace.sRGB;
        }
    }

    /// <summary>Windows picks the best size from the ones inside the icon.</summary>
    private static void MakeIcon(MagickImageCollection pictures)
    {
        IMagickImage<byte> picture = pictures[0];
        foreach (uint size in IconSizes)
        {
            IMagickImage<byte> icon = picture.Clone();
            icon.Resize(size, size);
            icon.Extent(size, size, Gravity.Center, MagickColors.Transparent);
            pictures.Add(icon);
        }

        pictures.Remove(picture);
        picture.Dispose();
    }
}
