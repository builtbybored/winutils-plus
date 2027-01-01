namespace WinUtilsPlus.App.Tools;

public static class ToolCatalog
{
    private const string ConvertIcon = "M4 8h13l-4-4M20 16H7l4 4";
    private const string CompressIcon = "M9 4v5H4M15 4v5h5M9 20v-5H4M15 20v-5h5";
    private const string ShrinkIcon = "M4 19h16M6 19V9M12 19V5M18 19v-6M15 10l3 3 3-3";

    private static readonly ToolInfo[] All =
    [
        new("Convert", ToolCategory.Images, ConvertIcon),
        new("Compress", ToolCategory.Images, CompressIcon),
        new("Shrink", ToolCategory.Images, ShrinkIcon),
        new("Upscale", ToolCategory.Images, "M14 4h6v6M20 4l-7 7M10 20H4v-6M4 20l7-7"),
        new("RemoveBackground", ToolCategory.Images, "M12 4a4 4 0 1 1 0 8 4 4 0 0 1 0-8M5 20c0-4 3-6 7-6s7 2 7 6"),
        new("RemoveMetadata", ToolCategory.Images, "M4 4h8l8 8-8 8-8-8zM8 8h.01"),
        new("MergePdfs", ToolCategory.Pdf, "M5 4h6v7H5zM13 13h6v7h-6zM11 8h5v5"),
        new("SplitPdf", ToolCategory.Pdf, "M5 3h14v7H5zM5 14h14v7H5zM3 12h18"),
        new("EditPdf", ToolCategory.Pdf, "M4 20l1-5L16 4l4 4L9 19z"),
        new("CompressPdf", ToolCategory.Pdf, CompressIcon),
        new("ConvertMedia", ToolCategory.Media, ConvertIcon),
        new("CompressVideo", ToolCategory.Media, CompressIcon),
        new("ShrinkVideo", ToolCategory.Media, ShrinkIcon),
        new("StorageView", ToolCategory.Storage, "M4 6c0-4 16-4 16 0v12c0 4-16 4-16 0zM4 6c0 4 16 4 16 0M4 12c0 4 16 4 16 0"),
        new("FindDuplicates", ToolCategory.Storage, "M4 4h11v11H4zM9 15v5h11V9h-5"),
        new("UninstallLeftovers", ToolCategory.Storage, "M5 7h14M9 7V4h6v3M7 7l1 13h8l1-13"),
        new("MergeFolders", ToolCategory.Files, "M3 6h7l2 3h9v10H3z"),
        new("CheckDownload", ToolCategory.Files, "M4 12l5 5L20 6"),
    ];

    private static readonly string[] PopularIds =
        ["Convert", "Compress", "Shrink", "Upscale", "RemoveBackground", "MergePdfs", "EditPdf", "StorageView"];

    public static IEnumerable<ToolInfo> Popular => PopularIds.Select(id => All.Single(tool => tool.Id == id));

    public static IEnumerable<ToolInfo> In(ToolCategory category)
    {
        return All.Where(tool => tool.Category == category);
    }
}
