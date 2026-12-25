using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

namespace SnapStack.Core;

internal static class CompositionEngine
{
    internal static Bitmap Render(IReadOnlyList<Bitmap> images, StyleOptions options, Size? preview = null)
    {
        var s = options.Validated();
        var plan = LayoutEngine.Plan(images.Select(x => x.Size).ToArray(), s);
        Size output = plan.Output(s.Scale);
        if (preview is null) Limits.Output(output);
        else output = Geometry.Scale(output, Geometry.Fit(output, preview.Value.Width, preview.Value.Height));
        Limits.Output(output);
        var result = new Bitmap(output.Width, output.Height, PixelFormat.Format32bppArgb);
        try
        {
            using var g = Graphics.FromImage(result);
            var background = s.ResolveColor(images[0].GetPixel(0, 0));
            g.Clear(background);
            bool dark = background.A > 0 && background.GetBrightness() < .5;
            Color ink = dark ? Color.FromArgb(244, 245, 252) : Color.FromArgb(30, 34, 48);
            Color line = dark ? Color.FromArgb(93, 99, 116) : Color.FromArgb(197, 202, 215);
            using var edge = new Pen(line, 1);
            using var inkBrush = new SolidBrush(ink);
            using var wrap = new ImageAttributes();
            wrap.SetWrapMode(WrapMode.TileFlipXY);
            double scale = (double)(plan.Size.Width >= plan.Size.Height ? output.Width : output.Height) /
                Math.Max(plan.Size.Width, plan.Size.Height);
            int P(int value) => (int)Math.Round(value * scale, MidpointRounding.AwayFromZero);
            Rectangle Target(Rectangle r) => new(P(r.X), P(r.Y), Math.Max(1, P(r.Right) - P(r.X)),
                Math.Max(1, P(r.Bottom) - P(r.Y)));
            g.InterpolationMode = scale < 1 ? InterpolationMode.HighQualityBicubic : InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            for (int i = 0; i < images.Count; i++)
            {
                var dest = Target(plan.Images[i]);
                var image = images[i];
                int radius = Math.Min(P(s.Radius), Math.Min(dest.Width, dest.Height) / 2);
                using var path = radius > 0 ? Rounded(dest, radius) : null;
                if (path != null) g.SetClip(path);
                if (image.Size == dest.Size)
                    g.DrawImageUnscaled(image, dest.Location);
                else
                    g.DrawImage(image, dest, 0, 0, image.Width, image.Height, GraphicsUnit.Pixel, wrap);
                if (path != null) g.ResetClip();
                if (!s.Border || dest.Width < 2 || dest.Height < 2) continue;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                if (path != null) g.DrawPath(edge, path);
                else g.DrawRectangle(edge, dest.X, dest.Y, dest.Width - 1, dest.Height - 1);
                g.SmoothingMode = SmoothingMode.None;
            }
            g.PixelOffsetMode = PixelOffsetMode.Default;
            if (plan.Divider is { } divider)
                g.DrawLine(edge, P(divider.From.X), P(divider.From.Y), P(divider.To.X), P(divider.To.Y));
            if (plan.Labels != null)
            {
                using var font = new Font("Segoe UI", Math.Max(1, P(16)), FontStyle.Bold, GraphicsUnit.Pixel);
                using var fmt = new StringFormat
                {
                    Alignment = StringAlignment.Center,
                    LineAlignment = StringAlignment.Center,
                    FormatFlags = StringFormatFlags.NoWrap,
                    Trimming = StringTrimming.EllipsisCharacter
                };
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                for (int i = 0; i < 2; i++)
                    g.DrawString(i == 0 ? s.FirstLabel : s.SecondLabel, font, inkBrush, Target(plan.Labels[i]), fmt);
            }
            return result;
        }
        catch { result.Dispose(); throw; }
    }

    private static GraphicsPath Rounded(Rectangle r, int radius)
    {
        var path = new GraphicsPath();
        int d = 2 * radius;
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
