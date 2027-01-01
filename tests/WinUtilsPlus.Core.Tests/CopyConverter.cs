using WinUtilsPlus.Core.Converting;

namespace WinUtilsPlus.Core.Tests;

/// <summary>A stand-in engine with one road on the map. It copies the file as it is.</summary>
internal sealed class CopyConverter(FileFormat from, params FileFormat[] to) : Converter
{
    public override IReadOnlyCollection<FileFormat> Reads => [from];

    public override IReadOnlyCollection<FileFormat> Writes => to;

    internal override JobNote Convert(string source, FileFormat start, FileFormat end, Stream result, CancellationToken cancel)
    {
        using FileStream stream = File.OpenRead(source);
        stream.CopyTo(result);
        return JobNote.None;
    }
}
