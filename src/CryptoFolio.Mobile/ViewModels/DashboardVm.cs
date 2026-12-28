using CommunityToolkit.Mvvm.ComponentModel;
using CryptoFolio.App.Services;
using CryptoFolio.Core.Localization;
using CryptoFolio.Core.Portfolio;
using CryptoFolio.Mobile.Controls;
using CryptoFolio.Mobile.Services;

namespace CryptoFolio.Mobile.ViewModels;

/// <summary>Base des écrans : se reconstruit quand les données ou la devise changent.</summary>
public abstract class PageVm : ObservableObject
{
    protected PageVm(AppState state)
    {
        State = state;
        state.Service.Changed += (_, _) => RequestRebuild();
        state.Currency.Changed += (_, _) => RequestRebuild();
    }

    // Optimisation : une mise à jour des cours signale plusieurs changements de suite (chargement, historique, alertes),
    // et chaque écran se recalculait à chaque fois, même invisible. Désormais les changements rapprochés sont regroupés
    // (un seul recalcul), et un écran non affiché n'est recalculé qu'au moment où on l'ouvre.
    private bool _scheduled, _dirty;

    /// <summary>Écran actuellement affiché (onglet sélectionné).</summary>
    public static PageVm? Active { get; private set; }

    /// <summary>Appelé par la navigation : l'écran affiché est recalculé s'il a manqué des changements.</summary>
    public static void Activate(PageVm? vm)
    {
        Active = vm;
        if (vm is { _dirty: true })
        {
            vm._dirty = false;
            vm.Rebuild();
        }
    }

    private void RequestRebuild()
    {
        if (_scheduled) return;
        _scheduled = true;
        _ = DebouncedAsync();
    }

    private async Task DebouncedAsync()
    {
        await Task.Delay(150);
        MainThread.BeginInvokeOnMainThread(() =>
        {
            _scheduled = false;
            if (ReferenceEquals(Active, this)) Rebuild();
            else _dirty = true;
        });
    }

    public AppState State { get; }
    protected PortfolioService Service => State.Service;
    protected DisplayCurrency Cur => State.Currency;

    public abstract void Rebuild();
}

public sealed record KpiItem(string Title, string Value, string Sub, Color SubColor);
public sealed record LegendItem(string Label, Color Color, string Share);
public sealed record TopItem(int AssetId, string Symbol, string Name, string Value, string Pnl, Color PnlColor, string Change, Color ChangeColor);
public sealed record WalletBarItem(int WalletId, string Name, string Value, double Ratio);

/// <summary>Valeur du portefeuille il y a 24 h ou 7 jours, et sa variation depuis.</summary>
public sealed record PastValueItem(string Value, string Change, Color ChangeColor);

public sealed partial class DashboardVm(AppState state) : PageVm(state)
{
    [ObservableProperty] private IReadOnlyList<KpiItem> _kpis = [];
    [ObservableProperty] private IReadOnlyList<ChartSlice> _slices = [];
    [ObservableProperty] private IReadOnlyList<LegendItem> _legend = [];
    [ObservableProperty] private IReadOnlyList<ChartPoint> _history = [];
    [ObservableProperty] private IReadOnlyList<ChartPoint> _historyCost = [];
    [ObservableProperty] private IReadOnlyList<TopItem> _top = [];
    [ObservableProperty] private IReadOnlyList<WalletBarItem> _wallets = [];
    [ObservableProperty] private string _totalValue = "";
    [ObservableProperty] private string _updatedText = "";
    [ObservableProperty] private string _offlineText = "";
    [ObservableProperty] private PastValueItem _past24 = new("—", "", Ui.Dim);
    [ObservableProperty] private PastValueItem _past7 = new("—", "", Ui.Dim);
    [ObservableProperty] private int _rangeDays;
    [ObservableProperty] private IReadOnlyList<PerfRow> _performance = [];
    public string PerformanceExplanation => Loc.T(PerformanceBoard.Explanation);

    public IReadOnlyList<(string Label, int Days)> Ranges { get; } = [(Loc.T("7 j"), 7), (Loc.T("1 mois"), 30), (Loc.T("3 mois"), 90), (Loc.T("1 an"), 365), (Loc.T("Tout"), 0)];

    partial void OnRangeDaysChanged(int value) => Rebuild();

    private PastValueItem Past(decimal value, decimal? before)
    {
        if (before is not > 0) return new("—", Loc.T("Après la prochaine mise à jour"), Ui.Dim);
        var change = value - before.Value;
        return new(Cur.Money(before.Value), $"{Fmt.Pct((double)(change / before.Value))} ({Cur.SignedMoney(change)})", Ui.Of(change));
    }

