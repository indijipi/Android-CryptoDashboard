using CryptoFolio.Core.Localization;
using CryptoFolio.Core.Portfolio;

namespace CryptoFolio.App.Services;

/// <summary>Ligne du tableau « Performance dans le temps » (partagé PC / mobile).</summary>
public sealed record PerfRow(
    string Period, string Return, double? ReturnValue, string Btc, double? BtcValue,
    string VsBtc, double? VsBtcValue, string Gain, double? GainValue, string Hint);

public static class PerformanceBoard
{
    /// <summary>Explication du tableau, dans la langue de l'interface.</summary>
    public static string Explanation => Loc.T(ExplanationFr);

    private const string ExplanationFr =
        "Rendement de chaque période hors apports et retraits (vos achats ne comptent pas comme un gain). " +
        "« Bitcoin » : variation du BTC sur la même période, c'est-à-dire ce qu'aurait fait un portefeuille « tout en BTC ». " +
        "Calculé à partir de l'historique enregistré à chaque mise à jour des cours.";

    public static IReadOnlyList<PerfRow> Build(PortfolioService service, DisplayCurrency currency)
    {
        var r = service.Result;
        return PerformanceCalculator.Compute(service.Snapshots, r.TotalValueUsd, r.TotalCostBasisUsd, service.BtcUsd, DateTime.UtcNow)
            .Select(p => new PerfRow(
                p.Label + (p.Partial ? "*" : ""),
                Fmt.RawPct(p.ReturnPct), p.ReturnPct,
                Fmt.RawPct(p.BtcPct), p.BtcPct,
                p.VsBtc is { } v ? (v >= 0 ? "+" : "") + v.ToString("0.0", Fmt.Culture) + " pts" : "—", p.VsBtc,
                currency.SignedMoney(p.GainUsd), (double)p.GainUsd,
                (p.Partial ? Loc.F("Historique disponible depuis le {0:dd/MM/yyyy} seulement. ", p.StartUtc.ToLocalTime()) : Loc.F("Depuis le {0:dd/MM/yyyy HH:mm}. ", p.StartUtc.ToLocalTime())) +
                (p.NetInvestedUsd != 0 ? Loc.F("Apports nets sur la période : {0}.", currency.SignedMoney(p.NetInvestedUsd)) : "")))
            .ToList();
    }
}
