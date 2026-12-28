using CryptoFolio.Core.Localization;

namespace CryptoFolio.App.Services;

/// <summary>
/// Palette de couleurs d'un thème (codes « #RRGGBB » ou « #AARRGGBB »).
/// Fichier partagé entre l'application Windows et l'application Android (lien de compilation).
/// </summary>
public sealed record ThemePalette(
    string Id, string Name, bool IsDark,
    string Bg, string Surface, string SurfaceHigh, string Stroke, string Nav,
    string Text, string TextDim, string TextFaint,
    string Accent, string AccentText,
    string Positive, string Negative, string Warning, string Staking)
{
    /// <summary>Nom affiché, dans la langue de l'interface (le nom français sert de clé de traduction).</summary>
    public string Name { get => Loc.T(field); init => field = value; } = Name;

    /// <summary>Couleur de survol / sélection légère (accent très transparent).</summary>
    public string AccentSoft => "#26" + Accent[^6..];
    /// <summary>Voile léger pour distinguer une zone (badge, encart).</summary>
    public string Overlay => IsDark ? "#16FFFFFF" : "#0F000000";
}

public static class Themes
{
    public const string SettingKey = "theme";

    public static readonly ThemePalette Noir = new("noir", "Noir", true,
        Bg: "#0E0F12", Surface: "#1A1C21", SurfaceHigh: "#262930", Stroke: "#2EFFFFFF", Nav: "#141519",
        Text: "#F3F3F3", TextDim: "#B4B8C0", TextFaint: "#7C818B",
        Accent: "#60CDFF", AccentText: "#0B1022",
        Positive: "#4CC38A", Negative: "#F06A6A", Warning: "#F2C94C", Staking: "#B18CF5");

    public static readonly ThemePalette Blanc = new("blanc", "Blanc", false,
        Bg: "#F3F4F6", Surface: "#FFFFFF", SurfaceHigh: "#E9EBEF", Stroke: "#1F000000", Nav: "#FFFFFF",
        Text: "#1A1C21", TextDim: "#5A606C", TextFaint: "#8A909B",
        Accent: "#0A6CD6", AccentText: "#FFFFFF",
        Positive: "#17915A", Negative: "#D23F3F", Warning: "#B07F0C", Staking: "#7A4FD6");

    public static readonly ThemePalette BleuCiel = new("bleu-ciel", "Bleu ciel", false,
        Bg: "#E6F2FC", Surface: "#FFFFFF", SurfaceHigh: "#D8EAF8", Stroke: "#2B2F6FA8", Nav: "#D2E7F8",
        Text: "#0F2A44", TextDim: "#46627D", TextFaint: "#7D95AC",
        Accent: "#1A84DE", AccentText: "#FFFFFF",
        Positive: "#17915A", Negative: "#D23F3F", Warning: "#A97A0A", Staking: "#7A4FD6");

    public static readonly ThemePalette BleuNuit = new("bleu-nuit", "Bleu nuit", true,
        Bg: "#0A1324", Surface: "#122039", SurfaceHigh: "#1B2C4B", Stroke: "#3A5B7DB8", Nav: "#0E1A30",
        Text: "#EAF1FB", TextDim: "#A7B8D2", TextFaint: "#6F84A6",
        Accent: "#5AA9FF", AccentText: "#06152B",
        Positive: "#4CC38A", Negative: "#F06A6A", Warning: "#F2C94C", Staking: "#B18CF5");

    public static readonly ThemePalette VioletSombre = new("violet-sombre", "Violet sombre", true,
        Bg: "#140F1E", Surface: "#20192F", SurfaceHigh: "#2C2340", Stroke: "#3AB9A2E6", Nav: "#1A1427",
        Text: "#F1ECFA", TextDim: "#BBAED3", TextFaint: "#8678A0",
        Accent: "#B58CFF", AccentText: "#1A0E33",
        Positive: "#4CC38A", Negative: "#F06A6A", Warning: "#F2C94C", Staking: "#6FD3E8");

    public static readonly ThemePalette Orange = new("orange", "Orange", true,
        Bg: "#16110D", Surface: "#231B14", SurfaceHigh: "#30251B", Stroke: "#38FFB27A", Nav: "#1C1610",
        Text: "#FBF3EC", TextDim: "#D2BFAE", TextFaint: "#9A8676",
        Accent: "#FF8C2E", AccentText: "#2A1300",
        Positive: "#4CC38A", Negative: "#F06A6A", Warning: "#FFD166", Staking: "#B18CF5");

    public static IReadOnlyList<ThemePalette> All { get; } = [Noir, Blanc, BleuCiel, BleuNuit, VioletSombre, Orange];

    public static ThemePalette Find(string? id) => All.FirstOrDefault(t => t.Id == id) ?? Noir;

    /// <summary>Thème actif (changé par l'écran Paramètres).</summary>
    public static ThemePalette Current { get; set; } = Noir;

    public static event Action? Changed;

    public static void Apply(ThemePalette palette)
    {
        Current = palette;
        Changed?.Invoke();
    }
}
