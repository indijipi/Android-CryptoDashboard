using System.Reflection;
using CryptoFolio.Core.Localization;

namespace CryptoFolio.App.Services;

/// <summary>Informations « À propos » (partagé PC / mobile).</summary>
public static class AboutInfo
{
    public const string ContactEmail = "cryptodbapp@proton.me";
    public const string AppName = "CryptoDashboard";

    /// <summary>Version de l'application (ex. « 1.6.0 »).</summary>
    public static string Version
    {
        get
        {
            var asm = typeof(AboutInfo).Assembly;
            var v = asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                    ?? asm.GetName().Version?.ToString(3) ?? "?";
            var plus = v.IndexOf('+'); // « 1.6.0+abcdef » : on retire l'identifiant de compilation
            return plus > 0 ? v[..plus] : v;
        }
    }

    /// <summary>Date de la version (date de compilation, inscrite dans l'application au moment du build).</summary>
    public static DateTime? BuildDate =>
        typeof(AboutInfo).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(a => a.Key == "BuildDate")?.Value is { } s
        && DateTime.TryParseExact(s, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.None, out var d) ? d : null;

    public static string VersionLine => Loc.F("Version {0}", Version);

    public static string DateLine => BuildDate is { } d
        ? Loc.F("Version du {0}", d.ToString(Loc.T("d MMMM yyyy"), Loc.Culture))
        : "";

    public static string Description => Loc.T(
        "Suivi de portefeuille crypto, sans compte ni serveur : vos données restent sur votre appareil.");

    public static string Credits => Loc.T(
        "Cours : CoinGecko (gratuit, sans inscription) ou CoinMarketCap avec votre clé. Indice Fear & Greed : alternative.me. " +
        "Taux de change historiques : Banque centrale européenne (frankfurter.app). Icônes : Material Icons, police Open Sans.");

    public static string Disclaimer => Loc.T(
        "CryptoDashboard est un outil de suivi : il ne donne pas de conseil en investissement, et ses calculs de plus-values ne sont pas des montants à déclarer aux impôts.");

    public static string ContactLine => Loc.T("Contact, suggestions et signalement de bugs :");
}

/// <summary>Une rubrique du guide utilisateur.</summary>
public sealed record HelpSection(string Title, string Body);

/// <summary>Guide utilisateur (partagé PC / mobile), en français ou en anglais selon la langue de l'interface.</summary>
public static class HelpContent
{
    public static IReadOnlyList<HelpSection> Sections => Loc.IsEnglish ? English : French;