    public override void Rebuild()
    {
        UpdatedText = Service.LastRefreshUtc is { } lr
            ? Loc.T("Mise à jour : ") + Fmt.LongDateTime(lr)
            : Loc.T("Cours pas encore mis à jour");
        OfflineText = Service.LastRefreshError is null ? ""
            : Loc.T("⚠ Hors connexion : valeurs de la dernière mise à jour réussie.");
        var r = Service.Result;
        var open = r.Open.ToList();
        Performance = PerformanceBoard.Build(Service, Cur);
        var value = r.TotalValueUsd;
        TotalValue = Cur.Money(value);

        Past24 = Past(value, r.ValueBefore(a => a.Change24h));
        Past7 = Past(value, r.ValueBefore(a => a.Change7d));

        var k = new List<KpiItem>();
        var invested = Service.TotalInvestedEur;
        if (invested > 0)
        {
            if (Service.EurUsd is > 0)
            {
                var vEur = value / Service.EurUsd.Value;
                var perf = (double)((vEur - invested) / invested);
                k.Add(new(Loc.T("Total investi (€)"), Loc.F("{0} €", Fmt.Number(invested, 2)), Loc.F("Valeur {0} € · {1}", Fmt.Number(vEur, 0), Fmt.Pct(perf)), Ui.Of(perf)));
            }
            else k.Add(new(Loc.T("Total investi (€)"), Loc.F("{0} €", Fmt.Number(invested, 2)), Loc.T("Depuis vos débuts"), Ui.Dim));
        }
        k.Add(new(Loc.T("Coût de revient"), Cur.Money(r.TotalCostBasisUsd), Loc.T("Positions ouvertes"), Ui.Dim));
        k.Add(new(Loc.T("Latent"), Cur.SignedMoney(r.TotalUnrealizedUsd), Fmt.Pct(r.TotalUnrealizedPct), Ui.Of(r.TotalUnrealizedUsd)));
        k.Add(new(Loc.T("Réalisé"), Cur.SignedMoney(r.TotalRealizedUsd), Loc.T("Ventes et swaps"), Ui.Dim));
        if (Service.BtcUsd is > 0)
            k.Add(new(Loc.T("Équivalent BTC"), Fmt.Qty(Math.Round(value / Service.BtcUsd.Value, 6)), "1 BTC = " + Cur.Money(Service.BtcUsd.Value, 0), Ui.Dim));
        k.Add(new(Loc.T("Apport net"), Cur.Money(r.NetFiatInvestedUsd), Loc.T("Achats − ventes"), Ui.Dim));
        if (r.TotalStakingValueUsd > 0)
            k.Add(new(Loc.T("Gains de staking"), Cur.Money(r.TotalStakingValueUsd), Loc.T("Valeur actuelle"), Ui.StakingColor));
        Kpis = k;

        var sorted = open.OrderByDescending(p => p.ValueUsd).ToList();
        var slices = sorted.Take(sorted.Count > 9 ? 8 : 9)
            .Select((p, i) => new ChartSlice(p.Asset.Symbol, (double)p.ValueUsd, Ui.Palette[i % Ui.Palette.Length], Cur.Money(p.ValueUsd))).ToList();
        if (sorted.Count > 9)
        {
            var others = sorted.Skip(8).Sum(p => p.ValueUsd);
            slices.Add(new ChartSlice(Loc.F("Autres ({0})", sorted.Count - 8), (double)others, Ui.Palette[^1], Cur.Money(others)));
        }
        slices.RemoveAll(s => s.Value <= 0);
        Slices = slices;
        Legend = slices.Select(s => new LegendItem(s.Label, s.Color, Fmt.Pct(value > 0 ? s.Value / (double)value : 0, false))).ToList();

        Top = sorted.Take(6).Select(p => new TopItem(p.Asset.Id, p.Asset.Symbol, p.Asset.Name, Cur.Money(p.ValueUsd),
            Fmt.Pct(p.UnrealizedPct), Ui.Of(p.UnrealizedPct), Fmt.RawPct(p.Asset.Change24h), Ui.Of(p.Asset.Change24h))).ToList();

        var byWallet = new Dictionary<int, decimal>();
        foreach (var p in open)
            foreach (var (w, u) in p.UnitsByWallet)
                byWallet[w] = byWallet.GetValueOrDefault(w) + u * p.PriceUsd;
        var names = Service.Wallets.ToDictionary(w => w.Id, w => w.Name);
        var max = byWallet.Values.DefaultIfEmpty(0).Max();
        Wallets = byWallet.Where(kv => kv.Value > 0.005m).OrderByDescending(kv => kv.Value)
            .Select(kv => new WalletBarItem(kv.Key, names.GetValueOrDefault(kv.Key, "?"), Cur.Money(kv.Value), max > 0 ? (double)(kv.Value / max) : 0)).ToList();

        var since = RangeDays > 0 ? DateTime.UtcNow.AddDays(-RangeDays) : DateTime.MinValue;
        var snaps = Service.Snapshots.Where(s => s.TimestampUtc >= since).ToList();
        if (snaps.Count > 300) snaps = snaps.GroupBy(s => s.TimestampUtc.Date).Select(g => g.Last()).ToList();
        decimal Conv(decimal usd, decimal? eur) => Cur.IsEur && (eur ?? Cur.EurUsd) is > 0 ? usd / (eur ?? Cur.EurUsd)!.Value : usd;
        History = snaps.Select(s => new ChartPoint(s.TimestampUtc, (double)Conv(s.ValueUsd, s.EurUsd))).ToList();
        HistoryCost = snaps.Select(s => new ChartPoint(s.TimestampUtc, (double)Conv(s.CostBasisUsd, s.EurUsd))).ToList();
    }
}
