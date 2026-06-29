using System.Text.Json.Serialization;

namespace MineGold.Core.Models;

public class ThemePreset
{
    [JsonPropertyName("id")]    public string Id   { get; set; } = "";
    [JsonPropertyName("name")]  public string Name { get; set; } = "";
    [JsonPropertyName("builtIn")] public bool BuiltIn { get; set; }

    // Backgrounds
    [JsonPropertyName("bgBase")]    public string BgBase    { get; set; } = "#0D0E14";
    [JsonPropertyName("bgSurface")] public string BgSurface { get; set; } = "#13141D";
    [JsonPropertyName("bgSidebar")] public string BgSidebar { get; set; } = "#0F1018";
    [JsonPropertyName("bgInput")]   public string BgInput   { get; set; } = "#14151E";
    [JsonPropertyName("bgCard")]    public string BgCard    { get; set; } = "#1A1C2A";

    // Accent (primary)
    [JsonPropertyName("accent")]     public string Accent     { get; set; } = "#C8880A";
    [JsonPropertyName("accentDim")]  public string AccentDim  { get; set; } = "#A87010";
    [JsonPropertyName("accentGlow")] public string AccentGlow { get; set; } = "#E8C87A";
    [JsonPropertyName("accentText")] public string AccentText { get; set; } = "#1A0F00";

    // Accent2 (secondary — vanilla/blue)
    [JsonPropertyName("accent2")]     public string Accent2     { get; set; } = "#3068A8";
    [JsonPropertyName("accent2Dim")]  public string Accent2Dim  { get; set; } = "#204878";
    [JsonPropertyName("accent2Glow")] public string Accent2Glow { get; set; } = "#6090C8";
    [JsonPropertyName("accent2Text")] public string Accent2Text { get; set; } = "#B0D0F0";

    // Text
    [JsonPropertyName("textPrimary")]   public string TextPrimary   { get; set; } = "#C8CDE0";
    [JsonPropertyName("textSecondary")] public string TextSecondary { get; set; } = "#8090A8";
    [JsonPropertyName("textMuted")]     public string TextMuted     { get; set; } = "#5A6080";
    [JsonPropertyName("textDim")]       public string TextDim       { get; set; } = "#3A3F55";

    // Borders
    [JsonPropertyName("borderSubtle")] public string BorderSubtle { get; set; } = "#1E2130";
    [JsonPropertyName("borderMedium")] public string BorderMedium { get; set; } = "#2A2E45";

    // Nav selected indicator
    [JsonPropertyName("navSelected")] public string NavSelected { get; set; } = "#1E2240";

    public static readonly IReadOnlyList<ThemePreset> BuiltIns = BuildBuiltIns();

