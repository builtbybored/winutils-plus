using ImageMagick;
using WinUtilsPlus.Core.Converting;

namespace WinUtilsPlus.Core.Compressing;

/// <summary>Makes pictures smaller without changing their format or how many pixels they have.</summary>
internal static class PictureCompressor
{
    private const int StartLength = 4096;

    // For PNG, this number sets how hard to compress. It never lowers the quality.
    private const uint PngEffort = 90;

    public static bool CanCompress(FileFormat format)
    {
        return format == Formats.Jpg || format == Formats.Png || format == Formats.WebP
            || format == Formats.Avif || format == Formats.Jxl || format == Formats.Gif;
    }

    public static void Compress(string path, FileFormat format, CompressLevel level, Stream result, CancellationToken cancel)
    {
        bool canMix = format == Formats.Png && level == CompressLevel.Balanced;
        Compress(path, format, level, canMix, result, cancel);
        if (canMix && result.Length >= new FileInfo(path).Length)
        {
            // Mixed dots make drawings and screenshots larger. Those look right in plain colors.
            result.SetLength(0);
            Compress(path, format, level, mixColors: false, result, cancel);
        }
    }

    public static void CompressTo(string path, FileFormat format, long largest, Stream result, CancellationToken cancel)
    {
        try
        {
            using FileStream file = FileConverter.Open(path);
            RefuseMovingPng(file, format);
            using MagickImageCollection pictures = [];
            pictures.Read(file, new MagickReadSettings { Format = FormatOf(format) });
            if (pictures.Count > 1)
            {
                pictures.Coalesce();
            }

            SizeSearch.Write(largest, (strength, stream) => Write(pictures, format, strength, stream, cancel), result, cancel);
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

    private static void Write(
        MagickImageCollection pictures, FileFormat format, Strength strength, Stream stream, CancellationToken cancel)
    {
        using MagickImageCollection copies = [];
        foreach (IMagickImage<byte> picture in pictures)
        {
            cancel.ThrowIfCancellationRequested();
            IMagickImage<byte> copy = picture.Clone();
            copies.Add(copy);
            if (strength.Scale < 1)
            {
                copy.Resize(
                    (uint)Math.Max(1, Math.Round(picture.Width * strength.Scale)),
                    (uint)Math.Max(1, Math.Round(picture.Height * strength.Scale)));
            }

            if (format == Formats.Png || format == Formats.Gif)
            {
                // The first step keeps every color.
                if (strength.Step > 0)
                {
                    copy.Quantize(new QuantizeSettings { Colors = strength.Colors, ColorSpace = ColorSpace.sRGB, DitherMethod = DitherMethod.No });
                }

                copy.Quality = PngEffort;
            }
            else
            {
                // AVIF looks as good as the others at a lower number.
                uint quality = format == Formats.Avif ? strength.Quality * 3 / 4 : strength.Quality;
                copy.Quality = format == Formats.Jpg ? Math.Min(quality, picture.Quality) : quality;
                if (format == Formats.Jpg && strength.Step > 2)
                {
                    copy.Settings.SetDefine(MagickFormat.Jpeg, "sampling-factor", "4:2:0");
                }
            }
        }

        if (copies.Count == 1)
        {
            copies[0].Write(stream, format == Formats.Jpg ? MagickFormat.Pjpeg : FormatOf(format));
            return;
        }

        if (format == Formats.Gif)
        {
            copies.OptimizePlus();
            copies.OptimizeTransparency();
        }

        copies.Write(stream, FormatOf(format));
    }

    private static void Compress(
        string path, FileFormat format, CompressLevel level, bool mixColors, Stream result, CancellationToken cancel)
    {
        try
        {
            using FileStream file = FileConverter.Open(path);
            RefuseMovingPng(file, format);
            using MagickImageCollection pictures = [];
            MagickReadSettings settings = new() { Format = FormatOf(format) };
            pictures.Read(file, settings);
            cancel.ThrowIfCancellationRequested();
            if (format == Formats.Gif)
            {
                // This swaps the pictures for copies. A copy must never have a progress handler, because the
                // library keeps calling it after the first picture is gone, and that crashes the app.
                ShrinkGif(pictures, level);
            }
            else
            {
                foreach (IMagickImage<byte> picture in pictures)
                {
                    picture.Progress += (_, args) => args.Cancel = cancel.IsCancellationRequested;
                    Shrink(picture, format, level, mixColors);
                }
            }

            cancel.ThrowIfCancellationRequested();
            if (pictures.Count == 1)
            {
                pictures[0].Write(result, format == Formats.Jpg ? MagickFormat.Pjpeg : FormatOf(format));
            }
            else
            {
                pictures.Write(result, FormatOf(format));
            }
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

    private static MagickFormat FormatOf(FileFormat format)
    {
        return format == Formats.Jpg ? MagickFormat.Jpeg
            : format == Formats.Png ? MagickFormat.Png
            : format == Formats.WebP ? MagickFormat.WebP
            : format == Formats.Avif ? MagickFormat.Avif
            : format == Formats.Jxl ? MagickFormat.Jxl
            : MagickFormat.Gif;
    }

    /// <summary>The library sees only the first picture of an animated PNG, so the copy would stand still.</summary>
    private static void RefuseMovingPng(FileStream file, FileFormat format)
    {
        byte[] start = new byte[StartLength];
        int length = file.ReadAtLeast(start, StartLength, throwOnEndOfStream: false);
        file.Position = 0;
        if (format == Formats.Png && start.AsSpan(0, length).IndexOf("acTL"u8) >= 0)
        {
            throw new JobException(JobProblem.CannotCompress);
        }
    }

    private static void Shrink(IMagickImage<byte> picture, FileFormat format, CompressLevel level, bool mixColors)
    {
        if (format == Formats.Png)
        {
            if (level != CompressLevel.Best)
            {
                // Fewer colors. Mixing them in tiny dots keeps photos looking the same.
                picture.Quantize(new QuantizeSettings
                {
                    Colors = level == CompressLevel.Balanced ? 256u : 128u,
                    ColorSpace = ColorSpace.sRGB,
                    DitherMethod = mixColors ? DitherMethod.FloydSteinberg : DitherMethod.No,
                });
            }

            picture.Quality = level == CompressLevel.Best ? 95u : PngEffort;
            return;
        }

        uint quality = (format == Formats.Avif, level) switch
        {
            (true, CompressLevel.Best) => 70,
            (true, CompressLevel.Balanced) => 55,
            (true, _) => 40,
            (_, CompressLevel.Best) => 88,
            (_, CompressLevel.Balanced) => 75,
            _ => 55,
        };
        if (format == Formats.Jpg)
        {
            // Saving at a higher quality than the original only makes it larger.
            quality = Math.Min(quality, picture.Quality);
            if (level != CompressLevel.Best)
            {
                picture.Settings.SetDefine(MagickFormat.Jpeg, "sampling-factor", "4:2:0");
            }
        }

        picture.Quality = quality;
    }

    private static void ShrinkGif(MagickImageCollection pictures, CompressLevel level)
    {
        if (pictures.Count > 1)
        {
            pictures.Coalesce();
        }

        if (level != CompressLevel.Best)
        {
            uint colors = level == CompressLevel.Balanced ? 128u : 64u;
            foreach (IMagickImage<byte> picture in pictures)
            {
                picture.Quantize(new QuantizeSettings { Colors = colors, DitherMethod = DitherMethod.No });
            }
        }

        if (pictures.Count > 1)
        {
            pictures.OptimizePlus();
            pictures.OptimizeTransparency();
        }
    }
}
