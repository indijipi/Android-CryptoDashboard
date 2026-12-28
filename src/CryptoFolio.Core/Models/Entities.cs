namespace CryptoFolio.Core.Models;

/// <summary>Type d'opération enregistrée dans le journal.</summary>
public enum TxKind
{
    /// <summary>Achat d'une crypto contre de la monnaie fiat (USD/EUR).</summary>
    Buy = 0,
    /// <summary>Vente d'une crypto contre de la monnaie fiat.</summary>
    Sell = 1,
    /// <summary>Échange d'une crypto contre une autre (vente + achat en une opération).</summary>
    Swap = 2,
    /// <summary>Déplacement d'une crypto d'un wallet/exchange vers un autre.</summary>
    Transfer = 3,
    /// <summary>Crypto reçue sans achat (airdrop, cashback…), comptée à sa valeur de marché.</summary>
    Reward = 4,
    /// <summary>
    /// Intérêts de staking : les unités s'ajoutent sans coût, ce qui fait baisser le prix moyen d'achat.
    /// La valeur à la réception est facultative et purement informative.
    /// </summary>
    Staking = 5,
}

public class Asset
{
    public int Id { get; set; }
    public string Symbol { get; set; } = "";
    public string Name { get; set; } = "";

    /// <summary>Identifiant CoinMarketCap (null pour un actif saisi manuellement).</summary>
    public int? CmcId { get; set; }
    public int? CmcRank { get; set; }

    /// <summary>Identifiant CoinGecko (cours sans clé API). Retrouvé automatiquement à partir du symbole si absent.</summary>
    public string? CoinGeckoId { get; set; }

    /// <summary>Vrai si le cours est mis à jour automatiquement (CoinGecko ou CoinMarketCap), faux pour un prix saisi à la main.</summary>
    public bool IsTracked => CmcId is not null || !string.IsNullOrEmpty(CoinGeckoId);

    public decimal? PriceUsd { get; set; }
    public double? Change24h { get; set; }
    public double? Change7d { get; set; }
    public DateTime? PriceUpdatedUtc { get; set; }

    /// <summary>Prix de vente visé (« Valeur finale » de l'Excel).</summary>
    public decimal? TargetPriceUsd { get; set; }
    public string? Notes { get; set; }

    public override string ToString() => string.IsNullOrWhiteSpace(Name) || Name == Symbol ? Symbol : $"{Symbol} — {Name}";
}

/// <summary>
/// Palier de vente d'une crypto : vendre <see cref="Percent"/> % des unités détenues quand le cours atteint <see cref="PriceUsd"/>.
/// </summary>
public class SellTarget
{
    public int Id { get; set; }
    public int AssetId { get; set; }
    public Asset? Asset { get; set; }
    public decimal PriceUsd { get; set; }
    /// <summary>Part des unités actuellement détenues à vendre à ce palier (0 à 100).</summary>
    public decimal Percent { get; set; }
    /// <summary>Moment où la notification « palier atteint » a été envoyée (null : pas encore atteint).</summary>
    public DateTime? AlertedUtc { get; set; }
}

/// <summary>Alerte de prix : prévenir quand le cours passe au-dessus (ou en dessous) d'un seuil.</summary>
public class PriceAlert
{
    public int Id { get; set; }
    public int AssetId { get; set; }
    public Asset? Asset { get; set; }
    /// <summary>Vrai : « au-dessus de », faux : « en dessous de ».</summary>
    public bool Above { get; set; } = true;
    public decimal PriceUsd { get; set; }
    public bool Enabled { get; set; } = true;
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    /// <summary>Dernier déclenchement.</summary>
    public DateTime? TriggeredUtc { get; set; }
    /// <summary>Nombre de notifications à envoyer : 1 (une seule fois), 3, ou 0 (indéfiniment, tant que l'alerte n'est pas désactivée ou supprimée).</summary>
    public int Repeat { get; set; } = 1;
    /// <summary>Notifications déjà envoyées depuis la création ou la dernière réactivation.</summary>
    public int TriggerCount { get; set; }
}

