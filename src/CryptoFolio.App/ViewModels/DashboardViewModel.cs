using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CryptoFolio.App.Controls;
using CryptoFolio.App.Services;
using CryptoFolio.Core.Localization;
using CryptoFolio.Core.Portfolio;

namespace CryptoFolio.App.ViewModels;

public sealed record Kpi(string Title, string Value, string? Sub = null, Brush? SubBrush = null, string? Hint = null);

public sealed record LegendItem(string Label, Brush Color, string Share, string Value);

public sealed record TopRow(string Symbol, string Name, string Value, string Pnl, Brush PnlBrush, string Change24h, Brush ChangeBrush, double ShareRatio, string Share);

public sealed record WalletBar(string Name, string Type, string Value, double Ratio, string Share);

public sealed partial class DashboardViewModel(PortfolioService service, DisplayCurrency currency) : PageViewModel(service, currency)
{
    public enum HistoryRange { Week, Month, Quarter, Year, All }

    [ObservableProperty] private IReadOnlyList<Kpi> _kpis = [];
    [ObservableProperty] private int _kpiColumns = 3;
    [ObservableProperty] private IReadOnlyList<ChartSlice> _slices = [];
    [ObservableProperty] private IReadOnlyList<LegendItem> _legend = [];
    [ObservableProperty] private IReadOnlyList<ChartPoint> _history = [];
    [ObservableProperty] private IReadOnlyList<ChartPoint> _historyCost = [];
    [ObservableProperty] private IReadOnlyList<TopRow> _top = [];
    [ObservableProperty] private IReadOnlyList<WalletBar> _walletBars = [];
    [ObservableProperty] private string _totalValue = "";
    [ObservableProperty] private string _updatedText = "";
    [ObservableProperty] private string _offlineText = "";
    [ObservableProperty] private bool _isEmpty = true;
    [ObservableProperty] private IReadOnlyList<PerfRow> _performance = [];
    public string PerformanceExplanation => PerformanceBoard.Explanation;
    [ObservableProperty] private HistoryRange _range = HistoryRange.All;

    partial void OnRangeChanged(HistoryRange value) => Rebuild();

