using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PixelFormat = System.Drawing.Imaging.PixelFormat;

namespace SnapStack.Core;

internal static class ImageFiles
{
    internal static string FileName(DateTime local, ExportKind kind) => "SnapStack_" +
        local.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture) +
        (kind == ExportKind.Jpeg ? ".jpg" : ".png");

    internal static Bitmap Read(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        return Decode(stream);
    }

    internal static Bitmap Decode(Stream stream)
    {
        if (stream.CanSeek && stream.Length > 96 * 1024 * 1024)
            throw new InvalidOperationException("Choose an encoded image smaller than 96 MB.");
        var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation |
            BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None);
        if (decoder is not (PngBitmapDecoder or JpegBitmapDecoder or BmpBitmapDecoder))
            throw new InvalidDataException("Choose a PNG, JPEG or BMP image.");
        var frame = decoder.Frames[0];
        var image = ToBitmap(frame);
        if (decoder is JpegBitmapDecoder)
        {
            try
            {
                if (frame.Metadata is BitmapMetadata metadata &&
                    metadata.GetQuery("/app1/ifd/{ushort=274}") is ushort value)
                    image.RotateFlip(value switch
                    {
                        2 => RotateFlipType.RotateNoneFlipX,
                        3 => RotateFlipType.Rotate180FlipNone,
                        4 => RotateFlipType.RotateNoneFlipY,
                        5 => RotateFlipType.Rotate90FlipX,
                        6 => RotateFlipType.Rotate90FlipNone,
                        7 => RotateFlipType.Rotate270FlipX,
                        8 => RotateFlipType.Rotate270FlipNone,
                        _ => RotateFlipType.RotateNoneFlipNone
                    });
            }
            catch (Exception ex) when (ex is NotSupportedException or ArgumentException or FileFormatException)
            { /* An optional orientation tag must not prevent decoding. */ }
        }
        return image;
    }

    internal static Bitmap ToBitmap(BitmapSource source)
    {
        var size = new Size(source.PixelWidth, source.PixelHeight);
        Limits.Source(size);
        var converted = source.Format == PixelFormats.Bgra32 ? source :
            new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        var bitmap = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppArgb);
        try
        {
            var data = bitmap.LockBits(new Rectangle(Point.Empty, size), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            try { converted.CopyPixels(System.Windows.Int32Rect.Empty, data.Scan0, data.Stride * data.Height, data.Stride); }
            finally { bitmap.UnlockBits(data); }
            return bitmap;
        }
        catch { bitmap.Dispose(); throw; }
    }

    internal static BitmapSource Source(Bitmap bitmap, int maxWidth = int.MaxValue, int maxHeight = int.MaxValue)
    {
        double fit = Geometry.Fit(bitmap.Size, maxWidth, maxHeight);
        if (fit < 1)
        {
            var size = Geometry.Scale(bitmap.Size, fit);
            using var small = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(small))
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
                g.DrawImage(bitmap, new Rectangle(Point.Empty, size));
            }
            return Source(small);
        }
        bool opaque = bitmap.PixelFormat == PixelFormat.Format32bppRgb;
        var bits = bitmap.LockBits(new Rectangle(Point.Empty, bitmap.Size), ImageLockMode.ReadOnly,
            opaque ? PixelFormat.Format32bppRgb : PixelFormat.Format32bppArgb);
        try
        {
            var src = BitmapSource.Create(bitmap.Width, bitmap.Height, 96, 96,
                opaque ? PixelFormats.Bgr32 : PixelFormats.Bgra32, null, bits.Scan0, bits.Stride * bits.Height, bits.Stride);
            src.Freeze();
            return src;
        }
        finally { bitmap.UnlockBits(bits); }
    }

    internal static Bitmap Opaque(Bitmap source)
    {
        var copy = new Bitmap(source.Width, source.Height, PixelFormat.Format24bppRgb);
        try
        {
            using var g = Graphics.FromImage(copy);
            g.Clear(System.Drawing.Color.White);
            g.DrawImageUnscaled(source, 0, 0);
            return copy;
        }
        catch { copy.Dispose(); throw; }
    }

    internal static void Write(Bitmap bitmap, string path, ExportKind format, bool confirmedOverwrite)
    {
        string full = Path.GetFullPath(path);
        string temp = Path.Combine(Path.GetDirectoryName(full)!, $".snapstack-{Guid.NewGuid():N}.tmp");
        try
        {
            using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                if (format == ExportKind.Jpeg)
                {
                    using var white = Opaque(bitmap);
                    var jpeg = ImageCodecInfo.GetImageEncoders().First(x => x.FormatID == ImageFormat.Jpeg.Guid);
                    using var parameters = new EncoderParameters(1);
                    parameters.Param[0] = new EncoderParameter(Encoder.Quality, 95L);
                    white.Save(file, jpeg, parameters);
                }
                else bitmap.Save(file, ImageFormat.Png);
                file.Flush(true);
            }
            File.Move(temp, full, confirmedOverwrite);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
