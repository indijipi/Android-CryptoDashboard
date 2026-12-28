using System.Windows.Markup;
using CryptoFolio.Core.Localization;

namespace CryptoFolio.App.Services;

/// <summary>
/// Texte traduit dans le XAML : <c>Text="{l:T 'Tableau de bord'}"</c> (avec <c>xmlns:l="clr-namespace:CryptoFolio.App.Services"</c>).
/// Dans le texte, l'apostrophe typographique ’ remplace l'apostrophe droite (« Devise d’affichage »).
/// </summary>
[MarkupExtensionReturnType(typeof(string))]
public sealed class TExtension : MarkupExtension
{
    public TExtension() { }
    public TExtension(string text) => Text = text;

    [ConstructorArgument("text")]
    public string Text { get; set; } = "";

    public override object ProvideValue(IServiceProvider serviceProvider) => Loc.T(Text);
}
