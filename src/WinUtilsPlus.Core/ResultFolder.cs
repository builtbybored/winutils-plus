namespace WinUtilsPlus.Core;

/// <summary>
/// A new folder that collects the results of several files. It is made when the first result is ready,
/// so a batch with no results leaves no empty folder behind.
/// </summary>
/// <param name="parent">The folder to make it in.</param>
/// <param name="name">Its name. A number is added if the name is taken.</param>
public sealed class ResultFolder(string parent, string name)
{
    private string? _path;

    internal string Open()
    {
        if (_path is null)
        {
            string path = Path.Combine(parent, name);
            for (int number = 2; Path.Exists(path); number++)
            {
                path = Path.Combine(parent, $"{name} ({number})");
            }

            Directory.CreateDirectory(path);
            _path = path;
        }

        return _path;
    }

    internal void RemoveIfEmpty()
    {
        if (_path is null || !Directory.Exists(_path) || Directory.EnumerateFileSystemEntries(_path).Any())
        {
            return;
        }

        Directory.Delete(_path, recursive: false);
        _path = null;
    }
}
