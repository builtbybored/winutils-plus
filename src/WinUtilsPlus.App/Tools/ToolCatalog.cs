using WinUtilsPlus.App.Pages;

namespace WinUtilsPlus.App.Tools;

public static class ToolCatalog
{
    private const string ConvertIcon = "\uE8AB";
    private const string CompressIcon = "\uE73F";
    private const string ShrinkIcon = "\uED5E";

    private static readonly string[] PopularIds =
        ["Convert", "Compress", "Shrink", "MergePdfs", "EditPdf", "ConvertMedia", "RemoveBackground", "StorageView"];

    public static IReadOnlyList<SectionInfo> Sections { get; } =
    [
        new(Section.Home, "\uE80F"),
        new(Section.Images, "\uE8B9"),
        new(Section.Pdf, "\uEA90"),
        new(Section.Media, "\uE714"),
        new(Section.Storage, "\uEDA2"),
        new(Section.Files, "\uE8B7"),
    ];

    /// <summary>Kept apart because it sits at the bottom of the left bar.</summary>
    public static SectionInfo Settings { get; } = new(Section.Settings, "\uE713");

    public static IReadOnlyList<ToolInfo> All { get; } =
    [
        new("Convert", Section.Images, ConvertIcon, typeof(ConvertPage)),
        new("Compress", Section.Images, CompressIcon),
        new("Shrink", Section.Images, ShrinkIcon),
        new("Upscale", Section.Images, "\uE740"),
        new("RemoveBackground", Section.Images, "\uE77B"),
        new("RemoveMetadata", Section.Images, "\uE8EC"),
        new("MergePdfs", Section.Pdf, "\uEA3C"),
        new("SplitPdf", Section.Pdf, "\uE8C6"),
        new("EditPdf", Section.Pdf, "\uE70F"),
        new("CompressPdf", Section.Pdf, CompressIcon),
        new("ConvertMedia", Section.Media, ConvertIcon),
        new("CompressVideo", Section.Media, CompressIcon),
        new("ShrinkVideo", Section.Media, ShrinkIcon),
        new("StorageView", Section.Storage, "\uEDA2"),
        new("FindDuplicates", Section.Storage, "\uE8C8"),
        new("UninstallLeftovers", Section.Storage, "\uE74D"),
        new("MergeFolders", Section.Files, "\uE8DE"),
        new("CheckDownload", Section.Files, "\uE73E"),
    ];

    public static IReadOnlyList<ToolInfo> Popular { get; } =
        [.. PopularIds.Select(id => All.Single(tool => tool.Id == id))];

    public static IReadOnlyList<ToolInfo> In(Section section)
    {
        return [.. All.Where(tool => tool.Section == section)];
    }

    public static IReadOnlyList<ToolInfo> Search(string words)
    {
        string[] parts = words.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return [.. All.Where(tool => parts.All(part => Matches(tool, part)))];
    }

    private static bool Matches(ToolInfo tool, string word)
    {
        return tool.DisplayName.Contains(word, StringComparison.CurrentCultureIgnoreCase)
            || tool.SectionName.Contains(word, StringComparison.CurrentCultureIgnoreCase);
    }
}
