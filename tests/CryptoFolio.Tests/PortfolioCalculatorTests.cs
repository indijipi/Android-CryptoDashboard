using CryptoFolio.Core.Models;
using CryptoFolio.Core.Portfolio;

namespace CryptoFolio.Tests;

public class PortfolioCalculatorTests
{
    private static readonly Asset Btc = new() { Id = 1, Symbol = "BTC", PriceUsd = 60000 };
    private static readonly Asset Eth = new() { Id = 2, Symbol = "ETH", PriceUsd = 2000 };
    private const int Binance = 10, Tangem = 11;
    private int _id;

    private Transaction Tx(TxKind kind, string date, int? inId = null, decimal qtyIn = 0, int? outId = null, decimal qtyOut = 0,
        decimal value = 0, decimal fee = 0, int wallet = Binance, int? to = null) => new()
    {
        Id = ++_id, Kind = kind, Date = DateTime.Parse(date), AssetInId = inId, QtyIn = qtyIn, AssetOutId = outId, QtyOut = qtyOut,
        ValueUsd = value, FeeUsd = fee, WalletId = wallet, ToWalletId = to,
    };

    private static Position Pos(PortfolioResult r, string sym) => r.Positions.Single(p => p.Asset.Symbol == sym);

    [Fact]
    public void Buys_use_weighted_average_price_including_fees()
    {
        var r = PortfolioCalculator.Compute(
        [
            Tx(TxKind.Buy, "2025-01-01", inId: 1, qtyIn: 0.1m, value: 4000, fee: 10),
            Tx(TxKind.Buy, "2025-02-01", inId: 1, qtyIn: 0.1m, value: 6000, fee: 10),
        ], [Btc, Eth]);

        var btc = Pos(r, "BTC");
        Assert.Equal(0.2m, btc.Units);
        Assert.Equal(10020m, btc.CostBasisUsd);
        Assert.Equal(50100m, btc.AvgPriceUsd);
        Assert.Equal(12000m, btc.ValueUsd);
        Assert.Equal(1980m, btc.UnrealizedPnlUsd);
        Assert.Equal(10020m, r.NetFiatInvestedUsd);
    }

    [Fact]
    public void Sell_realizes_pnl_against_average_cost()
    {
        var r = PortfolioCalculator.Compute(
        [
            Tx(TxKind.Buy, "2025-01-01", inId: 1, qtyIn: 1, value: 40000),
            Tx(TxKind.Sell, "2025-03-01", outId: 1, qtyOut: 0.25m, value: 15000, fee: 50),
        ], [Btc, Eth]);

        var btc = Pos(r, "BTC");
        Assert.Equal(0.75m, btc.Units);
        Assert.Equal(30000m, btc.CostBasisUsd);
        Assert.Equal(15000m - 50m - 10000m, btc.RealizedPnlUsd);
        Assert.Equal(40000m - 14950m, r.NetFiatInvestedUsd);
    }

    [Fact]
    public void Swap_moves_value_between_assets_and_realizes_pnl_on_the_sold_one()
    {
        var r = PortfolioCalculator.Compute(
        [
            Tx(TxKind.Buy, "2025-01-01", inId: 2, qtyIn: 2, value: 3000),
            Tx(TxKind.Swap, "2025-02-01", inId: 1, qtyIn: 0.05m, outId: 2, qtyOut: 1, value: 2500),
        ], [Btc, Eth]);

        var eth = Pos(r, "ETH");
        var btc = Pos(r, "BTC");
        Assert.Equal(1m, eth.Units);
        Assert.Equal(1500m, eth.CostBasisUsd);
        Assert.Equal(1000m, eth.RealizedPnlUsd);
        Assert.Equal(0.05m, btc.Units);
        Assert.Equal(2500m, btc.CostBasisUsd);
        Assert.Equal(3000m, r.NetFiatInvestedUsd); // un swap n'injecte pas de fiat
        Assert.Empty(r.Warnings);
    }