    private static readonly HelpSection[] French =
    [
        new("Bien démarrer",
            "Au premier lancement, trois choix vous sont proposés :\n" +
            "• Importer un fichier : l'export CSV de votre plateforme (Binance, Coinbase, Kraken, Bitpanda…). Voir « Importer un fichier CSV ».\n" +
            "• Saisir mes achats : ajoutez vos opérations une par une dans l'onglet Opérations.\n" +
            "• Restaurer une sauvegarde : un fichier .cfbackup venant de CryptoDashboard sur un autre appareil.\n\n" +
            "Aucun compte n'est nécessaire, et aucune clé API : les cours arrivent tout seuls."),
        new("Les cours",
            "Les cours viennent de CoinGecko, gratuitement et sans inscription. Ils sont mis à jour au démarrage, à intervalle régulier " +
            "(Paramètres › Source des cours) et avec le bouton d'actualisation (F5 sur PC, tirer vers le bas sur Android).\n\n" +
            "Une clé CoinMarketCap est facultative : si vous en avez une, collez-la dans Paramètres. En cas de problème avec CoinMarketCap, " +
            "l'application repasse automatiquement sur CoinGecko.\n\n" +
            "Sans connexion, les derniers cours connus restent affichés, avec la date et l'heure de leur mise à jour : la valeur de votre portefeuille ne tombe jamais à zéro."),
        new("Les opérations",
            "Chaque mouvement est une opération :\n" +
            "• Achat : crypto achetée avec de l'argent (euros, dollars). Indiquez le montant payé et les frais.\n" +
            "• Vente : crypto vendue contre de l'argent.\n" +
            "• Swap : échange d'une crypto contre une autre.\n" +
            "• Transfert : déplacement d'un wallet ou d'une plateforme à une autre (ne change pas la valeur).\n" +
            "• Récompense : crypto reçue gratuitement (airdrop, cashback…).\n" +
            "• Staking : intérêts reçus ; ils font baisser votre prix moyen d'achat.\n\n" +
            "Sur Android, le crayon à côté de la crypto ouvre la liste des cryptos proposées : ajoutez-en, masquez celles qui ne vous servent plus (elles restent comptées dans votre portefeuille) " +
            "ou supprimez celles qui n'ont aucune opération.\n\n" +
            "Touchez ou double-cliquez une opération pour la modifier ou la supprimer. Le prix moyen d'achat de chaque crypto est calculé automatiquement (prix moyen pondéré, frais compris)."),
        new("Importer un fichier CSV",
            "Exportez l'historique depuis votre plateforme, puis Paramètres › Importer un fichier CSV :\n" +
            "• Binance : Portefeuille › Historique des transactions › Exporter (ou l'historique des trades).\n" +
            "• Coinbase : Relevés › Historique des transactions (CSV).\n" +
            "• Kraken : Documents › Exporter › Registres (ledgers).\n" +
            "• Bitpanda : Historique › Exporter l'historique des transactions.\n" +
            "• Autre plateforme : format CryptoDashboard (colonnes date, type, received_asset, received_qty, sent_asset, sent_qty, value, value_currency, fee, fee_currency, note).\n\n" +
            "Les montants sont convertis en dollars au cours du jour de chaque opération. Les dépôts et retraits sont ignorés (ils ne changent pas la valeur). " +
            "Importer deux fois le même fichier ne crée pas de doublons. Une opération sans montant dans le fichier est marquée « valeur estimée » : vous pouvez la corriger."),
        new("Tableau de bord et performance",
            "Le tableau de bord résume la valeur du portefeuille, le coût de revient, les plus-values latentes et réalisées, la répartition et l'historique.\n\n" +
            "Sur Android, la case « Valeur du portefeuille » affiche aussi la valeur il y a 24 h et 7 jours, avec la variation. Elle est calculée avec les cryptos que vous détenez aujourd'hui, " +
            "aux cours d'alors : un achat récent n'apparaît donc pas comme un gain.\n\n" +
            "Touchez une crypto dans « Principales positions » pour ouvrir son détail, ou un wallet dans « Par wallet / exchange » pour voir les cryptos qui y sont stockées.\n\n" +
            "« Performance dans le temps » donne le rendement de chaque période (24 h, 7 jours, 30 jours, 3 mois, 1 an, depuis le début) sans compter vos achats comme un gain, " +
            "et le compare au bitcoin sur la même période : un écart positif signifie que vous faites mieux qu'un portefeuille « tout en BTC »."),
        new("Marché",
            "Les 100 premières cryptos avec leurs variations, les plus fortes hausses et baisses, et des indicateurs globaux. " +
            "Touchez ou cliquez une crypto pour ouvrir sa fiche : historique sur 30 jours, 3 mois ou 1 an, chiffres clés, présentation et liens."),
        new("Simulateur et paliers de vente",
            "« Et si j'investissais encore… ? » montre l'effet d'un nouvel achat sur votre prix moyen.\n\n" +
            "Les objectifs de vente par paliers permettent de prévoir plusieurs prix de vente, avec pour chacun la part de vos tokens à vendre. " +
            "Quand le cours atteint un palier, une notification vous prévient (si les alertes sont activées)."),
        new("Alertes",
            "Onglet Alertes : choisissez une crypto, « au-dessus de » ou « en dessous de », un prix, et le nombre de notifications :\n" +
            "• Une seule fois ;\n• 3 fois : une notification à chaque vérification des cours tant que le seuil reste franchi, trois fois au plus ;\n" +
            "• Indéfiniment : jusqu'à ce que vous désactiviez ou supprimiez l'alerte.\n\n" +
            "Chaque notification d'alerte a un bouton « Supprimer l'alerte ». L'interrupteur « Alertes activées » coupe tout (sur Android, plus aucune vérification en arrière-plan : économie de batterie).\n\n" +
            "Sur Android, les cours sont vérifiés en arrière-plan environ toutes les 30 minutes. Si les alertes arrivent en retard, réglez la batterie de CryptoDashboard sur « Non restreinte » dans les paramètres d'Android."),
        new("Sauvegardes et transfert PC ↔ téléphone",
            "« Exporter une sauvegarde » crée un fichier .cfbackup avec toutes vos données. Restaurez-le sur un autre PC ou sur le téléphone (et inversement) pour retrouver le même portefeuille.\n\n" +
            "Sauvegarde automatique : manuelle, tous les jours / semaines / mois, à la fermeture de l'application ou après chaque nouvelle opération, vers le dossier de votre choix : sur le téléphone ou dans Google Drive (sur Android : « Choisir un dossier », puis menu ☰ › Drive). Vous choisissez le nombre de sauvegardes gardées (30 par défaut) et si la date figure dans le nom du fichier.\n\n" +
            "La clé CoinMarketCap éventuelle n'est incluse que si vous définissez un mot de passe de sauvegarde : notez-le, il sera demandé pour restaurer."),
        new("Widget Android",
            "Appui long sur l'écran d'accueil › Widgets › CryptoDashboard : la valeur du portefeuille et sa variation sur 24 h, mises à jour avec les cours."),
        new("Confidentialité",
            "CryptoDashboard fonctionne sans compte et sans serveur. Vos opérations restent sur votre appareil ; seuls des cours publics sont téléchargés. " +
            "Les sauvegardes vont uniquement où vous le décidez. Aucune publicité, aucun traceur."),
        new("Problèmes fréquents",
            "• « Trop de demandes » : le service gratuit de cours limite le nombre d'appels par minute. Patientez une minute, l'application réessaie seule.\n" +
            "• Pas de notification : vérifiez que les alertes sont activées et que les notifications de CryptoDashboard sont autorisées (paramètres du système).\n" +
            "• Une crypto n'a pas de cours : elle est peut-être absente de CoinGecko. Ajoutez-la en saisie manuelle, puis indiquez son prix dans son détail (onglet Wallet sur Android, Portefeuille sur PC).\n" +
            "• Un fichier CSV n'est pas reconnu : écrivez-nous (À propos) avec quelques lignes d'exemple, montants modifiés."),
    ];

