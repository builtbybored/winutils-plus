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

    /// <summary>Everything that at least one of these files can become. Files with unknown names don't limit the list.</summary>
    public IReadOnlyList<FileFormat> TargetsFor(IEnumerable<SelectedFile> files)
    {
        FileFormat[] known = [.. files.Select(file => Formats.FromName(file.Name)).OfType<FileFormat>().Distinct()];
        IEnumerable<FileFormat> targets = known.Length == 0
            ? converters.SelectMany(converter => converter.Writes)
            : known.SelectMany(TargetsFor);
        return [.. targets.Distinct().OrderBy(Position)];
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

            foreach (Converter converter in converters.Where(converter => converter.Reads.Contains(current)))
            {
                foreach (FileFormat target in converter.Writes)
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
