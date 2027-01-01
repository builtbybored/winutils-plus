using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace WinUtilsPlus.Core.Pdf;

/// <summary>
/// The objects inside a PDF. It reads only the plain layout that <see cref="PdfWriter.SaveDocument"/> writes,
/// so it never has to deal with the many odd files out there.
/// </summary>
internal sealed partial class PdfFile
{
    private const int ObjectsInGroup = 200;
    private const int WorthPacking = 128;

    private readonly string _trailer;

    private PdfFile(SortedDictionary<int, PdfObject> objects, string trailer)
    {
        Objects = objects;
        _trailer = trailer;
    }

    public SortedDictionary<int, PdfObject> Objects { get; }

    /// <exception cref="FormatException">The layout isn't the expected one.</exception>
    public static PdfFile Read(byte[] bytes)
    {
        // Latin 1 keeps every byte as it is.
        int tail = Math.Max(0, bytes.Length - 64);
        Match start = StartXref().Match(Encoding.Latin1.GetString(bytes, tail, bytes.Length - tail));
        Expect(start.Success);
        int position = Number(start.Groups[1].Value);
        Expect(bytes.AsSpan(position).StartsWith("xref"u8));
        position += 4;

        SortedDictionary<int, PdfObject> objects = [];
        while (true)
        {
            string word = PdfSyntax.Word(bytes, ref position);
            if (word == "trailer")
            {
                break;
            }

            int first = Number(word);
            int count = Number(PdfSyntax.Word(bytes, ref position));
            for (int i = 0; i < count; i++)
            {
                int offset = Number(PdfSyntax.Word(bytes, ref position));
                _ = PdfSyntax.Word(bytes, ref position);
                if (PdfSyntax.Word(bytes, ref position) == "n")
                {
                    objects[first + i] = ReadObject(bytes, offset, first + i);
                }
            }
        }

        string trailer = PdfSyntax.Value(bytes, ref position);
        PdfFile file = new(objects, trailer);
        file.RemoveUnused();
        return file;
    }

    /// <summary>Writes the objects packed together, which is smaller than one by one.</summary>
    public void Write(Stream stream)
    {
        List<(int Number, int Kind, long Place, int Index)> places = [(0, 0, 0, 65535)];
        long position = 0;
        void Put(ReadOnlySpan<byte> bytes)
        {
            stream.Write(bytes);
            position += bytes.Length;
        }

        void PutStream(int number, string dictionary, byte[] content)
        {
            places.Add((number, 1, position, 0));
            Put(Encoding.Latin1.GetBytes(string.Create(CultureInfo.InvariantCulture,
                $"{number} 0 obj\n{PdfSyntax.Set(dictionary, "Length", content.Length.ToString(CultureInfo.InvariantCulture))}\nstream\n")));
            Put(content);
            Put("\nendstream\nendobj\n"u8);
        }

        Put("%PDF-1.7\n%\u00E2\u00E3\u00CF\u00D3\n"u8);
        int next = Objects.Keys.Max() + 1;
        foreach ((int number, PdfObject item) in Objects.Where(pair => pair.Value.Content is not null))
        {
            string dictionary = item.Text;
            byte[] content = item.Content!;
            if (content.Length >= WorthPacking && PdfSyntax.Get(dictionary, "Filter") is null && PdfSyntax.Get(dictionary, "F") is null)
            {
                content = Pack(content);
                dictionary = PdfSyntax.Set(dictionary, "Filter", "/FlateDecode");
            }

            PutStream(number, dictionary, content);
        }

        foreach (KeyValuePair<int, PdfObject>[] group in Objects.Where(pair => pair.Value.Content is null).Chunk(ObjectsInGroup))
        {
            StringBuilder numbers = new();
            StringBuilder bodies = new();
            for (int i = 0; i < group.Length; i++)
            {
                numbers.Append(CultureInfo.InvariantCulture, $"{group[i].Key} {bodies.Length} ");
                bodies.Append(group[i].Value.Text).Append('\n');
                places.Add((group[i].Key, 2, next, i));
            }

            string dictionary = string.Create(CultureInfo.InvariantCulture,
                $"<</Type/ObjStm/N {group.Length}/First {numbers.Length}/Filter/FlateDecode>>");
            PutStream(next++, dictionary, Pack(Encoding.Latin1.GetBytes(numbers.Append(bodies).ToString())));
        }

        // The table of where everything is. It lists itself too.
        long tableStart = position;
        places.Add((next, 1, tableStart, 0));
        using MemoryStream table = new();
        StringBuilder ranges = new();
        (int Number, int Kind, long Place, int Index)[] sorted = [.. places.OrderBy(place => place.Number)];
        for (int i = 0; i < sorted.Length; i++)
        {
            if (i == 0 || sorted[i].Number != sorted[i - 1].Number + 1)
            {
                int length = 1;
                while (i + length < sorted.Length && sorted[i + length].Number == sorted[i].Number + length)
                {
                    length++;
                }

                ranges.Append(CultureInfo.InvariantCulture, $"{sorted[i].Number} {length} ");
            }

            table.WriteByte((byte)sorted[i].Kind);
            table.Write([(byte)(sorted[i].Place >> 24), (byte)(sorted[i].Place >> 16), (byte)(sorted[i].Place >> 8), (byte)sorted[i].Place]);
            table.Write([(byte)(sorted[i].Index >> 8), (byte)sorted[i].Index]);
        }

        string head = PdfSyntax.Remove(PdfSyntax.Remove(PdfSyntax.Remove(_trailer, "Prev"), "XRefStm"), "DecodeParms");
        head = PdfSyntax.Set(PdfSyntax.Set(PdfSyntax.Set(head, "Type", "/XRef"), "W", "[1 4 2]"), "Filter", "/FlateDecode");
        head = PdfSyntax.Set(head, "Size", (next + 1).ToString(CultureInfo.InvariantCulture));
        PutStream(next, PdfSyntax.Set(head, "Index", $"[{ranges}]"), Pack(table.ToArray()));
        Put(Encoding.Latin1.GetBytes(string.Create(CultureInfo.InvariantCulture, $"startxref\n{tableStart}\n%%EOF\n")));
    }

