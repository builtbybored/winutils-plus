using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace WinUtilsPlus.Core.Converting;

/// <summary>
/// Removes everything in an SVG that points outside the file. Without this, a drawing could show another picture
/// from the PC or contact a server, because the drawing library follows such links.
/// </summary>
internal static partial class SafeSvg
{
    private const int MaxEntityCharacters = 1_000_000;

    private static readonly string[] SafePictures =
        ["data:image/png;", "data:image/jpeg;", "data:image/jpg;", "data:image/gif;", "data:image/webp;"];

    /// <exception cref="JobException">The file is not a readable drawing.</exception>
    public static MemoryStream Read(Stream source)
    {
        // Drawing apps write their own short names at the top of the file, so those are read, but never from elsewhere.
        XmlReaderSettings settings = new()
        {
            DtdProcessing = DtdProcessing.Parse,
            XmlResolver = null,
            MaxCharactersFromEntities = MaxEntityCharacters,
        };
        try
        {
            using XmlReader reader = XmlReader.Create(source, settings);
            XDocument drawing = XDocument.Load(reader);
            Clean(drawing);
            MemoryStream result = new();
            drawing.Save(result, SaveOptions.DisableFormatting);
            result.Position = 0;
            return result;
        }
        catch (XmlException error)
        {
            throw new JobException(JobProblem.Damaged, error);
        }
    }

    private static void Clean(XDocument drawing)
    {
        drawing.DocumentType?.Remove();
        drawing.DescendantNodes().OfType<XProcessingInstruction>().Remove();
        drawing.Descendants().Where(element => element.Name.NamespaceName.Contains("XInclude", StringComparison.OrdinalIgnoreCase)).Remove();
        foreach (XElement element in drawing.Descendants())
        {
            element.Attributes().Where(attribute => !attribute.IsNamespaceDeclaration && PointsOutside(attribute)).Remove();
            if (element.Name.LocalName.Equals("style", StringComparison.OrdinalIgnoreCase) && HasOutsideStyle(element.Value))
            {
                element.Value = "";
            }
        }
    }

    private static bool PointsOutside(XAttribute attribute)
    {
        string value = attribute.Value.Trim();
        return attribute.Name.LocalName.ToLowerInvariant() switch
        {
            "href" or "src" => !value.StartsWith('#')
                && !SafePictures.Any(start => value.StartsWith(start, StringComparison.OrdinalIgnoreCase)),
            "base" => true,
            _ => HasOutsideStyle(value),
        };
    }

    private static bool HasOutsideStyle(string style)
    {
        // A backslash can hide a word from this check, and drawings have no need for one in a style.
        return OutsideLink().IsMatch(style)
            || (style.Contains('\\') && (style.Contains('(') || style.Contains('@')));
    }

    [GeneratedRegex(@"@import|url\(\s*[""']?\s*(?![#""'\s])", RegexOptions.IgnoreCase)]
    private static partial Regex OutsideLink();
}
