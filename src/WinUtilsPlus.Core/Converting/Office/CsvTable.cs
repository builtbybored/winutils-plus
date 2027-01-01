using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace WinUtilsPlus.Core.Converting.Office;

/// <summary>The rows of a CSV file, and which columns hold only numbers.</summary>
internal sealed partial class CsvTable
{
    private readonly bool[] _isNumber;

    private CsvTable(List<List<string>> rows)
    {
        Rows = rows;
        Columns = rows.Count == 0 ? 0 : rows.Max(row => row.Count);

        // The first row often holds names.
        _isNumber = [.. Enumerable.Range(0, Columns).Select(column =>
        {
            string[] cells = [.. rows.Skip(rows.Count > 1 ? 1 : 0).Select(row => Cell(row, column)).Where(text => text.Length > 0)];
            return cells.Length > 0 && cells.All(text => PlainNumber().IsMatch(text));
        })];
    }

    public IReadOnlyList<IReadOnlyList<string>> Rows { get; }

    public int Columns { get; }

    public static CsvTable Read(string text)
    {
        char separator = SeparatorOf(text);
        List<List<string>> rows = [];
        List<string> row = [];
        StringBuilder cell = new();
        bool isQuoted = false;
        for (int i = 0; i < text.Length; i++)
        {
            char letter = text[i];
            if (isQuoted)
            {
                if (letter != '"')
                {
                    cell.Append(letter);
                }
                else if (i + 1 < text.Length && text[i + 1] == '"')
                {
                    cell.Append('"');
                    i++;
                }
                else
                {
                    isQuoted = false;
                }
            }
            else if (letter == '"' && cell.Length == 0)
            {
                isQuoted = true;
            }
            else if (letter == separator)
            {
                EndCell();
            }
            else if (letter is '\n' or '\r')
            {
                i += letter == '\r' && i + 1 < text.Length && text[i + 1] == '\n' ? 1 : 0;
                EndRow();
            }
            else
            {
                cell.Append(letter);
            }
        }

        if (cell.Length > 0 || row.Count > 0)
        {
            EndRow();
        }

        return new CsvTable(rows);

        void EndCell()
        {
            row.Add(cell.ToString());
            cell.Clear();
        }

        void EndRow()
        {
            EndCell();
            rows.Add(row);
            row = [];
        }
    }

    public bool IsNumber(int column)
    {
        return _isNumber[column];
    }

    public object? Value(int row, int column)
    {
        string text = Cell(Rows[row], column);
        return text.Length == 0 ? null
            : _isNumber[column] && PlainNumber().IsMatch(text) ? double.Parse(text, CultureInfo.InvariantCulture)
            : text;
    }

    private static string Cell(IReadOnlyList<string> row, int column)
    {
        return column < row.Count ? row[column] : "";
    }

    /// <summary>Many countries use semicolons, because their numbers have a comma.</summary>
    private static char SeparatorOf(string text)
    {
        int end = text.AsSpan().IndexOfAny('\r', '\n');
        string first = end < 0 ? text : text[..end];
        return new[] { ',', ';', '\t' }.MaxBy(letter => first.Count(other => other == letter));
    }

    // Excel keeps 15 digits. Longer ones, such as card numbers, would change.
    [GeneratedRegex(@"^-?(?:0|[1-9]\d{0,8})(?:\.\d{1,6})?$|^-?[1-9]\d{0,14}$")]
    private static partial Regex PlainNumber();
}
