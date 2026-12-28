using CryptoFolio.App.Services;
using CryptoFolio.Core.Market;
using CryptoFolio.Mobile.Services;

namespace CryptoFolio.Mobile.ViewModels;

/// <summary>Onglet « Marché » : données publiques, sans clé CoinMarketCap (voir <see cref="MarketBoard"/>).</summary>
public sealed class MarketVm(AppState state, PublicMarketClient client) : PageVm(state)
{
    public MarketBoard Board { get; } = new(client, state.Service, state.Currency);

    public override void Rebuild() { }
}
