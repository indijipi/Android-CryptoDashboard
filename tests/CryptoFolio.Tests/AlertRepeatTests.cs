using CryptoFolio.Core.Data;
using CryptoFolio.Core.Market;
using CryptoFolio.Core.Models;
using CryptoFolio.Core.Portfolio;
using Xunit;

namespace CryptoFolio.Tests;

public class AlertRepeatTests
{
    private static async Task<(PortfolioService Svc, Asset Btc)> CreateAsync()
    {
        var db = Path.Combine(Path.GetTempPath(), $"cf-alerts-{Guid.NewGuid():N}.db");
        var svc = new PortfolioService(() => new AppDbContext(db), new CoinMarketCapClient(new HttpClient()));
        svc.Initialize();
        await svc.LoadAsync();
        var btc = await svc.AddManualAssetAsync("BTC", "Bitcoin", 100_000m);
        return (svc, btc);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(3, 3)]
    [InlineData(0, 5)]
    public async Task Alert_fires_the_chosen_number_of_times(int repeat, int expectedHits)
    {
        var (svc, btc) = await CreateAsync();
        await svc.SavePriceAlertAsync(new PriceAlert { AssetId = btc.Id, Above = true, PriceUsd = 90_000m, Repeat = repeat });
        var total = 0;
        for (var i = 0; i < 5; i++) total += (await svc.CheckAlertsAsync()).Count;
        Assert.Equal(expectedHits, total);
        var alert = Assert.Single(svc.PriceAlerts);
        Assert.Equal(repeat == 0, alert.Enabled);   // « indéfiniment » reste active
        Assert.NotNull((await svc.CheckAlertsAsync()).FirstOrDefault()?.AlertId ?? (repeat == 0 ? null : alert.Id));
    }

    [Fact]
    public async Task Global_switch_off_stops_alerts_and_reenable_resets_count()
    {
        var (svc, btc) = await CreateAsync();
        await svc.SavePriceAlertAsync(new PriceAlert { AssetId = btc.Id, Above = true, PriceUsd = 90_000m, Repeat = 1 });
        await svc.SetAlertsEnabledAsync(false);
        Assert.Empty(await svc.CheckAlertsAsync());
        await svc.SetAlertsEnabledAsync(true);
        var hit = Assert.Single(await svc.CheckAlertsAsync());
        Assert.Equal(svc.PriceAlerts[0].Id, hit.AlertId);
        Assert.Empty(await svc.CheckAlertsAsync());                    // une seule fois
        await svc.SetPriceAlertEnabledAsync(svc.PriceAlerts[0].Id, true); // réactivée
        Assert.Single(await svc.CheckAlertsAsync());
    }
}
