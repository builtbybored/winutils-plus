namespace WinUtilsPlus.Core.Tests;

/// <summary>A new folder for one test, removed when the test ends.</summary>
internal sealed class TemporaryFolder : IDisposable
{
    public string FullPath { get; } = Directory.CreateTempSubdirectory("winutils-plus-tests").FullName;

    public string[] FileNames => [.. Directory.GetFiles(FullPath).Select(path => Path.GetFileName(path)).Order(StringComparer.Ordinal)];

    public string PathOf(string name)
    {
        return Path.Combine(FullPath, name);
    }

    public void Dispose()
    {
        Directory.Delete(FullPath, recursive: true);
    }
}
