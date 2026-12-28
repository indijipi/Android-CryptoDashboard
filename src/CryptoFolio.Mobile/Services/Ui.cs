using CryptoFolio.Core.Localization;

namespace CryptoFolio.Mobile.Services;

/// <summary>Couleurs de tendance et accès aux boîtes de dialogue de la page au premier plan.</summary>
public static class Ui
{
    // Couleurs du thème actif (voir ThemeColors).
    public static Color Positive => ThemeColors.Color(ThemeColors.Theme.Positive);
    public static Color Negative => ThemeColors.Color(ThemeColors.Theme.Negative);
    public static Color Neutral => ThemeColors.Color(ThemeColors.Theme.Text);
    public static Color Dim => ThemeColors.Color(ThemeColors.Theme.TextDim);
    public static Color StakingColor => ThemeColors.Color(ThemeColors.Theme.Staking);
    public static Color Accent => ThemeColors.Color(ThemeColors.Theme.Accent);
    public static Color Warning => ThemeColors.Color(ThemeColors.Theme.Warning);

    public static Color Of(decimal v) => v > 0 ? Positive : v < 0 ? Negative : Neutral;
    public static Color Of(double? v) => v is > 0 ? Positive : v is < 0 ? Negative : Neutral;

    public static readonly Color[] Palette =
    [
        Color.FromArgb("#F7931A"), Color.FromArgb("#627EEA"), Color.FromArgb("#14F195"), Color.FromArgb("#00B4D8"),
        Color.FromArgb("#E05A9B"), Color.FromArgb("#F2C94C"), Color.FromArgb("#9B6BF2"), Color.FromArgb("#4CC38A"),
        Color.FromArgb("#EF6F6C"), Color.FromArgb("#8D99AE"),
    ];

    public static Page Top
    {
        get
        {
            var root = Application.Current!.Windows[0].Page!;
            return root.Navigation.ModalStack.LastOrDefault() ?? root;
        }
    }

    public static INavigation Nav => Application.Current!.Windows[0].Page!.Navigation;

    public static Task Alert(string title, string message) => Top.DisplayAlertAsync(title, message, "OK");
    public static Task<bool> Confirm(string title, string message, string? accept = null) =>
        Top.DisplayAlertAsync(title, message, accept ?? Loc.T("Confirmer"), Loc.T("Annuler"));
}

/// <summary>Icônes Material (police MaterialIcons).</summary>
public static class Icons
{
    public const string Dashboard = "";
    public const string Wallet = "";
    public const string Market = "\ue8e5"; // trending_up
    public const string Alert = "\ue7f4"; // notifications
    public const string Swap = "";
    public const string Calculate = "";
    public const string Settings = "";
    public const string Refresh = "";
    public const string Add = "";
    public const string Edit = "";
    public const string Delete = "";
    public const string Close = "";
    public const string Search = "";
    public const string Back = "";
    public const string Chevron = "";
    public const string Share = "";
}