    private static readonly HelpSection[] English =
    [
        new("Getting started",
            "On first launch you get three choices:\n" +
            "• Import a file: your exchange's CSV export (Binance, Coinbase, Kraken, Bitpanda…). See \"Importing a CSV file\".\n" +
            "• Enter my purchases: add your transactions one by one in the Transactions tab.\n" +
            "• Restore a backup: a .cfbackup file from CryptoDashboard on another device.\n\n" +
            "No account and no API key are needed: prices arrive on their own."),
        new("Prices",
            "Prices come from CoinGecko, free and without sign-up. They are updated at startup, at a regular interval " +
            "(Settings › Price source) and with the refresh button (F5 on PC, pull down on Android).\n\n" +
            "A CoinMarketCap key is optional: if you have one, paste it in Settings. If CoinMarketCap has a problem, the app automatically falls back to CoinGecko.\n\n" +
            "Offline, the last known prices stay on screen with the date and time of their update: your portfolio value never drops to zero."),
        new("Transactions",
            "Every movement is a transaction:\n" +
            "• Buy: crypto bought with money (euros, dollars). Enter the amount paid and the fees.\n" +
            "• Sell: crypto sold for money.\n" +
            "• Swap: one crypto exchanged for another.\n" +
            "• Transfer: moving between wallets or exchanges (doesn't change the value).\n" +
            "• Reward: crypto received for free (airdrop, cashback…).\n" +
            "• Staking: interest received; it lowers your average buy price.\n\n" +
            "On Android, the pencil next to the crypto opens the list of cryptos on offer: add some, hide the ones you no longer need (they still count in your portfolio) " +
            "or delete those with no transactions.\n\n" +
            "Tap or double-click a transaction to edit or delete it. Each crypto's average buy price is computed automatically (weighted average, fees included)."),
        new("Importing a CSV file",
            "Export your history from your exchange, then Settings › Import a CSV file:\n" +
            "• Binance: Wallet › Transaction history › Export (or the trade history).\n" +
            "• Coinbase: Statements › Transaction history (CSV).\n" +
            "• Kraken: Documents › Export › Ledgers.\n" +
            "• Bitpanda: History › Export transaction history.\n" +
            "• Other exchanges: CryptoDashboard format (columns date, type, received_asset, received_qty, sent_asset, sent_qty, value, value_currency, fee, fee_currency, note).\n\n" +
            "Amounts are converted to dollars at each transaction's daily rate. Deposits and withdrawals are skipped (they don't change the value). " +
            "Importing the same file twice creates no duplicates. A transaction without an amount in the file is marked \"estimated value\": you can correct it."),
        new("Dashboard and performance",
            "The dashboard sums up portfolio value, cost basis, unrealized and realized gains, allocation and history.\n\n" +
            "On Android, the \"Portfolio value\" card also shows the value 24 hours and 7 days ago, with the change. It uses the cryptos you hold today " +
            "at the prices of that time, so a recent purchase does not show up as a gain.\n\n" +
            "Tap a crypto under \"Top holdings\" to open its details, or a wallet under \"By wallet / exchange\" to see the cryptos stored in it.\n\n" +
            "\"Performance over time\" shows each period's return (24h, 7 days, 30 days, 3 months, 1 year, since the start) without counting your purchases as gains, " +
            "and compares it with bitcoin over the same period: a positive gap means you beat an \"all in BTC\" portfolio."),
        new("Market",
            "The top 100 cryptos with their changes, biggest gainers and losers, and global indicators. " +
            "Tap or click a crypto to open its sheet: 30-day, 3-month or 1-year history, key figures, description and links."),
        new("Simulator and sell tiers",
            "\"What if I invested more…?\" shows how a new purchase changes your average price.\n\n" +
            "Tiered sell targets let you plan several sell prices, each with the share of your tokens to sell. " +
            "When the price reaches a tier, a notification tells you (if alerts are on)."),
        new("Alerts",
            "Alerts tab: pick a crypto, \"above\" or \"below\", a price, and how many notifications:\n" +
            "• Once;\n• 3 times: one notification at each price check while the threshold stays crossed, three at most;\n" +
            "• Indefinitely: until you disable or delete the alert.\n\n" +
            "Each alert notification has a \"Delete alert\" button. The \"Alerts on\" switch turns everything off (on Android, no more background checks: saves battery).\n\n" +
            "On Android, prices are checked in the background about every 30 minutes. If alerts arrive late, set CryptoDashboard's battery usage to \"Unrestricted\" in Android settings."),
        new("Backups and PC ↔ phone transfer",
            "\"Export a backup\" creates a .cfbackup file with all your data. Restore it on another PC or on the phone (and vice versa) to get the same portfolio.\n\n" +
            "Automatic backup: manual, daily / weekly / monthly, when the app closes or after each new transaction, to the folder of your choice: on the phone or in Google Drive (on Android: \"Choose a folder\", then ☰ menu › Drive). You choose how many backups to keep (30 by default) and whether the date is in the file name.\n\n" +
            "An optional CoinMarketCap key is only included if you set a backup password: write it down, it is required to restore."),
        new("Android widget",
            "Long-press the home screen › Widgets › CryptoDashboard: portfolio value and its 24h change, updated with prices."),
        new("Privacy",
            "CryptoDashboard works without an account or server. Your transactions stay on your device; only public prices are downloaded. " +
            "Backups go only where you decide. No ads, no trackers."),
        new("Common issues",
            "• \"Too many requests\": the free price service limits calls per minute. Wait a minute; the app retries on its own.\n" +
            "• No notification: check that alerts are on and that CryptoDashboard notifications are allowed (system settings).\n" +
            "• A crypto has no price: it may be missing from CoinGecko. Add it with manual entry, then set its price in its details (Wallet tab on Android, Portfolio on PC).\n" +
            "• A CSV file isn't recognized: write to us (About) with a few sample lines, amounts changed."),
    ];
}
