namespace WinUtilsPlus.Core;

/// <summary>Saves results without ever replacing a file that is already there.</summary>
public static class SafeFileWriter
{
    /// <summary>
    /// Writes to a temporary file, then gives it the first free name, such as "photo.jpg" or "photo (2).jpg".
    /// If writing fails or is cancelled, the temporary file is removed.
    /// </summary>
    /// <returns>The full path of the saved file.</returns>
    public static string Save(string folder, string name, string extension, Action<Stream> write, CancellationToken cancel)
    {
        string temporary = Path.Combine(folder, $"~winutils-plus-{Guid.NewGuid():N}.tmp");
        try
        {
            using (FileStream stream = new(temporary, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            {
                write(stream);
                stream.Flush(flushToDisk: true);
            }

            cancel.ThrowIfCancellationRequested();
            return MoveToFreeName(temporary, folder, name, extension);
        }
        finally
        {
            // Nothing is left to delete after a successful move.
            File.Delete(temporary);
        }
    }

    private static string MoveToFreeName(string temporary, string folder, string name, string extension)
    {
        for (int number = 1; ; number++)
        {
            string path = Path.Combine(folder, number == 1 ? $"{name}{extension}" : $"{name} ({number}){extension}");
            try
            {
                File.Move(temporary, path, overwrite: false);
                return path;
            }
            catch (IOException) when (Path.Exists(path))
            {
                // The name is taken, so try the next one.
            }
        }
    }
}
