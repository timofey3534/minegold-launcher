using System.IO;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using MineGold.Core.Models;

namespace MineGold.Avalonia.Services;

/// <summary>
/// Порт WPF ThemeService на Avalonia. Та же математика цветов и те же ключи
/// ресурсов — пресеты (включая custom-themes.json) полностью совместимы.
/// </summary>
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
        var res = Application.Current!.Resources;

        var bgBase    = Parse(preset.BgBase);
        var bgSidebar = Parse(preset.BgSidebar);
        var bgCard    = Parse(preset.BgCard);
        var accent    = Parse(preset.Accent);
        var accentGlow = Parse(preset.AccentGlow);
        var accentDim  = Parse(preset.AccentDim);
        var accent2    = Parse(preset.Accent2);
        var accent2Dim = Parse(preset.Accent2Dim);

        // ── Solid brushes ──────────────────────────────────────────────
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

        // ── Gradient brushes ───────────────────────────────────────────
        res["WindowBgBrush"] = MakeLinear((0, 0), (1, 1),
            (bgBase, 0.0),
            (Adjust(bgBase, -3), 0.5),
            (Adjust(bgBase, 2), 1.0));

        res["SidebarBrush"] = MakeLinear((0, 0), (0, 1),
            (bgSidebar, 0.0),
            (Adjust(bgSidebar, 2), 1.0));

        res["TitleBarBrush"] = MakeLinear((0, 0), (1, 0),
            (Adjust(bgBase, -4), 0.0),
            (Adjust(bgBase, 2), 0.5),
            (Adjust(bgBase, -4), 1.0));

        res["StatusBarBrush"] = MakeLinear((0, 0), (1, 0),
            (Adjust(bgBase, -4), 0.0),
            (Adjust(bgBase, -1), 0.5),
            (Adjust(bgBase, -4), 1.0));

        res["GoldGradientBrush"] = MakeLinear((0, 0), (1, 0),
            (accent, 0.0), (accentGlow, 1.0));

        res["GoldGradientVBrush"] = MakeLinear((0, 0), (0, 1),
            (Adjust(accent, 22), 0.0), (Darken(accent, 18), 1.0));

        res["BlueGradientBrush"] = MakeLinear((0, 0), (1, 0),
            (Darken(accent2, 28), 0.0), (accent2, 1.0));

        res["BlueGradientVBrush"] = MakeLinear((0, 0), (0, 1),
            (Darken(accent2, 38), 0.0), (Darken(accent2, 55), 1.0));

        res["CardGoldBrush"] = MakeLinear((0, 0), (1, 1),
            (bgCard, 0.0), (BlendWith(bgCard, accent, 0.08), 1.0));

        res["CardBlueBrush"] = MakeLinear((0, 0), (1, 1),
            (bgCard, 0.0), (BlendWith(bgCard, accent2, 0.08), 1.0));

        res["GoldGlowBrush"] = MakeRadial(
            (WithAlpha(accent, 0x30), 0.0),
            (WithAlpha(accent, 0x00), 1.0));

        res["BlueGlowBrush"] = MakeRadial(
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

    // ── helpers ────────────────────────────────────────────────────────

    private static void SetBrush(IResourceDictionary res, string key, Color color) =>
        res[key] = new SolidColorBrush(color);

    public static Color Parse(string hex)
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

    public static string ToHex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    public static Color Adjust(Color c, int delta) =>
        Color.FromRgb(
            Clamp(c.R + delta), Clamp(c.G + delta), Clamp(c.B + delta));

    public static Color Darken(Color c, int by) => Adjust(c, -by);

    public static Color Lighten(Color c, int by) => Adjust(c, by);

    public static Color Offset(Color c, int dr, int dg, int db) =>
        Color.FromRgb(Clamp(c.R + dr), Clamp(c.G + dg), Clamp(c.B + db));

    private static Color WithAlpha(Color c, byte a) =>
        Color.FromArgb(a, c.R, c.G, c.B);

    private static Color BlendWith(Color base_, Color tint, double amount) =>
        Color.FromRgb(
            (byte)(base_.R + (tint.R - base_.R) * amount),
            (byte)(base_.G + (tint.G - base_.G) * amount),
            (byte)(base_.B + (tint.B - base_.B) * amount));

    private static byte Clamp(int v) => (byte)Math.Clamp(v, 0, 255);

    private static LinearGradientBrush MakeLinear((double x, double y) start,
        (double x, double y) end, params (Color color, double offset)[] stops)
    {
        var b = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(start.x, start.y, RelativeUnit.Relative),
            EndPoint   = new RelativePoint(end.x, end.y, RelativeUnit.Relative),
        };
        foreach (var (c, o) in stops) b.GradientStops.Add(new GradientStop(c, o));
        return b;
    }

    private static RadialGradientBrush MakeRadial(
        params (Color color, double offset)[] stops)
    {
        var b = new RadialGradientBrush
        {
            Center         = new RelativePoint(0.5, 1.0, RelativeUnit.Relative),
            GradientOrigin = new RelativePoint(0.5, 1.0, RelativeUnit.Relative),
            RadiusX        = new RelativeScalar(0.6, RelativeUnit.Relative),
            RadiusY        = new RelativeScalar(0.6, RelativeUnit.Relative),
        };
        foreach (var (c, o) in stops) b.GradientStops.Add(new GradientStop(c, o));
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