    private static List<ThemePreset> BuildBuiltIns() =>
    [
        // ── Dark ─────────────────────────────────────────────────────────────
        new ThemePreset
        {
            Id = "dark-gold", Name = "Dark Gold", BuiltIn = true,
            BgBase = "#111318", BgSurface = "#16181F", BgSidebar = "#0D0E13", BgInput = "#16181F", BgCard = "#1A1C25",
            Accent = "#D49A18", AccentDim = "#241A06", AccentGlow = "#E8B840", AccentText = "#1A0F00",
            Accent2 = "#3D7ABD", Accent2Dim = "#0E1E33", Accent2Glow = "#6AADDF", Accent2Text = "#B8D8F0",
            TextPrimary = "#D8DCF0", TextSecondary = "#A0A8C0", TextMuted = "#606880", TextDim = "#404560",
            BorderSubtle = "#1E2130", BorderMedium = "#2A2E45", NavSelected = "#1A1C2A",
        },
        new ThemePreset
        {
            Id = "abyss", Name = "Abyss", BuiltIn = true,
            BgBase = "#08090E", BgSurface = "#0D0E15", BgSidebar = "#060709", BgInput = "#0D0E15", BgCard = "#111320",
            Accent = "#D49A18", AccentDim = "#241A06", AccentGlow = "#E8B840", AccentText = "#1A0F00",
            Accent2 = "#3D7ABD", Accent2Dim = "#0E1E33", Accent2Glow = "#6AADDF", Accent2Text = "#B8D8F0",
            TextPrimary = "#C8CCDF", TextSecondary = "#8890A8", TextMuted = "#505868", TextDim = "#353A50",
            BorderSubtle = "#141620", BorderMedium = "#1E2235", NavSelected = "#141828",
        },
        new ThemePreset
        {
            Id = "midnight", Name = "Midnight", BuiltIn = true,
            BgBase = "#0E0F1A", BgSurface = "#131425", BgSidebar = "#0A0B14", BgInput = "#131425", BgCard = "#181930",
            Accent = "#7B5CF0", AccentDim = "#3A2880", AccentGlow = "#B09CF8", AccentText = "#0A0820",
            Accent2 = "#22C8A0", Accent2Dim = "#0A4030", Accent2Glow = "#60E8C8", Accent2Text = "#D0FFF0",
            TextPrimary = "#D0D5F5", TextSecondary = "#7880A8", TextMuted = "#484E70", TextDim = "#303558",
            BorderSubtle = "#1A1C30", BorderMedium = "#262A48", NavSelected = "#1C1E38",
        },
        // ── Medium ───────────────────────────────────────────────────────────
        new ThemePreset
        {
            Id = "slate", Name = "Slate", BuiltIn = true,
            BgBase = "#1C2030", BgSurface = "#222638", BgSidebar = "#181C28", BgInput = "#222638", BgCard = "#282D40",
            Accent = "#E05878", AccentDim = "#601828", AccentGlow = "#F090A8", AccentText = "#FFFFFF",
            Accent2 = "#40A8E8", Accent2Dim = "#104870", Accent2Glow = "#80C8F8", Accent2Text = "#D0EEFF",
            TextPrimary = "#D0D5E8", TextSecondary = "#8890B0", TextMuted = "#606880", TextDim = "#404858",
            BorderSubtle = "#262B3E", BorderMedium = "#323848", NavSelected = "#282E42",
        },
        new ThemePreset
        {
            Id = "stone", Name = "Stone", BuiltIn = true,
            BgBase = "#252830", BgSurface = "#2C2F38", BgSidebar = "#202228", BgInput = "#2C2F38", BgCard = "#333640",
            Accent = "#F0A030", AccentDim = "#5A3800", AccentGlow = "#FFD080", AccentText = "#1A0800",
            Accent2 = "#50B8A0", Accent2Dim = "#104030", Accent2Glow = "#80D8C0", Accent2Text = "#D0FFF8",
            TextPrimary = "#E0E2E8", TextSecondary = "#A0A4B0", TextMuted = "#707480", TextDim = "#505460",
            BorderSubtle = "#383C48", BorderMedium = "#44485A", NavSelected = "#383C48",
        },
        new ThemePreset
        {
            Id = "forest", Name = "Forest", BuiltIn = true,
            BgBase = "#141D18", BgSurface = "#192420", BgSidebar = "#101812", BgInput = "#192420", BgCard = "#1E2A22",
            Accent = "#5AC870", AccentDim = "#184820", AccentGlow = "#90ECA0", AccentText = "#081808",
            Accent2 = "#C89030", Accent2Dim = "#503808", Accent2Glow = "#F0C870", Accent2Text = "#201000",
            TextPrimary = "#C8D8C8", TextSecondary = "#88A890", TextMuted = "#506858", TextDim = "#384840",
            BorderSubtle = "#1E2E22", BorderMedium = "#283C2C", NavSelected = "#1E2E24",
        },
        // ── Light ────────────────────────────────────────────────────────────
        new ThemePreset
        {
            Id = "light-frost", Name = "Frost", BuiltIn = true,
            BgBase = "#EEF0F6", BgSurface = "#FFFFFF", BgSidebar = "#E2E5EE", BgInput = "#FFFFFF", BgCard = "#F5F6FB",
            Accent = "#2060C0", AccentDim = "#D0DCFF", AccentGlow = "#4888F0", AccentText = "#FFFFFF",
            Accent2 = "#B02860", Accent2Dim = "#FFD0E8", Accent2Glow = "#D84888", Accent2Text = "#FFFFFF",
            TextPrimary = "#181C30", TextSecondary = "#404860", TextMuted = "#7880A0", TextDim = "#B0B8CC",
            BorderSubtle = "#D4D8E8", BorderMedium = "#BEC4D8", NavSelected = "#E0E8FA",
        },
        new ThemePreset
        {
            Id = "light-warm", Name = "Warm", BuiltIn = true,
            BgBase = "#F2EDE4", BgSurface = "#FAF7F0", BgSidebar = "#E8E2D6", BgInput = "#FAF7F0", BgCard = "#F6F2E8",
            Accent = "#C86010", AccentDim = "#FFE0C0", AccentGlow = "#F08030", AccentText = "#FFFFFF",
            Accent2 = "#3A6840", Accent2Dim = "#C0EACC", Accent2Glow = "#5A9860", Accent2Text = "#FFFFFF",
            TextPrimary = "#201408", TextSecondary = "#584030", TextMuted = "#907060", TextDim = "#C0A888",
            BorderSubtle = "#D8CEB8", BorderMedium = "#C4B89E", NavSelected = "#EAE0CC",
        },
    ];
}
