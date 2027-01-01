using WinUtilsPlus.Core;
using WinUtilsPlus.Core.Compressing;
using WinUtilsPlus.Core.Converting;

namespace WinUtilsPlus.App.Tools;

/// <summary>What the right-click menu can do without opening the app. Results go beside the original.</summary>
/// <param name="Target">What each file is turned into.</param>
internal sealed record QuickWork(string Target, Func<SelectedFile, CancellationToken, JobResult> Run)
{
    /// <returns>Null when the action needs choices, which only the app can offer.</returns>
    public static QuickWork? For(LaunchRequest request)
    {
        if (!request.StartsNow || request.Files.Count == 0)
        {
            return null;
        }

        if (request.Tool == "Compress" && Enum.TryParse(request.Choice, out CompressLevel level))
        {
            return new QuickWork(level.ToString(), (file, cancel) => FileCompressor.Compress(
                file.FullPath, level, Text.Format("CompressedName", Path.GetFileNameWithoutExtension(file.Name)), cancel));
        }

        if (request.Tool == "Convert" && Formats.All.FirstOrDefault(format => format.Id == request.Choice) is FileFormat target)
        {
            // The pages of one file share a folder, so they don't fill up the one they came from.
            PartNames parts = new(Text.Format("ResultFolderName", target.Name), Text.Get("PageWord"));
            return new QuickWork(target.Name, (file, cancel) => FileConverter.Default.Convert(file.FullPath, target, cancel, null, parts));
        }

        return null;
    }
}
