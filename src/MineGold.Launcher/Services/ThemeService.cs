using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using MineGold.Core.Models;

namespace MineGold.Launcher.Services;

public class ThemeService
{
    private static readonly string CustomPresetsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "MineGold", "custom-themes.json");

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    private List<ThemePreset> _custom = [];

    public IReadOnlyList<ThemePreset> BuiltIn => ThemePreset.BuiltIns;
    public IReadOnlyList<ThemePreset> Custom   => _custom;
    public IEnumerable<ThemePreset>   All      => BuiltIn.Concat(_custom);

    public ThemePreset Current { get; private set; } = ThemePreset.BuiltIns[0];

    public event Action? ThemeChanged;

    public ThemeService() => LoadCustom();

    public void Apply(ThemePreset preset)
    {
        Current = preset;
        var res = Application.Current.Resources;

        var bgBase    = Parse(preset.BgBase);
        var bgSidebar = Parse(preset.BgSidebar);
        var bgCard    = Parse(preset.BgCard);
        var accent    = Parse(preset.Accent);
        var accentGlow = Parse(preset.AccentGlow);
        var accentDim  = Parse(preset.AccentDim);
        var accent2    = Parse(preset.Accent2);
        var accent2Dim = Parse(preset.Accent2Dim);

        // ── Solid brushes (named resources in Colors.xaml) ───────────────────
        SetBrush(res, "BgPrimaryBrush",   bgBase);
        SetBrush(res, "BgSecondaryBrush", bgSidebar);
        SetBrush(res, "BgCardBrush",      bgCard);
        SetBrush(res, "BorderDimBrush",   Parse(preset.BorderSubtle));
        SetBrush(res, "BorderMidBrush",   Parse(preset.BorderMedium));

        SetBrush(res, "GoldBrush",      accent);
        SetBrush(res, "GoldLightBrush", accentGlow);
        SetBrush(res, "GoldDimBrush",   accentDim);

        SetBrush(res, "BlueBrush",     accent2);
        SetBrush(res, "BlueDimBrush",  accent2Dim);
        SetBrush(res, "BlueTextBrush", Parse(preset.Accent2Text));

        SetBrush(res, "TextPrimaryBrush",   Parse(preset.TextPrimary));
        SetBrush(res, "TextSecondaryBrush", Parse(preset.TextSecondary));
        SetBrush(res, "TextMutedBrush",     Parse(preset.TextMuted));
        SetBrush(res, "TextDimBrush",       Parse(preset.TextDim));

        // Extra semantic brushes used in Controls/MainWindow
        SetBrush(res, "GoldButtonFgBrush",     Parse(preset.AccentText));
        SetBrush(res, "NavActiveGlowBrush",    WithAlpha(accent, 0x12));
        res["NavActiveGlowColor"]     = WithAlpha(accent, 0x28);
        res["NavActiveGlowFadeColor"] = WithAlpha(accent, 0x00);
        res["BlueGlowStartColor"]     = WithAlpha(accent2, 0x0E);
        SetBrush(res, "GoldBorderAlphaBrush",  WithAlpha(accent, 0x55));
        SetBrush(res, "BlueBorderAlphaBrush",  WithAlpha(accent2, 0x55));
        SetBrush(res, "UserPillBgBrush",       Adjust(bgCard, -2));
        SetBrush(res, "UserPillBorderBrush",   Parse(preset.BorderMedium));
        SetBrush(res, "ContentCardBgBrush",    Adjust(bgBase, -3));
        SetBrush(res, "OuterBorderBrush",      Parse(preset.BorderMedium));

        // ── Gradient brushes ─────────────────────────────────────────────────
        res["WindowBgBrush"] = FreezeLinear(StartPoint(0,0), EndPoint(1,1),
            (bgBase,          0.0),
            (Adjust(bgBase, -3), 0.5),
            (Adjust(bgBase,  2), 1.0));

        res["SidebarBrush"] = FreezeLinear(StartPoint(0,0), EndPoint(0,1),
            (bgSidebar,         0.0),
            (Adjust(bgSidebar, 2), 1.0));

        res["TitleBarBrush"] = FreezeLinear(StartPoint(0,0), EndPoint(1,0),
            (Adjust(bgBase, -4), 0.0),
            (Adjust(bgBase,  2), 0.5),
            (Adjust(bgBase, -4), 1.0));

        res["StatusBarBrush"] = FreezeLinear(StartPoint(0,0), EndPoint(1,0),
            (Adjust(bgBase, -4), 0.0),
            (Adjust(bgBase, -1), 0.5),
            (Adjust(bgBase, -4), 1.0));

        res["GoldGradientBrush"] = FreezeLinear(StartPoint(0,0), EndPoint(1,0),
            (accent, 0.0), (accentGlow, 1.0));

        res["GoldGradientVBrush"] = FreezeLinear(StartPoint(0,0), EndPoint(0,1),
            (Adjust(accent, 22), 0.0), (Darken(accent, 18), 1.0));

        res["BlueGradientBrush"] = FreezeLinear(StartPoint(0,0), EndPoint(1,0),
            (Darken(accent2, 28), 0.0), (accent2, 1.0));

        res["BlueGradientVBrush"] = FreezeLinear(StartPoint(0,0), EndPoint(0,1),
            (Darken(accent2, 38), 0.0), (Darken(accent2, 55), 1.0));

        res["CardGoldBrush"] = FreezeLinear(StartPoint(0,0), EndPoint(1,1),
            (bgCard, 0.0), (BlendWith(bgCard, accent, 0.08), 1.0));

        res["CardBlueBrush"] = FreezeLinear(StartPoint(0,0), EndPoint(1,1),
            (bgCard, 0.0), (BlendWith(bgCard, accent2, 0.08), 1.0));

        res["GoldGlowBrush"] = FreezeRadial(
            (WithAlpha(accent, 0x30), 0.0),
            (WithAlpha(accent, 0x00), 1.0));

        res["BlueGlowBrush"] = FreezeRadial(
            (WithAlpha(accent2, 0x28), 0.0),
            (WithAlpha(accent2, 0x00), 1.0));

        ThemeChanged?.Invoke();
    }

    public void ApplyById(string id)
    {
        var p = All.FirstOrDefault(p => p.Id == id);
        if (p != null) Apply(p);
    }

    public void SaveCustom(ThemePreset preset)
    {
        preset.BuiltIn = false;
        var idx = _custom.FindIndex(p => p.Id == preset.Id);
        if (idx >= 0) _custom[idx] = preset;
        else _custom.Add(preset);
        PersistCustom();
    }

    public void DeleteCustom(string id)
    {
        _custom.RemoveAll(p => p.Id == id);
        PersistCustom();
    }

    // ── helpers ──────────────────────────────────────────────────────────────

    private static void SetBrush(ResourceDictionary res, string key, Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        res[key] = brush;
    }

    private static Color Parse(string hex)
    {
        hex = hex.TrimStart('#');
        return hex.Length switch
        {
            6 => Color.FromRgb(
                    Convert.ToByte(hex[..2], 16),
                    Convert.ToByte(hex[2..4], 16),
                    Convert.ToByte(hex[4..6], 16)),
            8 => Color.FromArgb(
                    Convert.ToByte(hex[..2], 16),
                    Convert.ToByte(hex[2..4], 16),
                    Convert.ToByte(hex[4..6], 16),
                    Convert.ToByte(hex[6..8], 16)),
            _ => Colors.HotPink
        };
    }

    private static Color Adjust(Color c, int delta) =>
        Color.FromRgb(
            Clamp(c.R + delta), Clamp(c.G + delta), Clamp(c.B + delta));

    private static Color Darken(Color c, int by) => Adjust(c, -by);

    private static Color WithAlpha(Color c, byte a) =>
        Color.FromArgb(a, c.R, c.G, c.B);

    private static Color BlendWith(Color base_, Color tint, double amount) =>
        Color.FromRgb(
            (byte)(base_.R + (tint.R - base_.R) * amount),
            (byte)(base_.G + (tint.G - base_.G) * amount),
            (byte)(base_.B + (tint.B - base_.B) * amount));

    private static byte Clamp(int v) => (byte)Math.Clamp(v, 0, 255);

    private static Point StartPoint(double x, double y) => new(x, y);
    private static Point EndPoint(double x, double y)   => new(x, y);

    private static LinearGradientBrush FreezeLinear(Point start, Point end,
        params (Color color, double offset)[] stops)
    {
        var b = new LinearGradientBrush { StartPoint = start, EndPoint = end };
        foreach (var (c, o) in stops) b.GradientStops.Add(new GradientStop(c, o));
        b.Freeze();
        return b;
    }

    private static RadialGradientBrush FreezeRadial(
        params (Color color, double offset)[] stops)
    {
        var b = new RadialGradientBrush
        {
            Center   = new Point(0.5, 1),
            RadiusX  = 0.6,
            RadiusY  = 0.4,
            GradientOrigin = new Point(0.5, 1)
        };
        foreach (var (c, o) in stops) b.GradientStops.Add(new GradientStop(c, o));
        b.Freeze();
        return b;
    }

    private void LoadCustom()
    {
        try
        {
            if (File.Exists(CustomPresetsPath))
                _custom = JsonSerializer.Deserialize<List<ThemePreset>>(
                    File.ReadAllText(CustomPresetsPath), Json) ?? [];
        }
        catch { _custom = []; }
    }

    private void PersistCustom()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(CustomPresetsPath)!);
            File.WriteAllText(CustomPresetsPath,
                JsonSerializer.Serialize(_custom, Json));
        }
        catch { }
    }
}
