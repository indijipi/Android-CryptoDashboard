using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CryptoFolio.App.Services;
using CryptoFolio.Core.Localization;
using CryptoFolio.Core.Models;
using CryptoFolio.Core.Portfolio;
using CryptoFolio.Mobile.Services;

namespace CryptoFolio.Mobile.ViewModels;

public sealed record DetailLine(string Label, string Value, Color Color);

public sealed class PositionItem
{
    public required Asset Asset { get; init; }
    public required Position Position { get; init; }
    public string Symbol => Asset.Symbol;
    public string Name => Asset.Name;
    public string Rank => Asset.CmcRank is { } r ? "#" + r : "";
    public string Value { get; init; } = "";
    public string Units { get; init; } = "";
    public string Price { get; init; } = "";
    public string Pnl { get; init; } = "";
    public string PnlPct { get; init; } = "";
    public Color PnlColor { get; init; } = Ui.Neutral;
    public string Change24 => Fmt.RawPct(Asset.Change24h);
    public Color Change24Color => Ui.Of(Asset.Change24h);
    public string Share { get; init; } = "";
    public double ShareRatio { get; init; }
    public bool HasStaking => Position.StakingUnits > 0;
    public string Staking => HasStaking ? Loc.F("+{0} staking", Fmt.Qty(Position.StakingUnits)) : "";
}

public sealed record WalletLineItem(string Symbol, string Units, string Value);
public sealed record WalletGroupItem(string Name, string Type, string Value, string Share, IReadOnlyList<WalletLineItem> Lines);

