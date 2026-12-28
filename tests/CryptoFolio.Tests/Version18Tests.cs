using CryptoFolio.Core.Data;
using CryptoFolio.Core.Market;
using CryptoFolio.Core.Models;
using CryptoFolio.Core.Portfolio;

namespace CryptoFolio.Tests;

public class Version18Tests
{
    private static async Task<PortfolioService> CreateAsync(string? path = null)
    {
        var db = path ?? Path.Combine(Path.GetTempPath(), $"cf-18-{Guid.NewGuid():N}.db");
        var svc = new PortfolioService(() => new AppDbContext(db), new CoinMarketCapClient(new HttpClient()));
        svc.Initialize();
        await svc.LoadAsync();
        return svc;
    }

    private static Transaction Buy(int asset, decimal qty, decimal usd) =>
        new() { Kind = TxKind.Buy, WalletId = 1, AssetInId = asset, QtyIn = qty, ValueUsd = usd };

    [Fact]
    public async Task New_installation_starts_with_nothing_invested()
    {
        var svc = await CreateAsync();
        Assert.Equal(0m, svc.EurInvestedBase);
        Assert.Equal(0m, svc.TotalInvestedEur);
    }

    [Fact]
    public void Value_before_uses_each_coin_change()
    {
        var a = new Asset { Id = 1, Symbol = "A", PriceUsd = 110, Change24h = 10, Change7d = -50 };
        var b = new Asset { Id = 2, Symbol = "B", PriceUsd = 50 };                    // variation inconnue : cours actuel
        var r = PortfolioCalculator.Compute([Buy(1, 2, 100), Buy(2, 1, 40)], [a, b]);
        Assert.Equal(270m, r.TotalValueUsd);
        Assert.Equal(250m, r.ValueBefore(x => x.Change24h));                          // 2 × 100 + 50
        Assert.Equal(490m, r.ValueBefore(x => x.Change7d));                           // 2 × 220 + 50
    }

    [Fact]
    public void Value_before_is_unknown_without_any_change()
    {
        var a = new Asset { Id = 1, Symbol = "A", PriceUsd = 110, Change7d = -100 };
        var r = PortfolioCalculator.Compute([Buy(1, 2, 100)], [a]);
        Assert.Null(r.ValueBefore(x => x.Change24h));
        Assert.Null(r.ValueBefore(x => x.Change7d));                                  // −100 % : pas de division par zéro
        Assert.Null(PortfolioCalculator.Compute([], []).ValueBefore(x => x.Change24h));
    }

    [Fact]
    public async Task Hidden_assets_are_remembered_and_still_counted()
    {
        var path = Path.Combine(Path.GetTempPath(), $"cf-18-{Guid.NewGuid():N}.db");
        var svc = await CreateAsync(path);
        var w = await svc.SaveWalletAsync(new Wallet { Name = "Ledger" });
        var a = await svc.AddManualAssetAsync("AAA", "A", 10);
        await svc.SaveTransactionAsync(new Transaction { Kind = TxKind.Buy, WalletId = w.Id, AssetInId = a.Id, QtyIn = 3, ValueUsd = 20 });
        await svc.SetAssetHiddenAsync(a.Id, true);

        var again = await CreateAsync(path);
        Assert.Contains(a.Id, again.HiddenAssetIds);
        Assert.Equal(30m, again.Result.TotalValueUsd);
        await again.SetAssetHiddenAsync(a.Id, false);
        Assert.Empty(again.HiddenAssetIds);
    }

    [Fact]
    public async Task Only_an_unused_asset_can_be_deleted()
    {
        var svc = await CreateAsync();
        var w = await svc.SaveWalletAsync(new Wallet { Name = "Ledger" });
        var used = await svc.AddManualAssetAsync("AAA", "A", 10);
        var unused = await svc.AddManualAssetAsync("BBB", "B", 10);
        await svc.SaveTransactionAsync(new Transaction { Kind = TxKind.Buy, WalletId = w.Id, AssetInId = used.Id, QtyIn = 3, ValueUsd = 20 });
        await svc.SavePriceAlertAsync(new PriceAlert { AssetId = unused.Id, PriceUsd = 20 });
        await svc.SaveSellTargetsAsync(unused.Id, [(20m, 50m)]);
        await svc.SetAssetHiddenAsync(unused.Id, true);

        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.DeleteAssetAsync(used.Id));
        await svc.DeleteAssetAsync(unused.Id);

        Assert.Equal(used.Id, Assert.Single(svc.Assets).Id);
        Assert.Empty(svc.PriceAlerts);
        Assert.Empty(svc.SellTargets);
        Assert.Empty(svc.HiddenAssetIds);
        Assert.Single(svc.Transactions);
    }
}
