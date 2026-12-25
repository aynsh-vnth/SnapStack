using System.Drawing;

namespace SnapStack.Core;

internal sealed record Arrangement(Size Size, Rectangle[] Images, Rectangle[]? Labels = null,
    (Point From, Point To)? Divider = null)
{
    internal Size Output(int percent) => Geometry.Scale(Size, percent / 100d);
}

internal static class LayoutEngine
{
    internal static Arrangement Plan(IReadOnlyList<Size> sources, StyleOptions options)
    {
        if (sources.Count is < 1 or > Limits.MaxItems)
            throw new InvalidOperationException("Add at least one region to compose an image.");
        foreach (var size in sources) Limits.Source(size);
        var s = options.Validated();
        return s.Layout switch
        {
            LayoutKind.Vertical => Grid(sources, 1, s),
            LayoutKind.Horizontal => Grid(sources, sources.Count, s),
            LayoutKind.Grid => BestGrid(sources, s, true),
            LayoutKind.Compact => Pack(sources, s, true),
            LayoutKind.Compare => Compare(sources, s),
            _ => Smart(sources, s)
        };
    }

    private static int Align(int extra, AlignKind alignment) => alignment switch
    {
        AlignKind.Start => 0,
        AlignKind.End => extra,
        _ => extra / 2
    };

    private static Arrangement Grid(IReadOnlyList<Size> a, int cols, StyleOptions s)
    {
        int rows = (a.Count + cols - 1) / cols;
        var widths = new int[cols];
        var heights = new int[rows];
        for (int i = 0; i < a.Count; i++)
        {
            widths[i % cols] = Math.Max(widths[i % cols], a[i].Width);
            heights[i / cols] = Math.Max(heights[i / cols], a[i].Height);
        }
        var items = new Rectangle[a.Count];
        int y = s.Padding;
        for (int row = 0; row < rows; row++)
        {
            int x = s.Padding;
            for (int col = 0; col < cols; col++)
            {
                int i = row * cols + col;
                if (i == a.Count) break;
                items[i] = new Rectangle(x + Align(widths[col] - a[i].Width, s.Alignment),
                    y + Align(heights[row] - a[i].Height, s.Alignment), a[i].Width, a[i].Height);
                x += widths[col] + s.Spacing;
            }
            y += heights[row] + s.Spacing;
        }
        return new(new Size(widths.Sum() + 2 * s.Padding + (cols - 1) * s.Spacing,
            y - s.Spacing + s.Padding), items);
    }

    private static double Score(Arrangement plan, bool compact, int scale)
    {
        var size = plan.Size;
        double aspect = (double)size.Width / size.Height;
        // Cost grows with wasted space and distance from a screen-friendly aspect ratio.
        double cost = Limits.Pixels(size) * (1 + (compact ? .035 : .48) * Math.Abs(Math.Log(aspect / 1.2)));
        var output = plan.Output(scale);
        if (Math.Max(output.Width, output.Height) > Limits.MaxSide || Limits.Pixels(output) > Limits.OutputPixels)
            cost += 1e15;
        return cost;
    }

    private static Arrangement BestGrid(IReadOnlyList<Size> a, StyleOptions s, bool balanced)
    {
        int min = balanced && a.Count >= 3 ? 2 : 1;
        int max = balanced && a.Count >= 3 ? a.Count - 1 : a.Count;
        return Enumerable.Range(min, max - min + 1).Select(cols => Grid(a, cols, s))
            .MinBy(p => Score(p, false, s.Scale))!;
    }

    private static Arrangement Smart(IReadOnlyList<Size> a, StyleOptions s)
    {
        var grid = BestGrid(a, s, false);
        var rows = Pack(a, s, false);
        return Score(rows, false, s.Scale) < .95 * Score(grid, false, s.Scale) ? rows : grid;
    }

