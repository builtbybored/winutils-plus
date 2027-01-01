using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml.Media.Imaging;
using WinUtilsPlus.Core.Pdf;

namespace WinUtilsPlus.App.Controls;

internal static class PdfPictures
{
    public static WriteableBitmap Show(PdfPicture picture)
    {
        // The screen expects colors to be darkened by how see-through they are.
        byte[] pixels = [.. picture.Pixels];
        for (int i = 0; i < pixels.Length; i += 4)
        {
            int solid = pixels[i + 3];
            if (solid < byte.MaxValue)
            {
                pixels[i] = (byte)(pixels[i] * solid / byte.MaxValue);
                pixels[i + 1] = (byte)(pixels[i + 1] * solid / byte.MaxValue);
                pixels[i + 2] = (byte)(pixels[i + 2] * solid / byte.MaxValue);
            }
        }

        WriteableBitmap bitmap = new(picture.Width, picture.Height);
        pixels.CopyTo(bitmap.PixelBuffer);
        bitmap.Invalidate();
        return bitmap;
    }

    public static async Task<PdfPicture> CaptureAsync(RenderTargetBitmap bitmap)
    {
        byte[] pixels = (await bitmap.GetPixelsAsync()).ToArray();
        for (int i = 0; i < pixels.Length; i += 4)
        {
            int solid = pixels[i + 3];
            if (solid is > 0 and < byte.MaxValue)
            {
                pixels[i] = (byte)Math.Min(byte.MaxValue, pixels[i] * byte.MaxValue / solid);
                pixels[i + 1] = (byte)Math.Min(byte.MaxValue, pixels[i + 1] * byte.MaxValue / solid);
                pixels[i + 2] = (byte)Math.Min(byte.MaxValue, pixels[i + 2] * byte.MaxValue / solid);
            }
        }

        return new PdfPicture(bitmap.PixelWidth, bitmap.PixelHeight, pixels);
    }
}
