using System.Drawing;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SnapStack.Core;

internal enum LayoutKind { SmartStack, Vertical, Horizontal, Grid, Compact, Compare }
internal enum FillKind { Light, Dark, Transparent, MatchFirst, Custom }
internal enum AlignKind { Start, Center, End }
internal enum MarkerKind { Dashed, Zigzag, Ellipsis }
internal enum ThemeKind { System, Light, Dark }
internal enum ExportKind { Png, Jpeg }

internal sealed record StyleOptions
{
    public LayoutKind Layout { get; init; } = LayoutKind.SmartStack;
    public FillKind Background { get; init; } = FillKind.Light;
    public string ColorHex { get; init; } = "#FFFFFF";
    public int Spacing { get; init; } = 12;
    public int Padding { get; init; } = 16;
    public int Radius { get; init; }
    public bool Border { get; init; }
    public int Scale { get; init; } = 100;
    public AlignKind Alignment { get; init; } = AlignKind.Center;
    public bool CompareVertical { get; init; }
    public bool Labels { get; init; } = true;
    public bool Divider { get; init; } = true;
    public string FirstLabel { get; init; } = "Before";
    public string SecondLabel { get; init; } = "After";

    internal StyleOptions Validated() => this with
    {
        Layout = Enum.IsDefined(Layout) ? Layout : LayoutKind.SmartStack,
        Background = Enum.IsDefined(Background) ? Background : FillKind.Light,
        Alignment = Enum.IsDefined(Alignment) ? Alignment : AlignKind.Center,
        ColorHex = IsHex(ColorHex) ? ColorHex.ToUpperInvariant() : "#FFFFFF",
        Spacing = Math.Clamp(Spacing, 0, 128),
        Padding = Math.Clamp(Padding, 0, 256),
        Radius = Math.Clamp(Radius, 0, 64),
        Scale = Math.Clamp(Scale, 10, 200),
        FirstLabel = (FirstLabel ?? "Before")[..Math.Min(FirstLabel?.Length ?? 6, 64)],
        SecondLabel = (SecondLabel ?? "After")[..Math.Min(SecondLabel?.Length ?? 5, 64)]
    };

    internal static bool IsHex(string? hex) =>
        hex is { Length: 7 } && hex[0] == '#' && hex.Skip(1).All(Uri.IsHexDigit);

    internal Color ResolveColor(Color first) => Background switch
    {
        FillKind.Light => Color.FromArgb(247, 248, 251),
        FillKind.Dark => Color.FromArgb(23, 25, 33),
        FillKind.Transparent => Color.FromArgb(0, 0, 0, 0),
        FillKind.MatchFirst => first.A == 0 ? Color.FromArgb(0, 0, 0, 0) : first,
        _ => ColorTranslator.FromHtml(ColorHex)
    };
}

internal sealed record Preferences
{
    public string Shortcut { get; init; } = "Ctrl+Shift+Space";
    public StyleOptions Style { get; init; } = new();
    public ThemeKind Theme { get; init; } = ThemeKind.System;
    public ExportKind Format { get; init; } = ExportKind.Png;
    public MarkerKind Marker { get; init; } = MarkerKind.Dashed;
    public bool CopyOnFinish { get; init; } = true;
    public bool Notify { get; init; } = true;
    public bool CloseToTray { get; init; } = true;
    public bool Welcomed { get; init; }

    internal Preferences Validated()
    {
        var style = (Style ?? new StyleOptions()).Validated();
        if (style.Layout == LayoutKind.Compare) style = style with { Layout = LayoutKind.SmartStack };
        return this with
        {
            Style = style,
            Shortcut = Hotkey.TryParse(Shortcut, out var key) ? key.ToString() : new Preferences().Shortcut,
            Theme = Enum.IsDefined(Theme) ? Theme : ThemeKind.System,
            Marker = Enum.IsDefined(Marker) ? Marker : MarkerKind.Dashed,
            Format = Enum.IsDefined(Format) ? Format : ExportKind.Png
        };
    }
}

internal sealed class SettingsStore(string directory)
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) }
    };

    private readonly string _path = Path.Combine(directory, "settings.json");
    private string? _last;
    internal bool Recovered { get; private set; }

    internal Preferences Load()
    {
        try
        {
            var file = new FileInfo(_path);
            if (!file.Exists) return new();
            if (file.Length > 65536) throw new InvalidDataException();
            var raw = File.ReadAllText(_path);
            var result = JsonSerializer.Deserialize<Preferences>(raw, Json)?.Validated()
                ?? throw new InvalidDataException();
            _last = raw;
            return result;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Recovered = true;
            return new();
        }
    }

    internal void Save(Preferences preferences)
    {
        var raw = JsonSerializer.Serialize(preferences.Validated(), Json);
        if (_last == raw && File.Exists(_path)) return;
        Directory.CreateDirectory(directory);
        var temp = _path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, raw);
            if (Recovered && File.Exists(_path))
                File.Move(_path, _path + ".invalid", true);
            File.Move(temp, _path, true);
            _last = raw;
            Recovered = false;
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
