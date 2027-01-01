using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace WinUtilsPlus.Core.Converting.Office;

/// <summary>Spreadsheets and CSV.</summary>
public sealed class ExcelConverter : OfficeConverter
{
    private const int MostRows = 1_048_576;
    private const int MostColumns = 16_384;
    private const int OldMostRows = 65_536;
    private const int OldMostColumns = 256;
    private const int RowsAtOnce = 10_000;
    private const int VisibleSheet = -1;

    private static readonly Dictionary<FileFormat, int> Written = new()
    {
        [Formats.Pdf] = 0,
        [Formats.Xlsx] = 51,
        [Formats.Xls] = 56,
        [Formats.Ods] = 60,
        [Formats.Csv] = 62,
    };

    public override IReadOnlyCollection<FileFormat> Reads { get; } = [Formats.Xlsx, Formats.Xls, Formats.Ods, Formats.Csv];

    public override IReadOnlyCollection<FileFormat> Writes => Written.Keys;

    [SupportedOSPlatform("windows")]
    private protected override OfficeApp App { get; } = new("Excel", "EXCEL", "XLMAIN", app => app.Workbooks);

    /// <summary>CSV holds one sheet, so each sheet gets a file.</summary>
    internal override bool MakesParts(FileFormat to)
    {
        return to == Formats.Csv;
    }

    [SupportedOSPlatform("windows")]
    private protected override IReadOnlyList<ResultPart> Save(dynamic app, string copy, FileFormat from, FileFormat to, string folder)
    {
        app.DisplayAlerts = false;
        app.ScreenUpdating = false;
        dynamic book = from == Formats.Csv
            ? app.Workbooks.Add(-4167)
            : app.Workbooks.Open(
                Filename: copy,
                UpdateLinks: 0,
                ReadOnly: true,
                Password: NotThePassword,
                IgnoreReadOnlyRecommended: true,
                AddToMru: false);
        try
        {
            if (from == Formats.Csv)
            {
                Fill(book.Worksheets[1], CsvTable.Read(SafeCopy.ReadText(copy)), to);
            }

            if (to == Formats.Csv)
            {
                return SaveSheets(app, book, folder);
            }

            string result = Path.Combine(folder, $"result{to.Extension}");
            if (to == Formats.Pdf)
            {
                book.ExportAsFixedFormat(Type: 0, Filename: result, OpenAfterPublish: false);
            }
            else
            {
                book.CheckCompatibility = false;
                book.SaveAs(Filename: result, FileFormat: Written[to], AddToMru: false);
            }

            return [new ResultPart(result)];
        }
        finally
        {
            book.Close(SaveChanges: false);
        }
    }

    [SupportedOSPlatform("windows")]
    private static List<ResultPart> SaveSheets(dynamic app, dynamic book, string folder)
    {
        List<(dynamic Sheet, string Name)> sheets = [];
        foreach (dynamic sheet in book.Worksheets)
        {
            if ((int)sheet.Visible == VisibleSheet && (double)app.WorksheetFunction.CountA(sheet.UsedRange) > 0)
            {
                sheets.Add((sheet, (string)sheet.Name));
            }
        }

        List<ResultPart> parts = [];
        foreach ((dynamic sheet, string name) in sheets)
        {
            string path = Path.Combine(folder, $"result{parts.Count}.csv");
            sheet.Activate();
            book.SaveAs(Filename: path, FileFormat: Written[Formats.Csv], AddToMru: false, Local: false);
            parts.Add(new ResultPart(path, name));
        }

        return parts;
    }

    /// <summary>
    /// Numbers become numbers. Everything else stays as written, because Excel would turn 00123 into 123 and
    /// "MAR1" into a date.
    /// </summary>
    [SupportedOSPlatform("windows")]
    private static void Fill(dynamic sheet, CsvTable table, FileFormat to)
    {
        (int rows, int columns) = to == Formats.Xls ? (OldMostRows, OldMostColumns) : (MostRows, MostColumns);
        if (table.Rows.Count == 0 || table.Rows.Count > rows || table.Columns > columns)
        {
            throw new JobException(table.Rows.Count == 0 ? JobProblem.Damaged : JobProblem.TooLarge);
        }

        for (int column = 0; column < table.Columns; column++)
        {
            if (!table.IsNumber(column))
            {
                sheet.Columns[column + 1].NumberFormat = "@";
            }
        }

        for (int first = 0; first < table.Rows.Count; first += RowsAtOnce)
        {
            int count = Math.Min(RowsAtOnce, table.Rows.Count - first);
            object?[,] values = new object?[count, table.Columns];
            for (int row = 0; row < count; row++)
            {
                for (int column = 0; column < table.Columns; column++)
                {
                    values[row, column] = table.Value(first + row, column);
                }
            }

            sheet.Range[sheet.Cells[first + 1, 1], sheet.Cells[first + count, table.Columns]].Value2 = values;
        }

        sheet.Columns.AutoFit();
        if (to == Formats.Pdf)
        {
            try
            {
                // A wide table is easier to read on one page than cut into strips.
                sheet.PageSetup.Zoom = false;
                sheet.PageSetup.FitToPagesWide = 1;
                sheet.PageSetup.FitToPagesTall = false;
            }
            catch (COMException)
            {
                // Without a printer, Excel can't set up a page. The PDF still works.
            }
        }
    }
}
