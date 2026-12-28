using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CryptoFolio.App.Services;
using CryptoFolio.App.Views;
using CryptoFolio.Core.Localization;
using CryptoFolio.Core.Models;
using CryptoFolio.Core.Portfolio;

namespace CryptoFolio.App.ViewModels;

public sealed class PositionRow
{
    public required Asset Asset { get; init; }
    public string Symbol => Asset.Symbol;
    public string Name => Asset.Name;
    public int RankSort => Asset.CmcRank ?? int.MaxValue;
    public string Rank => Asset.CmcRank is { } r ? "#" + r : "";
    public bool IsManual => !Asset.IsTracked;
    public bool IsOpen { get; init; }

    public decimal Units { get; init; }
    public string UnitsText => Fmt.Qty(Units);
    public decimal AvgPrice { get; init; }
    public string AvgPriceText { get; init; } = "";
    public decimal Price { get; init; }
    public string PriceText { get; init; } = "";
    public decimal CostBasis { get; init; }
    public string CostBasisText { get; init; } = "";
    public decimal Value { get; init; }
    public string ValueText { get; init; } = "";
    public decimal Pnl { get; init; }
    public string PnlText { get; init; } = "";
    public double PnlPct { get; init; }
    public string PnlPctText { get; init; } = "";
    public Brush PnlBrush { get; init; } = Tone.Neutral;
    public decimal Realized { get; init; }
    public string RealizedText { get; init; } = "";
    public Brush RealizedBrush { get; init; } = Tone.Neutral;
    public double Share { get; init; }
    public string ShareText { get; init; } = "";
    public double Change24 => Asset.Change24h ?? 0;
    public string Change24Text => Fmt.RawPct(Asset.Change24h);
    public Brush Change24Brush => Tone.Of(Asset.Change24h);
    public double Change7 => Asset.Change7d ?? 0;
    public string Change7Text => Fmt.RawPct(Asset.Change7d);
    public Brush Change7Brush => Tone.Of(Asset.Change7d);
    public decimal StakingValue { get; init; }
    public string StakingText { get; init; } = "";
    public string? StakingTip { get; init; }
    public decimal Btc { get; init; }
    public string BtcText { get; init; } = "";
    public decimal TargetPrice => Asset.TargetPriceUsd ?? 0;
    public string TargetText { get; init; } = "";
    public double ToTarget { get; init; }
    public string ToTargetText { get; init; } = "";
    public string Wallets { get; init; } = "";
    public string PriceAge => !Asset.IsTracked ? Loc.T("Prix saisi manuellement") : Loc.F("Cours mis à jour {0}", Fmt.Ago(Asset.PriceUpdatedUtc));
}

public sealed record WalletLine(string Symbol, string Units, string Value, decimal ValueSort);

public sealed record WalletGroup(string Name, string Type, string Value, string Share, IReadOnlyList<WalletLine> Lines);

public sealed partial class PortfolioViewModel(PortfolioService service, DisplayCurrency currency) : PageViewModel(service, currency)
{
    [ObservableProperty] private IReadOnlyList<PositionRow> _rows = [];
    [ObservableProperty] private IReadOnlyList<WalletGroup> _walletGroups = [];
    [ObservableProperty] private string _search = "";
    [ObservableProperty] private bool _showClosed;
    [ObservableProperty] private string _footer = "";
    [ObservableProperty] private PositionRow? _selected;

    partial void OnSearchChanged(string value) => Rebuild();
    partial void OnShowClosedChanged(bool value) => Rebuild();