    public override void Rebuild()
    {
        UpdatedText = Service.LastRefreshUtc is { } lr
            ? Loc.T("Dernière mise à jour des cours : ") + Fmt.LongDateTime(lr)
            : Loc.T("Les cours n'ont pas encore été mis à jour.");
        OfflineText = Service.LastRefreshError is null ? ""
            : Loc.T("⚠ Mise à jour impossible (connexion ?) : les valeurs affichées sont celles de la dernière mise à jour réussie.");
        var r = Service.Result;
        var open = r.Open.ToList();
        IsEmpty = open.Count == 0;
        var cur = Currency;

        // ----- Indicateurs -----
        var value = r.TotalValueUsd;
        var change24 = open.Sum(p => p.Asset.Change24h is { } c ? p.ValueUsd - p.ValueUsd / (1 + (decimal)c / 100) : 0);
        var change24Pct = value - change24 != 0 ? (double)(change24 / (value - change24)) : (double?)null;
        TotalValue = cur.Money(value);

        var kpis = new List<Kpi>
        {
            open.Any(p => p.Asset.Change24h is not null)
                ? new(Loc.T("Valeur actuelle"), cur.Money(value), Loc.F("{0} ({1}) sur 24 h", cur.SignedMoney(change24), Fmt.Pct(change24Pct)), Tone.Of(change24))
                : new(Loc.T("Valeur actuelle"), cur.Money(value), Loc.T("Variation 24 h disponible après une mise à jour des cours")),
            new(Loc.T("Coût de revient"), cur.Money(r.TotalCostBasisUsd), Loc.T("Montant investi dans les positions ouvertes"), null,
                Loc.T("Prix moyen pondéré : achats + frais, diminués au prorata des ventes et swaps.")),
            new(Loc.T("Plus/moins-value latente"), cur.SignedMoney(r.TotalUnrealizedUsd), Fmt.Pct(r.TotalUnrealizedPct), Tone.Of(r.TotalUnrealizedUsd)),
            new(Loc.T("Plus/moins-value réalisée"), cur.SignedMoney(r.TotalRealizedUsd), Loc.T("Encaissée lors des ventes et swaps")),
        };
        // Total investi en euros depuis le début (case B3 de l'Excel), toujours affiché en euros.
        var investedEur = Service.TotalInvestedEur;
        if (investedEur > 0 || Service.Transactions.Count > 0)
        {
            var hint = Loc.F("Montant de départ {0} € + achats saisis dans l'application {1} €. Le montant de départ se modifie dans Paramètres.",
                       Fmt.Number(Service.EurInvestedBase, 2), Fmt.Number(Service.InvestedEurFromTransactions, 2));
            if (Service.BuysWithoutEurRate > 0)
                hint += "\n" + Loc.F("{0} achat(s) sans taux EUR ne sont pas comptés.", Service.BuysWithoutEurRate);
            if (Service.EurUsd is > 0 && investedEur > 0)
            {
                var valueEur = value / Service.EurUsd.Value;
                var perf = (double)((valueEur - investedEur) / investedEur);
                kpis.Insert(1, new(Loc.T("Total investi (€)"), Fmt.Number(investedEur, 2) + " €",
                    Loc.F("Valeur actuelle {0} € · {1}", Fmt.Number(valueEur, 2), Fmt.Pct(perf)), Tone.Of(perf), hint));
            }
            else
                kpis.Insert(1, new(Loc.T("Total investi (€)"), Fmt.Number(investedEur, 2) + " €", Loc.T("Depuis vos débuts dans la crypto"), null, hint));
        }

        if (Service.BtcUsd is > 0)
            kpis.Add(new(Loc.T("Équivalent BTC"), Fmt.Qty(Math.Round(value / Service.BtcUsd.Value, 6)) + " BTC",
                $"1 BTC = {cur.Money(Service.BtcUsd.Value, 0)}"));
        kpis.Add(new(Loc.T("Apport net en fiat"), cur.Money(r.NetFiatInvestedUsd), Loc.T("Achats − ventes, frais compris"), null,
            Loc.T("Total des sommes injectées depuis votre banque, moins ce que vous avez récupéré en vendant.")));
        var staked = r.Positions.Where(p => p.StakingUnits > 0).ToList();
        if (staked.Count > 0)
            kpis.Add(new(Loc.T("Gains de staking"), cur.Money(r.TotalStakingValueUsd),
                Loc.F("Valeur actuelle des intérêts reçus sur {0}", string.Join(", ", staked.Select(p => p.Asset.Symbol))), Tone.Positive,
                Loc.T("Unités reçues en staking × cours actuel. Elles sont ajoutées sans coût et font baisser votre prix moyen d'achat.")));
        Kpis = kpis;
        KpiColumns = kpis.Count > 6 ? 4 : 3;
        Performance = PerformanceBoard.Build(Service, cur);

        // ----- Répartition -----
        var sorted = open.OrderByDescending(p => p.ValueUsd).ToList();
        var slices = new List<ChartSlice>();
        for (var i = 0; i < sorted.Count; i++)
        {
            if (i < 8 || sorted.Count == 9)
                slices.Add(new ChartSlice(sorted[i].Asset.Symbol, (double)sorted[i].ValueUsd, ChartPalette.At(i), cur.Money(sorted[i].ValueUsd)));
        }
        if (sorted.Count > 9)
        {
            var others = sorted.Skip(8).Sum(p => p.ValueUsd);
            slices.Add(new ChartSlice(Loc.F("Autres ({0})", sorted.Count - 8), (double)others, ChartPalette.Colors[^1], cur.Money(others)));
        }
        slices.RemoveAll(s => s.Value <= 0);
        Slices = slices;
        Legend = slices.Select(s => new LegendItem(s.Label, new SolidColorBrush(s.Color),
            Fmt.Pct(value > 0 ? s.Value / (double)value : 0, false), s.ValueText)).ToList();

        // ----- Top positions -----
        Top = sorted.Take(6).Select(p => new TopRow(p.Asset.Symbol, p.Asset.Name, cur.Money(p.ValueUsd),
            Fmt.Pct(p.UnrealizedPct), Tone.Of(p.UnrealizedPct), Fmt.RawPct(p.Asset.Change24h), Tone.Of(p.Asset.Change24h),
            r.ShareOf(p), Fmt.Pct(r.ShareOf(p), false))).ToList();

        // ----- Par wallet -----
        var byWallet = new Dictionary<int, decimal>();
        foreach (var p in open)
            foreach (var (walletId, units) in p.UnitsByWallet)
                byWallet[walletId] = byWallet.GetValueOrDefault(walletId) + units * p.PriceUsd;
        var wallets = Service.Wallets.ToDictionary(w => w.Id);
        var maxW = byWallet.Values.DefaultIfEmpty(0).Max();
        WalletBars = byWallet.Where(kv => kv.Value > 0.005m).OrderByDescending(kv => kv.Value)
            .Select(kv => new WalletBar(wallets.TryGetValue(kv.Key, out var w) ? w.Name : "?", Loc.T(wallets.GetValueOrDefault(kv.Key)?.Type ?? ""),
                cur.Money(kv.Value), maxW > 0 ? (double)(kv.Value / maxW) : 0, Fmt.Pct(value > 0 ? (double)(kv.Value / value) : 0, false)))
            .ToList();

        // ----- Historique -----
        var since = Range switch
        {
            HistoryRange.Week => DateTime.UtcNow.AddDays(-7),
            HistoryRange.Month => DateTime.UtcNow.AddMonths(-1),
            HistoryRange.Quarter => DateTime.UtcNow.AddMonths(-3),
            HistoryRange.Year => DateTime.UtcNow.AddYears(-1),
            _ => DateTime.MinValue,
        };
        var snaps = Service.Snapshots.Where(s => s.TimestampUtc >= since).ToList();
        // Au-delà de 3 mois, un point par jour suffit.
        if (snaps.Count > 400)
            snaps = snaps.GroupBy(s => s.TimestampUtc.Date).Select(g => g.Last()).ToList();
        decimal Conv(decimal usd, decimal? eur) => cur.IsEur && (eur ?? cur.EurUsd) is > 0 ? usd / (eur ?? cur.EurUsd)!.Value : usd;
        History = snaps.Select(s => new ChartPoint(s.TimestampUtc, (double)Conv(s.ValueUsd, s.EurUsd))).ToList();
        HistoryCost = snaps.Select(s => new ChartPoint(s.TimestampUtc, (double)Conv(s.CostBasisUsd, s.EurUsd))).ToList();
    }
}
