using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace WinUtilsPlus.Core.Converting.Office;

/// <summary>
/// Gives Office a copy to work on, so the original is never locked or changed. Links that Office would follow to
/// the internet or another PC are taken out of the copy. In older files, such as DOC, they can't be found.
/// </summary>
internal static partial class SafeCopy
{
    private const string Nowhere = "file:///C:/removed";
    private const long LargestLinkList = 16 * 1024 * 1024;

    private static readonly FileFormat[] Zipped = [Formats.Docx, Formats.Xlsx, Formats.Pptx];

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: true, throwOnInvalidBytes: true);

    /// <returns>The path of the copy.</returns>
    public static string Make(string source, FileFormat format, string folder)
    {
        string extension = Path.GetExtension(source);
        string copy = Path.Combine(folder, "source" + (format.Extensions.Contains(extension, StringComparer.OrdinalIgnoreCase) ? extension : format.Extension));
        using (FileStream from = FileConverter.Open(source))
        using (FileStream to = new(copy, FileMode.CreateNew))
        {
            from.CopyTo(to);
        }

        if (Zipped.Contains(format))
        {
            RemoveLinks(copy);
        }
        else if (format == Formats.Html)
        {
            string place = Path.GetDirectoryName(Path.GetFullPath(source))!;
            File.WriteAllText(copy, CleanPage(ReadText(copy), new Uri(Path.Combine(place, "x")).AbsoluteUri[..^1]), StrictUtf8);
        }
        else if (format == Formats.Txt)
        {
            File.WriteAllText(copy, ReadText(copy), StrictUtf8);
        }

        return copy;
    }

    /// <summary>Reads text that doesn't say how it is written. Older files use the letters Windows is set to.</summary>
    public static string ReadText(string path)
    {
        try
        {
            using StreamReader reader = new(path, StrictUtf8, detectEncodingFromByteOrderMarks: true);
            return reader.ReadToEnd();
        }
        catch (DecoderFallbackException)
        {
            return File.ReadAllText(path, CodePagesEncodingProvider.Instance.GetEncoding(0) ?? Encoding.Latin1);
        }
    }

    internal static string CleanPage(string page, string place)
    {
        page = BaseOrCode().Replace(page, "");
        page = Sources().Replace(page, match => IsNear(match.Groups["value"].Value) ? match.Value : $"{match.Groups["name"].Value}=\"\"");
        page = StyleLinks().Replace(page, match => IsNear(match.Groups["value"].Value) ? match.Value : "url()");

        // Pictures that lie beside the page are found from the copy too. Word reads this only inside the head.
        string start = $"<base href=\"{WebUtility.HtmlEncode(place)}\">";
        Match head = Head().Match(page);
        if (head.Success)
        {
            return page.Insert(head.Index + head.Length, start);
        }

        Match top = Top().Match(page);
        return page.Insert(top.Index + top.Length, $"<head>{start}</head>");
    }

    /// <summary>Whether a link points to something on this PC or inside the file.</summary>
    private static bool IsNear(string link)
    {
        link = WebUtility.HtmlDecode(link).Trim(' ', '\t', '\r', '\n', '"', '\'');
        return !Far().IsMatch(link) || link.StartsWith("data:", StringComparison.OrdinalIgnoreCase);
    }

    private static void RemoveLinks(string path)
    {
        try
        {
            using ZipArchive file = ZipFile.Open(path, ZipArchiveMode.Update);
            foreach (ZipArchiveEntry entry in file.Entries
                .Where(entry => entry.FullName.EndsWith(".rels", StringComparison.OrdinalIgnoreCase)).ToArray())
            {
                if (entry.Length > LargestLinkList)
                {
                    throw new JobException(JobProblem.OfficeFailed);
                }

                using Stream stream = entry.Open();
                using XmlReader reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, CloseInput = false });
                XDocument links = XDocument.Load(reader);
                XElement[] outside = [.. links.Descendants().Where(link =>
                    (string?)link.Attribute("TargetMode") == "External"
                    && (string?)link.Attribute("Type") is string type
                    && !type.EndsWith("/hyperlink", StringComparison.Ordinal))];
                if (outside.Length == 0)
                {
                    continue;
                }

                foreach (XElement link in outside)
                {
                    link.SetAttributeValue("Target", Nowhere);
                }

                stream.SetLength(0);
                links.Save(stream);
            }
        }
        catch (Exception error) when (error is InvalidDataException or XmlException)
        {
            // With a password, the file isn't a zip at all.
            throw new JobException(JobProblem.OfficeFailed, error);
        }
    }

    [GeneratedRegex(@"<head\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex Head();

    [GeneratedRegex(@"<html\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex Top();

    [GeneratedRegex("""<base\b[^>]*>|<script\b.*?</script\s*>|<(?:iframe|frame|object|embed)\b[^>]*>|@import[^;]*;""", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex BaseOrCode();

    [GeneratedRegex("""(?<name>\bsrc|\bsrcset|\bbackground|\bdata|\bposter|(?<=<link\b[^>]*)\bhref)\s*=\s*(?<value>"[^"]*"|'[^']*'|[^\s>]+)""", RegexOptions.IgnoreCase)]
    private static partial Regex Sources();

    [GeneratedRegex("""\burl\(\s*(?<value>[^)]*)\)""", RegexOptions.IgnoreCase)]
    private static partial Regex StyleLinks();

    [GeneratedRegex("""^(?!file:///[a-z]:[\\/](?![\\/]))(?:[a-z][a-z0-9+.-]+:|[\\/]\s*[\\/])""", RegexOptions.IgnoreCase)]
    private static partial Regex Far();
}
