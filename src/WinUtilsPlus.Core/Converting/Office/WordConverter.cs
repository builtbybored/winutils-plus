using System.Net;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text.RegularExpressions;
using WinUtilsPlus.Core.Pdf;

namespace WinUtilsPlus.Core.Converting.Office;

/// <summary>Word documents, text and web pages, and PDF to Word.</summary>
public sealed partial class WordConverter : OfficeConverter
{
    private const int ToPdf = 17;
    private const int Utf8 = 65001;

    private static readonly Dictionary<FileFormat, int> Written = new()
    {
        [Formats.Pdf] = ToPdf,
        [Formats.Docx] = 16,
        [Formats.Doc] = 0,
        [Formats.Odt] = 23,
        [Formats.Rtf] = 6,
        [Formats.Txt] = 2,
        [Formats.Html] = 10,
    };

    public override IReadOnlyCollection<FileFormat> Reads => Written.Keys;

    public override IReadOnlyCollection<FileFormat> Writes => Written.Keys;

    [SupportedOSPlatform("windows")]
    private protected override OfficeApp App { get; } = new("Word", "WINWORD", "OpusApp", app => app.Documents);

    public override IReadOnlyCollection<FileFormat> WritesFrom(FileFormat from)
    {
        return from == Formats.Pdf ? [Formats.Docx] : base.WritesFrom(from);
    }

    private protected override string MakeCopy(string source, FileFormat from, string folder)
    {
        if (from == Formats.Pdf)
        {
            // This says clearly when a PDF is protected or damaged. Word would only fail.
            PdfSource.Open(source).Dispose();
        }

        return base.MakeCopy(source, from, folder);
    }

    [SupportedOSPlatform("windows")]
    private protected override IReadOnlyList<ResultPart> Save(dynamic app, string copy, FileFormat from, FileFormat to, string folder)
    {
        app.DisplayAlerts = 0;
        string result = Path.Combine(folder, $"result{to.Extension}");
        dynamic options = app.Options;
        bool updatesLinks = options.UpdateLinksAtOpen;
        options.UpdateLinksAtOpen = false;
        try
        {
            // Word itself stays out of sight. It only says that it broke a link when the document is hidden as well.
            dynamic document = app.Documents.Open(
                FileName: copy,
                ConfirmConversions: false,
                ReadOnly: true,
                AddToRecentFiles: false,
                PasswordDocument: NotThePassword,
                Visible: from == Formats.Html,
                NoEncodingDialog: true);
            try
            {
                if (from == Formats.Html)
                {
                    KeepPictures(document.InlineShapes);
                    KeepPictures(document.Shapes);
                }

                if (to == Formats.Pdf)
                {
                    document.ExportAsFixedFormat(OutputFileName: result, ExportFormat: ToPdf, OpenAfterExport: false);
                }
                else
                {
                    if (to == Formats.Html)
                    {
                        document.WebOptions.Encoding = Utf8;
                    }

                    document.SaveAs2(FileName: result, FileFormat: Written[to], AddToRecentFiles: false, Encoding: Utf8);
                }
            }
            finally
            {
                document.Close(SaveChanges: No);
            }
        }
        finally
        {
            options.UpdateLinksAtOpen = updatesLinks;
        }

        if (to == Formats.Html)
        {
            File.WriteAllText(result, PutPicturesInside(File.ReadAllText(result), folder));
        }

        return [new ResultPart(result)];
    }

    /// <summary>Word only links to the pictures of a web page. They would be missing once the document moves.</summary>
    [SupportedOSPlatform("windows")]
    private static void KeepPictures(dynamic shapes)
    {
        foreach (dynamic shape in shapes)
        {
            dynamic? link = shape.LinkFormat;
            if (link is null)
            {
                continue;
            }

            try
            {
                link.SavePictureWithDocument = true;
                link.BreakLink();
            }
            catch (COMException)
            {
                // The picture isn't there, so there is nothing to keep.
            }
        }
    }

    /// <summary>Word keeps the pictures of a web page in a folder beside it. This makes it one file.</summary>
    internal static string PutPicturesInside(string page, string folder)
    {
        return PictureSource().Replace(page, match =>
        {
            // The link can be a full address, so look for the last folder and name among the files Word just made.
            string link = Uri.UnescapeDataString(WebUtility.HtmlDecode(match.Groups[1].Value)).Replace('/', Path.DirectorySeparatorChar);
            string path = Path.Combine(folder, Path.GetFileName(Path.GetDirectoryName(link)) ?? "", Path.GetFileName(link));
            string kind = Path.GetExtension(path).ToLowerInvariant() is ".jpg" or ".jpeg" ? "jpeg" : Path.GetExtension(path).TrimStart('.');
            return File.Exists(path) ? $"src=\"data:image/{kind};base64,{System.Convert.ToBase64String(File.ReadAllBytes(path))}\"" : match.Value;
        });
    }

    [GeneratedRegex("""\bsrc="([^"]+)"(?=[^<]*>)""", RegexOptions.IgnoreCase)]
    private static partial Regex PictureSource();
}
