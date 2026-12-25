using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace SnapStack.Core;

internal enum Tool { GapHorizontal, GapVertical, Redact, Outline, Arrow, Label }

internal readonly record struct Edit(Tool Tool, Rectangle Area, MarkerKind Marker, Color Cover,
    string? Label = null, bool ReverseX = false, bool ReverseY = false)
{
    internal static Edit FromDrag(Tool tool, Point from, Point to, Size image, MarkerKind marker, Color color, string? label = null)
    {
        if (tool == Tool.GapHorizontal) { from.X = 0; to.X = image.Width; }
        if (tool == Tool.GapVertical) { from.Y = 0; to.Y = image.Height; }
        if (tool == Tool.Arrow)
        {
            if (Math.Abs(to.X - from.X) < 8 && Math.Abs(to.Y - from.Y) >= 24)
                (from.X, to.X) = (from.X - 12, from.X + 12);
            if (Math.Abs(to.Y - from.Y) < 8 && Math.Abs(to.X - from.X) >= 24)
                (from.Y, to.Y) = (from.Y - 12, from.Y + 12);
        }
        return new(tool, Geometry.Selection(from, to, new Rectangle(Point.Empty, image), 1), marker,
            Color.FromArgb(255, color.R, color.G, color.B), tool == Tool.Label ? label : null,
            from.X > to.X, from.Y > to.Y);
    }

    internal bool Horizontal => Tool == Tool.GapHorizontal;
    internal bool IsCut => Tool is Tool.GapHorizontal or Tool.GapVertical;
    internal int Start => Horizontal ? Area.Top : Area.Left;
    internal int Length => Horizontal ? Area.Height : Area.Width;
    internal int Axis(Size size) => Horizontal ? size.Height : size.Width;
    internal int Separator(Size size) => Start == 0 || Start + Length == Axis(size) ? 0 : Math.Min(9, Length - 1);

    internal Size ResultSize(Size size)
    {
        if (Area.Width < 1 || Area.Height < 1 || !new Rectangle(Point.Empty, size).Contains(Area))
            throw new InvalidOperationException("Drag inside the selected region.");
        if (Tool == Tool.Label && string.IsNullOrWhiteSpace(Label))
            throw new InvalidOperationException("Enter the label text.");
        if (Tool == Tool.Label && (Area.Width < 18 || Area.Height < 12))
            throw new InvalidOperationException("Draw a label at least 18 × 12 pixels.");
        if (!IsCut) return size;
        if (Length < 2 || Length >= Axis(size))
            throw new InvalidOperationException("Cut at least two pixels and keep part of the image.");
        int removed = Length - Separator(size);
        return Horizontal ? new(size.Width, size.Height - removed) : new(size.Width - removed, size.Height);
    }

    internal Bitmap Render(Bitmap source)
    {
        Size size = ResultSize(source.Size);
        var output = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppArgb);
        try
        {
            using var g = Graphics.FromImage(output);
            g.CompositingMode = CompositingMode.SourceCopy;
            if (!IsCut)
            {
                g.DrawImageUnscaled(source, 0, 0);
                if (Tool == Tool.Redact)
                {
                    using var brush = new SolidBrush(Color.FromArgb(255, Cover.R, Cover.G, Cover.B));
                    g.FillRectangle(brush, Area);
                }
                else
                {
                    g.CompositingMode = CompositingMode.SourceOver;
                    DrawAnnotation(g);
                }
                return output;
            }

            int split = Separator(source.Size), after = Start + Length;
            if (Start > 0)
            {
                var before = Horizontal ? new Rectangle(0, 0, size.Width, Start) : new Rectangle(0, 0, Start, size.Height);
                g.DrawImage(source, before, before, GraphicsUnit.Pixel);
            }
            if (after < Axis(source.Size))
            {
                var tail = Horizontal
                    ? new Rectangle(0, after, size.Width, source.Height - after)
                    : new Rectangle(after, 0, source.Width - after, size.Height);
                var dest = tail;
                if (Horizontal) dest.Y = Start + split;
                else dest.X = Start + split;
                g.DrawImage(source, dest, tail, GraphicsUnit.Pixel);
            }
            if (split > 0) DrawMarker(g, size, split);
            return output;
        }
        catch { output.Dispose(); throw; }
    }

    internal void DrawAnnotation(Graphics g)
    {
        g.SetClip(Area);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float stroke = Math.Clamp(Math.Max(Area.Width, Area.Height) / 85f, 2f, 8f);
        using var pen = new Pen(Cover, stroke);
        float inset = stroke / 2;
        if (Tool == Tool.Outline)
        {
            g.DrawRectangle(pen, Area.Left + inset, Area.Top + inset,
                Math.Max(1, Area.Width - stroke), Math.Max(1, Area.Height - stroke));
        }
        else if (Tool == Tool.Arrow)
        {
            float pad = Math.Min(stroke * 2, Math.Min(Area.Width, Area.Height) * .25f);
            using var cap = new AdjustableArrowCap(4, 5, true);
            pen.CustomEndCap = cap;
            pen.StartCap = LineCap.Round;
            float x1 = Area.Left + pad, x2 = Area.Right - pad, y1 = Area.Top + pad, y2 = Area.Bottom - pad;
            if (Area.Width <= 24 && Area.Height > 24) x1 = x2 = Area.Left + Area.Width / 2f;
            if (Area.Height <= 24 && Area.Width >= 24) y1 = y2 = Area.Top + Area.Height / 2f;
            g.DrawLine(pen, ReverseX ? x2 : x1, ReverseY ? y2 : y1, ReverseX ? x1 : x2, ReverseY ? y1 : y2);
        }
        else if (Tool == Tool.Label)
        {
            using var background = new SolidBrush(Cover);
            using var foreground = new SolidBrush(Cover.GetBrightness() < .62 ? Color.White : Color.Black);
            g.FillRectangle(background, Area);
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using var format = new StringFormat
            {
                Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center,
                FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter
            };
            using var measure = new Font("Segoe UI", 20, FontStyle.Bold, GraphicsUnit.Pixel);
            float natural = g.MeasureString(Label, measure).Width;
            float height = Math.Min(Area.Height * .6f, 20 * (Area.Width - 6) / Math.Max(1, natural));
            using var font = new Font("Segoe UI", Math.Clamp(height, 8, 48), FontStyle.Bold, GraphicsUnit.Pixel);
            g.DrawString(Label, font, foreground, Area, format);
        }
    }

    private void DrawMarker(Graphics g, Size size, int split)
    {
        int span = Horizontal ? size.Width : size.Height;
        var strip = Horizontal ? new Rectangle(0, Start, span, split) : new Rectangle(Start, 0, split, span);
        g.SetClip(strip);
        using var paper = new SolidBrush(Color.FromArgb(238, 241, 248));
        using var ink = new SolidBrush(Color.FromArgb(91, 99, 130));
        using var pen = new Pen(ink, 1);
        g.FillRectangle(paper, strip);
        using var transpose = Horizontal ? null : new Matrix(0, 1, 1, 0, 0, 0);
        if (transpose != null) g.Transform = transpose;
        int mid = Start + split / 2;
        if (Marker == MarkerKind.Ellipsis && split >= 3 && span >= 18)
        {
            for (int i = -1; i <= 1; i++) g.FillEllipse(ink, span / 2 - 1 + i * 6, mid - 1, 3, 3);
        }
        else if (Marker == MarkerKind.Zigzag && split >= 3)
        {
            int amp = Math.Min(2, (split - 1) / 2);
            for (int x = 0; x < span; x += 12)
            {
                g.DrawLine(pen, x, mid - amp, x + 6, mid + amp);
                g.DrawLine(pen, x + 6, mid + amp, x + 12, mid - amp);
            }
        }
        else
        {
            pen.DashPattern = [5, 4];
            g.DrawLine(pen, 0, mid, span, mid);
        }
    }
}
