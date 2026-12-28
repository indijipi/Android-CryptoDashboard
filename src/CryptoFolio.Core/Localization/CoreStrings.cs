namespace CryptoFolio.Core.Localization;

/// <summary>Traductions anglaises des textes de CryptoFolio.Core. Clé = texte français exact.</summary>
internal static partial class CoreStrings
{
    public static readonly Dictionary<string, string> En = new(StringComparer.Ordinal)
    {
        ["Cette crypto est utilisée par des opérations : elle ne peut pas être supprimée, mais vous pouvez la masquer."] = "This crypto is used by transactions: it cannot be deleted, but you can hide it.",
        // Sauvegarde automatique
        [" (sans clé API : aucun mot de passe de sauvegarde défini)"] = " (without API key: no backup password set)",
        ["Sauvegarde réussie : {0} opérations{1}."] = "Backup successful: {0} transactions{1}.",
        ["Sauvegarde automatique impossible : "] = "Automatic backup failed: ",

        // Sauvegarde / restauration
        ["Un mot de passe est nécessaire pour inclure la clé API."] = "A password is required to include the API key.",
        ["Ce fichier n'est pas une sauvegarde CryptoFolio."] = "This file is not a CryptoDashboard backup.",
        ["La sauvegarde ne contient pas de base de données."] = "The backup does not contain a database.",
        ["Sauvegarde illisible."] = "Unreadable backup.",
        ["Ce fichier n'est pas une sauvegarde CryptoDashboard (archive invalide)."] = "This file is not a CryptoDashboard backup (invalid archive).",
        ["Cette sauvegarde ne contient pas de clé API."] = "This backup does not contain an API key.",
        ["La base contenue dans la sauvegarde est illisible ou n'est pas une base CryptoFolio."] = "The database in the backup is unreadable or is not a CryptoDashboard database.",
        ["Mot de passe incorrect."] = "Incorrect password.",
        ["La clé API de la sauvegarde est endommagée."] = "The backup's API key is corrupted.",

        // Types de wallet (valeurs enregistrées en base : à traduire seulement à l'affichage)
        ["Extension navigateur"] = "Browser extension",
        ["Autre"] = "Other",

        // Données de marché : liens et catégories
        ["Site officiel"] = "Official website",
        ["Livre blanc"] = "Whitepaper",
        ["Explorateur"] = "Explorer",
        ["Code source"] = "Source code",
        ["Page CoinMarketCap"] = "CoinMarketCap page",
        ["Page CoinGecko"] = "CoinGecko page",
        ["Blockchain (coin)"] = "Blockchain (coin)",
        ["Jeton (token)"] = "Token",

        // CoinMarketCap
        ["Aucune clé API CoinMarketCap n'est configurée (onglet Paramètres)."] = "No CoinMarketCap API key is configured (Settings tab).",
        ["CoinMarketCap ne répond pas (connexion lente ou absente). Les derniers cours connus sont conservés."] = "CoinMarketCap is not responding (slow or no connection). The last known prices are kept.",
        ["Pas de connexion à CoinMarketCap. Les derniers cours connus sont conservés. ({0})"] = "No connection to CoinMarketCap. The last known prices are kept. ({0})",
        ["Réponse inattendue de CoinMarketCap (HTTP {0})."] = "Unexpected response from CoinMarketCap (HTTP {0}).",
        ["Erreur CoinMarketCap (HTTP {0}) : {1}"] = "CoinMarketCap error (HTTP {0}): {1}",
        ["inconnue"] = "unknown",

        // Données de marché publiques
        ["Pas de connexion au service de données de marché."] = "No connection to the market data service.",
        ["Trop de demandes au service gratuit de données de marché : réessayez dans une minute."] = "Too many requests to the free market data service: try again in a minute.",
        ["Le service de données de marché a répondu {0}."] = "The market data service responded {0}.",
        ["Réponse inattendue du service de données de marché."] = "Unexpected response from the market data service.",

        // Fear & Greed
        ["Peur extrême"] = "Extreme fear",
        ["Peur"] = "Fear",
        ["Neutre"] = "Neutral",
        ["Avidité"] = "Greed",
        ["Avidité extrême"] = "Extreme greed",

        // Performance par période
        ["24 h"] = "24 h",
        ["7 jours"] = "7 days",
        ["30 jours"] = "30 days",
        ["3 mois"] = "3 months",
        ["1 an"] = "1 year",
        ["Depuis le début"] = "Since inception",

        // Calcul du portefeuille
        ["Opération #{0} du {1:d} : actif manquant."] = "Transaction #{0} of {1:d}: missing asset.",
        ["{0:d} : {1:0.########} {2} cédés alors que seulement {3:0.########} sont détenus."] = "{0:d}: {1:0.########} {2} disposed of while only {3:0.########} are held.",
        ["{0:d} : transfert de {1} sans wallet de destination, ignoré."] = "{0:d}: {1} transfer without a destination wallet, ignored.",
        ["{0:d} : transfert de {1:0.########} {2} depuis un wallet qui n'en contient que {3:0.########}."] = "{0:d}: transfer of {1:0.########} {2} from a wallet that holds only {3:0.########}.",

        // Service du portefeuille
        ["Chaque palier doit avoir un prix de vente positif."] = "Each tier must have a positive sell price.",
        ["Chaque pourcentage doit être compris entre 0 et 100 %."] = "Each percentage must be between 0 and 100%.",
        ["Le montant ne peut pas être négatif."] = "The amount cannot be negative.",
        ["Mise à jour des cours impossible : {0} Les derniers cours connus sont conservés."] = "Unable to update prices: {0} The last known prices are kept.",
        ["Aucun cours reçu. Les derniers cours connus sont conservés."] = "No prices received. The last known prices are kept.",
        ["Aucun cours reçu : {0} Les derniers cours connus sont conservés."] = "No prices received: {0} The last known prices are kept.",
        ["CoinMarketCap indisponible ({0}) : cours obtenus via CoinGecko."] = "CoinMarketCap unavailable ({0}): prices obtained from CoinGecko.",
        ["Opération introuvable."] = "Transaction not found.",
        ["Choisissez un wallet / exchange."] = "Choose a wallet / exchange.",
        ["Choisissez la crypto reçue."] = "Choose the crypto received.",
        ["La quantité doit être positive."] = "The quantity must be positive.",
        ["Indiquez le montant payé."] = "Enter the amount paid.",
        ["Choisissez la crypto vendue."] = "Choose the crypto sold.",
        ["Choisissez les deux cryptos du swap."] = "Choose both cryptos of the swap.",
        ["Les deux cryptos du swap doivent être différentes."] = "The two cryptos of the swap must be different.",
        ["Les quantités doivent être positives."] = "Quantities must be positive.",
        ["Indiquez la valeur en USD de l'échange."] = "Enter the USD value of the swap.",
        ["Choisissez la crypto transférée."] = "Choose the crypto transferred.",
        ["Choisissez un wallet de destination différent."] = "Choose a different destination wallet.",
        ["La quantité envoyée doit être positive."] = "The quantity sent must be positive.",
        ["La quantité reçue ne peut pas dépasser la quantité envoyée."] = "The quantity received cannot exceed the quantity sent.",
        ["Les montants ne peuvent pas être négatifs."] = "Amounts cannot be negative.",
        ["Indiquez le wallet / exchange de ces opérations."] = "Enter the wallet / exchange for these transactions.",
        ["Indiquez un prix positif."] = "Enter a positive price.",
        ["Choisissez une crypto."] = "Choose a crypto.",
        ["Alerte introuvable."] = "Alert not found.",
        ["{0} au-dessus de {1}"] = "{0} above {1}",
        ["{0} en dessous de {1}"] = "{0} below {1}",
        ["Cours actuel : {0}"] = "Current price: {0}",
        ["(notification n° {0})"] = "(notification #{0})",
        ["(notification {0}/{1})"] = "(notification {0}/{1})",
        ["Palier de vente atteint : {0}"] = "Sell tier reached: {0}",
        ["Cours {0} ≥ palier {1} : vendre {2:0.##} % selon votre plan."] = "Price {0} ≥ tier {1}: sell {2:0.##}% according to your plan.",
        ["Le symbole est obligatoire."] = "The symbol is required.",
        ["Actif introuvable."] = "Asset not found.",
        ["Le nom du wallet est obligatoire."] = "The wallet name is required.",
        ["Un wallet « {0} » existe déjà."] = "A wallet named “{0}” already exists.",
        ["Wallet introuvable."] = "Wallet not found.",
        ["Ce wallet est utilisé par des opérations : il ne peut pas être supprimé."] = "This wallet is used by transactions: it cannot be deleted.",

        // Import CSV
        ["Import CSV"] = "CSV import",
        ["Inconnu"] = "Unknown",
        ["Binance : « Historique des transactions » (Portefeuille › Historique des transactions › Exporter) ou « Historique des trades ».\n" +
         "Coinbase : « Relevés » › Historique des transactions (CSV).\n" +
         "Kraken : « Documents » › Exporter › Registres (ledgers.csv).\n" +
         "Bitpanda : Historique › Exporter l'historique des transactions (CSV).\n" +
         "Autre plateforme : format CryptoDashboard (date, type, received_asset, received_qty, sent_asset, sent_qty, value, value_currency, fee, fee_currency, note)."] =
            "Binance: “Transaction History” (Wallet › Transaction History › Export) or “Trade History”.\n" +
            "Coinbase: “Statements” › Transaction history (CSV).\n" +
            "Kraken: “Documents” › Export › Ledgers (ledgers.csv).\n" +
            "Bitpanda: History › Export transaction history (CSV).\n" +
            "Other platform: CryptoDashboard format (date, type, received_asset, received_qty, sent_asset, sent_qty, value, value_currency, fee, fee_currency, note).",
        ["Format de fichier non reconnu."] = "Unrecognized file format.",
        ["{0:dd/MM/yyyy} : ligne ignorée ({1})"] = "{0:MM/dd/yyyy}: line skipped ({1})",
        ["date illisible « {0} »"] = "unreadable date “{0}”",
        ["{0:dd/MM/yyyy HH:mm} : opération Binance complexe ignorée ({1})"] = "{0:MM/dd/yyyy h:mm tt}: complex Binance transaction skipped ({1})",
        ["{0:dd/MM/yyyy} : conversion Coinbase illisible ({1})"] = "{0:MM/dd/yyyy}: unreadable Coinbase conversion ({1})",
        ["{0:dd/MM/yyyy} : échange Kraken incomplet ({1})"] = "{0:MM/dd/yyyy}: incomplete Kraken trade ({1})",
        ["cours de {0} introuvable"] = "price of {0} not found",
    };
}

