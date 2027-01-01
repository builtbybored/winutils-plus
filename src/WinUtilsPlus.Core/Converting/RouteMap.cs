namespace WinUtilsPlus.Core.Converting;

/// <summary>One step of a route.</summary>
public sealed record RouteStep(Converter Converter, FileFormat From, FileFormat To);

/// <summary>Finds a way from one format to another, through other formats when no converter does it directly.</summary>
public sealed class RouteMap(IReadOnlyList<Converter> converters)
{
    // Every extra step costs time and can cost quality.
    private const int MaxSteps = 3;

    /// <returns>The fewest steps that work, or null when there is no way.</returns>
    public IReadOnlyList<RouteStep>? Find(FileFormat from, FileFormat to)
    {
        return Explore(from).GetValueOrDefault(to);
    }

    /// <summary>Everything a file can become, in the order of <see cref="Formats.All"/>.</summary>
    public IReadOnlyList<FileFormat> TargetsFor(FileFormat from)
    {
        Dictionary<FileFormat, IReadOnlyList<RouteStep>> routes = Explore(from);
        return [.. routes.Keys.Where(format => format != from).OrderBy(Position)];
    }

    /// <summary>
    /// What all of these files can become, or what any of them can when they have nothing in common. A file that
    /// already has a format doesn't rule it out for the others. Files with unknown names don't limit the list.
    /// </summary>
    public IReadOnlyList<FileFormat> TargetsFor(IEnumerable<SelectedFile> files)
    {
        FileFormat[] known = KnownIn(files);
        if (known.Length == 0)
        {
            return [.. converters.SelectMany(converter => converter.Writes).Distinct().OrderBy(Position)];
        }

        FileFormat[] any = [.. known.SelectMany(TargetsFor).Distinct().OrderBy(Position)];
        FileFormat[] all = [.. any.Where(target => known.All(format => format == target || Find(format, target) is not null))];
        return all.Length > 0 ? all : any;
    }

    /// <summary>Whether this PC has what it takes to make this from at least one of the files.</summary>
    public bool IsAvailable(IEnumerable<SelectedFile> files, FileFormat target)
    {
        FileFormat[] known = KnownIn(files);
        return known.Length == 0
            ? converters.Any(converter => converter.IsAvailable && converter.Writes.Contains(target))
            : known.Any(format => format != target && Find(format, target)?.All(step => step.Converter.IsAvailable) == true);
    }

    private static FileFormat[] KnownIn(IEnumerable<SelectedFile> files)
    {
        return [.. files.Select(file => Formats.FromName(file.Name)).OfType<FileFormat>().Distinct()];
    }

    private static int Position(FileFormat format)
    {
        int index = Formats.All.ToList().IndexOf(format);
        return index < 0 ? int.MaxValue : index;
    }

    private Dictionary<FileFormat, IReadOnlyList<RouteStep>> Explore(FileFormat from)
    {
        // Formats one step away come first, then two, so the first route found is the shortest.
        Dictionary<FileFormat, IReadOnlyList<RouteStep>> routes = new() { [from] = [] };
        Queue<FileFormat> next = new([from]);
        while (next.TryDequeue(out FileFormat? current))
        {
            if (routes[current].Count == MaxSteps)
            {
                continue;
            }

            Converter? before = routes[current].LastOrDefault()?.Converter;
            foreach (Converter converter in converters.Where(converter => before is null || converter.CanFollow(before)))
            {
                foreach (FileFormat target in converter.WritesFrom(current))
                {
                    if (routes.TryAdd(target, [.. routes[current], new RouteStep(converter, current, target)]))
                    {
                        next.Enqueue(target);
                    }
                }
            }
        }

        return routes;
    }
}