public class Wallet
{
    public int Id { get; set; }
    public string Name { get; set; } = "";

    /// <summary>CEX, Cold Wallet, DEX, Staking… (voir <see cref="WalletTypes"/>).</summary>
    public string? Type { get; set; }

    public override string ToString() => Name;
}

public static class WalletTypes
{
    public static readonly string[] All =
    [
        "CEX", "Cold Wallet", "DEX", "Android Wallet", "Windows Wallet", "Extension navigateur", "Staking", "Autre",
    ];

    public const string ColdWallet = "Cold Wallet";

    /// <summary>Wallets matériels proposés par défaut pour le nom d'un nouveau wallet (ordre alphabétique).</summary>
    public static readonly string[] SuggestedNames =
    [
        "Ledger Atom", "Ledger Flex", "Ledger Nano Gen5", "Ledger Nano S Plus", "Ledger Nano X", "Ledger Stax",
        "SafePal S1", "Tangem", "Trezor Safe 3", "Trezor Safe 5", "Trezor Safe 7",
    ];

    /// <summary>Modèles proposés qui ne sont pas déjà utilisés comme nom de wallet.</summary>
    public static IReadOnlyList<string> AvailableSuggestions(IEnumerable<Wallet> existing)
    {
        var used = existing.Select(w => w.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return SuggestedNames.Where(n => !used.Contains(n)).ToList();
    }
}

public class Transaction
{
    public int Id { get; set; }
    public DateTime Date { get; set; } = DateTime.Today;
    public TxKind Kind { get; set; }

    /// <summary>Wallet / exchange où a lieu l'opération (source pour un transfert).</summary>
    public int WalletId { get; set; }
    public Wallet? Wallet { get; set; }

    /// <summary>Destination d'un transfert.</summary>
    public int? ToWalletId { get; set; }
    public Wallet? ToWallet { get; set; }

    /// <summary>Crypto reçue (achat, swap, récompense, transfert).</summary>
    public int? AssetInId { get; set; }
    public Asset? AssetIn { get; set; }
    public decimal QtyIn { get; set; }

    /// <summary>Crypto cédée (vente, swap, transfert).</summary>
    public int? AssetOutId { get; set; }
    public Asset? AssetOut { get; set; }
    public decimal QtyOut { get; set; }

    /// <summary>
    /// Valeur en USD de l'opération : montant payé (achat), montant reçu (vente),
    /// valeur échangée (swap), valeur de marché (récompense). Ignorée pour un transfert.
    /// </summary>
    public decimal ValueUsd { get; set; }

    /// <summary>Frais en USD (ajoutés au coût d'un achat, déduits du produit d'une vente/d'un swap).</summary>
    public decimal FeeUsd { get; set; }

    /// <summary>
    /// Taux EUR/USD (prix d'un euro en dollars) au moment de la saisie. Il permet de retrouver le montant
    /// en euros d'un achat pour le « Total investi (€) ». Null pour les opérations importées d'Excel
    /// (leur montant en euros est inclus dans le montant de départ).
    /// </summary>
    public decimal? EurUsdRate { get; set; }

    /// <summary>Montant en euros débité pour un achat (frais compris), si le taux est connu.</summary>
    public decimal? InvestedEur => Kind == TxKind.Buy && EurUsdRate is > 0 ? (ValueUsd + FeeUsd) / EurUsdRate.Value : null;

    public string? Note { get; set; }

    /// <summary>Empreinte de la ligne d'origine pour une opération importée d'un fichier CSV (évite les doublons à la ré-importation).</summary>
    public string? ImportKey { get; set; }
}

/// <summary>Photo de la valeur du portefeuille, enregistrée à chaque mise à jour des cours.</summary>
public class PortfolioSnapshot
{
    public int Id { get; set; }
    public DateTime TimestampUtc { get; set; }
    public decimal ValueUsd { get; set; }
    public decimal CostBasisUsd { get; set; }
    public decimal? BtcPriceUsd { get; set; }
    public decimal? EurUsd { get; set; }
}

public class AppSetting
{
    public string Key { get; set; } = "";
    public string? Value { get; set; }
}
