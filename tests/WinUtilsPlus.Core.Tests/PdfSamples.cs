using System.Globalization;
using System.Text;
using ImageMagick;
using WinUtilsPlus.Core.Pdf;

namespace WinUtilsPlus.Core.Tests;

/// <summary>Builds small PDFs by hand, so each test controls exactly what is inside.</summary>
internal static class PdfSamples
{
    /// <summary>One page for each text, all with the same font.</summary>
    public static string WriteText(TemporaryFolder folder, string name, params string[] texts)
    {
        string pages = string.Join(' ', texts.Select((_, i) => $"{4 + (i * 2)} 0 R"));
        List<(string, byte[]?)> objects =
        [
            ("<</Type/Catalog/Pages 2 0 R/PageMode/UseOutlines>>", null),
            ($"<</Type/Pages/Kids[{pages}]/Count {texts.Length}>>", null),
            ("<</Type/Font/Subtype/Type1/BaseFont/Helvetica>>", null),
        ];
        foreach (string text in texts)
        {
            objects.Add(($"<</Type/Page/Parent 2 0 R/MediaBox[0 0 300 400]/Resources<</Font<</F 3 0 R>>>>/Contents {objects.Count + 2} 0 R>>", null));
            objects.Add(("<<>>", Encoding.Latin1.GetBytes($"BT /F 24 Tf 40 300 Td ({text}) Tj ET")));
        }

        return Write(folder, name, objects);
    }

    /// <summary>One page filled by a picture that is see-through at the top.</summary>
    public static string WritePicture(TemporaryFolder folder, string name, bool asJpg)
    {
        const int Side = 900;
        using MagickImage picture = new("plasma:orange-blue", new MagickReadSettings { Width = Side, Height = Side });
        picture.ColorSpace = ColorSpace.sRGB;
        picture.Quality = 98;
        byte[] content = asJpg ? picture.ToByteArray(MagickFormat.Jpeg) : Zip(picture.GetPixelsUnsafe().ToByteArray("RGB")!);
        byte[] mask = Zip([.. Enumerable.Range(0, Side * Side).Select(i => i < Side * Side / 2 ? (byte)0 : byte.MaxValue)]);
        string size = $"/Type/XObject/Subtype/Image/Width {Side}/Height {Side}/BitsPerComponent 8";
        return Write(folder, name,
        [
            ("<</Type/Catalog/Pages 2 0 R>>", null),
            ("<</Type/Pages/Kids[3 0 R]/Count 1>>", null),
            ("<</Type/Page/Parent 2 0 R/MediaBox[0 0 300 300]/Resources<</XObject<</I 5 0 R>>>>/Contents 4 0 R>>", null),
            ("<<>>", "q 300 0 0 300 0 0 cm /I Do Q"u8.ToArray()),
            ($"<<{size}/ColorSpace/DeviceRGB/SMask 6 0 R/Filter/{(asJpg ? "DCTDecode" : "FlateDecode")}>>", content),
            ($"<<{size}/ColorSpace/DeviceGray/Filter/FlateDecode>>", mask),
        ]);
    }

    public static string Write(TemporaryFolder folder, string name, IReadOnlyList<(string Text, byte[]? Content)> objects, string trailer = "")
    {
        using MemoryStream file = new();
        List<long> offsets = [];
        void Put(string text)
        {
            file.Write(Encoding.Latin1.GetBytes(text));
        }

        Put("%PDF-1.5\n");
        for (int i = 0; i < objects.Count; i++)
        {
            (string text, byte[]? content) = objects[i];
            offsets.Add(file.Position);
            Put($"{i + 1} 0 obj\n{(content is null ? text : $"<</Length {content.Length}{text[2..]}")}\n");
            if (content is not null)
            {
                Put("stream\n");
                file.Write(content);
                Put("\nendstream\n");
            }

            Put("endobj\n");
        }

        long table = file.Position;
        Put($"xref\n0 {objects.Count + 1}\n0000000000 65535 f \n");
        offsets.ForEach(offset => Put(offset.ToString("D10", CultureInfo.InvariantCulture) + " 00000 n \n"));
        Put($"trailer\n<</Size {objects.Count + 1}/Root 1 0 R{trailer}>>\nstartxref\n{table}\n%%EOF\n");
        string path = folder.PathOf(name);
        File.WriteAllBytes(path, file.ToArray());
        return path;
    }

    /// <summary>Where there is ink, from 0 to 1. Null when the area is white.</summary>
    public static (double Left, double Top, double Right, double Bottom)? InkOf(PdfPage page)
    {
        PdfPicture picture = PdfDrawing.Draw(page, 400, 400);
        int left = int.MaxValue;
        int top = int.MaxValue;
        int right = -1;
        int bottom = -1;
        for (int i = 0; i < picture.Width * picture.Height; i++)
        {
            if (picture.Pixels[i * 4] < 128 || picture.Pixels[(i * 4) + 1] < 128)
            {
                left = Math.Min(left, i % picture.Width);
                right = Math.Max(right, i % picture.Width);
                top = Math.Min(top, i / picture.Width);
                bottom = Math.Max(bottom, i / picture.Width);
            }
        }

        return right < 0
            ? null
            : ((double)left / picture.Width, (double)top / picture.Height, (double)right / picture.Width, (double)bottom / picture.Height);
    }

    /// <summary>The average difference between two drawings, where 255 is black against white.</summary>
    public static double Difference(PdfPage one, PdfPage other, int side = 300)
    {
        PdfPicture first = PdfDrawing.Draw(one, side, side);
        PdfPicture second = PdfDrawing.Draw(other, side, side);
        return (first.Width, first.Height) != (second.Width, second.Height)
            ? double.MaxValue
            : first.Pixels.Zip(second.Pixels, (a, b) => (double)Math.Abs(a - b)).Average();
    }

    /// <summary>Everything written in a PDF made by this app, unpacked, whether a page uses it or not.</summary>
    public static string EverythingIn(string path)
    {
        byte[] bytes = File.ReadAllBytes(path);
        StringBuilder text = new(Encoding.Latin1.GetString(bytes));
        for (int start = 0; (start = bytes.AsSpan(start).IndexOf("stream\r\n"u8) is int next and >= 0 ? start + next + 8 : -1) >= 0;)
        {
            try
            {
                using MemoryStream plain = new();
                using System.IO.Compression.ZLibStream zip = new(new MemoryStream(bytes, start, bytes.Length - start), System.IO.Compression.CompressionMode.Decompress);
                zip.CopyTo(plain);
                text.Append(Encoding.Latin1.GetString(plain.ToArray()));
            }
            catch (InvalidDataException)
            {
                // The end of a stream looks the same as the start of one.
            }
        }

        return text.ToString();
    }

    private static byte[] Zip(byte[] bytes)
    {
        using MemoryStream packed = new();
        using (System.IO.Compression.ZLibStream zip = new(packed, System.IO.Compression.CompressionLevel.Fastest))
        {
            zip.Write(bytes);
        }

        return packed.ToArray();
    }
}
