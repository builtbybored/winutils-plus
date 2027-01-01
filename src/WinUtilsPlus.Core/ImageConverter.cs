using ImageMagick;

namespace WinUtilsPlus.Core;

public enum ImageTarget
{
    Jpg,
    Png,
    WebP,
    Pdf,
}

/// <summary>Turns a JPG, PNG, WebP or HEIC photo into another format and saves it as a new file.</summary>
public static class ImageConverter
{
    private const uint Quality = 92;
    private const int HeaderLength = 32;
    private const int DiskFull = unchecked((int)0x80070070);
    private const double LongSideOfA4InInches = 11.69;

    /// <param name="folder">Where to save, or null for beside the original.</param>
    /// <returns>The full path of the new file.</returns>
    /// <exception cref="JobException">The file can't be converted. The exception says why.</exception>
    public static string Convert(string path, ImageTarget target, CancellationToken cancel, ResultFolder? folder = null)
    {
        cancel.ThrowIfCancellationRequested();
        try
        {
            using MagickImage image = Read(path, target, cancel);
            Prepare(image, target);
            cancel.ThrowIfCancellationRequested();
            return Save(image, path, target, folder, cancel);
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

    /// <summary>
    /// Looks at the first bytes, because a file name can be wrong. Naming the format also stops the
    /// image library from treating a file as one of the many other formats it knows.
    /// </summary>
    internal static MagickFormat DetectFormat(ReadOnlySpan<byte> header)
    {
        if (header.StartsWith<byte>([0xFF, 0xD8, 0xFF]))
        {
            return MagickFormat.Jpeg;
        }

        if (header.StartsWith<byte>([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]))
        {
            return MagickFormat.Png;
        }

        if (header.Length >= 12 && header.StartsWith("RIFF"u8) && header[8..].StartsWith("WEBP"u8))
        {
            const int animated = 0x02;
            return header.Length > 20 && header[12..].StartsWith("VP8X"u8) && (header[20] & animated) != 0
                ? throw new JobException(JobProblem.Animated)
                : MagickFormat.WebP;
        }

        if (header.Length >= 12 && header[4..].StartsWith("ftyp"u8))
        {
            ReadOnlySpan<byte> brand = header.Slice(8, 4);
            if (brand.StartsWith("hei"u8) || brand.SequenceEqual("hevc"u8) || brand.SequenceEqual("mif1"u8))
            {
                return MagickFormat.Heic;
            }
        }

        throw new JobException(JobProblem.NotSupported);
    }

    private static MagickImage Read(string path, ImageTarget target, CancellationToken cancel)
    {
        using FileStream stream = Open(path);
        byte[] header = new byte[HeaderLength];
        int length = stream.ReadAtLeast(header, HeaderLength, throwOnEndOfStream: false);
        MagickFormat format = DetectFormat(header.AsSpan(0, length));
        if (format == FormatOf(target))
        {
            throw new JobException(JobProblem.AlreadyInFormat);
        }

        stream.Position = 0;
        MagickImage image = new();
        image.Progress += (_, args) => args.Cancel = cancel.IsCancellationRequested;
        try
        {
            image.Read(stream, new MagickReadSettings { Format = format });
            return image;
        }
        catch
        {
            image.Dispose();
            throw;
        }
    }

    private static FileStream Open(string path)
    {
        try
        {
            return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            throw new JobException(JobProblem.Missing, error);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // A folder ends up here too.
            throw new JobException(Directory.Exists(path) ? JobProblem.NotSupported : JobProblem.CannotOpen, error);
        }
    }

    private static void Prepare(MagickImage image, ImageTarget target)
    {
        image.AutoOrient();
        if (image.ColorSpace == ColorSpace.CMYK || target == ImageTarget.Pdf)
        {
            ToStandardColors(image);
        }

        if (image.HasAlpha && target is ImageTarget.Jpg or ImageTarget.Pdf)
        {
            image.ColorAlpha(MagickColors.White);
        }

        image.Quality = Quality;
        if (target == ImageTarget.Png)
        {
            // For PNG, this number sets how hard to compress. It never lowers the quality.
            image.Quality = 75;
        }
        else if (target == ImageTarget.Pdf)
        {
            image.Settings.Compression = CompressionMethod.JPEG;
            image.Density = new Density(Math.Max(image.Width, image.Height) / LongSideOfA4InInches);
        }
    }

    private static void ToStandardColors(MagickImage image)
    {
        if (image.GetColorProfile() is not null)
        {
            image.TransformColorSpace(ColorProfiles.SRGB);
        }
        else if (image.ColorSpace == ColorSpace.CMYK)
        {
            image.ColorSpace = ColorSpace.sRGB;
        }
    }

    private static string Save(
        MagickImage image, string path, ImageTarget target, ResultFolder? folder, CancellationToken cancel)
    {
        string name = Path.GetFileNameWithoutExtension(path);
        try
        {
            string destination = folder?.Open() ?? Path.GetDirectoryName(Path.GetFullPath(path))!;
            return SafeFileWriter.Save(destination, name, ExtensionOf(target), stream => image.Write(stream, FormatOf(target)), cancel);
        }
        catch (IOException error) when (error.HResult == DiskFull)
        {
            throw new JobException(JobProblem.DiskFull, error);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            throw new JobException(JobProblem.CannotSave, error);
        }
        finally
        {
            folder?.RemoveIfEmpty();
        }
    }

    private static MagickFormat FormatOf(ImageTarget target)
    {
        return target switch
        {
            ImageTarget.Jpg => MagickFormat.Jpeg,
            ImageTarget.Png => MagickFormat.Png,
            ImageTarget.WebP => MagickFormat.WebP,
            ImageTarget.Pdf => MagickFormat.Pdf,
            _ => throw new ArgumentOutOfRangeException(nameof(target)),
        };
    }

    private static string ExtensionOf(ImageTarget target)
    {
        return "." + target.ToString().ToLowerInvariant();
    }
}
