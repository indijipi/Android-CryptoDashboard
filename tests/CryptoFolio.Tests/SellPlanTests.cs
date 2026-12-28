using CryptoFolio.Core.Data;
using CryptoFolio.Core.Models;
using CryptoFolio.Core.Portfolio;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CryptoFolio.Tests;

public class SellPlanTests
{
    private static Position Position(decimal units, decimal cost, decimal price)
    {
        var asset = new Asset { Id = 1, Symbol = "SOL", PriceUsd = price };
        var w = new Wallet { Id = 1, Name = "W" };
        var tx = new Transaction { Id = 1, Kind = TxKind.Buy, WalletId = 1, Wallet = w, AssetInId = 1, AssetIn = asset, QtyIn = units, ValueUsd = cost };
        return PortfolioCalculator.Compute([tx], [asset]).Positions.Single();
    }

    [Fact]
    public void Tiers_are_sorted_and_use_average_cost()
    {
        var p = Position(100, 1000, 20); // prix moyen 10 $
        var plan = PortfolioCalculator.PlanSales(p, [(50m, 25m), (30m, 50m)]);

        Assert.Equal(2, plan.Steps.Count);
        Assert.Equal(30m, plan.Steps[0].PriceUsd);
        Assert.Equal(50m, plan.Steps[0].Units);
        Assert.Equal(1500m, plan.Steps[0].ProceedsUsd);
        Assert.Equal(1000m, plan.Steps[0].GainUsd);          // 1500 − 50 × 10
        Assert.Equal(25m, plan.Steps[1].Units);
        Assert.Equal(1250m, plan.Steps[1].ProceedsUsd);
        Assert.Equal(2750m, plan.ProceedsUsd);
        Assert.Equal(2000m, plan.GainUsd);
        Assert.Equal(25m, plan.RemainingUnits);
        Assert.Equal(1250m, plan.RemainingValueUsd);          // reste valorisé au dernier palier (50 $)
        Assert.Equal(0.5, plan.Steps[0].DistancePct!.Value, 6);
        Assert.False(plan.Steps[0].Reached);
    }

    [Fact]
    public void Total_above_100_percent_is_capped()
    {
        var p = Position(10, 100, 5);
        var plan = PortfolioCalculator.PlanSales(p, [(10m, 80m), (20m, 50m)]);

        Assert.True(plan.OverAllocated);
        Assert.Equal(100m, plan.SoldPercent);
        Assert.Equal(20m, plan.Steps[1].Percent);
        Assert.Equal(0m, plan.RemainingUnits);
    }

    [Fact]
    public void Existing_target_prices_become_a_100_percent_tier_on_upgrade()
    {
        var path = Path.Combine(Path.GetTempPath(), $"cf-sell-{Guid.NewGuid():N}.db");
        try
        {
            // Base « ancienne version » : pas de table SellTargets.
            using (var db = new AppDbContext(path))
            {
                db.Database.EnsureCreated();
                db.Assets.Add(new Asset { Symbol = "BTC", TargetPriceUsd = 150000m });
                db.Assets.Add(new Asset { Symbol = "ETH" });
                db.SaveChanges();
                db.Database.ExecuteSqlRaw("DROP TABLE SellTargets;");
            }
            using (var db = new AppDbContext(path))
            {
                db.EnsureSchema();
                var t = db.SellTargets.Single();
                Assert.Equal(150000m, t.PriceUsd);
                Assert.Equal(100m, t.Percent);
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }
}
