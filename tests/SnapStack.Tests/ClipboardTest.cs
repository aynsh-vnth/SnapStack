using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Interop;
using SnapStack.Core;
using SnapStack.Windows;
using static SnapStack.Tests.Program;

namespace SnapStack.Tests;

// Explicit opt-in only. The previous clipboard content is never read.
internal static class ClipboardTest
{
    [DllImport("user32.dll")]
    private static extern bool OpenClipboard(nint owner);
    [DllImport("user32.dll")]
    private static extern bool CloseClipboard();
    [DllImport("user32.dll")]
    private static extern nint GetClipboardData(uint format);
    [DllImport("kernel32.dll")]
    private static extern nint GlobalLock(nint data);
    [DllImport("kernel32.dll")]
    private static extern bool GlobalUnlock(nint data);

    internal static int Run()
    {
        try
        {
            using var window = new HwndSource(new HwndSourceParameters("SnapStack clipboard test")
                { Width = 0, Height = 0, ParentWindow = -3, WindowStyle = 0 });
            using var sample = Flat(53, 42, Color.FromArgb(0, 0, 0, 0));
            sample.SetPixel(1, 0, Color.Red);
            sample.SetPixel(13, 41, Color.Lime);
            sample.SetPixel(18, 13, Color.FromArgb(150, 5, 6, 7));
            ImageClipboard.Copy(window.Handle, sample);
            using var result = ImageClipboard.Paste();
            Equal(sample.Size, result.Size);
            Pixel(result, 1, 0, Color.Red);
            Pixel(result, 13, 41, Color.Lime);
            Equal((byte)0, result.GetPixel(2, 2).A);
            Equal((byte)150, result.GetPixel(18, 13).A);
            Console.WriteLine("PASS Windows PNG clipboard round trip, including alpha");
            Check(OpenClipboard(window.Handle));
            try
            {
                var dib = GetClipboardData(8);
                Check(dib != 0);
                nint bytes = GlobalLock(dib);
                try
                {
                    Check(bytes != 0);
                    Equal(sample.Width, Marshal.ReadInt32(bytes, 4));
                    Equal(sample.Height, Marshal.ReadInt32(bytes, 8));
                    Equal((short)24, Marshal.ReadInt16(bytes, 14));
                    Equal((byte)255, Marshal.ReadByte(bytes, 40 + 13 * 3 + 1));
                    Equal((byte)0, Marshal.ReadByte(bytes, 40 + 13 * 3 + 2));
                    Equal((byte)255, Marshal.ReadByte(bytes, 40 + 41 * 160 + 1 * 3 + 2));
                    Equal((byte)255, Marshal.ReadByte(bytes, 40 + 7 * 3));
                }
                finally { GlobalUnlock(dib); }
            }
            finally { CloseClipboard(); }
            Console.WriteLine("PASS Windows DIB compatibility, bottom-up stride and white background");
            foreach (int busy in new[] { 90, 650 })
            {
                using var signal = new ManualResetEventSlim();
                bool locked = false;
                var other = new Thread(() =>
                {
                    locked = OpenClipboard(0);
                    signal.Set();
                    if (locked) { Thread.Sleep(busy); CloseClipboard(); }
                });
                other.Start();
                signal.Wait();
                Check(locked, "Couldn't acquire the test lock.");
                bool copied = true;
                try { ImageClipboard.Copy(window.Handle, sample); }
                catch (InvalidOperationException) { copied = false; }
                other.Join();
                Equal(busy == 90, copied);
            }
            Console.WriteLine("PASS temporary clipboard lock recovery and bounded failure");
            using var code = Samples.Code();
            using var error = Samples.Error();
            using var output = CompositionEngine.Render([code, error], new() { Layout = Core.LayoutKind.Vertical });
            ImageClipboard.Copy(window.Handle, output);
            using var pasted = ImageClipboard.Paste();
            Equal(output.Size, pasted.Size);
            Pixel(pasted, 30, 30, output.GetPixel(30, 30));
            Pixel(pasted, 20, output.Height - 22, output.GetPixel(20, output.Height - 22));
            Console.WriteLine("PASS composite copied and read back");
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
