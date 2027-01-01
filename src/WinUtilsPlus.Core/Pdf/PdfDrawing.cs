namespace WinUtilsPlus.Core.Pdf;

/// <summary>Shows pages as pictures, and adds marks to them.</summary>
public static unsafe class PdfDrawing
{
    // Large enough that rounding to whole units doesn't show.
    private const int Units = 100_000;

    /// <summary>Draws the page with its marks, as large as fits in the given space.</summary>
    public static PdfPicture Draw(PdfPage page, int maxWidth, int maxHeight)
    {
        (double width, double height) = page.Source.SizeOf(page.Index, page.Turns);
        double scale = Math.Min(maxWidth / width, maxHeight / height);
        int pixelsWide = Math.Clamp((int)Math.Round(width * scale), 1, maxWidth);
        int pixelsHigh = Math.Clamp((int)Math.Round(height * scale), 1, maxHeight);
        byte[] pixels = new byte[pixelsWide * pixelsHigh * 4];
        lock (Pdfium.Gate)
        {
            ObjectDisposedException.ThrowIf(page.Source.Document == 0, page.Source);
            nint open = Pdfium.FPDF_LoadPage(page.Source.Document, page.Index);
            if (open == 0)
            {
                throw new JobException(JobProblem.Damaged);
            }

            int before = Pdfium.FPDFPage_GetRotation(open);
            try
            {
                Apply(page.Source.Document, open, page);
                fixed (byte* start = pixels)
                {
                    nint bitmap = Pdfium.FPDFBitmap_CreateEx(pixelsWide, pixelsHigh, Pdfium.BitmapBgrx, start, pixelsWide * 4);
                    _ = Pdfium.FPDFBitmap_FillRect(bitmap, 0, 0, pixelsWide, pixelsHigh, 0xFFFFFFFF);
                    Pdfium.FPDF_RenderPageBitmap(bitmap, open, 0, 0, pixelsWide, pixelsHigh, 0, Pdfium.DrawAnnotations);
                    Pdfium.FPDFBitmap_Destroy(bitmap);
                }
            }
            finally
            {
                // The marks go away with the page, but turning it would stay.
                Pdfium.FPDFPage_SetRotation(open, before);
                Pdfium.FPDF_ClosePage(open);
            }
        }

        for (int i = 3; i < pixels.Length; i += 4)
        {
            pixels[i] = byte.MaxValue;
        }

        return new PdfPicture(pixelsWide, pixelsHigh, pixels);
    }

    /// <summary>Puts the marks on an open page and turns it. Hold the gate.</summary>
    internal static void Apply(nint document, nint open, PdfPage page)
    {
        int original = Pdfium.FPDFPage_GetRotation(open);

        // Read this first. It changes as soon as the page turns.
        (double upright, double side) = page.Source.SizeOf(page.Index);
        foreach (PdfMark mark in page.Marks)
        {
            Pdfium.FPDFPage_SetRotation(open, (original + mark.Turns) % 4);
            (double width, double height) = mark.Turns % 2 == 0 ? (upright, side) : (side, upright);
            Add(document, open, mark, Map.For(open, width, height));
        }

        Pdfium.FPDFPage_SetRotation(open, (original + page.Turns) % 4);
    }

    private static void Add(nint document, nint open, PdfMark mark, Map map)
    {
        switch (mark)
        {
            case PdfText { Picture: PdfPicture picture } text:
                double width = text.PictureHeight * picture.Width / picture.Height;
                AddPicture(document, open, map, text.X, text.Y, width, text.PictureHeight, picture);
                break;
            case PdfText text:
                AddText(document, open, map, text);
                break;
            case PdfImage image:
                AddPicture(document, open, map, image.X, image.Y, image.Width, image.Height, image.Picture);
                break;
            case PdfInk { Points.Count: > 0 } ink:
                AddInk(open, map, ink);
                break;
            default:
                break;
        }
    }

