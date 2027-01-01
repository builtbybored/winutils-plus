namespace WinUtilsPlus.Core.Converting;

/// <summary>One engine that can turn some formats into others. Each one adds roads to the map that <see cref="RouteMap"/> searches.</summary>
public abstract class Converter
{
    public abstract IReadOnlyCollection<FileFormat> Reads { get; }

    public abstract IReadOnlyCollection<FileFormat> Writes { get; }

    /// <summary>Whether this PC has what the engine needs.</summary>
    public virtual bool IsAvailable => true;

    public virtual IReadOnlyCollection<FileFormat> WritesFrom(FileFormat from)
    {
        return Reads.Contains(from) ? Writes : [];
    }

    /// <summary>Whether it may take what another engine made, as the next step of a route.</summary>
    public virtual bool CanFollow(Converter before)
    {
        return true;
    }

    /// <summary>Whether one file can become several, such as a picture of each page.</summary>
    internal virtual bool MakesParts(FileFormat to)
    {
        return false;
    }

    /// <summary>Like <see cref="Convert"/>, but writes every part into the folder.</summary>
    internal virtual IReadOnlyList<ResultPart> ConvertToParts(string source, FileFormat from, FileFormat to, string folder, CancellationToken cancel)
    {
        throw new NotSupportedException();
    }

    /// <summary>Reads the source, which is never changed, and writes the result to the stream.</summary>
    /// <exception cref="JobException">The file can't be converted. The exception says why.</exception>
    internal abstract JobNote Convert(string source, FileFormat from, FileFormat to, Stream result, CancellationToken cancel);
}

/// <summary>One of several files made from one.</summary>
/// <param name="Name">What sets it apart, such as the name of a sheet. Null for pages, which are numbered.</param>
internal sealed record ResultPart(string Path, string? Name = null);
