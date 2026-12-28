using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CryptoFolio.App.Services;
using CryptoFolio.Core.Localization;
using CryptoFolio.Core.Market;
using CryptoFolio.Core.Models;
using CryptoFolio.Core.Portfolio;
using CryptoFolio.Mobile.Services;

namespace CryptoFolio.Mobile.ViewModels;

public sealed record CoinItem(CoinInfo Coin, bool Tracked)
{
    public string Symbol => Coin.Symbol;
    public string Name => Coin.Name;
    public string Rank => (Coin.Rank is { } r ? "#" + r : "") + (Tracked ? Loc.T(" · déjà suivi") : "");
}

/// <summary>Ajout d'un token : recherche CoinMarketCap ou saisie manuelle.</summary>
public sealed partial class AssetSearchVm(PortfolioService service) : ObservableObject
{
    public TaskCompletionSource<Asset?> Completion { get; } = new();

    [ObservableProperty] private string _query = "";
    [ObservableProperty] private IReadOnlyList<CoinItem> _results = [];
    [ObservableProperty] private string _message = Loc.T("Symbole (ex. ADA) ou nom (ex. Cardano).");
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private bool _manual;
    [ObservableProperty] private string _manualSymbol = "";
    [ObservableProperty] private string _manualName = "";
    [ObservableProperty] private string _manualPrice = "";

    [RelayCommand]
    private async Task SearchAsync()
    {
        if (string.IsNullOrWhiteSpace(Query)) return;
        IsBusy = true;
        try
        {
            
            Results = (await service.SearchCoinsAsync(Query)).Select(c => new CoinItem(c, service.IsTracked(c))).ToList();
            Message = Results.Count == 0 ? Loc.T("Aucun résultat : utilisez la saisie manuelle.") : Loc.T("Touchez un token pour l'ajouter.");
        }
        catch (CoinMarketCapException ex) { Message = ex.Message; }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private async Task PickAsync(CoinItem? item)
    {
        if (item is null) return;
        IsBusy = true;
        try { await FinishAsync(await service.AddAssetFromCmcAsync(item.Coin)); }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private async Task AddManualAsync()
    {
        decimal? price = null;
        if (!string.IsNullOrWhiteSpace(ManualPrice))
        {
            if (!Fmt.TryParseDecimal(ManualPrice, out var p)) { Message = Loc.T("Prix invalide."); return; }
            price = p;
        }
        try { await FinishAsync(await service.AddManualAssetAsync(ManualSymbol, ManualName, price)); }
        catch (ArgumentException ex) { Message = ex.Message; }
    }

    [RelayCommand]
    private void ToggleManual() => Manual = !Manual;

    [RelayCommand]
    private Task CancelAsync() => FinishAsync(null);

    private async Task FinishAsync(Asset? asset)
    {
        await Ui.Nav.PopModalAsync();
        Completion.TrySetResult(asset);
    }
}
