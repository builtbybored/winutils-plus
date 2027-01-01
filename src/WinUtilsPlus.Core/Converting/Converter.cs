namespace WinUtilsPlus.Core.Converting;

/// <summary>One engine that can turn some formats into others. Each one adds roads to the map that <see cref="RouteMap"/> searches.</summary>
public abstract class Converter
{
    public abstract IReadOnlyCollection<FileFormat> Reads { get; }

    public abstract IReadOnlyCollection<FileFormat> Writes { get; }

    /// <summary>Reads the source, which is never changed, and writes the result to the stream.</summary>
    /// <exception cref="JobException">The file can't be converted. The exception says why.</exception>
    internal abstract JobNote Convert(string source, FileFormat from, FileFormat to, Stream result, CancellationToken cancel);
}
