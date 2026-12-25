using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Media.Imaging;
using Bitmap = System.Drawing.Bitmap;

namespace SnapStack.Windows;

internal static class ImageClipboard
{
    private const uint Dib = 8;
    private static readonly uint Png = RegisterClipboardFormat("PNG");

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool OpenClipboard(nint owner);
    [DllImport("user32.dll")]
    private static extern bool CloseClipboard();
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool EmptyClipboard();
    [DllImport("user32.dll", SetLastError = true)]
    private static extern nint SetClipboardData(uint format, nint data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterClipboardFormat(string format);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint GlobalAlloc(uint flags, nuint bytes);
    [DllImport("kernel32.dll")]
    private static extern nint GlobalFree(nint handle);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint GlobalLock(nint handle);
    [DllImport("kernel32.dll")]
    private static extern bool GlobalUnlock(nint handle);

    // PNG retains alpha. A bottom-up, white-backed 24-bit DIB supports traditional Windows apps.
    internal static void Copy(nint owner, Bitmap image)
    {
        if (owner == 0) throw new InvalidOperationException("Clipboard owner unavailable.");
        Limits.Output(image.Size);
        using var png = Encoded(image);
        using var dib = DeviceIndependentBitmap(image);
        int attempt = 0;
        while (!OpenClipboard(owner))
        {
            if (++attempt >= 8) throw Busy();
            Thread.Sleep(12 * attempt);
        }
        try
        {
            if (!EmptyClipboard()) throw Busy();
            // Best effort to keep this item out of Windows clipboard history and roaming sync.
            SetPrivacyFlag("CanIncludeInClipboardHistory");
            SetPrivacyFlag("CanUploadToCloudClipboard");
            bool sentPng = Png != 0 && png.Transfer(Png);
            bool sentDib = dib.Transfer(Dib);
            if (!sentPng && !sentDib) throw new Win32Exception(Marshal.GetLastWin32Error());
        }
        finally { CloseClipboard(); }
    }

    private static void SetPrivacyFlag(string name)
    {
        uint format = RegisterClipboardFormat(name);
        if (format == 0) return;
        using var zero = new Allocation(4);
        zero.Transfer(format);
    }

    private static Allocation Encoded(Bitmap image)
    {
        using var stream = new MemoryStream();
        image.Save(stream, ImageFormat.Png);
        int count = checked((int)stream.Length);
        var block = new Allocation(count);
        try
        {
            block.Fill(p => Marshal.Copy(stream.GetBuffer(), 0, p, count));
            return block;
        }
        catch { block.Dispose(); throw; }
    }

    private static Allocation DeviceIndependentBitmap(Bitmap image)
    {
        using var white = ImageFiles.Opaque(image);
        int width = white.Width, height = white.Height;
        int stride = checked((width * 3 + 3) & ~3);
        int bytes = checked(stride * height);
        var block = new Allocation(40 + bytes);
        try
        {
            block.Fill(pointer =>
            {
                Marshal.WriteInt32(pointer, 0, 40);
                Marshal.WriteInt32(pointer, 4, width);
                Marshal.WriteInt32(pointer, 8, height);
                Marshal.WriteInt16(pointer, 12, 1);
                Marshal.WriteInt16(pointer, 14, 24);
                Marshal.WriteInt32(pointer, 20, bytes);
                var row = new byte[width * 3];
                var data = white.LockBits(new Rectangle(0, 0, width, height),
                    ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
                try
                {
                    for (int y = 0; y < height; y++)
                    {
                        Marshal.Copy(data.Scan0 + y * data.Stride, row, 0, row.Length);
                        Marshal.Copy(row, 0, pointer + 40 + (height - y - 1) * stride, row.Length);
                    }
                }
                finally { white.UnlockBits(data); }
            });
            return block;
        }
        catch { block.Dispose(); throw; }
    }

    internal static Bitmap Paste()
    {
        for (int attempt = 0; attempt < 8; attempt++)
        {
            try
            {
                var data = Clipboard.GetDataObject();
                if (data?.GetData("PNG") is Stream png)
                {
                    using (png)
                    {
                        if (png.CanSeek) png.Position = 0;
                        return ImageFiles.Decode(png);
                    }
                }
                if (data?.GetData(DataFormats.Bitmap) is BitmapSource source)
                {
                    // Classic clipboard bitmaps may leave the alpha byte unset.
                    return ImageFiles.ToBitmap(new FormatConvertedBitmap(source,
                        System.Windows.Media.PixelFormats.Bgr32, null, 0));
                }
                if (data?.GetData(DataFormats.FileDrop) is string[] { Length: 1 } paths)
                    return ImageFiles.Read(paths[0]);
                throw new InvalidOperationException("No image found. Copy a PNG, JPEG, BMP or a screen selection first.");
            }
            catch (COMException) { Thread.Sleep(12 * (attempt + 1)); }
        }
        throw Busy();
    }

    private static InvalidOperationException Busy() =>
        new("Another app is using the clipboard. Try again in a moment.");

    private sealed class Allocation : IDisposable
    {
        private nint _handle;
        internal Allocation(int bytes)
        {
            _handle = GlobalAlloc(0x0042, (nuint)bytes); // GMEM_MOVEABLE | GMEM_ZEROINIT
            if (_handle == 0) throw new OutOfMemoryException();
        }

        internal void Fill(Action<nint> write)
        {
            nint p = GlobalLock(_handle);
            if (p == 0) throw new Win32Exception(Marshal.GetLastWin32Error());
            try { write(p); }
            finally { GlobalUnlock(_handle); }
        }

        internal bool Transfer(uint format)
        {
            if (SetClipboardData(format, _handle) == 0) return false;
            _handle = 0; // Windows owns the allocation after SetClipboardData.
            return true;
        }

        public void Dispose()
        {
            if (_handle != 0) GlobalFree(_handle);
            _handle = 0;
        }
    }
}
