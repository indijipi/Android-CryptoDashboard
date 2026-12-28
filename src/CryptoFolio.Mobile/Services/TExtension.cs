using CryptoFolio.Core.Localization;

namespace CryptoFolio.Mobile.Services;

/// <summary>
/// Texte traduit dans le XAML : <c>Text="{ms:T 'Tableau de bord'}"</c> (avec <c>xmlns:ms="clr-namespace:CryptoFolio.Mobile.Services"</c>).
/// Dans le texte, l'apostrophe typographique ’ remplace l'apostrophe droite (« Devise d’affichage »).
/// Les espaces en début et en fin de texte sont supprimés à l'analyse du XAML : les mettre dans un Span à part.
/// </summary>
[ContentProperty(nameof(Text))]
[AcceptEmptyServiceProvider]
public sealed class TExtension : IMarkupExtension<string>
{
    public string Text { get; set; } = "";

    public string ProvideValue(IServiceProvider serviceProvider) => Loc.T(Text);

    object IMarkupExtension.ProvideValue(IServiceProvider serviceProvider) => ProvideValue(serviceProvider);
}

/// <summary>Traduit une valeur enregistrée en français (type de wallet, sens d'une alerte…) au moment de l'affichage : <c>Converter={StaticResource Loc}</c>.</summary>
public sealed class LocConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) =>
        value is string s ? Loc.T(s) : value;

    public object? ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) => throw new NotSupportedException();
}
