using System.Runtime.Versioning;

namespace WinUtilsPlus.Core.Converting.Office;

/// <summary>Slides. Pictures of them are made from the PDF.</summary>
public sealed class PowerPointConverter : OfficeConverter
{
    private static readonly Dictionary<FileFormat, int> Written = new()
    {
        [Formats.Pdf] = 32,
        [Formats.Pptx] = 24,
        [Formats.Ppt] = 1,
        [Formats.Odp] = 35,
    };

    public override IReadOnlyCollection<FileFormat> Reads { get; } = [Formats.Pptx, Formats.Ppt, Formats.Odp];

    public override IReadOnlyCollection<FileFormat> Writes => Written.Keys;

    [SupportedOSPlatform("windows")]
    private protected override OfficeApp App { get; } = new("PowerPoint", "POWERPNT", "PPTFrameClass", app => app.Presentations);

    [SupportedOSPlatform("windows")]
    private protected override IReadOnlyList<ResultPart> Save(dynamic app, string copy, FileFormat from, FileFormat to, string folder)
    {
        app.DisplayAlerts = 1;
        string result = Path.Combine(folder, $"result{to.Extension}");

        // PowerPoint takes a password only as part of the name.
        string name = from == Formats.Ppt ? $"{copy}::{NotThePassword}::" : copy;
        dynamic slides = app.Presentations.Open(FileName: name, ReadOnly: Yes, Untitled: No, WithWindow: No);
        try
        {
            slides.SaveAs(FileName: result, FileFormat: Written[to]);
        }
        finally
        {
            slides.Close();
        }

        return [new ResultPart(result)];
    }
}