    /// <summary>The value itself, or what it points to.</summary>
    public string? Resolve(string? value)
    {
        return Find(value)?.Text ?? value;
    }

    public PdfObject? Find(string? value)
    {
        return value is not null && OneReference().Match(value) is { Success: true } match
            ? Objects.GetValueOrDefault(Number(match.Groups[1].Value))
            : null;
    }

    private static PdfObject ReadObject(byte[] bytes, int offset, int number)
    {
        int position = offset;
        Expect(PdfSyntax.Word(bytes, ref position) == number.ToString(CultureInfo.InvariantCulture));
        _ = PdfSyntax.Word(bytes, ref position);
        Expect(PdfSyntax.Word(bytes, ref position) == "obj");
        string text = PdfSyntax.Value(bytes, ref position);
        if (PdfSyntax.Word(bytes, ref position) != "stream")
        {
            return new PdfObject(text, null);
        }

        position += bytes[position] == '\r' ? 2 : 1;
        int length = Number(PdfSyntax.Get(text, "Length") ?? "");
        byte[] content = bytes.AsSpan(position, length).ToArray();
        position += length;
        Expect(PdfSyntax.Word(bytes, ref position) == "endstream");
        return new PdfObject(text, content);
    }

    private static byte[] Pack(byte[] bytes)
    {
        using MemoryStream packed = new();
        using (ZLibStream zip = new(packed, CompressionLevel.SmallestSize))
        {
            zip.Write(bytes);
        }

        return packed.ToArray();
    }

    /// <summary>Editing a PDF often leaves old versions of things behind that nothing uses any more.</summary>
    private void RemoveUnused()
    {
        HashSet<int> used = [];
        Stack<string> open = new([_trailer]);
        while (open.TryPop(out string? text))
        {
            foreach (Match match in References().Matches(text))
            {
                int number = Number(match.Groups[1].Value);
                if (Objects.TryGetValue(number, out PdfObject? item) && used.Add(number))
                {
                    open.Push(item.Text);
                }
            }
        }

        foreach (int number in Objects.Keys.Where(number => !used.Contains(number)).ToArray())
        {
            Objects.Remove(number);
        }
    }

    private static int Number(string text)
    {
        return int.Parse(text, NumberStyles.None, CultureInfo.InvariantCulture);
    }

    private static void Expect(bool isTrue)
    {
        if (!isTrue)
        {
            throw new FormatException("This is not the PDF layout that was expected.");
        }
    }

    [GeneratedRegex(@"startxref\s+(\d+)\s+%%EOF\s*$")]
    private static partial Regex StartXref();

    [GeneratedRegex(@"(\d{1,9})\s+\d+\s+R\b")]
    private static partial Regex References();

    [GeneratedRegex(@"^\s*(\d{1,9})\s+\d+\s+R\s*$")]
    private static partial Regex OneReference();
}

/// <param name="Text">The object as written, one character for each byte. For a stream, only the part that describes it.</param>
/// <param name="Content">The bytes of a stream, or null for anything else.</param>
internal sealed record PdfObject(string Text, byte[]? Content);
