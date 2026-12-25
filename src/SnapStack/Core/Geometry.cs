using System.Drawing;

namespace SnapStack.Core;

internal static class Limits
{
    internal const int MaxItems = 24;
    internal const int MaxEdits = 64;
    internal const int MaxSide = 16384;
    internal const long SourcePixels = 16_000_000;
    internal const long SessionPixels = 32_000_000;
    internal const long OutputPixels = 24_000_000;
    internal const long DesktopPixels = 32_000_000;

    internal static long Pixels(Size size) => (long)size.Width * size.Height;
    internal static void Check(Size size, long limit, string message)
    {
        if (size.Width < 1 || size.Height < 1 || size.Width > MaxSide ||
            size.Height > MaxSide || Pixels(size) > limit)
            throw new InvalidOperationException(message);
    }
    internal static void Source(Size size) => Check(size, SourcePixels,
        "Choose a smaller region or image. Each source can be up to 16 megapixels and 16,384 pixels per side.");
    internal static void Output(Size size) => Check(size, OutputPixels,
        "The result exceeds 24 megapixels or 16,384 pixels per side. Reduce output scale, change layout or remove a region.");
    internal static void Desktop(Size size) => Check(size, DesktopPixels,
        "The combined desktop is too large to freeze safely. Reduce the desktop span or import a file instead.");
    internal static void Session(int count, long pixels)
    {
        if (count > MaxItems || pixels > SessionPixels)
            throw new InvalidOperationException("Session limit reached. Use up to 24 regions and 32 megapixels in total. Finish or remove a region first.");
    }
}

internal static class Geometry
{
    internal static Rectangle Selection(Point start, Point end, Rectangle bounds, int minimum = 2)
    {
        int left = Math.Clamp(Math.Min(start.X, end.X), bounds.Left, bounds.Right);
        int top = Math.Clamp(Math.Min(start.Y, end.Y), bounds.Top, bounds.Bottom);
        int right = Math.Clamp(Math.Max(start.X, end.X), bounds.Left, bounds.Right);
        int bottom = Math.Clamp(Math.Max(start.Y, end.Y), bounds.Top, bounds.Bottom);
        return right - left < minimum || bottom - top < minimum
            ? Rectangle.Empty : Rectangle.FromLTRB(left, top, right, bottom);
    }

    internal static Point Pixel(double x, double y, double width, double height, Size pixels) =>
        new(ToPixel(x, width, pixels.Width), ToPixel(y, height, pixels.Height));

    private static int ToPixel(double value, double span, int pixels) => span <= 0 ? 0 :
        (int)Math.Round(Math.Clamp(value / span, 0, 1) * pixels, MidpointRounding.AwayFromZero);

    internal static Point Relative(Point position, Rectangle desktop) =>
        new(Math.Clamp(position.X - desktop.Left, 0, desktop.Width),
            Math.Clamp(position.Y - desktop.Top, 0, desktop.Height));

    internal static Size Scale(Size source, double scale) =>
        new(Math.Max(1, (int)Math.Round(source.Width * scale, MidpointRounding.AwayFromZero)),
            Math.Max(1, (int)Math.Round(source.Height * scale, MidpointRounding.AwayFromZero)));

    internal static double Fit(Size size, int width, int height) =>
        Math.Min(1d, Math.Min((double)width / size.Width, (double)height / size.Height));
}