public sealed partial class PortfolioVm(AppState state) : PageVm(state)
{
    [ObservableProperty] private IReadOnlyList<PositionItem> _rows = [];
    [ObservableProperty] private IReadOnlyList<WalletGroupItem> _walletGroups = [];
    [ObservableProperty] private string _search = "";
    [ObservableProperty] private bool _showClosed;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(ViewLabel))] private bool _byWallet;

    public string ViewLabel => ByWallet ? Loc.T("Vue : par wallet ⇄") : Loc.T("Vue : par crypto ⇄");
    [ObservableProperty] private string _footer = "";

    // ---- Détail de la position sélectionnée ----
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection))]
    private PositionItem? _selected;
    [ObservableProperty] private IReadOnlyList<DetailLine> _details = [];
    [ObservableProperty] private string _targetText = "";
    [ObservableProperty] private string _noteText = "";
    [ObservableProperty] private string _manualPriceText = "";
    [ObservableProperty] private bool _isManual;
    [ObservableProperty] private string _detailMessage = "";

    public bool HasSelection => Selected is not null;
    private int? _detailId;

    partial void OnSearchChanged(string value) => Rebuild();
    partial void OnShowClosedChanged(bool value) => Rebuild();
    partial void OnSelectedChanged(PositionItem? value) => BuildDetail();

    public override void Rebuild()
    {
        var r = Service.Result;
        var q = Search.Trim();
        var keep = Selected?.Asset.Id;
        Rows = r.Positions
            .Where(p => ShowClosed || p.IsOpen)
            .Where(p => q.Length == 0 || p.Asset.Symbol.Contains(q, StringComparison.OrdinalIgnoreCase) || p.Asset.Name.Contains(q, StringComparison.OrdinalIgnoreCase))
            .Select(p => new PositionItem
            {
                Asset = p.Asset,
                Position = p,
                Value = Cur.Money(p.ValueUsd),
                Units = Fmt.Qty(p.Units) + " " + p.Asset.Symbol,
                Price = p.Asset.PriceUsd is null ? "—" : Cur.Price(p.PriceUsd),
                Pnl = p.IsOpen ? Cur.SignedMoney(p.UnrealizedPnlUsd) : Loc.T("Clôturée"),
                PnlPct = p.IsOpen ? Fmt.Pct(p.UnrealizedPct) : "",
                PnlColor = Ui.Of(p.UnrealizedPnlUsd),
                Share = Fmt.Pct(r.ShareOf(p), false),
                ShareRatio = r.ShareOf(p),
            }).ToList();
        Footer = Loc.F("{0} positions · Coût {1} · Latent {2} ({3})", r.Open.Count(), Cur.Money(r.TotalCostBasisUsd), Cur.SignedMoney(r.TotalUnrealizedUsd), Fmt.Pct(r.TotalUnrealizedPct));

        var total = r.TotalValueUsd;
        var wallets = Service.Wallets.ToDictionary(w => w.Id);
        WalletGroups = r.Open
            .SelectMany(p => p.UnitsByWallet.Where(kv => kv.Value > PortfolioCalculator.Dust).Select(kv => (w: kv.Key, p, u: kv.Value)))
            .GroupBy(x => x.w)
            .Select(g =>
            {
                var v = g.Sum(x => x.u * x.p.PriceUsd);
                var w = wallets.GetValueOrDefault(g.Key);
                return (v, item: new WalletGroupItem(w?.Name ?? "?", Loc.T(w?.Type ?? ""), Cur.Money(v), Fmt.Pct(total > 0 ? (double)(v / total) : 0, false),
                    g.OrderByDescending(x => x.u * x.p.PriceUsd).Select(x => new WalletLineItem(x.p.Asset.Symbol, Fmt.Qty(x.u), Cur.Money(x.u * x.p.PriceUsd))).ToList()));
            })
            .OrderByDescending(x => x.v).Select(x => x.item).ToList();

        Selected = keep is { } id ? Rows.FirstOrDefault(x => x.Asset.Id == id) : null;
        if (Selected is null && State.IsTwoPane) Selected = Rows.FirstOrDefault();
    }

    /// <summary>Sélectionne une crypto depuis un autre écran. Une recherche en cours qui la masquerait est effacée.</summary>
    public bool SelectAsset(int assetId)
    {
        if (Service.Result.Positions.All(p => p.Asset.Id != assetId)) return false;
        Rebuild();
        if (Rows.All(x => x.Asset.Id != assetId)) Search = "";
        Selected = Rows.FirstOrDefault(x => x.Asset.Id == assetId);
        return Selected is not null;
    }

    private void BuildDetail()
    {
        if (Selected?.Asset.Id != _detailId) DetailMessage = "";
        _detailId = Selected?.Asset.Id;
        if (Selected is not { } s) { Details = []; return; }
        var p = s.Position;
        var btc = Service.BtcUsd;
        var lines = new List<DetailLine>
        {
            new(Loc.T("Quantité"), Fmt.Qty(p.Units), Ui.Neutral),
            new(Loc.T("Prix moyen"), p.Units > 0 ? Cur.Price(p.AvgPriceUsd) : "—", Ui.Neutral),
            new(Loc.T("Cours"), s.Price, Ui.Neutral),
            new(Loc.T("Variation 24 h / 7 j"), $"{Fmt.RawPct(p.Asset.Change24h)} / {Fmt.RawPct(p.Asset.Change7d)}", Ui.Of(p.Asset.Change24h)),
            new(Loc.T("Investi"), Cur.Money(p.CostBasisUsd), Ui.Neutral),
            new(Loc.T("Valeur"), Cur.Money(p.ValueUsd), Ui.Neutral),
            new(Loc.T("Plus/moins-value latente"), p.IsOpen ? $"{Cur.SignedMoney(p.UnrealizedPnlUsd)} ({Fmt.Pct(p.UnrealizedPct)})" : "—", Ui.Of(p.UnrealizedPnlUsd)),
            new(Loc.T("Réalisé"), p.RealizedPnlUsd == 0 ? "—" : Cur.SignedMoney(p.RealizedPnlUsd), Ui.Of(p.RealizedPnlUsd)),
            new(Loc.T("Part du portefeuille"), s.Share, Ui.Neutral),
        };
        if (btc is > 0) lines.Add(new(Loc.T("En BTC"), Fmt.Qty(Math.Round(p.ValueUsd / btc.Value, 6)), Ui.Neutral));
        if (p.StakingUnits > 0)
        {
            lines.Add(new(Loc.T("Reçu en staking"), $"{Fmt.Qty(p.StakingUnits)} ({Cur.Money(p.StakingValueUsd)})", Ui.StakingColor));
            if (p.Units > p.StakingUnits)
                lines.Add(new(Loc.T("Prix moyen sans staking"), Cur.Price(p.CostBasisUsd / (p.Units - p.StakingUnits)), Ui.Dim));
        }
        if (p.Asset.TargetPriceUsd is { } t && t > 0 && p.PriceUsd > 0)
            lines.Add(new(Loc.T("Objectif"), $"{Fmt.Pct((double)(t / p.PriceUsd - 1))} → {Cur.Money(t * p.Units, 0)}", Ui.Of((double)(t / p.PriceUsd - 1))));
        var names = Service.Wallets.ToDictionary(w => w.Id, w => w.Name);
        foreach (var (w, u) in p.UnitsByWallet.Where(kv => kv.Value > 0))
            lines.Add(new(Loc.F("Sur {0}", names.GetValueOrDefault(w, "?")), Fmt.Qty(u), Ui.Dim));
        Details = lines;

        TargetText = p.Asset.TargetPriceUsd is { } tp ? Fmt.Price(Cur.Convert(tp)) : "";
        NoteText = p.Asset.Notes ?? "";
        IsManual = !p.Asset.IsTracked;
        ManualPriceText = IsManual && p.Asset.PriceUsd is { } mp ? Fmt.Price(Cur.Convert(mp)) : "";
    }

    [RelayCommand]
    private async Task SaveAssetAsync()
    {
        if (Selected is not { } s) return;
        decimal? target = null, manual = null;
        if (!string.IsNullOrWhiteSpace(TargetText))
        {
            if (!Fmt.TryParseDecimal(TargetText, out var t) || t < 0) { DetailMessage = Loc.T("Prix cible invalide."); return; }
            target = Cur.ToUsd(t);
        }
        if (IsManual && !string.IsNullOrWhiteSpace(ManualPriceText))
        {
            if (!Fmt.TryParseDecimal(ManualPriceText, out var m) || m < 0) { DetailMessage = Loc.T("Cours invalide."); return; }
            manual = Cur.ToUsd(m);
        }
        await Service.UpdateAssetAsync(s.Asset.Id, target, NoteText, manual);
        DetailMessage = Loc.T("Enregistré.");
    }

    [RelayCommand]
    private void ToggleView() => ByWallet = !ByWallet;
}
