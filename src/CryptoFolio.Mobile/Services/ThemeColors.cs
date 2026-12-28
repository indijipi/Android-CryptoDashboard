using CryptoFolio.App.Services;

namespace CryptoFolio.Mobile.Services;

/// <summary>
/// Applique un thème à l'application mobile : les couleurs nommées (Bg, Surface, Accent…) sont remplacées
/// dans les ressources (les vues utilisent DynamicResource), et les couleurs dessinées par le code
/// (graphiques, navigation) lisent <see cref="Theme"/>.
/// </summary>
public static class ThemeColors
{
    private static readonly Dictionary<string, Color> Cache = [];

    public static ThemePalette Theme => Themes.Current;

    public static Color Color(string hex)
    {
        lock (Cache)
        {
            if (!Cache.TryGetValue(hex, out var c)) Cache[hex] = c = Microsoft.Maui.Graphics.Color.FromArgb(hex);
            return c;
        }
    }

    public static void Apply(ThemePalette p)
    {
        var r = Application.Current!.Resources;
        r["Bg"] = Color(p.Bg);
        r["Surface"] = Color(p.Surface);
        r["SurfaceHigh"] = Color(p.SurfaceHigh);
        r["Stroke"] = Color(p.Stroke);
        r["Nav"] = Color(p.Nav);
        r["Text"] = Color(p.Text);
        r["TextDim"] = Color(p.TextDim);
        r["TextFaint"] = Color(p.TextFaint);
        r["Accent"] = Color(p.Accent);
        r["AccentText"] = Color(p.AccentText);
        r["AccentSoft"] = Color(p.AccentSoft);
        r["Overlay"] = Color(p.Overlay);
        r["Positive"] = Color(p.Positive);
        r["Negative"] = Color(p.Negative);
        r["Warning"] = Color(p.Warning);
        r["Staking"] = Color(p.Staking);
        Application.Current.UserAppTheme = p.IsDark ? AppTheme.Dark : AppTheme.Light;
#if ANDROID
        // Icônes de la barre d'état et de navigation : claires sur fond sombre, sombres sur fond clair.
        if (Microsoft.Maui.ApplicationModel.Platform.CurrentActivity?.Window is { } w
            && AndroidX.Core.View.WindowCompat.GetInsetsController(w, w.DecorView) is { } controller)
        {
            controller.AppearanceLightStatusBars = !p.IsDark;
            controller.AppearanceLightNavigationBars = !p.IsDark;
        }
#endif
        Themes.Apply(p);
    }
}
