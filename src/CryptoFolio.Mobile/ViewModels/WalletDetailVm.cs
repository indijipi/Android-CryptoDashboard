using CommunityToolkit.Mvvm.ComponentModel;
using CryptoFolio.App.Services;
using CryptoFolio.Core.Localization;
using CryptoFolio.Core.Portfolio;
using CryptoFolio.Mobile.Services;

namespace CryptoFolio.Mobile.ViewModels;

public sealed record WalletCoinItem(int AssetId, string Symbol, string Name, string Units, string Value, string Pnl, Color PnlColor,
    string Price, string Change24, Color Change24Color, string AvgPrice, string Share);

/// <summary>Contenu d'un wallet / exchange : une ligne par crypto qui y est stockée.</summary>
public sealed partial class WalletDetailVm(AppState state) : PageVm(state)
{
    private int _walletId;

    [ObservableProperty] private string _name = "";
    [ObservableProperty] private string _value = "";
    [ObservableProperty] private string _summary = "";
    [ObservableProperty] private IReadOnlyList<WalletCoinItem> _coins = [];

    public void Show(int walletId)
    {
        _walletId = walletId;
        Rebuild();
    }

    public override void Rebuild()
    {
        var r = Service.Result;
        var wallet = Service.Wallets.FirstOrDefault(w => w.Id == _walletId);
        var held = r.Open.Select(p => (p, units: p.UnitsByWallet.GetValueOrDefault(_walletId)))
            .Where(x => x.units > PortfolioCalculator.Dust)
            .OrderByDescending(x => x.units * x.p.PriceUsd).ToList();
        var total = held.Sum(x => x.units * x.p.PriceUsd);

        Name = wallet?.Name ?? "?";
        Value = Cur.Money(total);
        Summary = (string.IsNullOrEmpty(wallet?.Type) ? "" : Loc.T(wallet.Type) + " · ") + Loc.F("{0} · {1} du portefeuille", held.Count == 1 ? "1 crypto" : held.Count + " cryptos",
            Fmt.Pct(r.TotalValueUsd > 0 ? (double)(total / r.TotalValueUsd) : 0, false));
        Coins = held.Select(x =>
        {
            var a = x.p.Asset;
            var value = x.units * x.p.PriceUsd;
            var pnl = value - x.units * x.p.AvgPriceUsd;
            return new WalletCoinItem(a.Id, a.Symbol, a.Name, $"{Fmt.Qty(x.units)} {a.Symbol}", Cur.Money(value),
                $"{Fmt.Pct(x.p.UnrealizedPct)}  {Cur.SignedMoney(pnl)}", Ui.Of(pnl),
                a.PriceUsd is null ? "—" : Cur.Price(x.p.PriceUsd), Fmt.RawPct(a.Change24h), Ui.Of(a.Change24h),
                Loc.F("Prix moyen {0}", Cur.Price(x.p.AvgPriceUsd)),
                Loc.F("{0} du wallet", Fmt.Pct(total > 0 ? (double)(value / total) : 0, false)));
        }).ToList();
    }
}