    // Try every meaningful row width. Dynamic programming finds the shortest arrangement
    // of consecutive rows for that width, preserving reading order and original pixels.
    private static Arrangement Pack(IReadOnlyList<Size> a, StyleOptions s, bool compact)
    {
        int n = a.Count, min = a.Max(x => x.Width);
        var widths = new SortedSet<int>();
        for (int i = 0; i < n; i++)
        {
            int width = 0;
            for (int j = i; j < n; j++)
            {
                width += a[j].Width + (j == i ? 0 : s.Spacing);
                if (width >= min) widths.Add(width);
            }
        }

        Arrangement? best = null;
        double bestScore = double.PositiveInfinity;
        var height = new int[n + 1];
        var start = new int[n + 1];
        foreach (int width in widths)
        {
            height[0] = -s.Spacing;
            for (int end = 1; end <= n; end++)
            {
                int rowWidth = 0, rowHeight = 0;
                height[end] = int.MaxValue;
                for (int j = end - 1; j >= 0; j--)
                {
                    rowWidth += a[j].Width + (j == end - 1 ? 0 : s.Spacing);
                    if (rowWidth > width) break;
                    rowHeight = Math.Max(rowHeight, a[j].Height);
                    int cost = height[j] + s.Spacing + rowHeight;
                    if (cost < height[end])
                    {
                        height[end] = cost;
                        start[end] = j;
                    }
                }
            }
            var rects = new Rectangle[n];
            int bottom = height[n] + s.Padding;
            for (int end = n; end > 0; end = start[end])
            {
                int rowHeight = 0, rowWidth = -s.Spacing;
                for (int j = start[end]; j < end; j++)
                {
                    rowHeight = Math.Max(rowHeight, a[j].Height);
                    rowWidth += a[j].Width + s.Spacing;
                }
                int x = s.Padding + Align(width - rowWidth, s.Alignment);
                for (int j = start[end]; j < end; j++)
                {
                    rects[j] = new(x, bottom - rowHeight + Align(rowHeight - a[j].Height, s.Alignment),
                        a[j].Width, a[j].Height);
                    x += a[j].Width + s.Spacing;
                }
                bottom -= rowHeight + s.Spacing;
            }
            var candidate = new Arrangement(new(width + 2 * s.Padding, height[n] + 2 * s.Padding), rects);
            double score = Score(candidate, compact, s.Scale);
            if (score < bestScore) (bestScore, best) = (score, candidate);
        }
        return best!;
    }

    private static Arrangement Compare(IReadOnlyList<Size> a, StyleOptions s)
    {
        if (a.Count != 2) throw new InvalidOperationException("Compare needs exactly two regions.");
        int p = s.Padding, gap = Math.Max(s.Spacing, s.Divider ? 9 : 0), header = s.Labels ? 34 : 0;
        int width = Math.Max(a[0].Width, a[1].Width);
        if (s.Labels) width = Math.Max(width, 140);
        int height = Math.Max(a[0].Height, a[1].Height);
        var rects = new Rectangle[2];
        var labels = new Rectangle[2];
        for (int i = 0; i < 2; i++)
        {
            int x = p + (s.CompareVertical ? 0 : i * (width + gap));
            int y = p + (s.CompareVertical ? i * (a[0].Height + header + gap) : 0);
            labels[i] = new(x, y, width, header);
            rects[i] = new(x + Align(width - a[i].Width, s.Alignment),
                y + header + (s.CompareVertical ? 0 : Align(height - a[i].Height, s.Alignment)),
                a[i].Width, a[i].Height);
        }
        int w = 2 * p + (s.CompareVertical ? width : 2 * width + gap);
        int h = 2 * p + (s.CompareVertical ? a[0].Height + a[1].Height + 2 * header + gap : height + header);
        int pos = p + (s.CompareVertical ? a[0].Height + header : width) + gap / 2;
        (Point, Point) line = s.CompareVertical
            ? (new Point(p, pos), new Point(w - p - 1, pos))
            : (new Point(pos, p), new Point(pos, h - p - 1));
        return new(new Size(w, h), rects, s.Labels ? labels : null, s.Divider ? line : null);
    }
}
