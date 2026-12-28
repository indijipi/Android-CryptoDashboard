using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CryptoFolio.App.Services;
using CryptoFolio.Core.Localization;
using CryptoFolio.Core.Market;
using CryptoFolio.Core.Models;
using CryptoFolio.Core.Portfolio;

namespace CryptoFolio.App.ViewModels;

public sealed record CoinResult(CoinInfo Coin, bool AlreadyTracked)
{
    public string Symbol => Coin.Symbol;
    public string Name => Coin.Name;
    public string Rank => Coin.Rank is { } r ? "#" + r : "—";
    public string Status => AlreadyTracked ? Loc.T("déjà suivi") : "";
}

/// <summary>Ajout d'un token : recherche CoinMarketCap ou saisie manuelle (token non listé).</summary>
public sealed partial class AssetSearchViewModel(PortfolioService service) : ObservableObject
{
    public event Action<bool>? CloseRequested;
    public Asset? Result { get; private set; }

    [ObservableProperty] private string _query = "";
    [ObservableProperty] private IReadOnlyList<CoinResult> _results = [];
    [ObservableProperty] private CoinResult? _selected;
    [ObservableProperty] private string _message = Loc.T("Tapez un symbole (ex. ADA) ou un nom (ex. Cardano), puis Entrée.");
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private bool _manualMode;
    [ObservableProperty] private string _manualSymbol = "";
    [ObservableProperty] private string _manualName = "";
    [ObservableProperty] private string _manualPrice = "";

    [RelayCommand]
    private async Task SearchAsync()
    {
        if (string.IsNullOrWhiteSpace(Query)) return;
        IsBusy = true;
        Message = Loc.T("Recherche…");
        try
        {
            
            Results = (await service.SearchCoinsAsync(Query)).Select(c => new CoinResult(c, service.IsTracked(c))).ToList();
            Selected = Results.FirstOrDefault();
            Message = Results.Count == 0 ? Loc.T("Aucun token trouvé. Vous pouvez l'ajouter manuellement.") : Loc.F("{0} résultat(s), triés par rang CoinMarketCap.", Results.Count);
        }
        catch (CoinMarketCapException ex)
        {
            Message = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task AddAsync()
    {
        try
        {
            IsBusy = true;
            if (ManualMode)
            {
                decimal? price = null;
                if (!string.IsNullOrWhiteSpace(ManualPrice))
                {
                    if (!Fmt.TryParseDecimal(ManualPrice, out var p)) { Message = Loc.T("Prix invalide."); return; }
                    price = p;
                }
                Result = await service.AddManualAssetAsync(ManualSymbol, ManualName, price);
            }
            else
            {
                if (Selected is null) { Message = Loc.T("Sélectionnez un token dans la liste."); return; }
                Result = await service.AddAssetFromCmcAsync(Selected.Coin);
            }
            CloseRequested?.Invoke(true);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            Message = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void Cancel() => CloseRequested?.Invoke(false);
}
