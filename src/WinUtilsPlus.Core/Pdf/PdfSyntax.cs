using System.Text;

namespace WinUtilsPlus.Core.Pdf;

/// <summary>Reads and changes the text that describes an object inside a PDF.</summary>
internal static class PdfSyntax
{
    /// <summary>Reads up to the next space or bracket.</summary>
    public static string Word(ReadOnlySpan<byte> bytes, ref int position)
    {
        SkipSpace(bytes, ref position);
        int start = position;
        while (position < bytes.Length && !IsSpace(bytes[position]) && !IsBracket(bytes[position]))
        {
            position++;
        }

        return Encoding.Latin1.GetString(bytes[start..position]);
    }

    /// <summary>Reads one whole value: a dictionary, list, text, name, number or reference.</summary>
    public static string Value(ReadOnlySpan<byte> bytes, ref int position)
    {
        SkipSpace(bytes, ref position);
        int start = position;
        SkipValue(bytes, ref position);
        return Encoding.Latin1.GetString(bytes[start..position]);
    }

    public static string? Get(string dictionary, string key)
    {
        return Find(dictionary, key) is (_, int start, int end) ? dictionary[start..end].Trim() : null;
    }

    public static string Remove(string dictionary, string key)
    {
        return Find(dictionary, key) is (int start, _, int end) ? dictionary.Remove(start, end - start) : dictionary;
    }

    public static string Set(string dictionary, string key, string value)
    {
        string rest = Remove(dictionary, key);
        return rest.Insert(rest.LastIndexOf(">>", StringComparison.Ordinal), $"/{key} {value}");
    }

    private static (int Key, int Start, int End)? Find(string dictionary, string key)
    {
        byte[] bytes = Encoding.Latin1.GetBytes(dictionary);
        int position = 0;
        SkipSpace(bytes, ref position);
        if (!bytes.AsSpan(position).StartsWith("<<"u8))
        {
            return null;
        }

        position += 2;
        while (true)
        {
            SkipSpace(bytes, ref position);
            if (position >= bytes.Length || bytes[position] != '/')
            {
                return null;
            }

            int start = position++;
            string name = Word(bytes, ref position);
            int value = position;
            SkipValue(bytes, ref position);
            if (name == key)
            {
                return (start, value, position);
            }
        }
    }

    private static void SkipValue(ReadOnlySpan<byte> bytes, ref int position)
    {
        SkipSpace(bytes, ref position);
        ReadOnlySpan<byte> rest = bytes[position..];
        if (rest.StartsWith("<<"u8))
        {
            position += 2;
            SkipUntil(bytes, ref position, ">>"u8);
        }
        else if (rest.StartsWith("["u8))
        {
            position++;
            SkipUntil(bytes, ref position, "]"u8);
        }
        else if (rest.StartsWith("<"u8))
        {
            position += rest.IndexOf((byte)'>') + 1;
        }
        else if (rest.StartsWith("("u8))
        {
            SkipText(bytes, ref position);
        }
        else if (rest.StartsWith("/"u8))
        {
            position++;
            _ = Word(bytes, ref position);
        }
        else
        {
            string word = Word(bytes, ref position);
            if (word.Length == 0)
            {
                throw new FormatException("A value is missing in the PDF.");
            }

            // A reference is two numbers and an R.
            int ahead = position;
            if (char.IsAsciiDigit(word[0]) && Word(bytes, ref ahead) is [>= '0' and <= '9', ..] && Word(bytes, ref ahead) == "R")
            {
                position = ahead;
            }
        }
    }

    private static void SkipUntil(ReadOnlySpan<byte> bytes, ref int position, ReadOnlySpan<byte> end)
    {
        while (true)
        {
            SkipSpace(bytes, ref position);
            if (position >= bytes.Length)
            {
                throw new FormatException("A bracket is not closed in the PDF.");
            }

            if (bytes[position..].StartsWith(end))
            {
                position += end.Length;
                return;
            }

            SkipValue(bytes, ref position);
        }
    }

    private static void SkipText(ReadOnlySpan<byte> bytes, ref int position)
    {
        int depth = 0;
        for (; position < bytes.Length; position++)
        {
            switch (bytes[position])
            {
                case (byte)'\\':
                    position++;
                    break;
                case (byte)'(':
                    depth++;
                    break;
                case (byte)')' when --depth == 0:
                    position++;
                    return;
                default:
                    break;
            }
        }

        throw new FormatException("A text is not closed in the PDF.");
    }

    private static void SkipSpace(ReadOnlySpan<byte> bytes, ref int position)
    {
        while (position < bytes.Length && IsSpace(bytes[position]))
        {
            position++;
        }
    }

    private static bool IsSpace(byte letter)
    {
        return letter is 0 or (byte)'\t' or (byte)'\n' or (byte)'\f' or (byte)'\r' or (byte)' ';
    }

    private static bool IsBracket(byte letter)
    {
        return letter is (byte)'(' or (byte)')' or (byte)'<' or (byte)'>' or (byte)'[' or (byte)']' or (byte)'/' or (byte)'%';
    }
}