    [Fact]
    public void Transfer_moves_units_between_wallets_and_network_fee_raises_average_price()
    {
        var r = PortfolioCalculator.Compute(
        [
            Tx(TxKind.Buy, "2025-01-01", inId: 2, qtyIn: 2, value: 4000),
            Tx(TxKind.Transfer, "2025-01-02", outId: 2, qtyOut: 2, qtyIn: 1.99m, to: Tangem),
        ], [Btc, Eth]);

        var eth = Pos(r, "ETH");
        Assert.Equal(1.99m, eth.Units);
        Assert.Equal(4000m, eth.CostBasisUsd);
        Assert.False(eth.UnitsByWallet.ContainsKey(Binance));
        Assert.Equal(1.99m, eth.UnitsByWallet[Tangem]);
    }

    [Fact]
    public void Staking_rewards_add_units_at_zero_cost_and_lower_average_price()
    {
        var r = PortfolioCalculator.Compute(
        [
            Tx(TxKind.Buy, "2025-01-01", inId: 2, qtyIn: 2, value: 4000),
            Tx(TxKind.Staking, "2025-02-01", inId: 2, qtyIn: 0.5m, value: 1100, wallet: Tangem),
        ], [Btc, Eth]);

        var eth = Pos(r, "ETH");
        Assert.Equal(2.5m, eth.Units);
        Assert.Equal(4000m, eth.CostBasisUsd);      // aucun coût ajouté
        Assert.Equal(1600m, eth.AvgPriceUsd);       // 4000 / 2,5 au lieu de 2000
        Assert.Equal(0.5m, eth.StakingUnits);
        Assert.Equal(1000m, eth.StakingValueUsd);   // 0,5 × 2000 $ (cours actuel)
        Assert.Equal(1100m, eth.StakingValueAtReceiptUsd);
        Assert.Equal(0.5m, eth.UnitsByWallet[Tangem]);
        Assert.Equal(4000m, r.NetFiatInvestedUsd);  // pas d'apport fiat

        // Une vente ultérieure profite du prix moyen abaissé.
        var r2 = PortfolioCalculator.Compute(
        [
            Tx(TxKind.Buy, "2025-01-01", inId: 2, qtyIn: 2, value: 4000),
            Tx(TxKind.Staking, "2025-02-01", inId: 2, qtyIn: 0.5m),
            Tx(TxKind.Sell, "2025-03-01", outId: 2, qtyOut: 2.5m, value: 5000),
        ], [Btc, Eth]);
        Assert.Equal(1000m, Pos(r2, "ETH").RealizedPnlUsd);
    }

    [Fact]
    public void Selling_more_than_held_is_clamped_and_reported()
    {
        var r = PortfolioCalculator.Compute(
        [
            Tx(TxKind.Buy, "2025-01-01", inId: 1, qtyIn: 0.1m, value: 5000),
            Tx(TxKind.Sell, "2025-01-02", outId: 1, qtyOut: 0.2m, value: 12000),
        ], [Btc, Eth]);

        Assert.Single(r.Warnings);
        var btc = Pos(r, "BTC");
        Assert.Equal(0m, btc.Units);
        Assert.False(btc.IsOpen);
        Assert.Equal(7000m, btc.RealizedPnlUsd);
    }

    [Fact]
    public void Simulation_matches_the_excel_new_invest_columns()
    {
        // WALLET!L9/M9 de l'Excel : BTC, 0.08452403 unités, 6030.13 $ investis, prix 63609.64, +200 $.
        var btc = new Asset { Id = 1, Symbol = "BTC", PriceUsd = 63609.642224059251m };
        var r = PortfolioCalculator.Compute([Tx(TxKind.Buy, "2026-05-15", inId: 1, qtyIn: 0.08452403m, value: 6030.13m)], [btc]);
        var sim = PortfolioCalculator.SimulateInvest(Pos(r, "BTC"), 200)!;

        Assert.Equal(0.087668207407813711, (double)sim.NewUnits, 10);
        Assert.Equal(71064.872708287177, (double)sim.NewAvgPriceUsd, 6);
        Assert.Equal(-0.104907392360087, sim.NewPct!.Value, 10);
    }
}
