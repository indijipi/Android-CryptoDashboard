using CommunityToolkit.Mvvm.ComponentModel;
using CryptoFolio.App.Services;
using CryptoFolio.Core.Localization;
using CryptoFolio.Core.Portfolio;
using CryptoFolio.Mobile.Services;

namespace CryptoFolio.Mobile.ViewModels;

public sealed record SimItem(string Symbol, string Now, Color NowColor, string NewAvg, string NewPct, Color NewColor, string Delta, Color DeltaColor);

public sealed partial class SimulatorVm(AppState state) : PageVm(state)
{
    /// <summary>Objectifs de vente par paliers (logique partagée avec l'application Windows).</summary>
    public SellPlanner Planner { get; } = new(state.Service, state.Currency);

    [ObservableProperty] private string _amount = "200";
    [ObservableProperty] private string _amountError = "";
    [ObservableProperty] private IReadOnlyList<SimItem> _rows = [];
    [ObservableProperty] private double _marketMove;
    [ObservableProperty] private string _marketMoveText = "0" + Fmt.PercentSign;
    [ObservableProperty] private string _marketValue = "";
    [ObservableProperty] private string _marketPnl = "";
    [ObservableProperty] private Color _marketPnlColor = Ui.Neutral;

    partial void OnAmountChanged(string value) => Rebuild();
    partial void OnMarketMoveChanged(double value) => Market();

    public override void Rebuild()
    {
        var open = Service.Result.Open.ToList();
        AmountError = "";
        if (!Fmt.TryParseDecimal(Amount, out var amount) || amount < 0) { AmountError = Loc.T("Montant invalide"); amount = 0; }
        var usd = Cur.ToUsd(amount);
        Rows = open.Select(p =>
        {
            var sim = PortfolioCalculator.SimulateInvest(p, usd);
            var delta = sim?.NewPct - p.UnrealizedPct;
            return new SimItem(p.Asset.Symbol, Fmt.Pct(p.UnrealizedPct), Ui.Of(p.UnrealizedPct),
                sim is null ? "—" : Cur.Price(sim.NewAvgPriceUsd), Fmt.Pct(sim?.NewPct), Ui.Of(sim?.NewPct),
                delta is null ? "—" : (delta > 0 ? "+" : "") + (delta.Value * 100).ToString("N2", Fmt.Culture) + " pts", Ui.Of(delta));
        }).ToList();

        Planner.Refresh();
        Market();
    }

    private void Market()
    {
        var r = Service.Result;
        var value = r.TotalValueUsd * (1 + (decimal)MarketMove / 100);
        var pnl = value - r.TotalCostBasisUsd;
        MarketMoveText = (MarketMove > 0 ? "+" : "") + MarketMove.ToString("N0", Fmt.Culture) + Fmt.PercentSign;
        MarketValue = Cur.Money(value);
        MarketPnl = $"{Cur.SignedMoney(pnl)} ({Fmt.Pct(r.TotalCostBasisUsd > 0 ? (double)(pnl / r.TotalCostBasisUsd) : null)})";
        MarketPnlColor = Ui.Of(pnl);
    }
}
