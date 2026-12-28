using CryptoFolio.App.Services;
using CryptoFolio.Core.Market;
using CryptoFolio.Core.Portfolio;

namespace CryptoFolio.App.ViewModels;

/// <summary>Onglet « Marché » : données publiques, sans clé CoinMarketCap (voir <see cref="MarketBoard"/>).</summary>
public sealed class MarketViewModel(PortfolioService service, DisplayCurrency currency, PublicMarketClient client) : PageViewModel(service, currency)
{
    public MarketBoard Board { get; } = new(client, service, currency);

    public override void Rebuild() { }
}
