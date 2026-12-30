using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SkiaSharp;

namespace FreeformHelper.Tests.TestInfrastructure;

/// <summary>Reads the pixels of a captured BGRA frame.</summary>
internal static class FramePixels
{
    public static SKBitmap Render(Control control)
    {
        using var bitmap = new RenderTargetBitmap(PixelSize.FromSize(control.Bounds.Size, 1));
        bitmap.Render(control);
        using var stream = new MemoryStream();
        bitmap.Save(stream, new PngBitmapEncoderOptions());
        stream.Position = 0;
        return SKBitmap.Decode(stream);
    }

    public static double Luma(byte red, byte green, byte blue) => (0.299 * red) + (0.587 * green) + (0.114 * blue);

    /// <summary>Counts the light pixels near the bottom of the window, where the open console draws its lines.</summary>
    public static int CountBrightPixelsInConsoleBody(ILockedFramebuffer locked)
    {
        var rowBytes = locked.RowBytes;
        var width = locked.Size.Width;
        var height = locked.Size.Height;
        var startY = Math.Max(0, height - 150);
        var endY = Math.Max(startY + 1, height - 20);
        var startX = 24;
        var endX = Math.Max(startX + 1, width - 24);
        var brightCount = 0;
        var bytes = new byte[rowBytes * height];
        Marshal.Copy(locked.Address, bytes, 0, bytes.Length);

        for (var y = startY; y < endY; y++)
        {
            for (var x = startX; x < endX; x++)
            {
                var offset = (y * rowBytes) + (x * 4);
                if (Luma(bytes[offset + 2], bytes[offset + 1], bytes[offset]) >= 175)
                {
                    brightCount++;
                }
            }
        }

        return brightCount;
    }
}
