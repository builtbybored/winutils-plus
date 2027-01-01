using WinUtilsPlus.Core.Converting;

namespace WinUtilsPlus.Core;

public enum FileKind
{
    Image,
    Pdf,
    Video,
    Audio,
    Document,
    Folder,
    Other,
}

/// <param name="Size">Size in bytes, or null for a folder or a file that can't be read.</param>
public sealed record SelectedFile(string FullPath, string Name, long? Size, FileKind Kind)
{
    public static SelectedFile Read(string path)
    {
        string fullPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        string name = Path.GetFileName(fullPath);
        if (name.Length == 0)
        {
            name = fullPath;
        }

        if (Directory.Exists(fullPath))
        {
            return new SelectedFile(fullPath, name, null, FileKind.Folder);
        }

        try
        {
            return new SelectedFile(fullPath, name, new FileInfo(fullPath).Length, KindOf(name));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return new SelectedFile(fullPath, name, null, KindOf(name));
        }
    }

    /// <summary>Decides from the name alone. The file is never opened.</summary>
    public static FileKind KindOf(string name)
    {
        return Path.GetExtension(name).ToLowerInvariant() switch
        {
            ".pdf" => FileKind.Pdf,
            ".mp4" or ".mov" or ".mkv" or ".avi" or ".webm" or ".wmv" or ".m4v" => FileKind.Video,
            ".mp3" or ".wav" or ".m4a" or ".aac" or ".flac" or ".ogg" or ".wma" => FileKind.Audio,
            _ => Formats.FromName(name) is not FileFormat format ? FileKind.Other
                : format.Group == FormatGroup.Documents ? FileKind.Document
                : FileKind.Image,
        };
    }
}
