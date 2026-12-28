using System.Windows;
using System.Windows.Media;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace CryptoFolio.App.Services;

/// <summary>
/// Applique un thème (<see cref="Themes"/>) à l'application Windows : thème clair/sombre de WPF-UI,
/// couleur d'accent, fond de fenêtre, cartes, textes et couleurs propres à CryptoFolio (ressources « Cf… »).
/// Les vues utilisent DynamicResource : le changement est immédiat.
/// </summary>
public static class ThemeManager
{
    private static readonly Dictionary<string, SolidColorBrush> Cache = [];

    public static Color ColorOf(string hex) => (Color)ColorConverter.ConvertFromString(hex);

    /// <summary>Pinceau figé (réutilisable) pour une couleur « #RRGGBB » / « #AARRGGBB ».</summary>
    public static SolidColorBrush BrushOf(string hex)
    {
        if (Cache.TryGetValue(hex, out var b)) return b;
        b = new SolidColorBrush(ColorOf(hex));
        b.Freeze();
        return Cache[hex] = b;
    }

    public static void Apply(ThemePalette p)
    {
        var app = Application.Current;
        var baseTheme = p.IsDark ? ApplicationTheme.Dark : ApplicationTheme.Light;
        ApplicationThemeManager.Apply(baseTheme, WindowBackdropType.None, updateAccent: false);
        ApplicationAccentColorManager.Apply(ColorOf(p.Accent), baseTheme);

        var r = app.Resources;
        void Set(string key, string hex)
        {
            r[key] = BrushOf(hex);
        }
        r["ApplicationBackgroundColor"] = ColorOf(p.Bg);
        Set("ApplicationBackgroundBrush", p.Bg);
        Set("CardBackgroundFillColorDefaultBrush", p.Surface);
        Set("CardBackgroundFillColorSecondaryBrush", p.SurfaceHigh);
        Set("CardStrokeColorDefaultBrush", p.Stroke);
        Set("TextFillColorPrimaryBrush", p.Text);
        Set("TextFillColorSecondaryBrush", p.TextDim);
        Set("TextFillColorTertiaryBrush", p.TextFaint);

        Set("CfBgBrush", p.Bg);
        Set("CfNavBrush", p.Nav);
        Set("CfSurfaceBrush", p.Surface);
        Set("CfSurfaceHighBrush", p.SurfaceHigh);
        Set("CfAccentBrush", p.Accent);
        Set("CfAccentSoftBrush", p.AccentSoft);
        Set("CfOverlayBrush", p.Overlay);
        Set("CfPositiveBrush", p.Positive);
        Set("CfNegativeBrush", p.Negative);
        Set("CfWarningBrush", p.Warning);
        Set("CfStakingBrush", p.Staking);
        Set("CfNegativeSoftBrush", "#66" + p.Negative[^6..]);

        foreach (Window w in app.Windows)
        {
            if (w is FluentWindow fw) fw.WindowBackdropType = WindowBackdropType.None;
            w.Background = BrushOf(p.Bg);
        }
        Themes.Apply(p);
    }
}
