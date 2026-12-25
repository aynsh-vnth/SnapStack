using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using D = System.Drawing;
using Geometry = SnapStack.Core.Geometry;

namespace SnapStack.Windows;

internal sealed class SelectionOverlay : Window
{
    private readonly D.Rectangle _bounds;
    private readonly SelectionSurface _surface;
    private D.Point? _anchor;
    private D.Point _pointer;
    private D.Point? _keyboardPoint;
    private bool _ready;
    internal D.Rectangle Result { get; private set; }
    internal bool FinishRequested { get; private set; }

    internal SelectionOverlay(D.Rectangle bounds, BitmapSource screen, string guidance)
    {
        _bounds = bounds;
        Title = "SnapStack — Select a region";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.Manual;
        ShowInTaskbar = false;
        Topmost = true;
        Cursor = Cursors.Cross;
        Background = Brushes.Black;
        Content = _surface = new SelectionSurface(screen, bounds.Size, guidance);
        SourceInitialized += (_, _) =>
        {
            var handle = new WindowInteropHelper(this).Handle;
            int square = 1;
            Native.DwmSetWindowAttribute(handle, 33, ref square, sizeof(int));
            HwndSource.FromHwnd(handle)?.AddHook(WindowMessage);
            FitDesktop();
        };
        Loaded += (_, _) =>
        {
            FitDesktop();
            Native.SetForegroundWindow(new WindowInteropHelper(this).Handle);
            Activate();
            Focus();
            _ready = true;
            UpdatePointer();
        };
        Deactivated += (_, _) => { if (_ready && IsVisible) Cancel(); };
        Closed += (_, _) => { _ready = false; _surface.Release(); };
    }

    private void FitDesktop()
    {
        if (!Native.SetWindowPos(new WindowInteropHelper(this).Handle, -1, _bounds.X, _bounds.Y,
            _bounds.Width, _bounds.Height, 0x0040))
            throw new InvalidOperationException("Couldn't place the capture overlay. Try again.");
    }

    private nint WindowMessage(nint hwnd, int msg, nint w, nint l, ref bool handled)
    {
        if (msg == 0x007E && _ready) Dispatcher.InvokeAsync(Cancel); // WM_DISPLAYCHANGE
        return 0;
    }

    private void UpdatePointer()
    {
        _pointer = _keyboardPoint ?? Geometry.Relative(Native.Pointer, _bounds);
        _surface.Update(_pointer, _anchor);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        _keyboardPoint = null;
        UpdatePointer();
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        _keyboardPoint = null;
        UpdatePointer();
        _anchor = _pointer;
        CaptureMouse();
        e.Handled = true;
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (!_anchor.HasValue) return;
        UpdatePointer();
        Complete();
        e.Handled = true;
    }

    protected override void OnMouseRightButtonDown(MouseButtonEventArgs e) => Cancel();

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape) Cancel();
        else if (e.Key == Key.Enter)
        {
            if (_anchor.HasValue) Complete();
            else { FinishRequested = true; Cancel(); }
        }
        else if (e.Key == Key.Space && !_anchor.HasValue && !e.IsRepeat)
        {
            _anchor = _pointer;
            UpdatePointer();
        }
        else if (e.Key is Key.Left or Key.Up or Key.Right or Key.Down)
        {
            int step = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? 10 : 1;
            int x = e.Key == Key.Right ? step : e.Key == Key.Left ? -step : 0;
            int y = e.Key == Key.Down ? step : e.Key == Key.Up ? -step : 0;
            _keyboardPoint = new(Math.Clamp(_pointer.X + x, 0, _bounds.Width),
                Math.Clamp(_pointer.Y + y, 0, _bounds.Height));
            UpdatePointer();
        }
        else return;
        e.Handled = true;
    }

    private void Complete()
    {
        var selection = Geometry.Selection(_anchor!.Value, _pointer, new D.Rectangle(D.Point.Empty, _bounds.Size));
        _anchor = null;
        ReleaseMouseCapture();
        if (selection.IsEmpty) { UpdatePointer(); return; }
        Result = selection;
        Cancel();
    }

    internal void Cancel()
    {
        if (!IsVisible) return;
        _ready = false;
        if (IsMouseCaptured) ReleaseMouseCapture();
        Close();
    }
}

internal sealed class SelectionSurface(BitmapSource screen, D.Size pixels, string guidance) : FrameworkElement
{
    private BitmapSource? _source = screen;
    private D.Point _pointer;
    private D.Point? _anchor;
    private readonly Brush _veil = new SolidColorBrush(Color.FromArgb(86, 10, 15, 30));
    private readonly Brush _badge = new SolidColorBrush(Color.FromArgb(245, 25, 27, 41));
    private readonly Pen _edge = new(new SolidColorBrush(Color.FromRgb(122, 231, 218)), 2);
    private readonly Pen _outline = new(new SolidColorBrush(Color.FromArgb(180, 11, 14, 30)), 4);
    private readonly Pen _cross = new(Brushes.White, 1);
    private readonly Typeface _face = new("Segoe UI Semibold");

    internal void Release() => _source = null;
    internal void Update(D.Point pointer, D.Point? anchor)
    {
        _pointer = pointer;
        _anchor = anchor;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (_source == null || ActualWidth == 0 || ActualHeight == 0) return;
        double sx = ActualWidth / pixels.Width, sy = ActualHeight / pixels.Height;
        var whole = new Rect(0, 0, ActualWidth, ActualHeight);
        dc.DrawImage(_source, whole);
        string caption = guidance;
        if (_anchor is { } start)
        {
            var r = Geometry.Selection(start, _pointer, new D.Rectangle(D.Point.Empty, pixels), 1);
            var hole = new Rect(r.X * sx, r.Y * sy, r.Width * sx, r.Height * sy);
            var shade = new GeometryGroup { FillRule = FillRule.EvenOdd };
            shade.Children.Add(new RectangleGeometry(whole));
            shade.Children.Add(new RectangleGeometry(hole));
            dc.DrawGeometry(_veil, null, shade);
            dc.DrawRectangle(null, _outline, hole);
            dc.DrawRectangle(null, _edge, hole);
            caption = $"{r.Width} × {r.Height} px";
        }
        else dc.DrawRectangle(_veil, null, whole);
        double x = _pointer.X * sx, y = _pointer.Y * sy;
        dc.DrawLine(_cross, new Point(x - 16, y), new Point(x + 16, y));
        dc.DrawLine(_cross, new Point(x, y - 16), new Point(x, y + 16));
        var text = new FormattedText(caption, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            _face, 13, Brushes.White, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        double w = text.Width + 24, h = text.Height + 14;
        double bx = x + 20 + w > ActualWidth ? Math.Max(0, x - 20 - w) : x + 20;
        double by = y + 22 + h > ActualHeight ? Math.Max(0, y - 22 - h) : y + 22;
        dc.DrawRoundedRectangle(_badge, null, new Rect(bx, by, w, h), 7, 7);
        dc.DrawText(text, new Point(bx + 12, by + 7));
    }
}
