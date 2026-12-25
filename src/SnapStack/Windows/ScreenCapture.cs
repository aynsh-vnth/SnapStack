using System.Drawing;
using System.Drawing.Imaging;

namespace SnapStack.Windows;

internal static class ScreenCapture
{
    internal static Bitmap Freeze(Rectangle bounds)
    {
        Limits.Desktop(bounds.Size);
        var image = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppRgb);
        try
        {
            using var g = Graphics.FromImage(image);
            g.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size, CopyPixelOperation.SourceCopy);
            return image;
        }
        catch { image.Dispose(); throw; }
    }

    internal static Bitmap Crop(Bitmap desktop, Rectangle selection)
    {
        if (!new Rectangle(Point.Empty, desktop.Size).Contains(selection) ||
            selection.Width < 2 || selection.Height < 2)
            throw new InvalidOperationException("Select an area at least 2 × 2 pixels inside the desktop.");
        Limits.Source(selection.Size);
        var crop = new Bitmap(selection.Width, selection.Height, PixelFormat.Format32bppArgb);
        try
        {
            using var g = Graphics.FromImage(crop);
            g.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
            g.DrawImage(desktop, new Rectangle(Point.Empty, selection.Size), selection, GraphicsUnit.Pixel);
            return crop;
        }
        catch { crop.Dispose(); throw; }
    }
}
