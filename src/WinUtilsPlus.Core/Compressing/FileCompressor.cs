using WinUtilsPlus.Core.Converting;

namespace WinUtilsPlus.Core.Compressing;

public enum CompressLevel
{
    Best,
    Balanced,
    Smallest,
}

/// <summary>Makes a smaller copy of a file in the same format.</summary>
public static class FileCompressor
{
    // A copy that saves less than this isn't worth having.
    private const double WorthSaving = 0.97;

    /// <summary>Decides from the name alone. The file is never opened.</summary>
    public static bool CanCompress(string name)
    {
        return Formats.FromName(name) is FileFormat format && CanCompress(format);
    }

    /// <param name="name">The name of the new file, without its ending.</param>
    /// <param name="folder">Where to save, or null for beside the original.</param>
    /// <exception cref="JobException">There is no smaller copy. The exception says why.</exception>
    public static JobResult Compress(
        string path, CompressLevel level, string name, CancellationToken cancel, ResultFolder? folder = null)
    {
        cancel.ThrowIfCancellationRequested();
        FileFormat? format = FileConverter.Detect(path);
        if (format is null || !CanCompress(format))
        {
            throw new JobException(JobProblem.CannotCompress);
        }

        long before = new FileInfo(path).Length;
        return ResultFolder.Guard(folder, () =>
        {
            long after = 0;
            string saved = SafeFileWriter.Save(
                folder?.Open() ?? Path.GetDirectoryName(Path.GetFullPath(path))!,
                name,
                format.Extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase)
                    ? Path.GetExtension(path)
                    : format.Extension,
                stream =>
                {
                    if (format == Formats.Pdf)
                    {
                        PdfCompressor.Compress(path, level, stream, cancel);
                    }
                    else
                    {
                        PictureCompressor.Compress(path, format, level, stream, cancel);
                    }

                    after = stream.Length;
                    if (after > before * WorthSaving)
                    {
                        throw new JobException(JobProblem.AlreadySmall);
                    }
                },
                cancel);
            return new JobResult(saved, Size: after);
        });
    }

    private static bool CanCompress(FileFormat format)
    {
        return format == Formats.Pdf || PictureCompressor.CanCompress(format);
    }
}
