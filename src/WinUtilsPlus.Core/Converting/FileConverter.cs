using WinUtilsPlus.Core.Converting.Office;

namespace WinUtilsPlus.Core.Converting;

/// <summary>Turns a file into another format and saves it as a new file.</summary>
public sealed class FileConverter(RouteMap map)
{
    // SVG has no fixed marker, so look far enough in to pass a long comment or header.
    private const int StartLength = 4096;

    public static FileConverter Default { get; } = new(new RouteMap(
        [new PictureConverter(), new PdfConverter(), new WordConverter(), new PowerPointConverter(), new ExcelConverter()]));

    public RouteMap Map { get; } = map;

    /// <param name="folder">Where to save, or null for beside the original.</param>
    /// <param name="parts">How to save when one file becomes several.</param>
    /// <exception cref="JobException">The file can't be converted. The exception says why.</exception>
    public JobResult Convert(string path, FileFormat target, CancellationToken cancel, ResultFolder? folder = null, PartNames? parts = null)
    {
        IReadOnlyList<RouteStep> route = FindRoute(path, target, cancel);
        if (route[^1].Converter.MakesParts(target))
        {
            return ConvertToParts(route, path, cancel, folder, parts ?? new PartNames());
        }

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

    private static JobResult ConvertToParts(
        IReadOnlyList<RouteStep> route, string path, CancellationToken cancel, ResultFolder? folder, PartNames names)
    {
        JobResult? result = null;
        WorkFolder.Use(work =>
        {
            RouteStep last = route[^1];
            string source = path;
            if (route.Count > 1)
            {
                source = Path.Combine(work, $"between{last.From.Extension}");
                using FileStream stream = new(source, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
                _ = Follow([.. route.SkipLast(1)], path, stream, cancel);
            }

            IReadOnlyList<ResultPart> parts = last.Converter.ConvertToParts(source, last.From, last.To, work, cancel);
            string beside = folder?.Parent ?? Path.GetDirectoryName(Path.GetFullPath(path))!;
            ResultFolder place = parts.Count > 1 && names.Folder is not null && folder?.IsNew != true
                ? new ResultFolder(beside, names.Folder)
                : folder ?? new ResultFolder(beside);
            result = ResultFolder.Guard(place, () => SaveAll(parts, path, last.To, place, names, cancel));
        });
        return result!;
    }

    private static JobResult SaveAll(
        IReadOnlyList<ResultPart> parts, string path, FileFormat target, ResultFolder place, PartNames names, CancellationToken cancel)
    {
        List<string> saved = [];
        try
        {
            string name = Path.GetFileNameWithoutExtension(path);
            for (int i = 0; i < parts.Count; i++)
            {
                string part = string.Concat((parts[i].Name ?? $"{names.Page} {i + 1}").Split(Path.GetInvalidFileNameChars()));
                saved.Add(SafeFileWriter.Save(
                    place.Open(),
                    parts.Count == 1 ? name : $"{name} {part}",
                    target.Extension,
                    stream =>
                    {
                        using FileStream made = File.OpenRead(parts[i].Path);
                        made.CopyTo(stream);
                    },
                    cancel));
            }

            return new JobResult(saved[0], Files: saved.Count);
        }
        catch
        {
            // Half of the pages would look like all of them.
            saved.ForEach(File.Delete);
            throw;
        }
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

/// <summary>What to call the files when one becomes several.</summary>
/// <param name="Folder">The new folder they share, or null to save them beside the original.</param>
/// <param name="Page">The word before a page number.</param>
public sealed record PartNames(string? Folder = null, string Page = "page");
