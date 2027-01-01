using System.Globalization;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage;
using Windows.Storage.FileProperties;
using WinUtilsPlus.Core;

namespace WinUtilsPlus.App.Controls;

public sealed record FileDetail(string Label, string Value);

/// <summary>Asks Windows for the same picture and details that File Explorer shows. It never changes the file.</summary>
internal static class FilePreview
{
    // Set on OneDrive files that are only online. Reading inside one would download it.
    private const System.IO.FileAttributes OnlineOnly = (System.IO.FileAttributes)0x00400000;

    public static bool CanHavePicture(FileKind kind)
    {
        return kind is FileKind.Image or FileKind.Video or FileKind.Pdf;
    }

    /// <summary>Returns null when Windows has no picture of the contents.</summary>
    public static async Task<ImageSource?> LoadPictureAsync(SelectedFile file, double pixels)
    {
        if (!CanHavePicture(file.Kind))
        {
            return null;
        }

        try
        {
            StorageFile source = await StorageFile.GetFileFromPathAsync(file.FullPath);
            using StorageItemThumbnail? picture = await source.GetThumbnailAsync(
                ThumbnailMode.SingleItem, (uint)Math.Ceiling(pixels), ThumbnailOptions.ResizeThumbnail);
            if (picture is null || picture.Type != ThumbnailType.Image)
            {
                return null;
            }

            BitmapImage image = new();
            await image.SetSourceAsync(picture);
            return image;
        }
        catch (Exception)
        {
            // A missing, locked or damaged file has no preview. Its icon and name still show.
            return null;
        }
    }

    public static async Task<IReadOnlyList<FileDetail>> LoadDetailsAsync(SelectedFile file)
    {
        List<FileDetail> details = [];
        if (file.Kind != FileKind.Folder)
        {
            try
            {
                StorageFile source = await StorageFile.GetFileFromPathAsync(file.FullPath);
                Add(details, "DetailType", source.DisplayType);
                if (!await Task.Run(() => File.GetAttributes(file.FullPath).HasFlag(OnlineOnly)))
                {
                    await AddMediaDetailsAsync(details, file.Kind, source);
                }
            }
            catch (Exception)
            {
                // Show whatever could be read.
            }

            Add(details, "DetailSize", FileTray.DetailFor(file.Size, file.Kind));
        }

        DateTime modified = await Task.Run(() => File.GetLastWriteTime(file.FullPath));
        Add(details, "DetailModified", FormatDate(modified));
        Add(details, "DetailFolder", Path.GetDirectoryName(file.FullPath));
        return details;
    }

    private static async Task AddMediaDetailsAsync(List<FileDetail> details, FileKind kind, StorageFile source)
    {
        if (kind == FileKind.Image)
        {
            ImageProperties image = await source.Properties.GetImagePropertiesAsync();
            AddDimensions(details, image.Width, image.Height);
            Add(details, "DetailTaken", FormatDate(image.DateTaken.LocalDateTime));
            Add(details, "DetailCamera", image.CameraModel);
        }
        else if (kind == FileKind.Video)
        {
            VideoProperties video = await source.Properties.GetVideoPropertiesAsync();
            AddDimensions(details, video.Width, video.Height);
            Add(details, "DetailLength", FormatLength(video.Duration));
        }
        else if (kind == FileKind.Audio)
        {
            MusicProperties audio = await source.Properties.GetMusicPropertiesAsync();
            Add(details, "DetailLength", FormatLength(audio.Duration));
        }
    }

    private static void AddDimensions(List<FileDetail> details, uint width, uint height)
    {
        if (width > 0 && height > 0)
        {
            Add(details, "DetailDimensions", $"{width} × {height}");
        }
    }

    private static void Add(List<FileDetail> details, string label, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            details.Add(new FileDetail(Text.Get(label), value));
        }
    }

    private static string? FormatDate(DateTime date)
    {
        // Windows uses the year 1601 for "no date".
        return date.Year > 1601 ? date.ToString("g", CultureInfo.CurrentCulture) : null;
    }

    private static string? FormatLength(TimeSpan length)
    {
        return length > TimeSpan.Zero
            ? length.ToString(length.TotalHours >= 1 ? @"h\:mm\:ss" : @"m\:ss", CultureInfo.CurrentCulture)
            : null;
    }
}
