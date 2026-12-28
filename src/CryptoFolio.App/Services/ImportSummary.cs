using CryptoFolio.Core.Import;
using CryptoFolio.Core.Localization;
using CryptoFolio.Core.Models;

namespace CryptoFolio.App.Services;

/// <summary>Textes de l'import CSV (partagés PC / mobile).</summary>
public static class ImportSummary
{
    /// <summary>Note de confidentialité, dans la langue de l'interface.</summary>
    public static string Privacy => Loc.T(PrivacyFr);

    private const string PrivacyFr =
        "Le fichier est lu sur cet appareil uniquement. Seuls des cours publics (CoinGecko, taux de change de la BCE) sont téléchargés " +
        "pour convertir les montants en dollars : aucune donnée personnelle n'est envoyée.";

    public static string Describe(CsvImportPreview p)
    {
        string Kind(TxKind k) => Loc.T(k switch
        {
            TxKind.Buy => "achat(s)", TxKind.Sell => "vente(s)", TxKind.Swap => "échange(s) crypto/crypto",
            TxKind.Staking => "intérêt(s) de staking", TxKind.Reward => "récompense(s)", _ => "opération(s)",
        });
        var lines = p.Operations.GroupBy(o => o.Kind).OrderBy(g => g.Key).Select(g => $"• {g.Count()} {Kind(g.Key)}");
        var cryptos = p.Operations.SelectMany(o => new[] { o.InSym, o.OutSym }).Where(s => s is not null).Distinct().Count();
        var text = Loc.F("Fichier {0} : {1} opération(s) sur {2} crypto(s)", Loc.T(p.PlatformName), p.Operations.Count, cryptos);
        if (p.Operations.Count > 0)
            text += Loc.F(", du {0:dd/MM/yyyy} au {1:dd/MM/yyyy}", p.Operations.Min(o => o.Date).ToLocalTime(), p.Operations.Max(o => o.Date).ToLocalTime());
        text += ".\n" + string.Join("\n", lines);
        if (p.IgnoredTransfers > 0)
            text += "\n\n" + Loc.F("{0} dépôt(s), retrait(s) ou transfert(s) ignorés : ils ne changent pas la valeur de votre portefeuille.", p.IgnoredTransfers);
        if (p.IgnoredOther > 0) text += "\n" + Loc.F("{0} ligne(s) non reconnue(s) ignorée(s).", p.IgnoredOther);
        if (p.EstimatedCount > 0)
            text += "\n\n" + Loc.F("{0} opération(s) sans montant dans le fichier : valeur estimée au cours du jour (ou au cours actuel au-delà d'un an). Vous pourrez la corriger dans le journal.", p.EstimatedCount);
        if (p.Warnings.Count > 0) text += "\n\n" + Loc.T("Remarques :") + "\n" + string.Join("\n", p.Warnings.Take(8).Select(w => "• " + w));
        text += "\n\n" + Loc.T("Les opérations déjà importées (même fichier importé deux fois) sont ignorées automatiquement.");
        return text;
    }
}
