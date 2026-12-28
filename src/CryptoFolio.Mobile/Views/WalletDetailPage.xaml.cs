using CryptoFolio.Mobile.ViewModels;

namespace CryptoFolio.Mobile.Views;

/// <summary>Cryptos stockées dans un wallet / exchange (ouverte depuis l'accueil).</summary>
public partial class WalletDetailPage : ContentPage
{
    public WalletDetailPage(WalletDetailVm vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }

    private async void OnBack(object? sender, EventArgs e) => await Navigation.PopModalAsync();

    private async void OnCoinTapped(object? sender, TappedEventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is WalletCoinItem item) await DetailNavigation.ShowPositionAsync(item.AssetId);
    }
}
