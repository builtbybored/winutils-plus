using System.Runtime.InteropServices;

namespace WinUtilsPlus.Core.Pdf;

/// <summary>The parts of the PDFium library this app uses. It can't do two things at once, so hold <see cref="Gate"/>.</summary>
internal static unsafe partial class Pdfium
{
    public const int ErrorPassword = 4;
    public const int ErrorSecurity = 5;
    public const int BitmapBgrx = 3;
    public const int BitmapBgra = 4;
    public const int DrawAnnotations = 1;
    public const int SaveWhole = 2;
    public const int Round = 1;

    private const string Library = "pdfium";

    static Pdfium()
    {
        FPDF_InitLibrary();
    }

    public static Lock Gate { get; } = new();

    [LibraryImport(Library)]
    private static partial void FPDF_InitLibrary();

    [LibraryImport(Library)]
    public static partial nint FPDF_LoadCustomDocument(FileAccess* access, byte* password);

    [LibraryImport(Library)]
    public static partial nint FPDF_CreateNewDocument();

    [LibraryImport(Library)]
    public static partial void FPDF_CloseDocument(nint document);

    [LibraryImport(Library)]
    public static partial uint FPDF_GetLastError();

    [LibraryImport(Library)]
    public static partial int FPDF_GetSecurityHandlerRevision(nint document);

    [LibraryImport(Library)]
    public static partial int FPDF_GetPageCount(nint document);

    [LibraryImport(Library)]
    public static partial int FPDF_GetPageSizeByIndexF(nint document, int index, PageSize* size);

    [LibraryImport(Library)]
    public static partial nint FPDF_LoadPage(nint document, int index);

    [LibraryImport(Library)]
    public static partial void FPDF_ClosePage(nint page);

    [LibraryImport(Library)]
    public static partial int FPDFPage_GetRotation(nint page);

    [LibraryImport(Library)]
    public static partial void FPDFPage_SetRotation(nint page, int quarterTurns);

    [LibraryImport(Library)]
    public static partial int FPDF_DeviceToPage(
        nint page, int left, int top, int width, int height, int rotate, int x, int y, double* pageX, double* pageY);

    [LibraryImport(Library)]
    public static partial nint FPDFBitmap_CreateEx(int width, int height, int format, void* pixels, int stride);

    [LibraryImport(Library)]
    public static partial int FPDFBitmap_FillRect(nint bitmap, int left, int top, int width, int height, uint color);

    [LibraryImport(Library)]
    public static partial void FPDFBitmap_Destroy(nint bitmap);

    [LibraryImport(Library)]
    public static partial void FPDF_RenderPageBitmap(
        nint bitmap, nint page, int left, int top, int width, int height, int rotate, int flags);

    [LibraryImport(Library)]
    public static partial int FPDF_ImportPagesByIndex(nint to, nint from, int* indexes, uint count, int at);

    [LibraryImport(Library)]
    public static partial int FPDF_MovePages(nint document, int* indexes, uint count, int to);

    [LibraryImport(Library)]
    public static partial int FPDF_SaveAsCopy(nint document, FileWrite* write, uint flags);

    [LibraryImport(Library)]
    public static partial int FPDFPage_InsertObject(nint page, nint item);

    [LibraryImport(Library)]
    public static partial int FPDFPage_GenerateContent(nint page);

    [LibraryImport(Library)]
    public static partial void FPDFPageObj_Destroy(nint item);

    [LibraryImport(Library)]
    public static partial void FPDFPageObj_Transform(nint item, double a, double b, double c, double d, double e, double f);

    [LibraryImport(Library)]
    public static partial int FPDFPageObj_SetFillColor(nint item, uint red, uint green, uint blue, uint alpha);

    [LibraryImport(Library)]
    public static partial int FPDFPageObj_SetStrokeColor(nint item, uint red, uint green, uint blue, uint alpha);

    [LibraryImport(Library)]
    public static partial int FPDFPageObj_SetStrokeWidth(nint item, float width);

    [LibraryImport(Library)]
    public static partial int FPDFPageObj_SetLineJoin(nint item, int join);

    [LibraryImport(Library)]
    public static partial int FPDFPageObj_SetLineCap(nint item, int cap);

    [LibraryImport(Library)]
    public static partial nint FPDFPageObj_CreateNewPath(float x, float y);

    [LibraryImport(Library)]
    public static partial int FPDFPath_LineTo(nint path, float x, float y);

    [LibraryImport(Library)]
    public static partial int FPDFPath_SetDrawMode(nint path, int fill, int stroke);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    public static partial nint FPDFPageObj_NewTextObj(nint document, string font, float size);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf16)]
    public static partial int FPDFText_SetText(nint item, string text);

    [LibraryImport(Library)]
    public static partial nint FPDFPageObj_NewImageObj(nint document);

    [LibraryImport(Library)]
    public static partial int FPDFImageObj_SetBitmap(nint* pages, int count, nint item, nint bitmap);

    [LibraryImport(Library)]
    public static partial nint FPDFText_LoadPage(nint page);

    [LibraryImport(Library)]
    public static partial void FPDFText_ClosePage(nint words);

    [LibraryImport(Library)]
    public static partial int FPDFText_CountChars(nint words);

    [LibraryImport(Library)]
    public static partial int FPDFText_GetText(nint words, int start, int count, char* text);

    [StructLayout(LayoutKind.Sequential)]
    public struct FileAccess
    {
        public uint Length;
        public delegate* unmanaged[Cdecl]<nint, uint, byte*, uint, int> Read;
        public nint Parameter;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct FileWrite
    {
        public int Version;
        public delegate* unmanaged[Cdecl]<FileWrite*, byte*, uint, int> Write;
        public nint Parameter;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PageSize
    {
        public float Width;
        public float Height;
    }
}
