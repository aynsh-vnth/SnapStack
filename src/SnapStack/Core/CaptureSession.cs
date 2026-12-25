using System.Drawing;

namespace SnapStack.Core;

internal sealed class RegionFrame(Bitmap original) : IDisposable
{
    private Bitmap? _edited;
    internal Bitmap Original { get; } = original;
    internal Bitmap Image => _edited ?? Original;
    internal Edit[] Edits { get; private set; } = [];
    internal int Revision { get; private set; }
    internal long PixelCount { get; } = Limits.Pixels(original.Size);
    internal int Number { get; init; }

    internal void Apply(Edit edit)
    {
        if (Edits.Length >= Limits.MaxEdits) throw new InvalidOperationException("A region can have up to 64 edits.");
        Edit[] next = [.. Edits, edit];
        Replace(edit.Render(Image), next);
    }

    internal void Restore(Edit[] edits)
    {
        Bitmap? image = null;
        try
        {
            foreach (var operation in edits)
            {
                var next = operation.Render(image ?? Original);
                image?.Dispose();
                image = next;
            }
            Replace(image, edits);
        }
        catch { image?.Dispose(); throw; }
    }

    private void Replace(Bitmap? image, Edit[] edits)
    {
        _edited?.Dispose();
        _edited = image;
        Edits = edits;
        Revision++;
    }

    public void Dispose()
    {
        _edited?.Dispose();
        Original.Dispose();
    }
}

internal sealed class CaptureSession : IDisposable
{
    private sealed record Step(string Description, Action Reverse, RegionFrame? Removed = null);
    private readonly List<RegionFrame> _frames = [];
    private readonly LinkedList<Step> _history = [];
    private int _lastNumber;
    private long _retained;
    internal IReadOnlyList<RegionFrame> Frames => _frames;
    internal int Count => _frames.Count;
    internal int SelectedIndex { get; private set; } = -1;
    internal RegionFrame? Selected => SelectedIndex == -1 ? null : _frames[SelectedIndex];
    internal string? UndoLabel => _history.Last?.Value.Description;
    internal long Pixels => _frames.Sum(f => f.PixelCount);

    internal void Select(int index)
    {
        if ((uint)index < (uint)Count) SelectedIndex = index;
    }

    // Ownership of the bitmap transfers only on successful addition.
    internal void Add(Bitmap image)
    {
        Limits.Source(image.Size);
        long next = Pixels + Limits.Pixels(image.Size);
        Limits.Session(Count + 1, next);
        while (next + _retained > Limits.SessionPixels) ForgetOldest();
        var frame = new RegionFrame(image) { Number = ++_lastNumber };
        _frames.Add(frame);
        SelectedIndex = Count - 1;
        Remember(new("add region", () =>
        {
            _frames.Remove(frame);
            frame.Dispose();
            SelectedIndex = Count - 1;
        }));
    }

    internal void Remove(int index)
    {
        if ((uint)index >= (uint)Count) return;
        var frame = _frames[index];
        _frames.RemoveAt(index);
        SelectedIndex = Math.Min(index, Count - 1);
        _retained += frame.PixelCount;
        Remember(new("remove region", () =>
        {
            _frames.Insert(index, frame);
            _retained -= frame.PixelCount;
            SelectedIndex = index;
        }, frame));
    }

    internal void Move(int from, int to)
    {
        if ((uint)from >= (uint)Count || (uint)to >= (uint)Count || from == to) return;
        void Shift(int a, int b)
        {
            var frame = _frames[a];
            _frames.RemoveAt(a);
            _frames.Insert(b, frame);
            SelectedIndex = b;
        }
        Shift(from, to);
        Remember(new("move region", () => Shift(to, from)));
    }

    internal void Apply(Edit edit)
    {
        if (Selected is not { } frame) throw new InvalidOperationException("Select a region first.");
        var previous = frame.Edits;
        frame.Apply(edit);
        Remember(new(edit.IsCut ? "Gap Cut" : edit.Tool == Tool.Redact ? "redaction" : "annotation",
            () => Restore(frame, previous)));
    }

    internal void Reset()
    {
        if (Selected is not { Edits.Length: > 0 } frame) return;
        var previous = frame.Edits;
        frame.Restore([]);
        Remember(new("reset edits", () => Restore(frame, previous)));
    }

    private void Restore(RegionFrame frame, Edit[] previous)
    {
        frame.Restore(previous);
        SelectedIndex = _frames.IndexOf(frame);
    }

    private void Remember(Step step)
    {
        _history.AddLast(step);
        if (_history.Count > 64) ForgetOldest();
    }

    private void ForgetOldest()
    {
        if (_history.First!.Value.Removed is { } removed)
        {
            _retained -= removed.PixelCount;
            removed.Dispose();
        }
        _history.RemoveFirst();
    }

    internal bool Undo()
    {
        if (_history.Last is not { } step) return false;
        step.Value.Reverse();
        _history.RemoveLast();
        return true;
    }

    internal void Clear()
    {
        foreach (var frame in _frames) frame.Dispose();
        _frames.Clear();
        while (_history.Count > 0) ForgetOldest();
        SelectedIndex = -1;
        _lastNumber = 0;
    }

    public void Dispose() => Clear();
}
