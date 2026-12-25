using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace SnapStack.Core;

// Small, locally drawn examples. No screen access, network request or image files.
internal static class Samples
{
    internal static Bitmap Code()
    {
        var image = new Bitmap(620, 234);
        using var g = Canvas(image, "#191D2B");
        using var code = Face(18, mono: true);
        using var label = Face(15, true);
        Fill(g, "#242939", 0, 0, 620, 46);
        Fill(g, "#877CFF", 0, 43, 155, 3);
        Text(g, "JS", label, "#F5CD70", 20, 13);
        Text(g, "totals.js", label, "#E4E7F7", 54, 13);
        Text(g, "checkout  /  src", label, "#A0AAC3", 475, 13);
        for (int i = 0; i < 5; i++) Text(g, (i + 1).ToString(), code, "#828CAA", 22, 65 + 29 * i);
        Text(g, "function", code, "#B6A5FF", 60, 65);
        Text(g, "subtotal", code, "#83D2FF", 150, 65);
        Text(g, "(items) {", code, "#EDF0FE", 232, 65);
        Fill(g, "#392937", 54, 92, 545, 29);
        Text(g, "return", code, "#B6A5FF", 82, 94);
        Text(g, "items.reduce((sum, item) =>", code, "#EDF0FE", 152, 94);
        Fill(g, "#FE889C", 155, 116, 50, 2);
        Text(g, "sum + item.price, 0);", code, "#EDF0FE", 104, 123);
        Text(g, "}", code, "#EDF0FE", 60, 152);
        Text(g, "subtotal();", code, "#83D2FF", 60, 181);
        return image;
    }

    internal static Bitmap Error()
    {
        var image = new Bitmap(620, 136);
        using var g = Canvas(image, "#FFF1F2");
        using var label = Face(16, true);
        using var mono = Face(15, mono: true);
        Fill(g, "#E6546C", 0, 0, 5, 136);
        Text(g, "TypeError", label, "#B91D3E", 23, 16);
        Text(g, "Cannot read properties of undefined (reading 'reduce')", mono, "#562936", 24, 50);
        Text(g, "at subtotal (totals.js:2:16)", mono, "#825464", 24, 84);
        return image;
    }

    internal static Bitmap Conversation()
    {
        var image = new Bitmap(540, 304);
        using var g = Canvas(image, "#FFFFFF");
        using var title = Face(16, true);
        using var body = Face(17);
        string[] messages = ["Is the prototype ready to review?", "I updated the file names.", "The old draft is in the archive.", "Yes, let's review it at 3 pm."];
        for (int i = 0; i < messages.Length; i++)
        {
            int y = i * 76;
            Fill(g, i % 2 == 0 ? "#F4F5FB" : "#EEF9F6", 0, y, 540, 76);
            Text(g, i % 2 == 0 ? "Sam" : "Rae", title, i % 2 == 0 ? "#5843BF" : "#086B58", 20, y + 11);
            Text(g, messages[i], body, "#22293B", 20, y + 36);
        }
        return image;
    }

    internal static Bitmap Card(bool revised)
    {
        var image = new Bitmap(346, 180);
        using var g = Canvas(image, revised ? "#FFFFFF" : "#EFF1F4");
        using var h = Face(21, true);
        using var p = Face(15);
        using var b = Face(15, true);
        Text(g, "Project brief", h, "#22273C", 22, 19);
        Text(g, "Share a read-only copy with the team.", p, "#525C70", 22, 60);
        Fill(g, revised ? "#5545CE" : "#D0D6E1", 24, 110, revised ? 296 : 113, 44);
        Text(g, revised ? "Copy share link" : "Share", b, revised ? "#FFFFFF" : "#34384B", revised ? 117 : 57, 122);
        return image;
    }

    private static Graphics Canvas(Bitmap image, string hex)
    {
        var g = Graphics.FromImage(image);
        g.Clear(ColorTranslator.FromHtml(hex));
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        return g;
    }

    private static Font Face(int size, bool bold = false, bool mono = false) =>
        new(mono ? "Consolas" : "Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);

    private static void Text(Graphics g, string value, Font font, string color, int x, int y)
    {
        using var brush = new SolidBrush(ColorTranslator.FromHtml(color));
        g.DrawString(value, font, brush, x, y, StringFormat.GenericTypographic);
    }

    private static void Fill(Graphics g, string color, int x, int y, int w, int h)
    {
        using var brush = new SolidBrush(ColorTranslator.FromHtml(color));
        g.FillRectangle(brush, x, y, w, h);
    }
}
