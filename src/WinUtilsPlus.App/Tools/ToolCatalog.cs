using WinUtilsPlus.App.Pages;
using WinUtilsPlus.Core;
using WinUtilsPlus.Core.Compressing;
using WinUtilsPlus.Core.Converting;

namespace WinUtilsPlus.App.Tools;

public static class ToolCatalog
{
    public static IReadOnlyList<ToolInfo> All { get; } =
    [
        new("Convert", Section.Convert, "\uE8AB", FileKind.Image, FileKind.Pdf, FileKind.Video, FileKind.Audio, FileKind.Document)
        {
            Page = typeof(ConvertPage),
            WorksOn = file => Formats.FromName(file.Name) is FileFormat format && FileConverter.Default.Map.TargetsFor(format).Count > 0,
        },
        new("Compress", Section.Compress, "\uE73F", FileKind.Image, FileKind.Pdf, FileKind.Video, FileKind.Audio)
        {
            Page = typeof(CompressPage),
            WorksOn = file => FileCompressor.CanCompress(file.Name),
        },
        new("EditPdf", Section.Pdf, "\uEA90", FileKind.Pdf, FileKind.Image)
        {
            Page = typeof(EditPdfPage),
            WorksOn = file => file.Kind is FileKind.Pdf or FileKind.Image,
        },
        new("Shrink", Section.Shrink, "\uED5E", FileKind.Image, FileKind.Pdf, FileKind.Video),
        new("Upscale", Section.Upscale, "\uE740", FileKind.Image),
        new("RemoveBackground", Section.Background, "\uE77B", FileKind.Image),
        new("RemoveMetadata", Section.Metadata, "\uE8EC", FileKind.Image),
        new("StorageView", Section.Storage, "\uEDA2", FileKind.Folder),
        new("FindDuplicates", Section.Storage, "\uE8C8", FileKind.Folder),
        new("UninstallLeftovers", Section.Storage, "\uE74D"),
        new("MergeFolders", Section.Files, "\uE8DE", FileKind.Folder),
        new("CheckDownload", Section.Files, "\uE73E", FileKind.Other),
    ];

    public static IReadOnlyList<SectionInfo> Sections { get; } =
    [
        new(Section.Home, "\uE80F"),
        new(Section.Convert, GlyphOf(Section.Convert)),
        new(Section.Compress, GlyphOf(Section.Compress)),
        new(Section.Pdf, GlyphOf(Section.Pdf)),
        new(Section.Shrink, GlyphOf(Section.Shrink)),
        new(Section.Upscale, GlyphOf(Section.Upscale)),
        new(Section.Background, GlyphOf(Section.Background)),
        new(Section.Metadata, GlyphOf(Section.Metadata)),
        new(Section.Storage, GlyphOf(Section.Storage)),
        new(Section.Files, "\uE8B7"),
    ];

    /// <summary>Kept apart because it sits at the bottom of the left bar.</summary>
    public static SectionInfo Settings { get; } = new(Section.Settings, "\uE713");

    public static IReadOnlyList<ToolInfo> In(Section section)
    {
        return [.. All.Where(tool => tool.Section == section)];
    }

    /// <summary>What can be done with at least one of these files. Tools that work today come first.</summary>
    public static IReadOnlyList<ToolChoice> For(IReadOnlyCollection<SelectedFile> files)
    {
        return [.. All
            .Where(tool => files.Any(tool.IsFor))
            .Select(tool => new ToolChoice(tool, files.Any(tool.WorksOn)))
            .OrderByDescending(choice => choice.IsReady)];
    }

    public static IReadOnlyList<ToolInfo> Search(string words)
    {
        string[] parts = words.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return [.. All.Where(tool => parts.All(part => Matches(tool, part)))];
    }

    private static string GlyphOf(Section section)
    {
        return All.First(tool => tool.Section == section).Glyph;
    }

    private static bool Matches(ToolInfo tool, string word)
    {
        // People look for a job, such as "merge", more often than for the name of a tool.
        return tool.DisplayName.Contains(word, StringComparison.CurrentCultureIgnoreCase)
            || tool.Place.Contains(word, StringComparison.CurrentCultureIgnoreCase)
            || Text.Get($"Words{tool.Id}").Contains(word, StringComparison.CurrentCultureIgnoreCase);
    }
}

/// <summary>A tool offered for the files on Home.</summary>
/// <param name="IsReady">Whether it can handle any of them today.</param>
public sealed record ToolChoice(ToolInfo Tool, bool IsReady)
{
    public string Name => Tool.DisplayName;

    public string AccessibleName => IsReady ? Name : Text.Format("ComingSoonAccessibleName", Name);

    public bool IsSoon => !IsReady;
}
