using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CryptoFolio.App.Services;
using CryptoFolio.Core.Portfolio;

namespace CryptoFolio.App.ViewModels;

/// <summary>Base des écrans : se reconstruit quand les données ou la devise d'affichage changent.</summary>
public abstract class PageViewModel : ObservableObject
{
    protected PageViewModel(PortfolioService service, DisplayCurrency currency)
    {
        Service = service;
        Currency = currency;
        service.Changed += (_, _) => Rebuild();
        currency.Changed += (_, _) => Rebuild();
    }

    protected PortfolioService Service { get; }
    public DisplayCurrency Currency { get; }

    public abstract void Rebuild();
}

public static class Tone
{
    // Couleurs du thème actif.
    public static Brush Positive => ThemeManager.BrushOf(Themes.Current.Positive);
    public static Brush Negative => ThemeManager.BrushOf(Themes.Current.Negative);
    public static Brush Neutral => ThemeManager.BrushOf(Themes.Current.Text);
    public static Brush Accent => ThemeManager.BrushOf(Themes.Current.Accent);
    public static Brush Warning => ThemeManager.BrushOf(Themes.Current.Warning);
    public static Brush Staking => ThemeManager.BrushOf(Themes.Current.Staking);
    public static Brush Dim => ThemeManager.BrushOf(Themes.Current.TextDim);

    public static Brush Of(decimal v) => v > 0 ? Positive : v < 0 ? Negative : Neutral;
    public static Brush Of(double? v) => v is > 0 ? Positive : v is < 0 ? Negative : Neutral;

}
