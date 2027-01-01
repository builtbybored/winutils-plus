namespace WinUtilsPlus.Core.Converting;

/// <summary>Turns a file into another format and saves it as a new file.</summary>
public sealed class FileConverter(RouteMap map)
{
    // SVG has no fixed marker, so look far enough in to pass a long comment or header.
    private const int StartLength = 4096;

    public static FileConverter Default { get; } = new(new RouteMap([new PictureConverter()]));

    public RouteMap Map { get; } = map;

    /// <param name="folder">Where to save, or null for beside the original.</param>
    /// <exception cref="JobException">The file can't be converted. The exception says why.</exception>
    public JobResult Convert(string path, FileFormat target, CancellationToken cancel, ResultFolder? folder = null)
    {
        IReadOnlyList<RouteStep> route = FindRoute(path, target, cancel);
        return ResultFolder.Guard(folder, () =>
        {
            JobNote note = JobNote.None;
            string saved = SafeFileWriter.Save(
                folder?.Open() ?? Path.GetDirectoryName(Path.GetFullPath(path))!,
                Path.GetFileNameWithoutExtension(path),
                target.Extension,
                stream => note = Follow(route, path, stream, cancel),
                cancel);
            return new JobResult(saved, note);
        });
    }

    /// <summary>Converts without saving a file, for tools that work on the result.</summary>
    internal JobNote ConvertTo(string path, FileFormat target, Stream result, CancellationToken cancel)
    {
        return Follow(FindRoute(path, target, cancel), path, result, cancel);
    }

    internal static FileFormat? Detect(string path)
    {
        using FileStream stream = Open(path);
        byte[] start = new byte[StartLength];
        int length = stream.ReadAtLeast(start, StartLength, throwOnEndOfStream: false);
        return Formats.Detect(start.AsSpan(0, length), path);
    }

    private IReadOnlyList<RouteStep> FindRoute(string path, FileFormat target, CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        FileFormat format = Detect(path) ?? throw new JobException(JobProblem.NotSupported);
        if (format == target)
        {
            throw new JobException(JobProblem.AlreadyInFormat);
        }

        return Map.Find(format, target) ?? throw new JobException(JobProblem.NotSupported);
    }

    private static JobNote Follow(IReadOnlyList<RouteStep> route, string path, Stream result, CancellationToken cancel)
    {
        List<string> between = [];
        try
        {
            string source = path;
            JobNote note = JobNote.None;
            foreach (RouteStep step in route.SkipLast(1))
            {
                string middle = Path.Combine(Path.GetTempPath(), $"winutils-plus-{Guid.NewGuid():N}{step.To.Extension}");
                between.Add(middle);
                using (FileStream stream = new(middle, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
                {
                    note = Combine(note, step.Converter.Convert(source, step.From, step.To, stream, cancel));
                }

                source = middle;
            }

            RouteStep last = route[^1];
            return Combine(note, last.Converter.Convert(source, last.From, last.To, result, cancel));
        }
        finally
        {
            between.ForEach(File.Delete);
        }
    }
    internal static FileStream Open(string path)
    {
        try
        {
            return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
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

    private static JobNote Combine(JobNote first, JobNote second)
    {
        return first == JobNote.None ? second : first;
    }
}
