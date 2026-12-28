using CryptoFolio.Mobile.Services;
using CryptoFolio.Mobile.ViewModels;

namespace CryptoFolio.Mobile.Views;

/// <summary>Ouvre le détail d'une crypto ou d'un wallet par-dessus l'écran courant ; « Retour » y ramène.</summary>
public static class DetailNavigation
{
    private static bool _opening;

    public static Task ShowPositionAsync(int assetId)
    {
        var vm = App.Services.GetRequiredService<PortfolioVm>();
        return OpenAsync(vm, () => vm.SelectAsset(assetId) ? new PositionDetailPage(vm, closeOnUnfold: false) : null);
    }

    public static Task ShowWalletAsync(int walletId)
    {
        var vm = App.Services.GetRequiredService<WalletDetailVm>();
        return OpenAsync(vm, () => { vm.Show(walletId); return new WalletDetailPage(vm); });
    }

    private static async Task OpenAsync(PageVm vm, Func<Page?> create)
    {
        if (_opening) return; // double appui
        _opening = true;
        try
        {
            if (create() is not { } page) return;
            // La page ouverte suit les cours en direct ; à sa fermeture, l'écran précédent reprend la main.
            var previous = PageVm.Active;
            var window = Application.Current!.Windows[0];
            void OnPopped(object? sender, ModalPoppedEventArgs e)
            {
                if (e.Modal != page) return;
                window.ModalPopped -= OnPopped;
                if (ReferenceEquals(PageVm.Active, vm)) PageVm.Activate(previous);
            }
            window.ModalPopped += OnPopped;
            PageVm.Activate(vm);
            await Ui.Nav.PushModalAsync(page);
        }
        finally { _opening = false; }
    }
}
