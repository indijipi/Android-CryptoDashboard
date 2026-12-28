using CryptoFolio.Core.Localization;
using CryptoFolio.Core.Models;

namespace CryptoFolio.Core.Portfolio;

/// <summary>
/// Performance du portefeuille sur une période, comparée à « tout en BTC » (évolution du cours du bitcoin sur la même période).
/// </summary>
/// <param name="StartUtc">Début réel de la période (premier point d'historique disponible si l'historique est plus court).</param>
/// <param name="NetInvestedUsd">Argent ajouté (positif) ou retiré (négatif) pendant la période, estimé par la variation du coût d'achat.</param>
/// <param name="GainUsd">Gain ou perte de la période, hors apports et retraits.</param>
/// <param name="ReturnPct">Rendement de la période (méthode de Dietz modifiée : neutralise les apports).</param>
/// <param name="BtcPct">Variation du bitcoin sur la même période.</param>
public sealed record PeriodPerformance(
    string Label, DateTime StartUtc, bool Partial, decimal StartValueUsd, decimal EndValueUsd,
    decimal NetInvestedUsd, decimal GainUsd, double? ReturnPct, double? BtcPct)
{
    /// <summary>Écart avec le bitcoin, en points de pourcentage (positif : mieux que « tout en BTC »).</summary>
    public double? VsBtc => ReturnPct is { } r && BtcPct is { } b ? r - b : null;
}

public static class PerformanceCalculator
{
    public static readonly (string Label, TimeSpan? Span)[] Periods =
    [
        ("24 h", TimeSpan.FromDays(1)), ("7 jours", TimeSpan.FromDays(7)), ("30 jours", TimeSpan.FromDays(30)),
        ("3 mois", TimeSpan.FromDays(91)), ("1 an", TimeSpan.FromDays(365)), ("Depuis le début", null),
    ];

    /// <param name="snapshots">Historique (trié ou non).</param>
    /// <param name="valueUsd">Valeur actuelle.</param>
    /// <param name="costBasisUsd">Coût d'achat actuel des positions ouvertes.</param>
    /// <param name="btcUsd">Cours actuel du bitcoin.</param>
    public static IReadOnlyList<PeriodPerformance> Compute(IReadOnlyList<PortfolioSnapshot> snapshots, decimal valueUsd, decimal costBasisUsd,
        decimal? btcUsd, DateTime nowUtc)
    {
        var snaps = snapshots.Where(s => s.ValueUsd > 0).OrderBy(s => s.TimestampUtc).ToList();
        var list = new List<PeriodPerformance>();
        foreach (var (label, span) in Periods)
        {
            if (span is null)
            {
                // Depuis le début : plus-value latente totale par rapport au coût d'achat ; bitcoin depuis le premier point d'historique.
                var first = snaps.FirstOrDefault();
                double? btc = first?.BtcPriceUsd is > 0 && btcUsd is > 0 ? (double)(btcUsd.Value / first.BtcPriceUsd!.Value - 1) * 100 : null;
                list.Add(new PeriodPerformance(Loc.T(label), first?.TimestampUtc ?? nowUtc, false, costBasisUsd, valueUsd, costBasisUsd,
                    valueUsd - costBasisUsd, costBasisUsd > 0 ? (double)((valueUsd - costBasisUsd) / costBasisUsd) * 100 : null, btc));
                continue;
            }
            var target = nowUtc - span.Value;
            var start = snaps.LastOrDefault(s => s.TimestampUtc <= target);
            var partial = false;
            if (start is null)
            {
                start = snaps.FirstOrDefault();
                partial = true;
                // Historique trop court pour cette période (moins de la moitié couverte) : rien à afficher.
                if (start is null || nowUtc - start.TimestampUtc < span.Value / 2) continue;
            }
            var flow = costBasisUsd - start.CostBasisUsd;
            var gain = valueUsd - start.ValueUsd - flow;
            var denom = start.ValueUsd + flow / 2;
            double? ret = denom > 0 ? (double)(gain / denom) * 100 : null;
            double? btcPct = start.BtcPriceUsd is > 0 && btcUsd is > 0 ? (double)(btcUsd.Value / start.BtcPriceUsd.Value - 1) * 100 : null;
            list.Add(new PeriodPerformance(Loc.T(label), start.TimestampUtc, partial, start.ValueUsd, valueUsd, flow, gain, ret, btcPct));
        }
        return list;
    }
}
