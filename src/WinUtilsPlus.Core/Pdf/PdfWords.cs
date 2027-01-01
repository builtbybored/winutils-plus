namespace WinUtilsPlus.Core.Pdf;

/// <summary>Reads the words on a page. A scanned page has none.</summary>
internal static unsafe class PdfWords
{
    public static string Read(PdfSource source, int index)
    {
        lock (Pdfium.Gate)
        {
            ObjectDisposedException.ThrowIf(source.Document == 0, source);
            nint page = Pdfium.FPDF_LoadPage(source.Document, index);
            if (page == 0)
            {
                throw new JobException(JobProblem.Damaged);
            }

            nint words = Pdfium.FPDFText_LoadPage(page);
            try
            {
                int count = words == 0 ? 0 : Pdfium.FPDFText_CountChars(words);
                if (count <= 0)
                {
                    return "";
                }

                // Rare letters take two places, and the text ends with a zero.
                char[] text = new char[(count * 2) + 1];
                fixed (char* start = text)
                {
                    int written = Pdfium.FPDFText_GetText(words, 0, count, start);
                    return new string(text, 0, Math.Max(0, written - 1)).ReplaceLineEndings();
                }
            }
            finally
            {
                if (words != 0)
                {
                    Pdfium.FPDFText_ClosePage(words);
                }

                Pdfium.FPDF_ClosePage(page);
            }
        }
    }
}
