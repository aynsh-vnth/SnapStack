using System;
using System.Drawing;
using System.IO;
using SnapStack.Core;

namespace SnapStack.Tests;

internal static class Examples
{
    internal static void Write(string path)
    {
        Directory.CreateDirectory(path);
        void Export(string name, Bitmap[] items, StyleOptions options)
        {
            using var output = CompositionEngine.Render(items, options);
            ImageFiles.Write(output, Path.Combine(path, name + ".png"), ExportKind.Png, true);
            Console.WriteLine($"{name}: {output.Width} × {output.Height}");
        }
        using var code = Samples.Code();
        using var error = Samples.Error();
        using var original = Samples.Conversation();
        using var trimmed = Edit.FromDrag(Tool.GapHorizontal, new Point(0, 76), new Point(0, 228),
            original.Size, MarkerKind.Zigzag, Color.Black).Render(original);
        using var before = Samples.Card(false);
        using var after = Samples.Card(true);
        Export("code-and-error", [code, error], new() { Layout = LayoutKind.Vertical, Radius = 8, Padding = 18 });
        Export("compare", [before, after], new() { Layout = LayoutKind.Compare, Padding = 22, Spacing = 32, Radius = 9, Border = true });
        Export("gap-cut", [original, trimmed], new() { Layout = LayoutKind.Compare, Padding = 20, Spacing = 28, Radius = 8,
            FirstLabel = "Original sample", SecondLabel = "Gap Cut · two messages omitted", Alignment = AlignKind.Start, Border = true });
    }
}