    private static void AddText(nint document, nint open, Map map, PdfText text)
    {
        double baseline = text.Y + (text.Size * PdfText.Ascent);
        foreach (string line in text.Text.ReplaceLineEndings("\n").Split('\n'))
        {
            if (line.Length > 0)
            {
                nint item = Pdfium.FPDFPageObj_NewTextObj(document, "Helvetica", (float)text.Size);
                _ = Pdfium.FPDFText_SetText(item, line);
                _ = Pdfium.FPDFPageObj_SetFillColor(item, text.Color.Red, text.Color.Green, text.Color.Blue, byte.MaxValue);
                PdfPoint start = map.At(text.X, baseline);
                Pdfium.FPDFPageObj_Transform(item, map.Right.X, map.Right.Y, -map.Down.X, -map.Down.Y, start.X, start.Y);
                Insert(open, item);
            }

            baseline += text.Size * PdfText.LineHeight;
        }
    }

    private static void AddPicture(
        nint document, nint open, Map map, double x, double y, double width, double height, PdfPicture picture)
    {
        nint item = Pdfium.FPDFPageObj_NewImageObj(document);
        fixed (byte* start = picture.Pixels)
        {
            nint bitmap = Pdfium.FPDFBitmap_CreateEx(picture.Width, picture.Height, Pdfium.BitmapBgra, start, picture.Width * 4);
            _ = Pdfium.FPDFImageObj_SetBitmap(&open, 1, item, bitmap);
            Pdfium.FPDFBitmap_Destroy(bitmap);
        }

        PdfPoint corner = map.At(x, y + height);
        Pdfium.FPDFPageObj_Transform(
            item, map.Right.X * width, map.Right.Y * width, -map.Down.X * height, -map.Down.Y * height, corner.X, corner.Y);
        Insert(open, item);
    }

    private static void AddInk(nint open, Map map, PdfInk ink)
    {
        PdfPoint start = map.At(ink.Points[0].X, ink.Points[0].Y);
        nint path = Pdfium.FPDFPageObj_CreateNewPath((float)start.X, (float)start.Y);
        foreach (PdfPoint point in ink.Points.Count == 1 ? ink.Points : ink.Points.Skip(1))
        {
            PdfPoint next = map.At(point.X, point.Y);
            _ = Pdfium.FPDFPath_LineTo(path, (float)next.X, (float)next.Y);
        }

        _ = Pdfium.FPDFPageObj_SetStrokeColor(path, ink.Color.Red, ink.Color.Green, ink.Color.Blue, byte.MaxValue);
        _ = Pdfium.FPDFPageObj_SetStrokeWidth(path, (float)ink.Width);
        _ = Pdfium.FPDFPageObj_SetLineCap(path, Pdfium.Round);
        _ = Pdfium.FPDFPageObj_SetLineJoin(path, Pdfium.Round);
        _ = Pdfium.FPDFPath_SetDrawMode(path, 0, 1);
        Insert(open, path);
    }

    private static void Insert(nint open, nint item)
    {
        if (Pdfium.FPDFPage_InsertObject(open, item) == 0)
        {
            Pdfium.FPDFPageObj_Destroy(item);
            throw new JobException(JobProblem.Unknown);
        }
    }

    /// <summary>Turns places on the shown page into places inside the PDF, which may be turned or cropped.</summary>
    private readonly record struct Map(PdfPoint Start, PdfPoint Right, PdfPoint Down)
    {
        public static Map For(nint open, double width, double height)
        {
            PdfPoint start = Read(open, 0, 0);
            PdfPoint right = Read(open, Units, 0);
            PdfPoint down = Read(open, 0, Units);
            return new Map(
                start,
                new PdfPoint((right.X - start.X) / width, (right.Y - start.Y) / width),
                new PdfPoint((down.X - start.X) / height, (down.Y - start.Y) / height));
        }

        public PdfPoint At(double x, double y)
        {
            return new PdfPoint(Start.X + (Right.X * x) + (Down.X * y), Start.Y + (Right.Y * x) + (Down.Y * y));
        }

        private static PdfPoint Read(nint open, int x, int y)
        {
            double pageX;
            double pageY;
            _ = Pdfium.FPDF_DeviceToPage(open, 0, 0, Units, Units, 0, x, y, &pageX, &pageY);
            return new PdfPoint(pageX, pageY);
        }
    }
}
