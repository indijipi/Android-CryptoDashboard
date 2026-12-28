using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CryptoFolio.App.Services;
using CryptoFolio.Core.Localization;
using CryptoFolio.Core.Portfolio;

namespace CryptoFolio.App.ViewModels;

public sealed record SimRow(
    string Symbol, string Units, string AvgPrice, string Pct, Brush PctBrush,
    string NewUnits, string NewAvgPrice, string NewPct, Brush NewPctBrush, string Delta, Brush DeltaBrush);

/// <summary>
/// Reprend la simulation « NEW INVEST » de l'Excel (que deviennent mon prix moyen et ma performance si j'ajoute X ?),
/// les objectifs de vente par paliers et un scénario de variation globale du marché.
/// </summary>
public sealed partial class SimulatorViewModel(PortfolioService service, DisplayCurrency currency) : PageViewModel(service, currency)
{
    /// <summary>Objectifs de vente par paliers (logique partagée avec l'application Android).</summary>
    public SellPlanner Planner { get; } = new(service, currency);


    [ObservableProperty] private string _amount = "200";
    [ObservableProperty] private IReadOnlyList<SimRow> _rows = [];
    [ObservableProperty] private double _marketMove;
    [ObservableProperty] private string _marketMoveText = "";
    [ObservableProperty] private string _marketValue = "";
    [ObservableProperty] private string _marketPnl = "";
    [ObservableProperty] private Brush _marketPnlBrush = Tone.Neutral;
    [ObservableProperty] private string _amountError = "";

    partial void OnAmountChanged(string value) => Rebuild();
    partial void OnMarketMoveChanged(double value) => RebuildMarket();

    public override void Rebuild()
    {
        var cur = Currency;
        var open = Service.Result.Open.ToList();

        AmountError = "";
        if (!Fmt.TryParseDecimal(Amount, out var amount) || amount < 0)
        {
            AmountError = Loc.T("Montant invalide");
            amount = 0;
        }
        var amountUsd = cur.ToUsd(amount);

        Rows = open.Select(p =>
        {
            var sim = PortfolioCalculator.SimulateInvest(p, amountUsd);
            var delta = sim?.NewPct - p.UnrealizedPct;
            return new SimRow(p.Asset.Symbol, Fmt.Qty(p.Units), cur.Price(p.AvgPriceUsd), Fmt.Pct(p.UnrealizedPct), Tone.Of(p.UnrealizedPct),
                sim is null ? "—" : Fmt.Qty(Math.Round(sim.NewUnits, 8)),
                sim is null ? "—" : cur.Price(sim.NewAvgPriceUsd),
                Fmt.Pct(sim?.NewPct), Tone.Of(sim?.NewPct),
                delta is null ? "—" : (delta > 0 ? "+" : "") + (delta.Value * 100).ToString("N2", Fmt.Culture) + Loc.T(" pts"), Tone.Of(delta));
        }).ToList();

        Planner.Refresh();

        RebuildMarket();
    }

    private void RebuildMarket()
    {
        var r = Service.Result;
        var factor = 1 + (decimal)MarketMove / 100;
        var value = r.TotalValueUsd * factor;
        var pnl = value - r.TotalCostBasisUsd;
        MarketMoveText = (MarketMove > 0 ? "+" : "") + MarketMove.ToString("N0", Fmt.Culture) + " %";
        MarketValue = Currency.Money(value);
        MarketPnl = $"{Currency.SignedMoney(pnl)} ({Fmt.Pct(r.TotalCostBasisUsd > 0 ? (double)(pnl / r.TotalCostBasisUsd) : null)})";
        MarketPnlBrush = Tone.Of(pnl);
    }
}
