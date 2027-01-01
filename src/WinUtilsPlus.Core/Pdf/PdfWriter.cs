using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;

namespace WinUtilsPlus.Core.Pdf;

/// <summary>Saves chosen pages as a new PDF.</summary>
public static unsafe class PdfWriter
{
    /// <param name="folder">Where to save.</param>
    /// <param name="name">The name of the new file, without ".pdf".</param>
    /// <exception cref="JobException">The PDF can't be saved. The exception says why.</exception>
    public static JobResult Save(IReadOnlyList<PdfPage> pages, ResultFolder folder, string name, CancellationToken cancel)
    {
        ArgumentOutOfRangeException.ThrowIfZero(pages.Count);
        return ResultFolder.Guard(folder, () =>
            new JobResult(SafeFileWriter.Save(folder.Open(), name, ".pdf", stream => Write(pages, stream, cancel), cancel)));
    }

    internal static void Write(IReadOnlyList<PdfPage> pages, Stream stream, CancellationToken cancel)
    {
        lock (Pdfium.Gate)
        {
            PdfSource first = pages[0].Source;

            // Bookmarks and forms stay when a file is used whole. If any page was taken out, start from an empty
            // PDF instead, so nothing of the removed page is left inside the new file.
            bool isWhole = pages.Where(page => page.Source == first).Select(page => page.Index).Order()
                .SequenceEqual(Enumerable.Range(0, first.PageCount));
            using PdfSource? copy = isWhole ? first.Reopen() : null;
            nint document = copy?.Document ?? Pdfium.FPDF_CreateNewDocument();
            try
            {
                int[] places = Gather(document, pages, isWhole ? first : null, cancel);
                for (int i = 0; i < pages.Count; i++)
                {
                    cancel.ThrowIfCancellationRequested();
                    if (pages[i].Turns != 0 || pages[i].Marks.Count > 0)
                    {
                        Change(document, places[i], pages[i]);
                    }
                }

                fixed (int* order = places)
                {
                    bool isInOrder = places.SequenceEqual(Enumerable.Range(0, places.Length));
                    Check(isInOrder || Pdfium.FPDF_MovePages(document, order, (uint)places.Length, 0) != 0);
                }

                SaveDocument(document, stream, cancel);
            }
            finally
            {
                if (copy is null)
                {
                    Pdfium.FPDF_CloseDocument(document);
                }
            }
        }
    }

    /// <summary>Writes a document the way the library sees it, with every object in plain sight. Hold the gate.</summary>
    internal static void SaveDocument(nint document, Stream stream, CancellationToken cancel)
    {
        Output output = new(stream, cancel);
        GCHandle handle = GCHandle.Alloc(output);
        try
        {
            Pdfium.FileWrite write = new() { Version = 1, Write = &WriteBlock, Parameter = GCHandle.ToIntPtr(handle) };
            bool saved = Pdfium.FPDF_SaveAsCopy(document, &write, Pdfium.SaveWhole) != 0;
            output.Error?.Throw();
            Check(saved);
        }
        finally
        {
            handle.Free();
        }
    }

    /// <summary>Brings every page into the document, one file at a time so shared fonts and pictures are copied once.</summary>
    /// <returns>Where each page ended up.</returns>
    private static int[] Gather(nint document, IReadOnlyList<PdfPage> pages, PdfSource? present, CancellationToken cancel)
    {
        int[] places = new int[pages.Count];
        int next = present?.PageCount ?? 0;
        foreach (IGrouping<PdfSource, int> group in Enumerable.Range(0, pages.Count).GroupBy(i => pages[i].Source))
        {
            cancel.ThrowIfCancellationRequested();
            if (group.Key == present)
            {
                foreach (int i in group)
                {
                    places[i] = pages[i].Index;
                }

                continue;
            }

            int[] indexes = [.. group.Select(i => pages[i].Index)];
            ObjectDisposedException.ThrowIf(group.Key.Document == 0, group.Key);
            fixed (int* start = indexes)
            {
                Check(Pdfium.FPDF_ImportPagesByIndex(document, group.Key.Document, start, (uint)indexes.Length, next) != 0);
            }

            foreach (int i in group)
            {
                places[i] = next++;
            }
        }

        return places;
    }

    private static void Change(nint document, int place, PdfPage page)
    {
        nint open = Pdfium.FPDF_LoadPage(document, place);
        Check(open != 0);
        try
        {
            PdfDrawing.Apply(document, open, page);
            Check(page.Marks.Count == 0 || Pdfium.FPDFPage_GenerateContent(open) != 0);
        }
        finally
        {
            Pdfium.FPDF_ClosePage(open);
        }
    }

    private static void Check(bool worked)
    {
        if (!worked)
        {
            throw new JobException(JobProblem.Damaged);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int WriteBlock(Pdfium.FileWrite* self, byte* data, uint size)
    {
        Output output = (Output)GCHandle.FromIntPtr(self->Parameter).Target!;
        try
        {
            output.Cancel.ThrowIfCancellationRequested();
            output.Stream.Write(new ReadOnlySpan<byte>(data, (int)size));
            return 1;
        }
        catch (Exception error)
        {
            // An exception must not travel through the library, so keep it for afterwards.
            output.Error = ExceptionDispatchInfo.Capture(error);
            return 0;
        }
    }

    private sealed class Output(Stream stream, CancellationToken cancel)
    {
        public Stream Stream { get; } = stream;

        public CancellationToken Cancel { get; } = cancel;

        public ExceptionDispatchInfo? Error { get; set; }
    }
}
