using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using WinUtilsPlus.Core.Converting;

namespace WinUtilsPlus.Core.Pdf;

/// <summary>An open PDF that pages can be taken from. The file itself is only read.</summary>
public sealed unsafe class PdfSource : IDisposable
{
    private readonly Stream _stream;
    private readonly bool _isCopy;
    private GCHandle _handle;
    private Pdfium.FileAccess* _access;

    private PdfSource(Stream stream, bool isCopy = false)
    {
        _stream = stream;
        _isCopy = isCopy;
        _handle = GCHandle.Alloc(stream);
        _access = (Pdfium.FileAccess*)NativeMemory.AllocZeroed((nuint)sizeof(Pdfium.FileAccess));
        _access->Length = (uint)stream.Length;
        _access->Read = &ReadBlock;
        _access->Parameter = GCHandle.ToIntPtr(_handle);
        lock (Pdfium.Gate)
        {
            Document = Pdfium.FPDF_LoadCustomDocument(_access, null);
            uint error = Document == 0 ? Pdfium.FPDF_GetLastError() : 0;

            // Some protected files open without a password but don't allow changes. Respect that.
            bool locked = error is Pdfium.ErrorPassword or Pdfium.ErrorSecurity
                || (Document != 0 && Pdfium.FPDF_GetSecurityHandlerRevision(Document) != -1);
            PageCount = Document == 0 ? 0 : Pdfium.FPDF_GetPageCount(Document);
            if (locked || PageCount == 0)
            {
                Dispose();
                throw new JobException(locked ? JobProblem.Protected : JobProblem.Damaged);
            }
        }
    }

    ~PdfSource()
    {
        Release();
    }

    public int PageCount { get; }

    internal nint Document { get; private set; }

    /// <summary>Opens a PDF, or a picture as a PDF with one page for each picture in it.</summary>
    /// <exception cref="JobException">The file can't be opened. The exception says why.</exception>
    public static PdfSource Open(string path, CancellationToken cancel = default)
    {
        if (SelectedFile.KindOf(path) != FileKind.Image)
        {
            return OpenPdf(path);
        }

        MemoryStream pdf = new();
        try
        {
            FileConverter.Default.ConvertTo(path, Formats.Pdf, pdf, cancel);
        }
        catch (JobException error) when (error.Problem == JobProblem.AlreadyInFormat)
        {
            return OpenPdf(path);
        }

        return new PdfSource(pdf);
    }

    internal static PdfSource Open(Stream stream)
    {
        return new PdfSource(stream);
    }

    public IReadOnlyList<PdfPage> AllPages()
    {
        return [.. Enumerable.Range(0, PageCount).Select(index => new PdfPage(this, index))];
    }

    /// <summary>The size in points, 72 to an inch, the way the page is shown.</summary>
    public (double Width, double Height) SizeOf(int index, int turns = 0)
    {
        Pdfium.PageSize size = default;
        lock (Pdfium.Gate)
        {
            ObjectDisposedException.ThrowIf(Document == 0, this);
            _ = Pdfium.FPDF_GetPageSizeByIndexF(Document, index, &size);
        }

        return turns % 2 == 0 ? (size.Width, size.Height) : (size.Height, size.Width);
    }

    /// <summary>A second copy that can be changed without changing what is on screen.</summary>
    internal PdfSource Reopen()
    {
        return new PdfSource(_stream, isCopy: true);
    }

    public void Dispose()
    {
        Release();
        GC.SuppressFinalize(this);
    }

    private static PdfSource OpenPdf(string path)
    {
        FileStream file = FileConverter.Open(path);
        try
        {
            return file.Length > uint.MaxValue ? throw new JobException(JobProblem.NotSupported) : new PdfSource(file);
        }
        catch
        {
            file.Dispose();
            throw;
        }
    }

    private void Release()
    {
        lock (Pdfium.Gate)
        {
            if (Document != 0)
            {
                Pdfium.FPDF_CloseDocument(Document);
                Document = 0;
            }

            if (_access is not null)
            {
                NativeMemory.Free(_access);
                _access = null;
                _handle.Free();
            }
        }

        if (!_isCopy)
        {
            _stream.Dispose();
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int ReadBlock(nint parameter, uint position, byte* buffer, uint size)
    {
        try
        {
            Stream stream = (Stream)GCHandle.FromIntPtr(parameter).Target!;
            stream.Position = position;
            stream.ReadExactly(new Span<byte>(buffer, (int)size));
            return 1;
        }
        catch (Exception)
        {
            // An exception must not travel through the library. Zero tells it that reading failed.
            return 0;
        }
    }
}