    public override void Rebuild()
    {
        var r = Service.Result;
        var cur = Currency;
        var btc = Service.BtcUsd;
        var walletNames = Service.Wallets.ToDictionary(w => w.Id, w => w.Name);
        var q = Search.Trim();

        Rows = r.Positions
            .Where(p => ShowClosed || p.IsOpen)
            .Where(p => q.Length == 0 || p.Asset.Symbol.Contains(q, StringComparison.OrdinalIgnoreCase) || p.Asset.Name.Contains(q, StringComparison.OrdinalIgnoreCase))
            .Select(p =>
            {
                var target = p.Asset.TargetPriceUsd;
                var toTarget = target is > 0 && p.PriceUsd > 0 ? (double)(target.Value / p.PriceUsd - 1) : 0;
                return new PositionRow
                {
                    Asset = p.Asset,
                    IsOpen = p.IsOpen,
                    Units = p.Units,
                    AvgPrice = p.AvgPriceUsd,
                    AvgPriceText = p.Units > 0 ? cur.Price(p.AvgPriceUsd) : "—",
                    Price = p.PriceUsd,
                    PriceText = p.Asset.PriceUsd is null ? "—" : cur.Price(p.PriceUsd),
                    CostBasis = p.CostBasisUsd,
                    CostBasisText = cur.Money(p.CostBasisUsd),
                    Value = p.ValueUsd,
                    ValueText = cur.Money(p.ValueUsd),
                    Pnl = p.UnrealizedPnlUsd,
                    PnlText = p.IsOpen ? cur.SignedMoney(p.UnrealizedPnlUsd) : "—",
                    PnlPct = p.UnrealizedPct ?? 0,
                    PnlPctText = p.IsOpen ? Fmt.Pct(p.UnrealizedPct) : "—",
                    PnlBrush = Tone.Of(p.UnrealizedPnlUsd),
                    Realized = p.RealizedPnlUsd,
                    RealizedText = p.RealizedPnlUsd == 0 ? "—" : cur.SignedMoney(p.RealizedPnlUsd),
                    RealizedBrush = Tone.Of(p.RealizedPnlUsd),
                    Share = r.ShareOf(p),
                    ShareText = Fmt.Pct(r.ShareOf(p), false),
                    StakingValue = p.StakingValueUsd,
                    StakingText = p.StakingUnits > 0 ? $"+{Fmt.Qty(p.StakingUnits)}" : "—",
                    StakingTip = p.StakingUnits > 0
                        ? Loc.F("{0} {1} reçus en staking, valeur actuelle {2}", Fmt.Qty(p.StakingUnits), p.Asset.Symbol, cur.Money(p.StakingValueUsd)) +
                          (p.StakingValueAtReceiptUsd > 0 ? Loc.F(" ({0} à la réception)", cur.Money(p.StakingValueAtReceiptUsd)) : "") +
                          (p.Units > p.StakingUnits ? ".\n" + Loc.F("Sans le staking, votre prix moyen serait {0}.", cur.Price(p.CostBasisUsd / (p.Units - p.StakingUnits))) : ".")
                        : null,
                    Btc = btc is > 0 ? p.ValueUsd / btc.Value : 0,
                    BtcText = btc is > 0 ? Fmt.Qty(Math.Round(p.ValueUsd / btc.Value, 6)) : "—",
                    TargetText = target is > 0 ? cur.Price(target) : "—",
                    ToTarget = toTarget,
                    ToTargetText = target is > 0 && p.PriceUsd > 0 ? Fmt.Pct(toTarget) + " → " + cur.Money(p.TargetValueUsd ?? 0, 0) : "—",
                    Wallets = string.Join(", ", p.UnitsByWallet.Where(kv => kv.Value > 0).Select(kv => walletNames.GetValueOrDefault(kv.Key, "?"))),
                };
            })
            .ToList();

        Footer = Loc.F("{0} positions ouvertes · Valeur {1} · Coût {2} · Latent {3} ({4})", r.Open.Count(), cur.Money(r.TotalValueUsd), cur.Money(r.TotalCostBasisUsd), cur.SignedMoney(r.TotalUnrealizedUsd), Fmt.Pct(r.TotalUnrealizedPct));

        // Vue par wallet
        var total = r.TotalValueUsd;
        var groups = new Dictionary<int, List<(Position p, decimal units)>>();
        foreach (var p in r.Open)
            foreach (var (w, u) in p.UnitsByWallet.Where(kv => kv.Value > PortfolioCalculator.Dust))
            {
                if (!groups.TryGetValue(w, out var list)) groups[w] = list = [];
                list.Add((p, u));
            }
        var wallets = Service.Wallets.ToDictionary(w => w.Id);
        WalletGroups = groups
            .Select(g =>
            {
                var v = g.Value.Sum(x => x.units * x.p.PriceUsd);
                var w = wallets.GetValueOrDefault(g.Key);
                return (v, group: new WalletGroup(w?.Name ?? "?", Loc.T(w?.Type ?? ""), cur.Money(v), Fmt.Pct(total > 0 ? (double)(v / total) : 0, false),
                    g.Value.Select(x => new WalletLine(x.p.Asset.Symbol, Fmt.Qty(x.units), cur.Money(x.units * x.p.PriceUsd), x.units * x.p.PriceUsd))
                        .OrderByDescending(l => l.ValueSort).ToList()));
            })
            .OrderByDescending(x => x.v)
            .Select(x => x.group)
            .ToList();
    }

    [RelayCommand]
    private async Task EditAssetAsync(PositionRow? row)
    {
        row ??= Selected;
        if (row is null) return;
        var dlg = new AssetEditDialog(row.Asset, Currency);
        if (dlg.ShowDialog() != true) return;
        try
        {
            await Service.UpdateAssetAsync(row.Asset.Id, dlg.TargetPriceUsd, dlg.Notes, dlg.ManualPriceUsd);
        }
        catch (Exception ex)
        {
            await Dialogs.ErrorAsync(ex.Message);
        }
    }
}
